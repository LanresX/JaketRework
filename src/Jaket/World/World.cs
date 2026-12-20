namespace Jaket.World;

using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

using Jaket.Content;
using Jaket.Input;
using Jaket.IO;
using Jaket.Net;
using Jaket.UI.Dialogs;

/// <summary> Class responsible for managing world objects and actions. </summary>
public class World
{
    static NewMovement nm => NewMovement.Instance;
    static StatsManager sm => StatsManager.Instance;

    /// <summary> Size of the pool of actions' arguments. </summary>
    public const int POOL = 32;
    /// <summary> Actions that were performed previously. </summary>
    private static bool[] performed = new bool[(byte.MaxValue + 1)];
    /// <summary> Vectors that were arguments of actions. </summary>
    private static Vector2[] pos = new Vector2[(byte.MaxValue + 1) * POOL];
    /// <summary> Number of recorded arguments per action. </summary>
    private static int[] counts = new int[byte.MaxValue + 1];

    /// <summary> Subscribes to several events for proper work. </summary>
    public static void Load()
    {
        Events.OnLoadingStart += () =>
        {
            if (LobbyController.Offline || LobbyController.IsOwner)
                Reset();

            if (LobbyController.Online && LobbyController.IsOwner && Pending != "Main Menu")
                Networking.Send(PacketType.Level, BufferSize, WriteData);
        };

        static void Restore()
        {
            if (LobbyController.Offline) return;

            ActionList.Each(a => !a.Dynamic, a => a.Perform(default));
            ActionList.Each(a => a.Dynamic && performed[a.Identifier], a =>
            {
                int count = Mathf.Min(counts[a.Identifier], POOL);
                for (int i = 0; i < count; i++)
                    a.Perform(pos[POOL * a.Identifier + i]);
            });
        }
        Events.OnLoad += Restore;
        Events.OnLobbyEnter += Restore;

        // Show welcome message when entering a level (not main menu)
        Events.OnLoad += () =>
        {
            if (Scene != "Main Menu" && !Settings.SkipWelcomeMessage)
            {
                Assets.Bundle.Hud2NS("welcome.developer");
            }
        };
    }

    /// <summary> Resets performed actions and their positions. </summary>
    public static void Reset() { performed.Clear(); pos.Clear(); counts.Clear(); }

    #region data

    /// <summary> Number of bytes that the world data takes in a snapshot. </summary>
    public static int BufferSize => BufferSizeFor(Jaket.Compat.AngryCompat.GetSceneKey(Pending ?? Scene));

    /// <summary> Number of bytes that the world data takes for a specific scene key. </summary>
    public static int BufferSizeFor(string sceneKey)
    {
        int entries = 0;
        for (int i = 0; i < performed.Length; i++) if (performed[i]) entries += Mathf.Min(counts[i], POOL);
        return 4 + (sceneKey ?? "").Length + Version.Readable.Length + Mathf.Min(performed.Count(b => b), byte.MaxValue) * 2 + entries * 8;
    }

    /// <summary> Writes the world data into a snapshot. </summary>
    public static void WriteData(Writer w) => WriteDataFor(w, Jaket.Compat.AngryCompat.GetSceneKey(Pending ?? Scene));

    /// <summary> Writes the world data for a specific scene key into a snapshot. </summary>
    public static void WriteDataFor(Writer w, string sceneKey)
    {
        w.String(sceneKey);
        w.String(Version.Readable);

        w.Byte((byte)(PrefsManager.Instance ? PrefsManager.Instance.GetInt("difficulty") : 0));
        int total = Mathf.Min(performed.Count(b => b), byte.MaxValue);
        w.Byte((byte)total);

        int written = 0;
        for (int i = 0; i < performed.Length && written < total; i++) if (performed[i])
        {
            int k = Mathf.Min(counts[i], POOL);

            w.Byte((byte)i);
            w.Byte((byte)k);

            for (int j = 0; j < k; j++) { w.Float(pos[POOL * i + j].x); w.Float(pos[POOL * i + j].y); }
            written++;
        }
    }

