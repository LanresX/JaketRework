using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JaketReworkInstaller;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

        if (args.Length > 0 && (args[0] == "--check" || args[0] == "--install-dir"))
            return RunHeadless(args).GetAwaiter().GetResult();

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
        return 0;
    }

    private static async Task<int> RunHeadless(string[] args)
    {
        string outFile = GetArg(args, "--out");
        var sb = new StringBuilder();
        void Emit(string line) => sb.AppendLine(line);

        try
        {
            if (args[0] == "--check")
            {
                Emit("STEAM_INSTALLED=" + InstallerCore.IsSteamInstalled());
                Emit("STEAM_RUNNING=" + InstallerCore.IsSteamRunning());
                Emit("ULTRAKILL_RUNNING=" + InstallerCore.IsUltrakillRunning());
                var found = InstallerCore.DetectInstallations();
                Emit("FOUND_COUNT=" + found.Count);
                foreach (var c in found)
                    Emit($"FOUND|profile={c.IsModManagerProfile}|bep={c.BepInExVersion}|bepOk={c.HasValidBepInEx}|mod={c.JaketVersion}|legacy={c.HasLegacyConflict}|src={c.Source}|path={c.Path}");

                var mod = await InstallerCore.FetchLatestModReleaseAsync(CancellationToken.None);
                var bep = await InstallerCore.FetchLatestBepInExReleaseAsync(CancellationToken.None);
                Emit($"MOD_RELEASE|ver={mod.Version}|asset={mod.AssetName}|fallback={mod.IsFallback}|url={mod.DownloadUrl}");
                Emit($"BEP_RELEASE|ver={bep.Version}|asset={bep.AssetName}|fallback={bep.IsFallback}|url={bep.DownloadUrl}");
                return 0;
            }

            string dir = GetArg(args, "--install-dir");
            string zip = GetArg(args, "--zip");
            bool skipBep = HasFlag(args, "--no-bepinex");
            bool noShortcut = HasFlag(args, "--no-shortcut");

            var target = InstallerCore.InspectDirectory(dir, "CLI", false);
            if (target == null)
            {
                Emit("ERROR=Invalid game directory: " + dir);
                return 2;
            }

            var opts = new InstallOptions
            {
                CreateShortcut = !noShortcut,
                SkipBepInExDownload = skipBep,
                LocalModZipPath = zip
            };

            var progress = new SyncProgress(p => Emit($"[{p.Percent}%] {p.Message}"));
            var res = await InstallerCore.InstallAsync(target, opts, progress, CancellationToken.None);
            Emit("SUCCESS=" + res.Success);
            Emit("VERSION=" + res.InstalledVersion);
            Emit("BEP_VERSION=" + res.BepInExVersion);
            Emit("MESSAGE=" + res.Message.Replace('\n', ' '));
            return res.Success ? 0 : 1;
        }
        catch (Exception ex)
        {
            Emit("EXCEPTION=" + ex);
            return 3;
        }
        finally
        {
            if (!string.IsNullOrEmpty(outFile))
                File.WriteAllText(outFile, sb.ToString(), Encoding.UTF8);
        }
    }

    private sealed class SyncProgress : IProgress<InstallProgress>
    {
        private readonly Action<InstallProgress> handler;
        private readonly object sync = new();
        public SyncProgress(Action<InstallProgress> handler) => this.handler = handler;
        public void Report(InstallProgress value)
        {
            lock (sync) handler(value);
        }
    }

    private static string GetArg(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        return null;
    }

    private static bool HasFlag(string[] args, string name)
    {
        foreach (var a in args)
            if (string.Equals(a, name, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}
