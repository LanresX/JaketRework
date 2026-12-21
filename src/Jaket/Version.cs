namespace Jaket;

using BepInEx.Bootstrap;
using System.Collections.Generic;
using UnityEngine.Networking;

using Jaket.Assets;

/// <summary> Class that handles interactions with the repository of the mod. This includes checking for updates and fetching compatible mods. </summary>
public static class Version
{
    /// <summary> Current version of the project. </summary>
    public const string CURRENT = "2.1.3";
    /// <summary> Whether current build is debug. </summary>
    public const bool DEBUG = false;

    /// <summary> Repository of the project to fetch the data from. </summary>
    public const string REPO = "LanresX/JaketRework";
    /// <summary> Json fragments preceding the name and tag of the latest version. </summary>
    public const string TAG = "\"tag_name\": \"V", NAME = "\"name\": \"";
    /// <summary> Various access points. </summary>
    public const string GITHUB_API = "https://api.github.com", GITHUB_RAW = "https://raw.githubusercontent.com";

    /// <summary> Readable version includes beta tag. </summary>
    public static string Readable => DEBUG ? $"{CURRENT}-beta" : CURRENT;

    /// <summary> List of mods compatible with Jaket. </summary>
    public static string[] Compatible =
    {
        "Jaket",
        "JaketRework",
        "xzxADIxzx.JaketRework",
        "com.eternalUnion.angryLevelLoader",
        "com.eternalUnion.pluginconfigurator",
        "com.eternalUnion.pluginConfigurator",
        "com.github.end-4.notiffy",
        "Flazhik.HandPaint",
        "dev.flazhik.handpaint",
        "FixPluginTypesSerialization",
    };
    /// <summary> Whether at least one incompatible mod is loaded. </summary>
    public static bool HasIncompatibility;

    /// <summary> Fetches data from the given URL address. </summary>
    public static void Fetch(string url, Cons<string> cons, Cons<long> pst)
    {
        var req = UnityWebRequest.Get(url);
        req.SendWebRequest().completed += t =>
        {
            var r = (t as UnityWebRequestAsyncOperation)?.webRequest ?? req;
            try
            {
                if (r.result == UnityWebRequest.Result.Success && r.responseCode == 200)
                    cons?.Invoke(r.downloadHandler?.text ?? string.Empty);
                pst?.Invoke(r.responseCode);
            }
            catch (System.Exception ex)
            {
                Log.Warning($"[UPDT] Error handling response from '{url}': {ex.Message}");
            }
            finally
            {
                r.Dispose();
            }
        };
    }

    /// <summary> Fetches the latest version from GitHub and notifies players about it. </summary>
    public static void Check4Updates()
    {
        Log.Info("[UPDT] Checking for updates...");
        Fetch($"{GITHUB_API}/repos/{REPO}/releases/latest", res =>
        {
            int tagIndex = res.IndexOf(TAG);
            int nameIndex = res.IndexOf(NAME);
            if (tagIndex == -1 || nameIndex == -1)
            {
                Log.Warning("[UPDT] Couldn't extract the latest version of the project.");
                return;
            }

            tagIndex += TAG.Length;
            nameIndex += NAME.Length;
            int tagEnd = res.IndexOf('"', tagIndex);
            int nameEnd = res.IndexOf('"', nameIndex);
            if (tagEnd == -1 || nameEnd == -1)
            {
                Log.Warning("[UPDT] Malformed version metadata received from GitHub.");
                return;
            }

            var latest = res.Substring(tagIndex, tagEnd - tagIndex);
            var name = res.Substring(nameIndex, nameEnd - nameIndex);

            if (latest != CURRENT) Bundle.Hud("outdated-mod", false, CURRENT, latest, name);
        },
        code => Log.Info($"[UPDT] {(code == 200 ? "Fetched" : "Couldn't fetch")} the latest version of the project"));
    }

    /// <summary> Fetches the list of mods that are compatible with Jaket from GitHub. </summary>
    public static void FetchCompatible()
    {
        Log.Info("[UPDT] Fetching the list of compatible mods...");
        Fetch($"{GITHUB_RAW}/{REPO}/refs/heads/main/compatible-mods.json", res =>
        {
            List<string> merged = new(Compatible);
            // Strip single-line // comments before extracting quoted mod IDs
            var cleaned = System.Text.RegularExpressions.Regex.Replace(res, "//.*$", string.Empty, System.Text.RegularExpressions.RegexOptions.Multiline);
            int e = -1;
            while (true)
            {
                int s = cleaned.IndexOf('"', e + 1);
                if (s == -1) break;
                s++;
                e = cleaned.IndexOf('"', s);
                if (e == -1) break;

                var id = cleaned[s..e];
                if (!string.IsNullOrEmpty(id) && !merged.Contains(id)) merged.Add(id);
            }

            Compatible = merged.ToArray();
        }, code =>
        {
            List<string> incompatible = new();
            // Filter out BepInEx system plugins and only check actual game mods
            Chainloader.PluginInfos.Keys.Each(p => 
                !p.StartsWith("BepInEx.") && // Ignore BepInEx system plugins
                Compatible.All(c => c != p), 
                incompatible.Add);

            if (HasIncompatibility = incompatible.Count > 0)
                Log.Warning($"[UPDT] Incompatible mods found: {string.Join(", ", incompatible)}");
            else
                Log.Info("[UPDT] All of the loaded mods are compatible with the project");
        });
    }
}
