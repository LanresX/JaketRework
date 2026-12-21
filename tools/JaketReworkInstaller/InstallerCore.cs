using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace JaketReworkInstaller;

internal sealed class GameCandidate
{
    public string Path { get; set; }
    public string Source { get; set; }
    public bool IsModManagerProfile { get; set; }
    public bool HasBepInEx { get; set; }
    public bool HasWinHttp { get; set; }
    public bool HasDoorstopConfig { get; set; }
    public string BepInExVersion { get; set; }
    public bool HasValidBepInEx { get; set; }
    public bool HasJaketRework { get; set; }
    public string JaketVersion { get; set; }
    public bool HasLegacyConflict { get; set; }

    public string DisplayName => IsModManagerProfile
        ? $"[{Source}] {Path}"
        : $"{Path}  ({Source})";

    public override string ToString() => DisplayName;
}

internal sealed class ReleaseInfo
{
    public string Tag { get; set; }
    public string Version { get; set; }
    public string AssetName { get; set; }
    public string DownloadUrl { get; set; }
    public long SizeBytes { get; set; }
    public bool IsFallback { get; set; }
}

internal sealed class InstallProgress
{
    public int Percent { get; set; }
    public string Message { get; set; }
}

internal sealed class InstallOptions
{
    public bool CreateShortcut { get; set; } = true;
    public bool ForceReinstallBepInEx { get; set; }
    public bool SkipBepInExDownload { get; set; }
    public string LocalModZipPath { get; set; }
}

internal sealed class InstallResult
{
    public bool Success { get; set; }
    public bool NeedsAdmin { get; set; }
    public bool GameRunning { get; set; }
    public string Message { get; set; }
    public string InstalledVersion { get; set; }
    public string BepInExVersion { get; set; }
    public string PluginDir { get; set; }
}

internal static class InstallerCore
{
    public const string ModRepo = "LanresX/JaketRework";
    public const string ModApiLatest = "https://api.github.com/repos/LanresX/JaketRework/releases/latest";
    public const string ModFallbackVersion = "2.1.3";
    public const string ModFallbackAsset = "JaketRework-2.1.3.zip";
    public const string ModFallbackUrl = "https://github.com/LanresX/JaketRework/releases/download/V2.1.3/JaketRework-2.1.3.zip";

    public const string BepApiReleases = "https://api.github.com/repos/BepInEx/BepInEx/releases";
    public const string BepFallbackVersion = "5.4.23.6";
    public const string BepFallbackAsset = "BepInEx_win_x64_5.4.23.6.zip";
    public const string BepFallbackUrl = "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip";

