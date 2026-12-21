using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JaketReworkInstaller;

internal sealed class MainForm : Form
{
    private static readonly Color BgDark = Color.FromArgb(14, 14, 17);
    private static readonly Color BgCard = Color.FromArgb(24, 24, 29);
    private static readonly Color BgInput = Color.FromArgb(32, 32, 39);
    private static readonly Color BorderCol = Color.FromArgb(52, 52, 62);
    private static readonly Color Accent = Color.FromArgb(204, 34, 48);
    private static readonly Color AccentHover = Color.FromArgb(230, 52, 66);
    private static readonly Color TextMain = Color.FromArgb(240, 240, 245);
    private static readonly Color TextMuted = Color.FromArgb(156, 158, 170);
    private static readonly Color OkGreen = Color.FromArgb(88, 200, 120);
    private static readonly Color WarnAmber = Color.FromArgb(240, 180, 68);

    private Label lblTitle;
    private Label lblSubtitle;
    private Button btnLang;

    private Label lblSteamStatus;
    private Label lblOnlineStatus;

    private Label lblFolderCaption;
    private ComboBox cmbTargets;
    private Button btnBrowse;
    private Button btnRescan;
    private Label lblTargetInfo;

    private CheckBox chkShortcut;
    private CheckBox chkForceBep;

    private Button btnInstall;
    private Button btnLocalZip;
    private Button btnUninstall;

    private ProgressBar progressBar;
    private RichTextBox txtLog;

    private Button btnLaunch;
    private Button btnOpenPlugin;
    private Button btnGitHub;

    private readonly List<GameCandidate> candidates = new();
    private ReleaseInfo latestMod;
    private ReleaseInfo latestBep;
    private bool busy;
    private CancellationTokenSource cts;
    private GameCandidate lastInstalledTarget;

    public MainForm()
    {
        BuildUi();
        ApplyLocalization();
        LoadIcon();
        Shown += async (_, __) => await InitAsync();
        FormClosing += (_, e) =>
        {
            if (busy)
            {
                cts?.Cancel();
            }
        };
    }

    private void LoadIcon()
    {
        try
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch { }
    }