    /// <summary> Reads the world data from a snapshot. </summary>
    public static void ReadData(Reader r)
    {
        var sceneKey = r.String();
        var version = r.String();

        if (version != Version.Readable)
        {
            LobbyController.LeaveLobby();
            Log.Info("[LOBY] Left the lobby as the owner is outdated");
            return;
        }

        if (!Jaket.Compat.AngryCompat.TryLoadRemoteLevel(sceneKey))
            LoadScn(sceneKey);
        Reset();

        PrefsManager.Instance?.SetInt("difficulty", r.Byte());

        for (int n = r.Byte(); n > 0; n--)
        {
            if (r.Remaining < 2)
            {
                Log.Warning($"[WRLD] Truncated world snapshot entry header (remaining={r.Remaining})");
                break;
            }

            byte i = r.Byte();
            byte k = r.Byte();
            if (i >= performed.Length || k > POOL || r.Remaining < k * 8)
            {
                Log.Warning($"[WRLD] Invalid world snapshot entry id={i} count={k} remaining={r.Remaining}");
                break;
            }

            performed[i] = true;
            counts[i] = k;
            for (int j = 0; j < k; j++) pos[POOL * i + j] = new(r.Float(), r.Float());
        }
    }

    #endregion
    #region actions

    /// <summary> Returns whether the given action has already been performed. </summary>
    private static bool Performed(Action a, Vector2 p)
    {
        if (a.Reperformable)
        {
            int count = Mathf.Min(counts[a.Identifier], POOL);
            for (int i = 0; i < count; i++) if (pos[POOL * a.Identifier + i] == p) return true;
            return false;
        }
        else return performed[a.Identifier];
    }

    /// <summary> Records an action argument without evicting earlier entries once the pool is full. </summary>
    private static bool TryRecord(int id, Vector2 p)
    {
        if ((uint)id >= (uint)performed.Length) return false;
        int c = counts[id];
        if (c >= POOL) return false;

        performed[id] = true;
        pos[POOL * id + c] = p;
        counts[id] = c + 1;
        return true;
    }

    /// <summary> Performs an action with the given path and position in the outer world. </summary>
    public static void Perform(string path, Vector2 p)
    {
        if (LobbyController.Offline || Networking.Loading) return;

        ActionList.Each(a => a.Dynamic && a.Path == path && counts[a.Identifier] < POOL && !Performed(a, p), a =>
        {
            if (!TryRecord(a.Identifier, p)) return;
            Networking.Send(PacketType.WorldAction, 9, w =>
            {
                w.Byte((byte)a.Identifier);
                w.Float(p.x);
                w.Float(p.y);
            });

            if (Version.DEBUG) Log.Debug($"[WRLD] Performed an action {a.Path}#{a.Identifier} in the outer world");
        });
    }

    /// <summary> Performs an action with the given identifier and position in the inner world. </summary>
    public static void Perform(int id, Vector2 p)
    {
        if (LobbyController.Offline || Networking.Loading) return;

        var a = ActionList.At(id);
        if (a == null || Performed(a, p) || !TryRecord(id, p)) return;

        a.Perform(p);

        if (Version.DEBUG) Log.Debug($"[WRLD] Performed an action {a.Path}#{id} in the inner world");
    }

    #endregion
    #region harmony

    [HarmonyPatch(typeof(ObjectActivator), nameof(ObjectActivator.Activate), typeof(bool))]
    [HarmonyPostfix]
    static void Activate(ObjectActivator __instance)
    {
        Perform(__instance.Path(), default);
    }

    [HarmonyPatch(typeof(Button), "Press")]
    [HarmonyPostfix]
    static void Activate(Button __instance)
    {
        if (LobbyController.Offline || Networking.Loading || !__instance || !IsReal(__instance)) return;
        if (__instance.GetComponentInParent<PauseMenu>(true) || __instance.GetComponentInParent<OptionsMenuToManager>(true)) return;
        var canvas = __instance.GetComponentInParent<Canvas>();
        if (canvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay) return;

        Perform(__instance.Path(), default);
    }

    [HarmonyPatch(typeof(Glass), nameof(Glass.Shatter))]
    [HarmonyPostfix]
    static void Activate(Glass __instance)
    {
        Perform("window", new(__instance.transform.position.x, __instance.transform.position.z));
    }

    [HarmonyPatch(typeof(StatueActivator), "Start")]
    [HarmonyPostfix]
    static void Activate(StatueActivator __instance)
    {
        Perform("statue", new(__instance.transform.position.x, __instance.transform.position.z));
    }

