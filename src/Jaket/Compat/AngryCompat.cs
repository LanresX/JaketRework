namespace Jaket.Compat;

using BepInEx.Bootstrap;
using HarmonyLib;
using System;
using System.Reflection;
using System.Text;

using Jaket.Content;
using Jaket.Net;
using Jaket.UI;
using Jaket.World;

/// <summary> Optional reflection-based integration for AngryLevelLoader custom levels (zero hard DLL dependency). </summary>
public static class AngryCompat
{
    public const string ANGRY_GUID = "com.eternalUnion.angryLevelLoader";
    public const string PREFIX = "angry:";

    public static bool Installed { get; private set; }

    private static Type sceneManagerType;
    private static Type pluginType;
    private static Type bundleType;
    private static Type levelType;

    private static PropertyInfo propIsInCustom;
    private static PropertyInfo propCurrentBundle;
    private static PropertyInfo propCurrentLevel;
    private static MethodInfo methodLoadLevel;
    private static MethodInfo methodTryGetBundle;
    private static MethodInfo methodTryGetLevelById;
    private static MethodInfo methodBundleGetLevel;

    private static FieldInfo fieldBundleGuid;
    private static PropertyInfo propBundleName;
    private static FieldInfo fieldLevelId;
    private static PropertyInfo propLevelName;

    private static Harmony harmony;
    private static bool loadingFromRemote;
    private static bool initialized;