    private Image LoadLogoPng()
    {
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("JaketReworkInstaller.icon.png");
            if (s != null) return Image.FromStream(s);
        }
        catch { }
        return null;
    }

    private void BuildUi()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        Text = "JaketRework Installer";
        ClientSize = new Size(650, 528);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BgDark;
        ForeColor = TextMain;
        Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

        // Header
        var pic = new PictureBox
        {
            Bounds = new Rectangle(22, 18, 48, 48),
            SizeMode = PictureBoxSizeMode.Zoom,
            Image = LoadLogoPng(),
            BackColor = Color.Transparent
        };
        Controls.Add(pic);

        lblTitle = new Label
        {
            Bounds = new Rectangle(82, 17, 420, 30),
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            ForeColor = TextMain,
            Text = "JaketRework"
        };
        Controls.Add(lblTitle);

        lblSubtitle = new Label
        {
            Bounds = new Rectangle(84, 46, 440, 20),
            Font = new Font("Segoe UI", 9f),
            ForeColor = TextMuted
        };
        Controls.Add(lblSubtitle);

        btnLang = CreateFlatButton("RU / EN", new Rectangle(552, 24, 76, 30), BgCard, BorderCol);
        btnLang.Click += (_, __) =>
        {
            Loc.IsRu = !Loc.IsRu;
            ApplyLocalization();
            RefreshStatusLabels();
            UpdateTargetInfo();
        };
        Controls.Add(btnLang);

        // Status strip card
        var statusCard = new Panel
        {
            Bounds = new Rectangle(22, 80, 606, 40),
            BackColor = BgCard
        };
        statusCard.Paint += DrawCardBorder;
        Controls.Add(statusCard);

        lblSteamStatus = new Label
        {
            Bounds = new Rectangle(14, 10, 290, 20),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = TextMuted
        };
        statusCard.Controls.Add(lblSteamStatus);

        lblOnlineStatus = new Label
        {
            Bounds = new Rectangle(306, 10, 286, 20),
            Font = new Font("Segoe UI", 9f),
            ForeColor = TextMuted,
            TextAlign = ContentAlignment.MiddleRight
        };
        statusCard.Controls.Add(lblOnlineStatus);

        // Folder card
        var folderCard = new Panel
        {
            Bounds = new Rectangle(22, 132, 606, 106),
            BackColor = BgCard
        };
        folderCard.Paint += DrawCardBorder;
        Controls.Add(folderCard);

        lblFolderCaption = new Label
        {
            Bounds = new Rectangle(14, 10, 560, 20),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = TextMain
        };
        folderCard.Controls.Add(lblFolderCaption);

        cmbTargets = new ComboBox
        {
            Bounds = new Rectangle(14, 34, 444, 28),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = BgInput,
            ForeColor = TextMain,
            FlatStyle = FlatStyle.Flat
        };
        cmbTargets.SelectedIndexChanged += (_, __) => UpdateTargetInfo();
        folderCard.Controls.Add(cmbTargets);

        btnBrowse = CreateFlatButton("...", new Rectangle(466, 33, 86, 28), BgInput, BorderCol);
        btnBrowse.Click += (_, __) => BrowseFolder();
        folderCard.Controls.Add(btnBrowse);

        btnRescan = CreateFlatButton("↻", new Rectangle(558, 33, 34, 28), BgInput, BorderCol);
        btnRescan.Font = new Font("Segoe UI Symbol", 11f);
        btnRescan.Click += async (_, __) => await ScanAsync();
        folderCard.Controls.Add(btnRescan);

        lblTargetInfo = new Label
        {
            Bounds = new Rectangle(14, 68, 578, 30),
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = TextMuted
        };
        folderCard.Controls.Add(lblTargetInfo);

        // Options card
        var optCard = new Panel
        {
            Bounds = new Rectangle(22, 250, 606, 44),
            BackColor = BgCard
        };
        optCard.Paint += DrawCardBorder;
        Controls.Add(optCard);

        chkShortcut = new CheckBox
        {
            Bounds = new Rectangle(14, 11, 340, 22),
            Checked = true,
            ForeColor = TextMain
        };
        optCard.Controls.Add(chkShortcut);

        chkForceBep = new CheckBox
        {
            Bounds = new Rectangle(356, 11, 236, 22),
            Checked = false,
            ForeColor = TextMuted
        };
        optCard.Controls.Add(chkForceBep);

        // Action buttons
        btnInstall = CreateFlatButton("", new Rectangle(22, 306, 316, 40), Accent, Accent);
        btnInstall.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        btnInstall.ForeColor = Color.White;
        btnInstall.MouseEnter += (_, __) => { if (btnInstall.Enabled) btnInstall.BackColor = AccentHover; };
        btnInstall.MouseLeave += (_, __) => { if (btnInstall.Enabled) btnInstall.BackColor = Accent; };
        btnInstall.Click += async (_, __) => await RunInstallAsync(null);
        Controls.Add(btnInstall);

        btnLocalZip = CreateFlatButton("", new Rectangle(348, 306, 160, 40), BgCard, BorderCol);
        btnLocalZip.Click += async (_, __) => await PickZipAndInstallAsync();
        Controls.Add(btnLocalZip);

        btnUninstall = CreateFlatButton("", new Rectangle(518, 306, 110, 40), BgCard, BorderCol);
        btnUninstall.ForeColor = Color.FromArgb(228, 110, 116);
        btnUninstall.Click += (_, __) => RunUninstall();
        Controls.Add(btnUninstall);

        // Progress + Log
        progressBar = new ProgressBar
        {
            Bounds = new Rectangle(22, 358, 606, 12),
            Minimum = 0,
            Maximum = 100,
            Style = ProgressBarStyle.Continuous
        };
        Controls.Add(progressBar);

        txtLog = new RichTextBox
        {
            Bounds = new Rectangle(22, 378, 606, 98),
            BackColor = Color.FromArgb(10, 10, 13),
            ForeColor = Color.FromArgb(204, 208, 218),
            BorderStyle = BorderStyle.FixedSingle,
            ReadOnly = true,
            Font = new Font("Consolas", 8.5f),
            WordWrap = true
        };
        Controls.Add(txtLog);

        // Footer buttons
        btnLaunch = CreateFlatButton("", new Rectangle(22, 484, 220, 32), Color.FromArgb(32, 66, 46), Color.FromArgb(52, 112, 74));
        btnLaunch.Enabled = false;
        btnLaunch.Click += (_, __) => LaunchGame();
        Controls.Add(btnLaunch);

        btnOpenPlugin = CreateFlatButton("", new Rectangle(252, 484, 220, 32), BgCard, BorderCol);
        btnOpenPlugin.Enabled = false;
        btnOpenPlugin.Click += (_, __) => OpenPluginFolder();
        Controls.Add(btnOpenPlugin);

        btnGitHub = CreateFlatButton("GitHub", new Rectangle(482, 484, 146, 32), BgCard, BorderCol);
        btnGitHub.Click += (_, __) =>
        {
            try { Process.Start("https://github.com/LanresX/JaketRework/releases"); } catch { }
        };
        Controls.Add(btnGitHub);
    }

    private Button CreateFlatButton(string text, Rectangle bounds, Color back, Color border)
    {
        var btn = new Button
        {
            Text = text,
            Bounds = bounds,
            BackColor = back,
            ForeColor = TextMain,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderColor = border;
        btn.FlatAppearance.BorderSize = 1;
        return btn;
    }

    private static void DrawCardBorder(object sender, PaintEventArgs e)
    {
        if (sender is Control c)
            ControlPaint.DrawBorder(e.Graphics, c.ClientRectangle, BorderCol, ButtonBorderStyle.Solid);
    }

    private void ApplyLocalization()
    {
        Text = Loc.T("JaketRework — Автоустановщик", "JaketRework — Auto-Installer");
        lblSubtitle.Text = Loc.T("Автоустановщик мода и BepInEx 5 x64 · Spacewar", "Mod & BepInEx 5 x64 auto-installer · Spacewar");
        lblFolderCaption.Text = Loc.T("Папка ULTRAKILL (или профиль Thunderstore / r2modman)", "ULTRAKILL folder (or Thunderstore / r2modman profile)");
        btnBrowse.Text = Loc.T("Обзор...", "Browse...");
        chkShortcut.Text = Loc.T("Ярлык на рабочем столе (прямой запуск)", "Desktop shortcut (direct launch)");
        chkForceBep.Text = Loc.T("Переустановить BepInEx 5", "Reinstall BepInEx 5");
        btnInstall.Text = Loc.T("Установить / Обновить", "Install / Update");
        btnLocalZip.Text = Loc.T("Из локального .zip", "From local .zip");
        btnUninstall.Text = Loc.T("Удалить мод", "Uninstall");
        btnLaunch.Text = Loc.T("Запустить ULTRAKILL", "Launch ULTRAKILL");
        btnOpenPlugin.Text = Loc.T("Открыть папку мода", "Open mod folder");
        btnLang.Text = Loc.IsRu ? "EN" : "RU";
    }

    private async Task InitAsync()
    {
        AppendLog(Loc.T("Ищу установленный ULTRAKILL...", "Searching for ULTRAKILL installations..."));
        RefreshStatusLabels();
        await ScanAsync();
        await CheckReleasesAsync();
    }

    private void RefreshStatusLabels()
    {
        bool running = InstallerCore.IsSteamRunning();
        bool installed = InstallerCore.IsSteamInstalled();
        if (running)
        {
            lblSteamStatus.ForeColor = OkGreen;
            lblSteamStatus.Text = Loc.T("● Steam запущен", "● Steam is running");
        }
        else if (installed)
        {
            lblSteamStatus.ForeColor = WarnAmber;
            lblSteamStatus.Text = Loc.T("● Steam не запущен (открой перед игрой)", "● Steam not running (open before playing)");
        }
        else
        {
            lblSteamStatus.ForeColor = WarnAmber;
            lblSteamStatus.Text = Loc.T("● Steam не найден", "● Steam not found");
        }

        if (latestMod != null)
        {
            lblOnlineStatus.ForeColor = latestMod.IsFallback ? WarnAmber : OkGreen;
            lblOnlineStatus.Text = Loc.T(
                $"Последний релиз: {latestMod.Version}  |  BepInEx {latestBep?.Version ?? InstallerCore.BepFallbackVersion}",
                $"Latest: {latestMod.Version}  |  BepInEx {latestBep?.Version ?? InstallerCore.BepFallbackVersion}");
        }
        else
        {
            lblOnlineStatus.ForeColor = TextMuted;
            lblOnlineStatus.Text = Loc.T("Проверяю GitHub...", "Checking GitHub...");
        }
    }

    private async Task ScanAsync()
    {
        SetBusy(true, false);
        try
        {
            string prev = (cmbTargets.SelectedItem as GameCandidate)?.Path;
            var found = await Task.Run(InstallerCore.DetectInstallations);
            candidates.Clear();
            candidates.AddRange(found);

            cmbTargets.Items.Clear();
            int selIdx = -1;
            for (int i = 0; i < candidates.Count; i++)
            {
                cmbTargets.Items.Add(candidates[i]);
                if (prev != null && candidates[i].Path.Equals(prev, StringComparison.OrdinalIgnoreCase))
                    selIdx = i;
            }
            if (candidates.Count > 0)
            {
                cmbTargets.SelectedIndex = selIdx >= 0 ? selIdx : 0;
                AppendLog(Loc.T($"Найдено установок/профилей: {candidates.Count}", $"Found installations/profiles: {candidates.Count}"));
            }
            else
            {
                AppendLog(Loc.T("ULTRAKILL не найден автоматически. Нажми «Обзор...» и выбери папку с ULTRAKILL.exe.", "ULTRAKILL was not found automatically. Click 'Browse...' and select the folder containing ULTRAKILL.exe."));
            }
            UpdateTargetInfo();
        }
        finally
        {
            SetBusy(false, false);
        }
    }

    private async Task CheckReleasesAsync()
    {
        try
        {
            using var tc = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var modTask = InstallerCore.FetchLatestModReleaseAsync(tc.Token);
            var bepTask = InstallerCore.FetchLatestBepInExReleaseAsync(tc.Token);
            await Task.WhenAll(modTask, bepTask);
            latestMod = modTask.Result;
            latestBep = bepTask.Result;
            RefreshStatusLabels();
            UpdateTargetInfo();
            if (latestMod.IsFallback)
                AppendLog(Loc.T("GitHub API недоступен — будет использована резервная ссылка на релиз " + latestMod.Version, "GitHub API unavailable — will use fallback URL for " + latestMod.Version));
        }
        catch { }
    }

    private void UpdateTargetInfo()
    {
        var c = cmbTargets.SelectedItem as GameCandidate;
        if (c == null)
        {
            lblTargetInfo.ForeColor = TextMuted;
            lblTargetInfo.Text = Loc.T("Папка не выбрана.", "No folder selected.");
            chkShortcut.Enabled = false;
            chkForceBep.Enabled = false;
            btnUninstall.Enabled = false;
            btnLaunch.Enabled = false;
            btnOpenPlugin.Enabled = false;
            return;
        }

        chkShortcut.Enabled = !c.IsModManagerProfile && !busy;
        chkForceBep.Enabled = !c.IsModManagerProfile && !busy;
        btnUninstall.Enabled = !busy && (c.HasJaketRework || c.HasLegacyConflict);
        btnLaunch.Enabled = !busy && !c.IsModManagerProfile && File.Exists(Path.Combine(c.Path, "ULTRAKILL.exe"));
        btnOpenPlugin.Enabled = !busy && Directory.Exists(Path.Combine(c.Path, "BepInEx", "plugins", "JaketRework"));

        string bepPart = c.IsModManagerProfile
            ? Loc.T("BepInEx: управляется менеджером", "BepInEx: managed by app")
            : c.HasValidBepInEx
                ? Loc.T($"BepInEx: {c.BepInExVersion} (OK)", $"BepInEx: {c.BepInExVersion} (OK)")
                : c.HasBepInEx
                    ? Loc.T($"BepInEx: {c.BepInExVersion ?? "?"} (нужно обновить до 5.4.21+)", $"BepInEx: {c.BepInExVersion ?? "?"} (needs 5.4.21+)")
                    : Loc.T("BepInEx: нет (поставлю сам)", "BepInEx: missing (will install)");

        string modPart = c.HasJaketRework
            ? Loc.T($"JaketRework: {c.JaketVersion ?? "?"}", $"JaketRework: {c.JaketVersion ?? "?"}")
            : Loc.T("JaketRework: не установлен", "JaketRework: not installed");

        string conflictPart = c.HasLegacyConflict
            ? Loc.T("  |  Есть старый Jaket (удалю)", "  |  Old Jaket found (will remove)")
            : "";

        lblTargetInfo.ForeColor = c.HasLegacyConflict ? WarnAmber : (c.HasJaketRework && (c.IsModManagerProfile || c.HasValidBepInEx) ? OkGreen : TextMuted);
        lblTargetInfo.Text = $"{bepPart}  |  {modPart}{conflictPart}";
    }

    private void BrowseFolder()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = Loc.T("Выбери папку с ULTRAKILL.exe (или папку профиля Thunderstore)", "Select the folder containing ULTRAKILL.exe (or a Thunderstore profile folder)"),
            ShowNewFolderButton = false
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var game = InstallerCore.InspectDirectory(dlg.SelectedPath, Loc.T("Выбрано вручную", "Selected manually"), false);
        var profile = game == null ? InstallerCore.InspectDirectory(dlg.SelectedPath, Loc.T("Профиль вручную", "Manual profile"), true) : null;
        var chosen = game ?? profile;
        if (chosen == null)
        {
            MessageBox.Show(
                this,
                Loc.T("В этой папке не найдены ULTRAKILL.exe + ULTRAKILL_Data (и это не профиль BepInEx).", "Could not find ULTRAKILL.exe + ULTRAKILL_Data (or a BepInEx profile) in this folder."),
                "JaketRework",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        for (int i = 0; i < candidates.Count; i++)
        {
            if (candidates[i].Path.Equals(chosen.Path, StringComparison.OrdinalIgnoreCase))
            {
                cmbTargets.SelectedIndex = i;
                return;
            }
        }
        candidates.Insert(0, chosen);
        cmbTargets.Items.Insert(0, chosen);
        cmbTargets.SelectedIndex = 0;
    }

    private async Task PickZipAndInstallAsync()
    {
        using var dlg = new OpenFileDialog
        {
            Title = Loc.T("Выбери архив JaketRework (*.zip)", "Select JaketRework archive (*.zip)"),
            Filter = "Zip archives (*.zip)|*.zip|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        await RunInstallAsync(dlg.FileName);
    }

    private async Task RunInstallAsync(string localZipPath)
    {
        var target = cmbTargets.SelectedItem as GameCandidate;
        if (target == null)
        {
            BrowseFolder();
            target = cmbTargets.SelectedItem as GameCandidate;
            if (target == null) return;
        }

        if (!target.IsModManagerProfile && InstallerCore.IsUltrakillRunning())
        {
            var dr = MessageBox.Show(
                this,
                Loc.T("ULTRAKILL сейчас запущен. Закрыть игру и продолжить установку?", "ULTRAKILL is currently running. Close it and continue installing?"),
                "JaketRework",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (dr != DialogResult.Yes) return;
            if (!InstallerCore.TryCloseUltrakill())
            {
                MessageBox.Show(this, Loc.T("Не удалось закрыть ULTRAKILL. Закрой вручную и попробуй снова.", "Could not close ULTRAKILL. Close it manually and retry."), "JaketRework", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        SetBusy(true, true);
        progressBar.Value = 0;
        cts = new CancellationTokenSource();

        var opts = new InstallOptions
        {
            CreateShortcut = chkShortcut.Checked,
            ForceReinstallBepInEx = chkForceBep.Checked,
            LocalModZipPath = localZipPath
        };

        var lastMsg = "";
        var progress = new Progress<InstallProgress>(p =>
        {
            int pct = Math.Max(0, Math.Min(100, p.Percent));
            progressBar.Value = pct;
            if (busy && btnInstall.Text != null)
                btnInstall.Text = Loc.T($"Установка... {pct}%", $"Installing... {pct}%");
            if (p.Message != lastMsg && !p.Message.Contains(" MB)"))
            {
                AppendLog(p.Message);
                lastMsg = p.Message;
            }
            else if (pct == 100 && p.Message != lastMsg)
            {
                AppendLog(p.Message);
                lastMsg = p.Message;
            }
        });

        try
        {
            var result = await Task.Run(() => InstallerCore.InstallAsync(target, opts, progress, cts.Token));
            if (result.Success)
            {
                lastInstalledTarget = target;
                progressBar.Value = 100;
                RefreshStatusLabels();
                var refreshed = InstallerCore.InspectDirectory(target.Path, target.Source, target.IsModManagerProfile);
                if (refreshed != null)
                {
                    int idx = cmbTargets.SelectedIndex;
                    candidates[idx] = refreshed;
                    cmbTargets.Items[idx] = refreshed;
                    cmbTargets.SelectedIndex = idx;
                }
                MessageBox.Show(this, result.Message, "JaketRework", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                AppendLog("ERR: " + result.Message);
                if (result.NeedsAdmin)
                {
                    var dr = MessageBox.Show(
                        this,
                        Loc.T(result.Message + "\n\nПерезапустить установщик от имени администратора?", result.Message + "\n\nRelaunch installer as Administrator?"),
                        "JaketRework",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);
                    if (dr == DialogResult.Yes) RelaunchAsAdmin();
                }
                else
                {
                    MessageBox.Show(this, result.Message, "JaketRework", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
        finally
        {
            cts.Dispose();
            cts = null;
            SetBusy(false, false);
            UpdateTargetInfo();
        }
    }

    private void RunUninstall()
    {
        var target = cmbTargets.SelectedItem as GameCandidate;
        if (target == null) return;
        var dr = MessageBox.Show(
            this,
            Loc.T("Удалить JaketRework из выбранной папки? BepInEx и другие моды останутся на месте.", "Remove JaketRework from the selected folder? BepInEx and other mods will be kept."),
            "JaketRework",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (dr != DialogResult.Yes) return;

        if (InstallerCore.UninstallMod(target, out string err))
        {
            AppendLog(Loc.T("JaketRework удалён.", "JaketRework removed."));
            var refreshed = InstallerCore.InspectDirectory(target.Path, target.Source, target.IsModManagerProfile);
            if (refreshed != null)
            {
                int idx = cmbTargets.SelectedIndex;
                candidates[idx] = refreshed;
                cmbTargets.Items[idx] = refreshed;
                cmbTargets.SelectedIndex = idx;
            }
        }
        else
        {
            MessageBox.Show(this, err, "JaketRework", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        UpdateTargetInfo();
    }

    private void LaunchGame()
    {
        var target = lastInstalledTarget ?? cmbTargets.SelectedItem as GameCandidate;
        if (target == null || target.IsModManagerProfile) return;
        string exe = Path.Combine(target.Path, "ULTRAKILL.exe");
        if (!File.Exists(exe)) return;

        if (!InstallerCore.IsSteamRunning())
        {
            var dr = MessageBox.Show(
                this,
                Loc.T("Steam сейчас не запущен. Без Steam мультиплеер не заработает. Всё равно запустить ULTRAKILL?", "Steam is not running. Multiplayer requires Steam. Launch ULTRAKILL anyway?"),
                "JaketRework",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (dr != DialogResult.Yes) return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                WorkingDirectory = target.Path,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "JaketRework", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenPluginFolder()
    {
        var target = cmbTargets.SelectedItem as GameCandidate;
        if (target == null) return;
        string dir = Path.Combine(target.Path, "BepInEx", "plugins", "JaketRework");
        if (Directory.Exists(dir))
        {
            try { Process.Start("explorer.exe", dir); } catch { }
        }
    }

    private void RelaunchAsAdmin()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = Application.ExecutablePath,
                Verb = "runas",
                UseShellExecute = true
            });
            Close();
        }
        catch { }
    }

    private void SetBusy(bool value, bool installing)
    {
        busy = value;
        btnInstall.Enabled = !value;
        btnLocalZip.Enabled = !value;
        btnBrowse.Enabled = !value;
        btnRescan.Enabled = !value;
        cmbTargets.Enabled = !value;
        btnUninstall.Enabled = !value && (cmbTargets.SelectedItem is GameCandidate c && (c.HasJaketRework || c.HasLegacyConflict));
        btnInstall.BackColor = value ? Color.FromArgb(90, 32, 38) : Accent;
        if (installing) btnInstall.Text = Loc.T("Установка...", "Installing...");
        else btnInstall.Text = Loc.T("Установить / Обновить", "Install / Update");
    }

    private void AppendLog(string line)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action<string>(AppendLog), line);
            return;
        }
        string ts = DateTime.Now.ToString("HH:mm:ss");
        txtLog.AppendText($"[{ts}] {line}{Environment.NewLine}");
        txtLog.SelectionStart = txtLog.TextLength;
        txtLog.ScrollToCaret();
    }
}