    [HarmonyPatch(typeof(LimboSwitch), nameof(LimboSwitch.Pressed))]
    [HarmonyPostfix]
    static void Activate(LimboSwitch __instance)
    {
        Perform("switch", new(__instance.transform.position.x, __instance.transform.position.z));
    }

    [HarmonyPatch(typeof(Flammable), nameof(Flammable.Burn))]
    [HarmonyPostfix]
    static void Activate(Flammable __instance)
    {
        if (__instance.name == "Flammable") Perform("flammable", new(__instance.transform.position.x, __instance.transform.position.z));
    }

    [HarmonyPatch(typeof(ActivateArena), nameof(ActivateArena.Activate))]
    [HarmonyPrefix]
    static void Activate(ActivateArena __instance)
    {
        Perform("arena", new(__instance.transform.position.x, __instance.transform.position.z));
    }

    [HarmonyPatch(typeof(FinalDoor), nameof(FinalDoor.Open))]
    [HarmonyPrefix]
    static void Activate(FinalDoor __instance)
    {
        Perform("final", new(__instance.transform.position.x, __instance.transform.position.z));
    }

    [HarmonyPatch(typeof(CheckPoint), nameof(CheckPoint.ActivateCheckPoint))]
    [HarmonyPrefix]
    static bool Activate(CheckPoint __instance, ref bool ___inDuringResetSafety)
    {
        ___inDuringResetSafety = false;
        if (!sm) return false;

        if (sm.currentCheckPoint && sm.currentCheckPoint != __instance)
        {
            if (sm.currentCheckPoint.resetOnGetOtherCheckpoint)
                sm.currentCheckPoint.ReactivateCheckpoint();

            if (nm) nm.sameCheckpointRestarts = 0;
        }
        if (nm && nm.rb) __instance.gravity = nm.rb.GetGravityVector();
        sm.currentCheckPoint = __instance;

        if (nm && __instance.activateEffect != null && __instance.activateEffect.RuntimeKeyIsValid() && !__instance.invisible)
            Inst(__instance.activateEffect.ToAsset(), nm.transform.position);
        if (__instance.graphic) __instance.graphic.SetActive(false);

        __instance.activated = true;
        return false;
    }

    [HarmonyPatch(typeof(CheckPoint), nameof(CheckPoint.OnRespawn))]
    [HarmonyPrefix]
    static bool Respawn(CheckPoint __instance)
    {
        Vector3 spawnPos = __instance.transform.position + Vector3.up * 1.25f;
        float spawnYaw = __instance.transform.eulerAngles.y;
        bool teleportedToTeammate = false;

        // During online play (especially boss arenas with locked doors), respawn at an alive teammate
        // instead of behind the closed checkpoint wall/door.
        if (LobbyController.Online && Scene != "Endless" && Scene != "Level 0-S")
        {
            Jaket.Net.Types.RemotePlayer best = null;
            float bestDist = float.PositiveInfinity;

            Networking.Entities.Player(p =>
            {
                if (!p.HasAliveAgent) return;

                // Prefer the lobby owner (host), otherwise pick the closest alive teammate to the checkpoint.
                if (p.Id == LobbyController.LastOwner)
                {
                    best = p;
                    bestDist = -1f;
                    return;
                }

                float d = (p.RespawnPosition - spawnPos).sqrMagnitude;
                if (bestDist >= 0f && d < bestDist)
                {
                    best = p;
                    bestDist = d;
                }
            });

            if (best != null)
            {
                var target = best.RespawnPosition;
                if (Physics.Raycast(target + Vector3.up * 0.5f, Vector3.down, out var hit, 25f, EnvMask))
                    spawnPos = hit.point + Vector3.up * 1.25f;
                else
                    spawnPos = target;

                spawnYaw = best.RespawnYaw;
                teleportedToTeammate = true;
                if (Version.DEBUG) Log.Debug($"[WRLD] Respawning at alive teammate {best.Id} ({spawnPos})");
            }
        }

        if (!teleportedToTeammate) __instance.onRestart?.Invoke();
        __instance.toActivate?.SetActive(true);

        Movement.Respawn(spawnPos, spawnYaw, teleportedToTeammate);
        return false;
    }

    [HarmonyPatch(typeof(Door), nameof(Door.Optimize))]
    [HarmonyPrefix]
    static bool Unload() => false;

    #endregion
}