    /// <summary> Detects AngryLevelLoader and caches reflection bindings if present. </summary>
    public static void Load()
    {
        if (initialized) return;
        initialized = true;

        try
        {
            Assembly angryAsm = null;
            if (Chainloader.PluginInfos.TryGetValue(ANGRY_GUID, out var info) && info?.Instance != null)
                angryAsm = info.Instance.GetType().Assembly;

            if (angryAsm == null)
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm.GetType("AngryLevelLoader.Managers.AngrySceneManager", false) != null)
                    {
                        angryAsm = asm;
                        break;
                    }
                }
            }

            if (angryAsm == null) return;

            sceneManagerType = angryAsm.GetType("AngryLevelLoader.Managers.AngrySceneManager", false);
            pluginType = angryAsm.GetType("AngryLevelLoader.Plugin", false);
            bundleType = angryAsm.GetType("AngryLevelLoader.Containers.BundleContainer", false);
            levelType = angryAsm.GetType("AngryLevelLoader.Containers.LevelContainer", false);

            if (sceneManagerType == null || pluginType == null || bundleType == null || levelType == null) return;

            propIsInCustom = sceneManagerType.GetProperty("isInCustomLevel", BindingFlags.Public | BindingFlags.Static);
            propCurrentBundle = sceneManagerType.GetProperty("currentBundleContainer", BindingFlags.Public | BindingFlags.Static);
            propCurrentLevel = sceneManagerType.GetProperty("currentLevelContainer", BindingFlags.Public | BindingFlags.Static);
            methodLoadLevel = sceneManagerType.GetMethod("LoadLevel", BindingFlags.Public | BindingFlags.Static, null, new[] { levelType, typeof(bool) }, null);

            methodTryGetBundle = pluginType.GetMethod("TryGetAngryBundleByGuid", BindingFlags.Public | BindingFlags.Static);
            methodTryGetLevelById = pluginType.GetMethod("TryGetAngryLevel", BindingFlags.Public | BindingFlags.Static);
            methodBundleGetLevel = bundleType.GetMethod("TryGetLevelContainer", BindingFlags.Public | BindingFlags.Instance);

            fieldBundleGuid = bundleType.GetField("bundleGuid", BindingFlags.Public | BindingFlags.Instance);
            propBundleName = bundleType.GetProperty("BundleName", BindingFlags.Public | BindingFlags.Instance);
            fieldLevelId = levelType.GetField("levelId", BindingFlags.Public | BindingFlags.Instance);
            propLevelName = levelType.GetProperty("LevelName", BindingFlags.Public | BindingFlags.Instance);

            if (propIsInCustom == null || methodLoadLevel == null) return;

            Installed = true;
            Log.Info("[ANGRY] Detected AngryLevelLoader; custom level sync enabled");

            // Notify lobby clients whenever the host launches a custom level via AngryLevelLoader UI.
            harmony = new Harmony("xzxADIxzx.Jaket.AngryCompat");
            var postfix = AccessTools.Method(typeof(AngryCompat), nameof(AfterHostLoadLevel));
            harmony.Patch(methodLoadLevel, postfix: new HarmonyMethod(postfix));
        }
        catch (Exception ex)
        {
            Installed = false;
            Log.Error("[ANGRY] Failed to initialize AngryLevelLoader integration", ex);
        }
    }

    /// <summary> Whether the local player is currently inside an AngryLevelLoader custom level. </summary>
    public static bool IsInCustomLevel
    {
        get
        {
            if (!Installed) return false;
            try { return propIsInCustom.GetValue(null) is true; }
            catch { return false; }
        }
    }

    /// <summary> Returns a readable display name for the current custom level, or null if in a vanilla level. </summary>
    public static string GetDisplayName()
    {
        if (!IsInCustomLevel) return null;
        try
        {
            var level = propCurrentLevel?.GetValue(null);
            var bundle = propCurrentBundle?.GetValue(null);
            var lvlName = level != null ? propLevelName?.GetValue(level) as string : null;
            var bndName = bundle != null ? propBundleName?.GetValue(bundle) as string : null;

            if (!string.IsNullOrEmpty(lvlName)) return lvlName;
            if (!string.IsNullOrEmpty(bndName)) return bndName;
            return "Custom Level";
        }
        catch { return "Custom Level"; }
    }

    /// <summary> Returns a network scene key (either vanilla scene name or angry:guid|levelId|levelName). </summary>
    public static string GetSceneKey(string fallbackScene)
    {
        if (!IsInCustomLevel) return fallbackScene;
        try
        {
            var bundle = propCurrentBundle?.GetValue(null);
            var level = propCurrentLevel?.GetValue(null);
            if (bundle == null || level == null) return fallbackScene;

            string guid = Sanitize(fieldBundleGuid?.GetValue(bundle) as string ?? "");
            string levelId = Sanitize(fieldLevelId?.GetValue(level) as string ?? "");
            string levelName = Sanitize(propLevelName?.GetValue(level) as string ?? "");

            if (string.IsNullOrEmpty(guid) && string.IsNullOrEmpty(levelId)) return fallbackScene;

            // Keep within Writer.String 1-byte ASCII length limit (255 bytes).
            string key = $"{PREFIX}{guid}|{levelId}|{levelName}";
            if (key.Length > 240) key = key[..240];
            return key;
        }
        catch { return fallbackScene; }
    }

    /// <summary> Attempts to load a remote level key; returns true if handled by AngryCompat. </summary>
    public static bool TryLoadRemoteLevel(string sceneKey)
    {
        if (string.IsNullOrEmpty(sceneKey) || !sceneKey.StartsWith(PREFIX)) return false;

        string payload = sceneKey[PREFIX.Length..];
        var parts = payload.Split('|');
        string bundleGuid = parts.Length > 0 ? parts[0] : "";
        string levelId = parts.Length > 1 ? parts[1] : "";
        string levelName = Sanitize(parts.Length > 2 ? parts[2] : levelId);

        if (!Installed)
        {
            UI.Chat?.Receive($"[red]AngryLevelLoader is required to join custom level: {levelName}");
            Log.Warning($"[ANGRY] Cannot load custom level '{levelName}' ({bundleGuid}|{levelId}): AngryLevelLoader not installed");
            return true;
        }

        try
        {
            // Skip duplicate load if we're already inside this exact custom level.
            if (IsInCustomLevel)
            {
                var curB = propCurrentBundle?.GetValue(null);
                var curL = propCurrentLevel?.GetValue(null);
                if (curB != null && curL != null
                    && (fieldBundleGuid?.GetValue(curB) as string) == bundleGuid
                    && (fieldLevelId?.GetValue(curL) as string) == levelId)
                {
                    return true;
                }
            }

            object levelContainer = null;

            if (!string.IsNullOrEmpty(bundleGuid) && methodTryGetBundle != null)
            {
                object[] bundleArgs = { bundleGuid, null };
                if ((bool)methodTryGetBundle.Invoke(null, bundleArgs) && bundleArgs[1] != null)
                {
                    object[] levelArgs = { levelId, null };
                    if (methodBundleGetLevel != null && (bool)methodBundleGetLevel.Invoke(bundleArgs[1], levelArgs))
                        levelContainer = levelArgs[1];
                }
            }

            if (levelContainer == null && !string.IsNullOrEmpty(levelId) && methodTryGetLevelById != null)
            {
                object[] args = { levelId, null };
                if ((bool)methodTryGetLevelById.Invoke(null, args))
                    levelContainer = args[1];
            }

            if (levelContainer == null)
            {
                UI.Chat?.Receive($"[red]Missing AngryLevelLoader level: {levelName} ({Sanitize(bundleGuid)})");
                Log.Warning($"[ANGRY] Bundle/level not found locally: guid='{bundleGuid}', id='{levelId}', name='{levelName}'");
                return true;
            }

            loadingFromRemote = true;
            try
            {
                Log.Info($"[ANGRY] Loading remote custom level '{levelName}' ({bundleGuid}|{levelId})");
                methodLoadLevel.Invoke(null, new[] { levelContainer, false });
            }
            finally
            {
                loadingFromRemote = false;
            }
        }
        catch (Exception ex)
        {
            Log.Error($"[ANGRY] Failed to load remote custom level '{levelName}'", ex);
            UI.Chat?.Receive($"[red]Failed to load custom level: {levelName}");
        }

        return true;
    }

    private static void AfterHostLoadLevel(object __0)
    {
        if (loadingFromRemote || LobbyController.Offline || !LobbyController.IsOwner || __0 == null) return;

        try
        {
            var levelId = Sanitize(fieldLevelId?.GetValue(__0) as string ?? "");
            var levelName = Sanitize(propLevelName?.GetValue(__0) as string ?? levelId);
            var bundleField = levelType?.GetField("bundleContainer", BindingFlags.Public | BindingFlags.Instance);
            var bundle = bundleField?.GetValue(__0);
            var bundleGuid = Sanitize(bundle != null ? fieldBundleGuid?.GetValue(bundle) as string ?? "" : "");

            string key = $"{PREFIX}{bundleGuid}|{levelId}|{levelName}";
            if (key.Length > 240) key = key[..240];

            Log.Info($"[ANGRY] Broadcasting custom level to lobby: {key}");
            Events.Post(() =>
            {
                if (LobbyController.Online && LobbyController.IsOwner)
                    Networking.Send(PacketType.Level, World.BufferSizeFor(key), w => World.WriteDataFor(w, key));
            });
        }
        catch (Exception ex)
        {
            Log.Error("[ANGRY] Failed to broadcast custom level", ex);
        }
    }

    private static string Sanitize(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var sb = new StringBuilder(value.Length);
        foreach (char c in value)
        {
            if (c >= 32 && c < 127 && c != '|' && c != '[' && c != ']') sb.Append(c);
        }
        return sb.ToString();
    }
}
