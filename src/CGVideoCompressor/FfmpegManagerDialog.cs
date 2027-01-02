using System.Diagnostics;

namespace CGVideoCompressor;

internal sealed class FfmpegManagerDialog : Form
{
    private readonly Label _currentStatus = new() { AutoSize = true, MaximumSize = new Size(720, 0) };
    private readonly Label _buildStatus = new() { AutoSize = true, MaximumSize = new Size(720, 0) };
    private readonly Label _capabilityStatus = new() { AutoSize = true, MaximumSize = new Size(720, 0) };
    private readonly CheckBox _licenseConsent = new()
    {
        AutoSize = true,
        Text = "I understand this downloads a third-party GPLv3 FFmpeg build from Gyan.dev and installs it for this Windows user."
    };
    private readonly ProgressBar _progress = new() { Dock = DockStyle.Fill, Minimum = 0, Maximum = 100, MinimumSize = new Size(0, 18) };
    private readonly Label _progressLabel = new() { Text = "Idle", AutoSize = true };
    private readonly TextBox _log = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, WordWrap = false, Font = new Font("Consolas", 9f) };
    private readonly Button _installButton = new() { Text = "Install / repair latest Essentials", AutoSize = true };
    private readonly Button _updateButton = new() { Text = "Check for updates", AutoSize = true };
    private readonly Button _openFolderButton = new() { Text = "Open managed folder", AutoSize = true };
    private readonly Button _closeButton = new() { Text = "Close", AutoSize = true };
    private readonly Button _cancelButton = new() { Text = "Cancel operation", AutoSize = true, Enabled = false };
    private CancellationTokenSource? _downloadCts;
    private CancellationTokenSource? _operationCts;
    private bool _busy;

    public bool ToolsChanged { get; private set; }

    public FfmpegManagerDialog()
    {
        Text = "FFmpeg Dependency Manager";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(760, 560);
        Size = new Size(860, 680);
        Font = new Font("Segoe UI", 9f);
        AutoScaleMode = AutoScaleMode.Dpi;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 8, Padding = new Padding(12) };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // title
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // package information
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // upstream links
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // license acknowledgement
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // current tools
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // action buttons
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // download progress
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // log

        var title = new Label
        {
            Text = "FFmpeg and FFprobe are managed separately from the application.",
            AutoSize = true,
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 10)
        };
        var info = new Label
        {
            Text = "Source: Gyan.dev Windows Essentials ZIP · currently pinned baseline: FFmpeg 9.1 · approximately 113 MB download. The installer checks the upstream SHA-256 before extracting only the required executables.",
            AutoSize = true,
            MaximumSize = new Size(800, 0),
            Margin = new Padding(0, 0, 0, 8)
        };
        var license = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        license.Controls.Add(_licenseConsent);
        var links = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 8) };
        var gyanLink = new LinkLabel { Text = "Gyan.dev build details", AutoSize = true, Margin = new Padding(0, 2, 18, 2) };
        gyanLink.LinkClicked += (_, _) => OpenUrl("https://www.gyan.dev/ffmpeg/builds/");
        var ffmpegLicenseLink = new LinkLabel { Text = "FFmpeg licensing information", AutoSize = true, Margin = new Padding(0, 2, 0, 2) };
        ffmpegLicenseLink.LinkClicked += (_, _) => OpenUrl("https://ffmpeg.org/legal.html");
        links.Controls.Add(gyanLink);
        links.Controls.Add(ffmpegLicenseLink);

        var status = new GroupBox { Text = "Current tools", Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8), Margin = new Padding(0, 4, 0, 8) };
        var statusLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, AutoSize = true };
        statusLayout.Controls.Add(_currentStatus, 0, 0);
        statusLayout.Controls.Add(_buildStatus, 0, 1);
        statusLayout.Controls.Add(_capabilityStatus, 0, 2);
        status.Controls.Add(statusLayout);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Padding = new Padding(0, 2, 0, 4),
            Margin = Padding.Empty
        };
        buttons.Controls.Add(_installButton);
        buttons.Controls.Add(_updateButton);
        buttons.Controls.Add(_openFolderButton);
        buttons.Controls.Add(_cancelButton);
        buttons.Controls.Add(_closeButton);

        var progressPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2
        };
        progressPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        progressPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        progressPanel.Controls.Add(_progressLabel, 0, 0);
        progressPanel.Controls.Add(_progress, 0, 1);

        var logGroup = new GroupBox { Text = "Installation log", Dock = DockStyle.Fill, Padding = new Padding(6) };
        logGroup.Controls.Add(_log);

        root.Controls.Add(title, 0, 0);
        root.Controls.Add(info, 0, 1);
        root.Controls.Add(links, 0, 2);
        root.Controls.Add(license, 0, 3);
        root.Controls.Add(status, 0, 4);
        root.Controls.Add(buttons, 0, 5);
        root.Controls.Add(progressPanel, 0, 6);
        root.Controls.Add(logGroup, 0, 7);
        Controls.Add(root);
        UiTheme.Apply(this);

        _installButton.Click += async (_, _) => await InstallLatestAsync();
        _updateButton.Click += async (_, _) => await CheckForUpdatesAsync();
        _openFolderButton.Click += (_, _) => OpenManagedFolder();
        _cancelButton.Click += (_, _) => { _operationCts?.Cancel(); _downloadCts?.Cancel(); };
        _closeButton.Click += (_, _) => Close();
        Shown += async (_, _) => await RefreshCurrentStatusAsync();
    }

    private async Task RefreshCurrentStatusAsync()
    {
        try
        {
            string? ffmpeg = FfTools.ResolveExecutable("ffmpeg");
            string? ffprobe = FfTools.ResolveExecutable("ffprobe");
            if (ffmpeg is null || ffprobe is null)
            {
                _currentStatus.Text = $"FFmpeg: {(ffmpeg is null ? "missing" : ffmpeg)}\nFFprobe: {(ffprobe is null ? "missing" : ffprobe)}";
                _buildStatus.Text = "Managed install: " + (await FfmpegDependencyManager.ReadManagedVersionAsync() ?? "not installed");
                _capabilityStatus.Text = "Install the Essentials build to add the required tools.";
                return;
            }

            ProcessResult version = await FfTools.RunCaptureAsync(ffmpeg, ["-hide_banner", "-version"], CancellationToken.None);
            string firstLine = version.StandardOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "FFmpeg found";
            bool x265 = await FfTools.HasEncoderAsync(ffmpeg, "libx265", CancellationToken.None);
            bool x264 = await FfTools.HasEncoderAsync(ffmpeg, "libx264", CancellationToken.None);
            bool ffv1 = await FfTools.HasEncoderAsync(ffmpeg, "ffv1", CancellationToken.None);
            bool nvenc = await FfTools.HasEncoderAsync(ffmpeg, "hevc_nvenc", CancellationToken.None);
            HashSet<string> filters = await FfTools.GetAvailableFiltersAsync(ffmpeg, CancellationToken.None);
            _currentStatus.Text = $"FFmpeg: {firstLine}\nPath: {ffmpeg}\nFFprobe: {ffprobe}";
            string managedVersion = await FfmpegDependencyManager.ReadManagedVersionAsync() ?? "not installed";
            _buildStatus.Text = $"Managed Gyan.dev install: {managedVersion} · active executable is {(FfmpegDependencyManager.IsManagedPath(ffmpeg) ? "managed" : "external/app-local")}.";
            _capabilityStatus.Text = $"Capabilities: libx265={x265}; libx264={x264}; ffv1={ffv1}; hevc_nvenc={nvenc}; libvmaf={filters.Contains("libvmaf")}; ssim={filters.Contains("ssim")}.";
            AddLog("Detected current FFmpeg and FFprobe executables.");
        }
        catch (Exception ex)
        {
            _currentStatus.Text = "Could not query current tools: " + ex.Message;
            AddLog("Status check warning: " + ex.Message);
        }
    }

    private async Task InstallLatestAsync()
    {
        if (!RequireLicenseConsent()) return;

        FfmpegBuildInfo build;
        string completionStatus = "Preparing download...";
        var checkCts = new CancellationTokenSource();
        _operationCts?.Dispose();
        _operationCts = checkCts;
        SetBusy(true, "Checking upstream release and SHA-256...");
        try
        {
            build = await FfmpegDependencyManager.FetchLatestReleaseInfoAsync(checkCts.Token);
            AddLog($"Latest upstream Essentials build: {build.Version}; checksum retrieved for the version-specific ZIP.");
        }
        catch (OperationCanceledException) when (checkCts.IsCancellationRequested)
        {
            completionStatus = "Release check cancelled.";
            AddLog("FFmpeg release check cancelled by the user.");
            return;
        }
        catch (Exception ex)
        {
            var answer = MessageBox.Show(this,
                "Could not check the current upstream version. Install the pinned FFmpeg 9.1 build using its verified SHA-256 instead?\n\n" + ex.Message,
                "Upstream check failed", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes || checkCts.IsCancellationRequested)
            {
                completionStatus = "Ready";
                return;
            }
            build = FfmpegDependencyManager.GetPinnedBuildInfo();
            AddLog("Using pinned fallback build FFmpeg 9.1.");
        }
        finally
        {
            if (ReferenceEquals(_operationCts, checkCts)) _operationCts = null;
            checkCts.Dispose();
            SetBusy(false, completionStatus);
        }

        await InstallBuildAsync(build);
    }

    private async Task CheckForUpdatesAsync()
    {
        // Get acknowledgement before entering the busy state so the checkbox is not disabled
        // when an update is subsequently offered for installation.
        if (!RequireLicenseConsent()) return;

        string completionStatus = "Ready";
        var checkCts = new CancellationTokenSource();
        _operationCts?.Dispose();
        _operationCts = checkCts;
        SetBusy(true, "Checking FFmpeg updates...");
        try
        {
            FfmpegBuildInfo latest = await FfmpegDependencyManager.FetchLatestReleaseInfoAsync(checkCts.Token);
            string? installed = await FfmpegDependencyManager.ReadManagedVersionAsync();
            string? installedHash = await FfmpegDependencyManager.ReadManagedSha256Async();
            bool sameHash = string.Equals(installedHash, latest.Sha256, StringComparison.OrdinalIgnoreCase);
            bool currentVersionParsed = Version.TryParse(installed, out Version? currentVersion);
            bool latestVersionParsed = Version.TryParse(latest.Version, out Version? latestVersion);
            bool versionParsed = currentVersionParsed && latestVersionParsed;
            bool installedAtLeastLatest = versionParsed && currentVersion!.CompareTo(latestVersion!) >= 0;
            bool sameVersionWithChangedPackage = versionParsed && currentVersion!.Equals(latestVersion) && !sameHash;
            if (installedAtLeastLatest && !sameVersionWithChangedPackage)
            {
                MessageBox.Show(this, $"The managed FFmpeg installation is current.\n\nInstalled: {installed}\nLatest: {latest.Version}\nSHA-256 matches: {sameHash}", "No update available", MessageBoxButtons.OK, MessageBoxIcon.Information);
                AddLog($"Update check: installed {installed}, latest {latest.Version}; no update available.");
                return;
            }

            string currentLabel = installed is null ? "No managed build installed" : $"{installed} (managed hash {(sameHash ? "matches" : "differs")})";
            DialogResult answer = MessageBox.Show(this,
                $"A newer or different official FFmpeg Essentials package is available.\n\nManaged build: {currentLabel}\nUpstream build: {latest.Version}\n\nDownload, verify and install it now?\nThe currently managed build is retained until the new build passes validation.",
                "FFmpeg update available", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer == DialogResult.Yes && !checkCts.IsCancellationRequested)
                await InstallBuildAsync(latest);
            else AddLog("Update check completed; installation not started.");
        }
        catch (OperationCanceledException) when (checkCts.IsCancellationRequested)
        {
            completionStatus = "Update check cancelled.";
            AddLog("FFmpeg update check cancelled by the user.");
        }
        catch (Exception ex)
        {
            AddLog("Update check failed: " + ex.Message);
            MessageBox.Show(this, "Could not check for FFmpeg updates: " + ex.Message, "Update check failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (ReferenceEquals(_operationCts, checkCts)) _operationCts = null;
            checkCts.Dispose();
            SetBusy(false, completionStatus);
        }
    }

    private bool RequireLicenseConsent()
    {
        if (_licenseConsent.Checked) return true;
        MessageBox.Show(this,
            "Review the Gyan.dev and FFmpeg licensing links, then tick the GPLv3 acknowledgement before downloading the third-party build.",
            "Acknowledgement required", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return false;
    }

    private async Task InstallBuildAsync(FfmpegBuildInfo build)
    {
        string completionStatus = "Ready";
        _downloadCts?.Dispose();
        _downloadCts = new CancellationTokenSource();
        SetBusy(true, $"Downloading FFmpeg {build.Version}...");
        _progress.Value = 0;
        var progress = new Progress<FfmpegDownloadProgress>(p =>
        {
            if (IsDisposed) return;
            if (p.Percent.HasValue)
            {
                _progress.Style = ProgressBarStyle.Continuous;
                _progress.Value = (int)Math.Clamp(Math.Round(p.Percent.Value), 0, 100);
                _progressLabel.Text = $"Downloaded {FormatBytes(p.BytesReceived)} of {(p.TotalBytes.HasValue ? FormatBytes(p.TotalBytes.Value) : "unknown size")} ({p.Percent.Value:0.0}%)";
            }
            else
            {
                _progress.Style = ProgressBarStyle.Marquee;
                _progressLabel.Text = $"Downloaded {FormatBytes(p.BytesReceived)}...";
            }
        });
        try
        {
            FfmpegInstallResult result = await FfmpegDependencyManager.InstallAsync(build, progress, AddLog, _downloadCts.Token);
            ToolsChanged = true;
            _progress.Value = 100;
            _progressLabel.Text = $"FFmpeg {result.Version} installed and verified.";
            AddLog("Installed path: " + result.InstallDirectory);
            AddLog("Verified features: " + result.Capabilities.Summary);
            MessageBox.Show(this,
                $"FFmpeg {result.Version} Essentials was installed successfully.\n\nLocation:\n{result.InstallDirectory}\n\nThe installed build provides x265, x264, FFV1, and the capabilities listed in the installation log. NVENC is listed in the build but still requires a compatible NVIDIA GPU/driver at encode time.",
                "FFmpeg installation complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await RefreshCurrentStatusAsync();
        }
        catch (OperationCanceledException)
        {
            completionStatus = "Download cancelled; existing installation was kept.";
            AddLog("FFmpeg download/installation cancelled. Existing installation was left unchanged.");
        }
        catch (Exception ex)
        {
            completionStatus = "Installation failed; existing installation was kept.";
            AddLog("FFmpeg installation failed: " + ex);
            MessageBox.Show(this, ex.Message, "FFmpeg installation failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _downloadCts.Dispose();
            _downloadCts = null;
            _progress.Style = ProgressBarStyle.Continuous;
            SetBusy(false, completionStatus);
        }
    }

    private void SetBusy(bool busy, string status)
    {
        _busy = busy;
        _installButton.Enabled = !busy;
        _updateButton.Enabled = !busy;
        _openFolderButton.Enabled = !busy;
        _closeButton.Enabled = !busy;
        _cancelButton.Enabled = busy && (_operationCts is not null || _downloadCts is not null);
        _licenseConsent.Enabled = !busy;
        _progressLabel.Text = status;
    }

    private void OpenManagedFolder()
    {
        try
        {
            Directory.CreateDirectory(FfmpegDependencyManager.ManagedRootDirectory);
            Process.Start(new ProcessStartInfo { FileName = FfmpegDependencyManager.ManagedRootDirectory, UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Could not open FFmpeg folder", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void AddLog(string message)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action<string>(AddLog), message); } catch { }
            return;
        }
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB"];
        double size = bytes;
        int unit = 0;
        while (size >= 1024 && unit < units.Length - 1) { size /= 1024; unit++; }
        return $"{size:0.0} {units[unit]}";
    }

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); }
        catch { }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_busy)
        {
            MessageBox.Show(this, "Wait for the FFmpeg download to stop, or cancel it before closing this window.", "Installation in progress", MessageBoxButtons.OK, MessageBoxIcon.Information);
            e.Cancel = true;
            return;
        }
        _downloadCts?.Cancel();
        base.OnFormClosing(e);
    }
}