    public static readonly Version MinBepInExVersion = new Version(5, 4, 21, 0);

    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = true,
            AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
        };
        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromMinutes(3)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("JaketRework-Installer/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static bool IsValidGameDirectory(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return false;
        try
        {
            return Directory.Exists(dir)
                && File.Exists(System.IO.Path.Combine(dir, "ULTRAKILL.exe"))
                && Directory.Exists(System.IO.Path.Combine(dir, "ULTRAKILL_Data"));
        }
        catch
        {
            return false;
        }
    }

    public static bool IsValidProfileDirectory(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return false;
        try
        {
            return Directory.Exists(dir)
                && (Directory.Exists(System.IO.Path.Combine(dir, "BepInEx"))
                    || File.Exists(System.IO.Path.Combine(dir, "mods.yml")));
        }
        catch
        {
            return false;
        }
    }

    public static GameCandidate InspectDirectory(string rawPath, string source, bool isProfile = false)
    {
        string path;
        try { path = System.IO.Path.GetFullPath(rawPath).TrimEnd('\\', '/'); }
        catch { return null; }

        if (isProfile)
        {
            if (!IsValidProfileDirectory(path)) return null;
        }
        else
        {
            if (!IsValidGameDirectory(path)) return null;
        }

        var c = new GameCandidate
        {
            Path = path,
            Source = source,
            IsModManagerProfile = isProfile
        };

        string bepDll = System.IO.Path.Combine(path, "BepInEx", "core", "BepInEx.dll");
        c.HasBepInEx = File.Exists(bepDll);
        c.HasWinHttp = File.Exists(System.IO.Path.Combine(path, "winhttp.dll"));
        c.HasDoorstopConfig = File.Exists(System.IO.Path.Combine(path, "doorstop_config.ini"));

        if (c.HasBepInEx)
        {
            c.BepInExVersion = ReadBepInExVersion(bepDll);
            var parsed = ParseVersionLoose(c.BepInExVersion);
            c.HasValidBepInEx = parsed != null && parsed.Major == 5 && parsed >= MinBepInExVersion
                && (isProfile || (c.HasWinHttp && c.HasDoorstopConfig));
        }

        string pluginDir = System.IO.Path.Combine(path, "BepInEx", "plugins", "JaketRework");
        string pluginDll = System.IO.Path.Combine(pluginDir, "JaketRework.dll");
        if (File.Exists(pluginDll))
        {
            c.HasJaketRework = true;
            c.JaketVersion = ReadManifestVersion(System.IO.Path.Combine(pluginDir, "manifest.json"))
                ?? ReadAssemblyVersion(pluginDll);
        }

        string pluginsRoot = System.IO.Path.Combine(path, "BepInEx", "plugins");
        c.HasLegacyConflict = File.Exists(System.IO.Path.Combine(pluginsRoot, "JaketRework.dll"))
            || File.Exists(System.IO.Path.Combine(pluginsRoot, "Jaket.dll"))
            || Directory.Exists(System.IO.Path.Combine(pluginsRoot, "Jaket"));

        return c;
    }

    public static List<GameCandidate> DetectInstallations()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var results = new List<GameCandidate>();

        void TryAddGame(string dir, string source)
        {
            if (string.IsNullOrWhiteSpace(dir)) return;
            string norm;
            try { norm = System.IO.Path.GetFullPath(dir).TrimEnd('\\', '/'); }
            catch { return; }
            if (seen.Contains(norm)) return;
            var candidate = InspectDirectory(norm, source, false);
            if (candidate != null)
            {
                seen.Add(norm);
                results.Add(candidate);
            }
        }

        void TryAddProfile(string dir, string source)
        {
            if (string.IsNullOrWhiteSpace(dir)) return;
            string norm;
            try { norm = System.IO.Path.GetFullPath(dir).TrimEnd('\\', '/'); }
            catch { return; }
            if (seen.Contains(norm)) return;
            var candidate = InspectDirectory(norm, source, true);
            if (candidate != null)
            {
                seen.Add(norm);
                results.Add(candidate);
            }
        }

        // 1. Next to installer exe (or parent folder)
        try
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            TryAddGame(baseDir, Loc.T("Рядом с установщиком", "Next to installer"));
            var parent = Directory.GetParent(baseDir);
            if (parent != null)
                TryAddGame(parent.FullName, Loc.T("Папка выше", "Parent folder"));
        }
        catch { }

        // 2. Steam registry + libraryfolders.vdf + appmanifest_1229490.acf
        foreach (string steamRoot in FindSteamRoots())
        {
            foreach (string lib in FindSteamLibraries(steamRoot))
            {
                string common = System.IO.Path.Combine(lib, "steamapps", "common");
                TryAddGame(System.IO.Path.Combine(common, "ULTRAKILL"), "Steam");

                string manifest = System.IO.Path.Combine(lib, "steamapps", "appmanifest_1229490.acf");
                if (File.Exists(manifest))
                {
                    try
                    {
                        string text = File.ReadAllText(manifest);
                        var m = Regex.Match(text, "\"installdir\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
                        if (m.Success)
                            TryAddGame(System.IO.Path.Combine(common, m.Groups[1].Value), "Steam");
                    }
                    catch { }
                }
            }
        }

        // 3. Uninstall registry keys
        foreach (string loc in FindUninstallLocations())
            TryAddGame(loc, Loc.T("Реестр Windows", "Windows Registry"));

        // 4. Common paths on every fixed drive (covers pirated / portable copies)
        string[] commonRelative =
        {
            @"Games\ULTRAKILL",
            @"ULTRAKILL",
            @"SteamLibrary\steamapps\common\ULTRAKILL",
            @"Steam\steamapps\common\ULTRAKILL",
            @"Program Files (x86)\Steam\steamapps\common\ULTRAKILL",
            @"Program Files\ULTRAKILL",
            @"Program Files (x86)\ULTRAKILL",
            @"Torrent\ULTRAKILL",
            @"Torrents\ULTRAKILL",
            @"Downloads\ULTRAKILL",
            @"GOG Games\ULTRAKILL"
        };

        DriveInfo[] drives;
        try { drives = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).ToArray(); }
        catch { drives = Array.Empty<DriveInfo>(); }

        foreach (var d in drives)
        {
            string root = d.RootDirectory.FullName;
            foreach (string rel in commonRelative)
                TryAddGame(System.IO.Path.Combine(root, rel), Loc.T("Диск " + root.TrimEnd('\\'), "Drive " + root.TrimEnd('\\')));

            // Shallow scan under root and common parent dirs for renamed folders (e.g., "ULTRAKILL v15c")
            string[] parents =
            {
                root,
                System.IO.Path.Combine(root, "Games"),
                System.IO.Path.Combine(root, "SteamLibrary", "steamapps", "common"),
                System.IO.Path.Combine(root, "Downloads"),
                System.IO.Path.Combine(root, "Torrent"),
                System.IO.Path.Combine(root, "Torrents")
            };
            foreach (string p in parents)
                ScanUltrakillSubfolders(p, 2, d.Name.TrimEnd('\\'), TryAddGame);
        }

        // 5. User profile folders (Desktop / Downloads / Documents)
        try
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string downloads = System.IO.Path.Combine(userProfile, "Downloads");
            foreach (string folder in new[] { desktop, downloads })
                ScanUltrakillSubfolders(folder, 2, Loc.T("Профиль", "User folder"), TryAddGame);
        }
        catch { }

        // 6. Thunderstore Mod Manager & r2modman profiles
        try
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var mgrRoots = new[]
            {
                new { Name = "Thunderstore", Path = System.IO.Path.Combine(appData, "Thunderstore Mod Manager", "DataFolder", "ULTRAKILL", "profiles") },
                new { Name = "r2modman", Path = System.IO.Path.Combine(appData, "r2modmanPlus-local", "ULTRAKILL", "profiles") }
            };
            foreach (var mgr in mgrRoots)
            {
                if (!Directory.Exists(mgr.Path)) continue;
                foreach (string profileDir in SafeGetDirectories(mgr.Path))
                {
                    string profileName = System.IO.Path.GetFileName(profileDir);
                    TryAddProfile(profileDir, $"{mgr.Name}: {profileName}");
                }
            }
        }
        catch { }

        return results;
    }

    private static void ScanUltrakillSubfolders(string startDir, int depth, string driveLabel, Action<string, string> add)
    {
        if (depth <= 0 || string.IsNullOrWhiteSpace(startDir) || !Directory.Exists(startDir)) return;

        foreach (string sub in SafeGetDirectories(startDir))
        {
            try
            {
                var attr = File.GetAttributes(sub);
                if ((attr & FileAttributes.ReparsePoint) != 0) continue;
            }
            catch { continue; }

            string name = System.IO.Path.GetFileName(sub);
            if (name.IndexOf("ultrakill", StringComparison.OrdinalIgnoreCase) >= 0)
                add(sub, Loc.T($"Найдено ({driveLabel})", $"Found ({driveLabel})"));

            if (depth > 1 && ShouldRecurse(name))
                ScanUltrakillSubfolders(sub, depth - 1, driveLabel, add);
        }
    }

    private static bool ShouldRecurse(string folderName)
    {
        if (string.IsNullOrEmpty(folderName)) return false;
        string lower = folderName.ToLowerInvariant();
        if (lower == "windows" || lower == "programdata" || lower == "$recycle.bin"
            || lower == "system volume information" || lower == "recovery" || lower == "node_modules"
            || lower == "appdata" || lower == "ultrakill_data" || lower == "bepinex" || lower == "steamapps")
            return false;
        return lower.Contains("ultrakill") || lower.Contains("game") || lower.Contains("torrent")
            || lower.Contains("repack") || lower.Contains("steam");
    }

    private static IEnumerable<string> SafeGetDirectories(string dir)
    {
        try { return Directory.GetDirectories(dir); }
        catch { return Array.Empty<string>(); }
    }

    private static List<string> FindSteamRoots()
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        TryAddReg(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath", roots);
        TryAddReg(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", roots);
        TryAddReg(Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath", roots);
        return roots.ToList();
    }

    private static void TryAddReg(RegistryKey hive, string subKey, string valueName, HashSet<string> target)
    {
        try
        {
            using var key = hive.OpenSubKey(subKey);
            var val = key?.GetValue(valueName) as string;
            if (!string.IsNullOrWhiteSpace(val) && Directory.Exists(val))
                target.Add(System.IO.Path.GetFullPath(val).Replace('/', '\\'));
        }
        catch { }
    }

    private static List<string> FindSteamLibraries(string steamRoot)
    {
        var libs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { steamRoot };
        string vdf = System.IO.Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
        if (!File.Exists(vdf)) return libs.ToList();

        try
        {
            string text = File.ReadAllText(vdf);
            foreach (Match m in Regex.Matches(text, "\"path\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase))
            {
                string p = m.Groups[1].Value.Replace("\\\\", "\\");
                if (Directory.Exists(p)) libs.Add(p);
            }
            foreach (Match m in Regex.Matches(text, "\"\\d+\"\\s*\"([A-Za-z]:\\\\\\\\[^\"]+)\""))
            {
                string p = m.Groups[1].Value.Replace("\\\\", "\\");
                if (Directory.Exists(p)) libs.Add(p);
            }
        }
        catch { }

        return libs.ToList();
    }

    private static List<string> FindUninstallLocations()
    {
        var list = new List<string>();
        var probes = new[]
        {
            Tuple.Create(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            Tuple.Create(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
            Tuple.Create(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
        };

        foreach (var probe in probes)
        {
            try
            {
                using var root = probe.Item1.OpenSubKey(probe.Item2);
                if (root == null) continue;
                foreach (string name in root.GetSubKeyNames())
                {
                    try
                    {
                        using var sub = root.OpenSubKey(name);
                        string display = sub?.GetValue("DisplayName") as string;
                        if (string.IsNullOrEmpty(display) || display.IndexOf("ULTRAKILL", StringComparison.OrdinalIgnoreCase) < 0)
                            continue;
                        string loc = sub?.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrWhiteSpace(loc)) list.Add(loc);
                    }
                    catch { }
                }
            }
            catch { }
        }
        return list;
    }

    public static bool IsSteamRunning()
    {
        try { return Process.GetProcessesByName("steam").Length > 0; }
        catch { return false; }
    }

    public static bool IsSteamInstalled() => FindSteamRoots().Count > 0;

    public static bool IsUltrakillRunning()
    {
        try { return Process.GetProcessesByName("ULTRAKILL").Length > 0; }
        catch { return false; }
    }

    public static bool TryCloseUltrakill()
    {
        try
        {
            var procs = Process.GetProcessesByName("ULTRAKILL");
            foreach (var p in procs)
            {
                try
                {
                    p.CloseMainWindow();
                    if (!p.WaitForExit(3000)) p.Kill();
                    p.WaitForExit(3000);
                }
                catch { }
            }
            return !IsUltrakillRunning();
        }
        catch { return false; }
    }

    public static async Task<ReleaseInfo> FetchLatestModReleaseAsync(CancellationToken ct)
    {
        try
        {
            using var resp = await Http.GetAsync(ModApiLatest, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var root = ser.Deserialize<Dictionary<string, object>>(json);
            if (root != null)
            {
                string tag = GetStr(root, "tag_name") ?? "";
                string ver = tag.TrimStart('v', 'V');
                var assets = root.ContainsKey("assets") ? root["assets"] as object[] : null;
                if (assets == null && root.ContainsKey("assets") && root["assets"] is System.Collections.ArrayList al)
                    assets = al.ToArray();

                Dictionary<string, object> chosen = null;
                if (assets != null)
                {
                    foreach (var obj in assets)
                    {
                        if (obj is not Dictionary<string, object> a) continue;
                        string name = GetStr(a, "name") ?? "";
                        if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                        if (name.IndexOf("JaketRework", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            chosen = a;
                            break;
                        }
                        if (chosen == null) chosen = a;
                    }
                }

                if (chosen != null)
                {
                    string url = GetStr(chosen, "browser_download_url");
                    if (!string.IsNullOrWhiteSpace(url))
                    {
                        return new ReleaseInfo
                        {
                            Tag = tag,
                            Version = string.IsNullOrWhiteSpace(ver) ? tag : ver,
                            AssetName = GetStr(chosen, "name"),
                            DownloadUrl = url,
                            SizeBytes = GetLong(chosen, "size")
                        };
                    }
                }
            }
        }
        catch { }

        return new ReleaseInfo
        {
            Tag = "V" + ModFallbackVersion,
            Version = ModFallbackVersion,
            AssetName = ModFallbackAsset,
            DownloadUrl = ModFallbackUrl,
            IsFallback = true
        };
    }

    public static async Task<ReleaseInfo> FetchLatestBepInExReleaseAsync(CancellationToken ct)
    {
        try
        {
            using var resp = await Http.GetAsync(BepApiReleases, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var list = ser.Deserialize<List<Dictionary<string, object>>>(json);
            if (list != null)
            {
                foreach (var rel in list)
                {
                    if (GetBool(rel, "prerelease") || GetBool(rel, "draft")) continue;
                    string tag = GetStr(rel, "tag_name") ?? "";
                    if (!tag.StartsWith("v5.", StringComparison.OrdinalIgnoreCase)) continue;

                    var assets = rel.ContainsKey("assets") && rel["assets"] is System.Collections.ArrayList al
                        ? al.ToArray()
                        : null;
                    if (assets == null) continue;

                    foreach (var obj in assets)
                    {
                        if (obj is not Dictionary<string, object> a) continue;
                        string name = GetStr(a, "name") ?? "";
                        if (name.IndexOf("win_x64", StringComparison.OrdinalIgnoreCase) >= 0
                            && name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                        {
                            string url = GetStr(a, "browser_download_url");
                            if (!string.IsNullOrWhiteSpace(url))
                            {
                                return new ReleaseInfo
                                {
                                    Tag = tag,
                                    Version = tag.TrimStart('v', 'V'),
                                    AssetName = name,
                                    DownloadUrl = url,
                                    SizeBytes = GetLong(a, "size")
                                };
                            }
                        }
                    }
                }
            }
        }
        catch { }

        return new ReleaseInfo
        {
            Tag = "v" + BepFallbackVersion,
            Version = BepFallbackVersion,
            AssetName = BepFallbackAsset,
            DownloadUrl = BepFallbackUrl,
            IsFallback = true
        };
    }

    public static async Task DownloadFileAsync(string url, string destPath, Action<long, long> onProgress, CancellationToken ct)
    {
        string partPath = destPath + ".part";
        string dir = System.IO.Path.GetDirectoryName(destPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        if (File.Exists(partPath)) File.Delete(partPath);

        using (var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
        {
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? -1;
            long received = 0;

            using (var src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using (var dst = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await src.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false)) > 0)
                {
                    await dst.WriteAsync(buffer, 0, read, ct).ConfigureAwait(false);
                    received += read;
                    onProgress?.Invoke(received, total);
                }
            }
        }

        if (File.Exists(destPath)) File.Delete(destPath);
        File.Move(partPath, destPath);
    }

    public static async Task<InstallResult> InstallAsync(
        GameCandidate target,
        InstallOptions opts,
        IProgress<InstallProgress> progress,
        CancellationToken ct)
    {
        void Report(int pct, string msg) => progress?.Report(new InstallProgress { Percent = pct, Message = msg });

        if (target == null || string.IsNullOrWhiteSpace(target.Path) || !Directory.Exists(target.Path))
            return new InstallResult { Success = false, Message = Loc.T("Папка ULTRAKILL не найдена.", "ULTRAKILL folder not found.") };

        if (!target.IsModManagerProfile && !IsValidGameDirectory(target.Path))
            return new InstallResult { Success = false, Message = Loc.T("В выбранной папке нет ULTRAKILL.exe и ULTRAKILL_Data.", "Selected folder does not contain ULTRAKILL.exe and ULTRAKILL_Data.") };

        if (!target.IsModManagerProfile && IsUltrakillRunning())
            return new InstallResult { Success = false, GameRunning = true, Message = Loc.T("ULTRAKILL сейчас запущен. Закрой игру перед установкой.", "ULTRAKILL is currently running. Close the game before installing.") };

        if (!CanWriteToDirectory(target.Path))
            return new InstallResult { Success = false, NeedsAdmin = true, Message = Loc.T("Нет прав на запись в папку игры. Запусти установщик от имени администратора.", "No write access to the game folder. Run the installer as Administrator.") };

        string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "JaketReworkInstaller_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            string pluginsRoot = System.IO.Path.Combine(target.Path, "BepInEx", "plugins");
            string pluginDir = System.IO.Path.Combine(pluginsRoot, "JaketRework");

            // Step 1: BepInEx 5 x64 (for direct game installs)
            string installedBepVer = target.BepInExVersion;
            if (!target.IsModManagerProfile)
            {
                bool needBep = opts.ForceReinstallBepInEx || !target.HasValidBepInEx;
                if (needBep && !opts.SkipBepInExDownload)
                {
                    Report(5, Loc.T("Проверяю последний BepInEx 5 x64...", "Checking latest BepInEx 5 x64..."));
                    var bep = await FetchLatestBepInExReleaseAsync(ct).ConfigureAwait(false);
                    string bepZip = System.IO.Path.Combine(tempDir, bep.AssetName);
                    Report(10, Loc.T($"Скачиваю BepInEx {bep.Version}...", $"Downloading BepInEx {bep.Version}..."));
                    await DownloadFileAsync(bep.DownloadUrl, bepZip, (got, total) =>
                    {
                        int p = total > 0 ? 10 + (int)(got * 30 / total) : 25;
                        string sizeText = total > 0 ? $"{got / 1048576.0:F1}/{total / 1048576.0:F1} MB" : $"{got / 1048576.0:F1} MB";
                        Report(p, Loc.T($"Скачиваю BepInEx {bep.Version} ({sizeText})", $"Downloading BepInEx {bep.Version} ({sizeText})"));
                    }, ct).ConfigureAwait(false);

                    Report(42, Loc.T("Распаковываю BepInEx 5 x64...", "Extracting BepInEx 5 x64..."));
                    ExtractZipSafe(bepZip, target.Path, null);
                    EnsureDoorstopEnabled(System.IO.Path.Combine(target.Path, "doorstop_config.ini"));
                    installedBepVer = ReadBepInExVersion(System.IO.Path.Combine(target.Path, "BepInEx", "core", "BepInEx.dll")) ?? bep.Version;
                }
                else
                {
                    EnsureDoorstopEnabled(System.IO.Path.Combine(target.Path, "doorstop_config.ini"));
                    Report(40, Loc.T($"BepInEx уже стоит ({installedBepVer ?? "ok"}) — пропускаю.", $"BepInEx already installed ({installedBepVer ?? "ok"}) — skipping."));
                }
            }
            else
            {
                Report(35, Loc.T("Профиль менеджера модов — BepInEx пропускаю.", "Mod manager profile — skipping BepInEx."));
            }

            // Step 2: Obtain JaketRework archive
            string modZip;
            string expectedVer = null;
            if (!string.IsNullOrWhiteSpace(opts.LocalModZipPath))
            {
                if (!File.Exists(opts.LocalModZipPath))
                    return new InstallResult { Success = false, Message = Loc.T("Выбранный .zip файл не найден.", "Selected .zip file not found.") };
                modZip = opts.LocalModZipPath;
                Report(55, Loc.T("Использую локальный архив: ", "Using local archive: ") + System.IO.Path.GetFileName(modZip));
            }
            else
            {
                Report(48, Loc.T("Проверяю последний релиз JaketRework...", "Checking latest JaketRework release..."));
                var modRel = await FetchLatestModReleaseAsync(ct).ConfigureAwait(false);
                expectedVer = modRel.Version;
                modZip = System.IO.Path.Combine(tempDir, modRel.AssetName);
                string fallbackNote = modRel.IsFallback ? Loc.T(" (резервная ссылка)", " (fallback URL)") : "";
                Report(52, Loc.T($"Скачиваю JaketRework {modRel.Version}{fallbackNote}...", $"Downloading JaketRework {modRel.Version}{fallbackNote}..."));
                await DownloadFileAsync(modRel.DownloadUrl, modZip, (got, total) =>
                {
                    int p = total > 0 ? 52 + (int)(got * 30 / total) : 68;
                    string sizeText = total > 0 ? $"{got / 1048576.0:F1}/{total / 1048576.0:F1} MB" : $"{got / 1048576.0:F1} MB";
                    Report(p, Loc.T($"Скачиваю JaketRework {modRel.Version} ({sizeText})", $"Downloading JaketRework {modRel.Version} ({sizeText})"));
                }, ct).ConfigureAwait(false);
            }

            // Validate archive layout before deleting old files
            string stripPrefix = DetectModZipPrefix(modZip);
            if (stripPrefix == null)
                return new InstallResult { Success = false, Message = Loc.T("В архиве не найден JaketRework.dll.", "JaketRework.dll was not found inside the archive.") };

            // Step 3: Clean old conflicting Jaket / JaketRework files (preserve logs\)
            Report(84, Loc.T("Чищу старые версии Jaket / JaketRework...", "Removing old Jaket / JaketRework files..."));
            Directory.CreateDirectory(pluginsRoot);
            DeleteFileSafe(System.IO.Path.Combine(pluginsRoot, "JaketRework.dll"));
            DeleteFileSafe(System.IO.Path.Combine(pluginsRoot, "Jaket.dll"));
            DeleteDirectorySafe(System.IO.Path.Combine(pluginsRoot, "Jaket"));

            string savedLogs = null;
            string oldLogs = System.IO.Path.Combine(pluginDir, "logs");
            if (Directory.Exists(oldLogs))
            {
                savedLogs = System.IO.Path.Combine(tempDir, "preserved_logs");
                CopyDirectory(oldLogs, savedLogs);
            }
            DeleteDirectorySafe(pluginDir);
            Directory.CreateDirectory(pluginDir);

            // Step 4: Extract JaketRework
            Report(88, Loc.T("Распаковываю JaketRework...", "Extracting JaketRework..."));
            ExtractZipSafe(modZip, pluginDir, stripPrefix);

            if (savedLogs != null)
                CopyDirectory(savedLogs, System.IO.Path.Combine(pluginDir, "logs"));

            // Step 5: Verify critical files
            string[] required =
            {
                "JaketRework.dll",
                "assets.bundle",
                System.IO.Path.Combine("bundles", "english.properties"),
                System.IO.Path.Combine("bundles", "russian.properties")
            };
            var missing = required.Where(r => !File.Exists(System.IO.Path.Combine(pluginDir, r))).ToList();
            if (missing.Count > 0)
            {
                return new InstallResult
                {
                    Success = false,
                    Message = Loc.T(
                        "Архив распакован неполно. Не хватает: " + string.Join(", ", missing),
                        "Archive extraction incomplete. Missing: " + string.Join(", ", missing))
                };
            }

            // Step 6: Optional Desktop shortcut
            if (!target.IsModManagerProfile && opts.CreateShortcut)
            {
                try
                {
                    CreateDesktopShortcut(target.Path);
                    Report(97, Loc.T("Создан ярлык «ULTRAKILL (JaketRework)» на рабочем столе.", "Created desktop shortcut 'ULTRAKILL (JaketRework)'."));
                }
                catch (Exception ex)
                {
                    Report(97, Loc.T("Не удалось создать ярлык: ", "Could not create shortcut: ") + ex.Message);
                }
            }

            string finalVer = ReadManifestVersion(System.IO.Path.Combine(pluginDir, "manifest.json"))
                ?? expectedVer
                ?? ReadAssemblyVersion(System.IO.Path.Combine(pluginDir, "JaketRework.dll"))
                ?? "?";

            Report(100, Loc.T($"Готово! Установлен JaketRework {finalVer}.", $"Done! Installed JaketRework {finalVer}."));
            return new InstallResult
            {
                Success = true,
                InstalledVersion = finalVer,
                BepInExVersion = installedBepVer,
                PluginDir = pluginDir,
                Message = Loc.T(
                    $"JaketRework {finalVer} установлен.\nЗапускай игру через ULTRAKILL.exe или созданный ярлык, не через кнопку «Играть» в Steam. Steam при этом должен быть открыт.",
                    $"JaketRework {finalVer} installed.\nLaunch the game via ULTRAKILL.exe or the desktop shortcut, not Steam's Play button. Make sure Steam is running.")
            };
        }
        catch (UnauthorizedAccessException)
        {
            return new InstallResult
            {
                Success = false,
                NeedsAdmin = true,
                Message = Loc.T("Нет прав на запись. Запусти установщик от имени администратора.", "Write permission denied. Run the installer as Administrator.")
            };
        }
        catch (Exception ex)
        {
            return new InstallResult
            {
                Success = false,
                Message = Loc.T("Ошибка установки: ", "Install failed: ") + ex.Message
            };
        }
        finally
        {
            DeleteDirectorySafe(tempDir);
        }
    }

    public static bool UninstallMod(GameCandidate target, out string error)
    {
        error = null;
        try
        {
            if (target == null || string.IsNullOrWhiteSpace(target.Path))
            {
                error = Loc.T("Папка не выбрана.", "No folder selected.");
                return false;
            }
            if (!target.IsModManagerProfile && IsUltrakillRunning())
            {
                error = Loc.T("Закрой ULTRAKILL перед удалением.", "Close ULTRAKILL before uninstalling.");
                return false;
            }
            string pluginsRoot = System.IO.Path.Combine(target.Path, "BepInEx", "plugins");
            DeleteDirectorySafe(System.IO.Path.Combine(pluginsRoot, "JaketRework"));
            DeleteFileSafe(System.IO.Path.Combine(pluginsRoot, "JaketRework.dll"));
            DeleteFileSafe(System.IO.Path.Combine(pluginsRoot, "Jaket.dll"));
            DeleteDirectorySafe(System.IO.Path.Combine(pluginsRoot, "Jaket"));
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static string DetectModZipPrefix(string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        string dllEntry = null;
        foreach (var e in zip.Entries)
        {
            string norm = e.FullName.Replace('\\', '/').TrimStart('/');
            if (norm.EndsWith("/JaketRework.dll", StringComparison.OrdinalIgnoreCase)
                || norm.Equals("JaketRework.dll", StringComparison.OrdinalIgnoreCase))
            {
                if (norm.IndexOf("BepInEx/plugins/JaketRework/JaketRework.dll", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    dllEntry = norm;
                    break;
                }
                if (dllEntry == null || norm.Length < dllEntry.Length)
                    dllEntry = norm;
            }
        }
        if (dllEntry == null) return null;
        int idx = dllEntry.LastIndexOf('/');
        return idx < 0 ? "" : dllEntry.Substring(0, idx + 1);
    }

    public static void ExtractZipSafe(string zipPath, string destDir, string stripPrefix)
    {
        string destRoot = System.IO.Path.GetFullPath(destDir);
        if (!destRoot.EndsWith(System.IO.Path.DirectorySeparatorChar.ToString()))
            destRoot += System.IO.Path.DirectorySeparatorChar;

        using var zip = ZipFile.OpenRead(zipPath);
        foreach (var entry in zip.Entries)
        {
            string entryPath = entry.FullName.Replace('\\', '/').TrimStart('/');
            if (string.IsNullOrEmpty(entryPath)) continue;

            if (!string.IsNullOrEmpty(stripPrefix))
            {
                if (!entryPath.StartsWith(stripPrefix, StringComparison.OrdinalIgnoreCase))
                    continue;
                entryPath = entryPath.Substring(stripPrefix.Length);
            }
            if (string.IsNullOrEmpty(entryPath)) continue;

            string relOs = entryPath.Replace('/', System.IO.Path.DirectorySeparatorChar);
            string fullTarget = System.IO.Path.GetFullPath(System.IO.Path.Combine(destRoot, relOs));
            if (!fullTarget.StartsWith(destRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Blocked unsafe zip entry path: " + entry.FullName);

            if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
            {
                Directory.CreateDirectory(fullTarget);
                continue;
            }

            string parent = System.IO.Path.GetDirectoryName(fullTarget);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
            entry.ExtractToFile(fullTarget, true);
        }
    }

    private static void EnsureDoorstopEnabled(string iniPath)
    {
        if (!File.Exists(iniPath)) return;
        try
        {
            string text = File.ReadAllText(iniPath);
            string updated = Regex.Replace(text, "^(\\s*enabled\\s*=\\s*)false\\b", "$1true", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            if (updated != text) File.WriteAllText(iniPath, updated);
        }
        catch { }
    }

    private static bool CanWriteToDirectory(string dir)
    {
        try
        {
            string probe = System.IO.Path.Combine(dir, ".jaket_write_test_" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void CopyDirectory(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (string file in Directory.GetFiles(src))
            File.Copy(file, System.IO.Path.Combine(dst, System.IO.Path.GetFileName(file)), true);
        foreach (string sub in Directory.GetDirectories(src))
            CopyDirectory(sub, System.IO.Path.Combine(dst, System.IO.Path.GetFileName(sub)));
    }

    private static void DeleteFileSafe(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
            }
        }
        catch { }
    }

    private static void DeleteDirectorySafe(string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return;
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                try { File.SetAttributes(f, FileAttributes.Normal); } catch { }
            }
            Directory.Delete(dir, true);
        }
        catch { }
    }

    public static void CreateDesktopShortcut(string gameDir)
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string linkPath = System.IO.Path.Combine(desktop, "ULTRAKILL (JaketRework).lnk");
        string exePath = System.IO.Path.Combine(gameDir, "ULTRAKILL.exe");

        Type shellType = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(shellType);
        object shortcut = null;
        try
        {
            shortcut = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { linkPath });
            var scType = shortcut.GetType();
            scType.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { exePath });
            scType.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { gameDir });
            scType.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { exePath + ",0" });
            scType.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { "Launch ULTRAKILL with JaketRework (Spacewar)" });
            scType.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, shortcut, null);
        }
        finally
        {
            if (shortcut != null && Marshal.IsComObject(shortcut)) Marshal.ReleaseComObject(shortcut);
            if (shell != null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
        }
    }

    public static string ReadBepInExVersion(string bepDll)
    {
        try
        {
            if (!File.Exists(bepDll)) return null;
            var info = FileVersionInfo.GetVersionInfo(bepDll);
            if (!string.IsNullOrWhiteSpace(info.FileVersion)) return info.FileVersion;
            return info.ProductVersion;
        }
        catch { return null; }
    }

    public static string ReadAssemblyVersion(string dll)
    {
        try
        {
            if (!File.Exists(dll)) return null;
            var info = FileVersionInfo.GetVersionInfo(dll);
            string pv = info.ProductVersion;
            if (!string.IsNullOrWhiteSpace(pv))
            {
                int plus = pv.IndexOf('+');
                return plus > 0 ? pv.Substring(0, plus) : pv;
            }
            return info.FileVersion;
        }
        catch { return null; }
    }

    public static string ReadManifestVersion(string manifestPath)
    {
        try
        {
            if (!File.Exists(manifestPath)) return null;
            var ser = new JavaScriptSerializer();
            var d = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(manifestPath));
            return GetStr(d, "version_number");
        }
        catch { return null; }
    }

    private static Version ParseVersionLoose(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var m = Regex.Match(raw, @"(\d+)\.(\d+)(?:\.(\d+))?(?:\.(\d+))?");
        if (!m.Success) return null;
        int a = int.Parse(m.Groups[1].Value);
        int b = int.Parse(m.Groups[2].Value);
        int c = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0;
        int d = m.Groups[4].Success ? int.Parse(m.Groups[4].Value) : 0;
        return new Version(a, b, c, d);
    }

    private static string GetStr(Dictionary<string, object> d, string key) =>
        d != null && d.TryGetValue(key, out var v) ? v as string : null;

    private static long GetLong(Dictionary<string, object> d, string key)
    {
        if (d == null || !d.TryGetValue(key, out var v) || v == null) return 0;
        try { return Convert.ToInt64(v); } catch { return 0; }
    }

    private static bool GetBool(Dictionary<string, object> d, string key)
    {
        if (d == null || !d.TryGetValue(key, out var v) || v == null) return false;
        try { return Convert.ToBoolean(v); } catch { return false; }
    }
}
