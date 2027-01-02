using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace CGVideoCompressor;

internal sealed class MainForm : Form
{
    private readonly TextBox _inputFolder = new() { Width = 520, ReadOnly = true };
    private readonly CheckBox _recursive = new() { Text = "Include subfolders", AutoSize = true };
    private readonly TextBox _outputFolderName = new() { Width = 230, Text = "Compressed" };
    private readonly RadioChoiceGroup _encoder = new("CPU x265", "NVIDIA NVENC", "CPU SVT-AV1");
    private readonly RadioChoiceGroup _resolution = new("Original", "720p");
    private readonly RadioChoiceGroup _fpsMode = new(FrameRateModes.Auto, FrameRateModes.KeepSource, FrameRateModes.Force2997);
    private readonly NumericUpDown _crf = MakeNumber(15, 40, 27);
    private readonly NumericUpDown _nvencCq = MakeNumber(15, 35, 24);
    private readonly NumericUpDown _svtAv1Crf = MakeNumber(0, 63, 30);
    private readonly NumericUpDown _svtAv1Preset = MakeNumber(0, 11, 8);
    private readonly ComboBox _x265Preset = MakeCombo("ultrafast", "superfast", "veryfast", "faster", "fast", "medium", "slow", "slower", "veryslow");
    private readonly RadioChoiceGroup _x265ContentProfile = new(X265ContentProfiles.Standard, X265ContentProfiles.CgLineArt, X265ContentProfiles.DarkScenes);
    private readonly ComboBox _nvencPreset = MakeCombo("p1", "p2", "p3", "p4", "p5", "p6", "p7");
    private readonly NumericUpDown _gop = MakeNumber(1, 10, 2);
    private readonly CheckBox _fastStart = new() { Text = "MP4 Fast Start", Checked = true, AutoSize = true };
    private readonly RadioChoiceGroup _audioMode = new("Keep original", "Gain (%)", "EBU R128");
    private readonly NumericUpDown _audioGain = MakeNumber(0, 200, 100);
    private readonly CheckBox _peakLimiter = new() { Text = "Peak limiter when boosting", Checked = true, AutoSize = true };
    private readonly NumericUpDown _loudnessTarget = MakeDecimalNumber(-24m, -10m, -16m, 1, 0.5m);
    private readonly NumericUpDown _truePeakTarget = MakeDecimalNumber(-9m, 0m, -1.5m, 1, 0.5m);
    private readonly NumericUpDown _audioBitrate = MakeNumber(64, 512, 256);
    private readonly CheckBox _qualityAssessmentEnabled = new() { Text = "Assess quality after encoding", AutoSize = true };
    private readonly RadioChoiceGroup _qualityMetricMode = new("Auto (VMAF → SSIM)", "VMAF only", "SSIM only");
    private readonly CheckBox _resumeBatch = new() { Text = "Resume batch (skip validated completed files)", Checked = true, AutoSize = true };
    private readonly CheckBox _discardIfNotSmaller = new() { Text = "Discard output if not smaller than source", Checked = false, AutoSize = true };
    private readonly Button _resetCheckpointButton = new() { Text = "Reset checkpoint...", AutoSize = true };
    private readonly Button _perFileSettingsButton = new() { Text = "Per-file settings...", AutoSize = true, Enabled = false };
    private readonly Button _compareButton = new() { Text = "Compare selected...", AutoSize = true, Enabled = false };
    private readonly Button _manageFfmpegButton = new() { Text = "Manage FFmpeg...", AutoSize = true };

    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoGenerateColumns = false,
        RowHeadersVisible = false,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
    };

    private readonly BindingList<VideoItem> _queue = [];
    private readonly ProgressBar _fileProgress = new() { Minimum = 0, Maximum = 100, Dock = DockStyle.Fill };
    private readonly ProgressBar _batchProgress = new() { Minimum = 0, Maximum = 100, Dock = DockStyle.Fill };
    private readonly Label _fileProgressLabel = new() { Text = "Current file: idle", AutoSize = true };
    private readonly Label _batchProgressLabel = new() { Text = "Batch: 0 / 0", AutoSize = true };
    private readonly Label _statusLabel = new() { Text = "Ready", AutoSize = true, ForeColor = Color.DimGray };
    private readonly TextBox _log = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, WordWrap = false, Font = new Font("Consolas", 9f) };

    private readonly Button _browseButton = new() { Text = "Choose folder...", AutoSize = true };
    private readonly Button _scanButton = new() { Text = "Scan / Analyze", AutoSize = true };
    private readonly Button _estimateButton = new() { Text = "Estimate sizes", AutoSize = true, Enabled = false };
    private readonly Button _benchmarkButton = new() { Text = "x265 Auto-Tune...", AutoSize = true, Enabled = false };
    private readonly Button _compareEncodersButton = new() { Text = "Compare encoders...", AutoSize = true, Enabled = false };
    private readonly Button _startButton = new() { Text = "Start compression", AutoSize = true };
    private readonly Button _cancelButton = new() { Text = "Cancel", AutoSize = true, Enabled = false };
    private readonly Button _openOutputButton = new() { Text = "Open output folder", AutoSize = true, Enabled = false };
    private readonly Button _openBatchReportButton = new() { Text = "Open batch report", AutoSize = true, Enabled = false };
    private string _lastBatchReportPath = "";

    private CancellationTokenSource? _operationCts;
    private bool _isBusy;
    private readonly ToolTip _toolTip = new();
    private readonly string _settingsPath;
    private AppSettings _settings = new();
    private PerFileProfileStore? _profileStore;

    public MainForm()
    {
        Text = "CG Video Compressor — Video Batch Workspace";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1080, 720);
        Size = new Size(1420, 900);
        Font = new Font("Segoe UI", 9f);
        AutoScaleMode = AutoScaleMode.Dpi;
        _settingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CGVideoCompressor", "settings.json");
        _toolTip.InitialDelay = 450;
        _toolTip.ReshowDelay = 100;
        _toolTip.AutoPopDelay = 12000;
        _toolTip.ShowAlways = true;

        _encoder.SetOptionToolTips(_toolTip, SettingHelp.EncoderOptions);
        _resolution.SetOptionToolTips(_toolTip, SettingHelp.ResolutionOptions);
        _fpsMode.SetOptionToolTips(_toolTip, SettingHelp.FrameRateOptions);
        _x265ContentProfile.SetOptionToolTips(_toolTip, SettingHelp.X265ContentOptions);
        _audioMode.SetOptionToolTips(_toolTip, SettingHelp.AudioModeOptions);
        _qualityMetricMode.SetOptionToolTips(_toolTip, SettingHelp.QualityMetricOptions);

        _toolTip.SetToolTip(_inputFolder, SettingHelp.InputFolder);
        _toolTip.SetToolTip(_recursive, SettingHelp.Recursive);
        _toolTip.SetToolTip(_outputFolderName, SettingHelp.OutputFolderName);
        _toolTip.SetToolTip(_crf, SettingHelp.Crf);
        _toolTip.SetToolTip(_nvencCq, SettingHelp.NvencCq);
        _toolTip.SetToolTip(_svtAv1Crf, SettingHelp.SvtAv1Crf);
        _toolTip.SetToolTip(_svtAv1Preset, SettingHelp.SvtAv1Preset);
        _toolTip.SetToolTip(_compareEncodersButton, SettingHelp.EncoderComparison);
        _toolTip.SetToolTip(_x265Preset, SettingHelp.X265Preset);
        _toolTip.SetToolTip(_nvencPreset, SettingHelp.NvencPreset);
        _toolTip.SetToolTip(_gop, SettingHelp.Gop);
        _toolTip.SetToolTip(_fastStart, SettingHelp.FastStart);
        _toolTip.SetToolTip(_audioGain, SettingHelp.AudioGain);
        _toolTip.SetToolTip(_peakLimiter, SettingHelp.PeakLimiter);
        _toolTip.SetToolTip(_loudnessTarget, SettingHelp.LoudnessTarget);
        _toolTip.SetToolTip(_truePeakTarget, SettingHelp.TruePeakTarget);
        _toolTip.SetToolTip(_audioBitrate, SettingHelp.AudioBitrate);
        _toolTip.SetToolTip(_qualityAssessmentEnabled, SettingHelp.QualityAssessment);
        _toolTip.SetToolTip(_resumeBatch, SettingHelp.ResumeBatch);
        _toolTip.SetToolTip(_discardIfNotSmaller, SettingHelp.DiscardIfNotSmaller);
        _toolTip.SetToolTip(_resetCheckpointButton, SettingHelp.ResetCheckpoint);
        _toolTip.SetToolTip(_compareButton, SettingHelp.Compare);
        _toolTip.SetToolTip(_benchmarkButton, SettingHelp.Benchmark);

        BuildGrid();
        Controls.Add(BuildLayout());
        LoadSettings();
        WireEvents();
        _grid.DataSource = _queue;
        UiTheme.Apply(this);
    }

    private Control BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 3,
            BackColor = UiTheme.Canvas
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 138));

        var header = new Panel
        {
            Dock = DockStyle.Fill, BackColor = UiTheme.Navy,
            Padding = new Padding(16, 8, 14, 8), Margin = new Padding(0, 0, 0, 10)
        };
        var headerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = UiTheme.Navy
        };
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var brand = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            BackColor = UiTheme.Navy, Margin = Padding.Empty
        };
        brand.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        brand.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        brand.Controls.Add(new Label
        {
            Text = "CG VIDEO COMPRESSOR", Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            ForeColor = Color.White, TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        brand.Controls.Add(new Label
        {
            Text = "Batch video encoding  ·  CPU x265, NVIDIA NVENC and SVT-AV1",
            Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9f),
            ForeColor = Color.FromArgb(205, 216, 232), TextAlign = ContentAlignment.MiddleLeft
        }, 0, 1);

        var headerActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false, BackColor = UiTheme.Navy,
            Padding = new Padding(0, 8, 0, 0), Margin = Padding.Empty
        };
        _manageFfmpegButton.Text = "FFmpeg tools";
        _manageFfmpegButton.Margin = new Padding(8, 0, 0, 0);
        _statusLabel.ForeColor = Color.White;
        _statusLabel.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        _statusLabel.Margin = new Padding(10, 8, 8, 0);
        headerActions.Controls.Add(_manageFfmpegButton);
        headerActions.Controls.Add(_statusLabel);
        headerLayout.Controls.Add(brand, 0, 0);
        headerLayout.Controls.Add(headerActions, 1, 0);
        header.Controls.Add(headerLayout);

        var tabs = new TabControl
        {
            Dock = DockStyle.Fill, Padding = new Point(18, 7),
            Font = new Font("Segoe UI", 9.5f), BackColor = UiTheme.Canvas,
            Margin = new Padding(0, 0, 0, 10)
        };
        tabs.TabPages.Add(new TabPage("Queue") { BackColor = UiTheme.Canvas, Padding = new Padding(8) });
        tabs.TabPages.Add(new TabPage("Video") { BackColor = UiTheme.Canvas, Padding = new Padding(8) });
        tabs.TabPages.Add(new TabPage("Audio") { BackColor = UiTheme.Canvas, Padding = new Padding(8) });
        tabs.TabPages.Add(new TabPage("Output & Quality") { BackColor = UiTheme.Canvas, Padding = new Padding(8) });
        tabs.TabPages.Add(new TabPage("Activity") { BackColor = UiTheme.Canvas, Padding = new Padding(8) });
        tabs.TabPages[0].Controls.Add(BuildQueuePage());
        tabs.TabPages[1].Controls.Add(BuildVideoPage());
        tabs.TabPages[2].Controls.Add(BuildAudioPage());
        tabs.TabPages[3].Controls.Add(BuildOutputQualityPage());
        tabs.TabPages[4].Controls.Add(BuildActivityPage());

        root.Controls.Add(header, 0, 0);
        root.Controls.Add(tabs, 0, 1);
        root.Controls.Add(BuildCommandFooter(), 0, 2);
        return root;
    }

    private Control BuildQueuePage()
    {
        var page = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(6), ColumnCount = 1, RowCount = 3,
            BackColor = UiTheme.Canvas
        };
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 160));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var sourceFields = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1,
            BackColor = Color.White, Padding = Padding.Empty
        };
        sourceFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        sourceFields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 116));
        sourceFields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 176));
        _inputFolder.Dock = DockStyle.Fill;
        _inputFolder.Margin = new Padding(4, 3, 8, 3);
        _browseButton.Text = "Browse...";
        _browseButton.Dock = DockStyle.Fill;
        _browseButton.Margin = new Padding(0, 0, 8, 0);
        _recursive.Text = "Include subfolders";
        _recursive.Anchor = AnchorStyles.Left;
        _recursive.Margin = new Padding(4, 9, 0, 0);
        sourceFields.Controls.Add(_inputFolder, 0, 0);
        sourceFields.Controls.Add(_browseButton, 1, 0);
        sourceFields.Controls.Add(_recursive, 2, 0);
        page.Controls.Add(CreateCard(
            "SOURCE FOLDER",
            "Choose a folder containing MP4 or MPEG-TS videos. Scanning reads metadata; it does not modify source files.",
            sourceFields), 0, 0);

        var queueToolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false, AutoScroll = true, BackColor = UiTheme.Canvas,
            Padding = new Padding(2, 8, 2, 4), Margin = Padding.Empty
        };
        queueToolbar.Controls.Add(new Label
        {
            Text = "QUEUE", AutoSize = true, Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = UiTheme.Ink, Margin = new Padding(4, 9, 12, 0)
        });
        _scanButton.Text = "Scan / Analyze";
        _estimateButton.Text = "Estimate sizes";
        _benchmarkButton.Text = "Benchmark";
        _perFileSettingsButton.Text = "Per-file settings";
        _compareButton.Text = "Compare";
        queueToolbar.Controls.Add(_scanButton);
        queueToolbar.Controls.Add(_estimateButton);
        queueToolbar.Controls.Add(_perFileSettingsButton);
        queueToolbar.Controls.Add(_benchmarkButton);
        queueToolbar.Controls.Add(_compareEncodersButton);
        queueToolbar.Controls.Add(_compareButton);
        page.Controls.Add(queueToolbar, 0, 1);

        var gridHost = new Panel
        {
            Dock = DockStyle.Fill, BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(1),
            Margin = new Padding(0, 2, 0, 0)
        };
        _grid.Dock = DockStyle.Fill;
        gridHost.Controls.Add(_grid);
        page.Controls.Add(gridHost, 0, 2);
        return page;
    }

    private Control BuildVideoPage()
    {
        var videoFlow = CreateSettingsFlow();
        videoFlow.Controls.Add(Labeled("Encoder", _encoder));
        videoFlow.Controls.Add(Labeled("Output resolution", _resolution));
        videoFlow.Controls.Add(Labeled("Frame rate", _fpsMode));
        videoFlow.Controls.Add(Labeled("GOP length (seconds)", _gop));
        var videoCard = CreateCard(
            "VIDEO OUTPUT",
            "Choose the video encoder and output timing. Original resolution is preserved unless 720p is selected.",
            videoFlow);

        var qualityFlow = CreateSettingsFlow();
        qualityFlow.Controls.Add(Labeled("x265 quality (CRF)", _crf));
        qualityFlow.Controls.Add(Labeled("x265 preset", _x265Preset));
        qualityFlow.Controls.Add(Labeled("x265 content profile", _x265ContentProfile));
        qualityFlow.Controls.Add(Labeled("NVENC quality (CQ)", _nvencCq));
        qualityFlow.Controls.Add(Labeled("NVENC preset", _nvencPreset));
        qualityFlow.Controls.Add(Labeled("SVT-AV1 quality (CRF)", _svtAv1Crf));
        qualityFlow.Controls.Add(Labeled("SVT-AV1 preset (0–11)", _svtAv1Preset));
        qualityFlow.Controls.Add(_fastStart);
        var qualityCard = CreateCard(
            "ENCODER QUALITY",
            "CPU x265, NVIDIA NVENC and CPU SVT-AV1 use separate quality scales. Controls not used by the selected encoder are disabled.",
            qualityFlow);
        return BuildTwoCardPage(videoCard, qualityCard);
    }

    private Control BuildAudioPage()
    {
        var modeFlow = CreateSettingsFlow();
        modeFlow.Controls.Add(Labeled("Audio handling", _audioMode));
        modeFlow.Controls.Add(Labeled("Gain (%)", _audioGain));
        modeFlow.Controls.Add(_peakLimiter);
        var modeCard = CreateCard(
            "AUDIO MODE",
            "Keep original avoids audio re-encoding where the MP4 container supports it. Gain and EBU R128 process audio.",
            modeFlow);

        var processingFlow = CreateSettingsFlow();
        processingFlow.Controls.Add(Labeled("Integrated loudness target (LUFS)", _loudnessTarget));
        processingFlow.Controls.Add(Labeled("True peak ceiling (dBTP)", _truePeakTarget));
        processingFlow.Controls.Add(Labeled("AAC bitrate per track (kbps)", _audioBitrate));
        var processingCard = CreateCard(
            "AUDIO PROCESSING",
            "These controls activate only when the selected audio mode needs them. Limiting is available when boosting above 100%.",
            processingFlow);
        return BuildTwoCardPage(modeCard, processingCard);
    }

    private Control BuildOutputQualityPage()
    {
        var page = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(6), ColumnCount = 2, RowCount = 2,
            BackColor = UiTheme.Canvas
        };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 47));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 53));

        var destinationFlow = CreateSettingsFlow();
        destinationFlow.Controls.Add(Labeled("Output subfolder name", _outputFolderName));
        var destinationCard = CreateCard(
            "OUTPUT DESTINATION",
            "The output folder is created inside the selected source folder. Existing output files are not overwritten.",
            destinationFlow);

        var qualityFlow = CreateSettingsFlow();
        qualityFlow.Controls.Add(_qualityAssessmentEnabled);
        qualityFlow.Controls.Add(Labeled("Quality metric", _qualityMetricMode));
        var qualityCard = CreateCard(
            "QUALITY ASSESSMENT",
            "Optional post-encode comparison. Auto prefers VMAF and falls back to SSIM when libvmaf is unavailable.",
            qualityFlow);

        var batchFlow = CreateSettingsFlow();
        batchFlow.Controls.Add(_resumeBatch);
        batchFlow.Controls.Add(_discardIfNotSmaller);
        batchFlow.Controls.Add(_resetCheckpointButton);
        var batchCard = CreateCard(
            "BATCH SAFETY",
            "Resume reuses only validated outputs. The not-smaller policy discards only a new temporary candidate when it is not smaller than the source.",
            batchFlow);

        page.Controls.Add(destinationCard, 0, 0);
        page.Controls.Add(qualityCard, 1, 0);
        page.Controls.Add(batchCard, 0, 1);
        page.SetColumnSpan(batchCard, 2);
        return page;
    }

    private Control BuildActivityPage()
    {
        _log.Dock = DockStyle.Fill;
        var card = CreateCard(
            "ACTIVITY LOG",
            "Detailed scan, FFmpeg, encoding, validation and resume messages appear here.",
            _log);
        var page = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6), BackColor = UiTheme.Canvas };
        page.Controls.Add(card);
        return page;
    }

    private Control BuildCommandFooter()
    {
        var footer = new Panel
        {
            Dock = DockStyle.Fill, BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(12),
            Margin = new Padding(0, 10, 0, 0)
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));

        var progressLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4,
            BackColor = Color.White, Padding = new Padding(0, 1, 12, 0)
        };
        progressLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        progressLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        progressLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        progressLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        _fileProgressLabel.Text = "Current file: idle";
        _batchProgressLabel.Text = "Batch: 0 / 0";
        _fileProgress.Dock = DockStyle.Fill;
        _batchProgress.Dock = DockStyle.Fill;
        _fileProgressLabel.Dock = DockStyle.Fill;
        _batchProgressLabel.Dock = DockStyle.Fill;
        progressLayout.Controls.Add(_fileProgressLabel, 0, 0);
        progressLayout.Controls.Add(_fileProgress, 0, 1);
        progressLayout.Controls.Add(_batchProgressLabel, 0, 2);
        progressLayout.Controls.Add(_batchProgress, 0, 3);

        var actions = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2,
            BackColor = Color.White, Padding = new Padding(8, 0, 0, 0)
        };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        actions.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        actions.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        _startButton.Text = "Start compression";
        _cancelButton.Text = "Cancel";
        _openOutputButton.Text = "Open output";
        _openBatchReportButton.Text = "Batch report";
        foreach (Button button in new[] { _startButton, _cancelButton, _openOutputButton, _openBatchReportButton })
        {
            button.Dock = DockStyle.Fill;
            button.Margin = new Padding(4);
        }
        actions.Controls.Add(_startButton, 0, 0);
        actions.Controls.Add(_cancelButton, 1, 0);
        actions.Controls.Add(_openOutputButton, 0, 1);
        actions.Controls.Add(_openBatchReportButton, 1, 1);
        layout.Controls.Add(progressLayout, 0, 0);
        layout.Controls.Add(actions, 1, 0);
        footer.Controls.Add(layout);
        return footer;
    }

    private static Control BuildTwoCardPage(Control first, Control second)
    {
        var page = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(6), ColumnCount = 2, RowCount = 1,
            BackColor = UiTheme.Canvas
        };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        page.Controls.Add(first, 0, 0);
        page.Controls.Add(second, 1, 0);
        return page;
    }

    private static FlowLayoutPanel CreateSettingsFlow()
        => new()
        {
            Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight, BackColor = Color.White,
            Padding = new Padding(2, 4, 2, 2), Margin = Padding.Empty
        };

    private static Panel CreateCard(string title, string description, Control content)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill, Padding = new Padding(14), Margin = new Padding(8),
            BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3,
            BackColor = Color.White, Margin = Padding.Empty
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(new Label
        {
            Text = title, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = UiTheme.Ink, TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        layout.Controls.Add(new Label
        {
            Text = description, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 8.5f),
            ForeColor = UiTheme.Muted, AutoSize = true, AutoEllipsis = false, TextAlign = ContentAlignment.MiddleLeft
        }, 0, 1);
        content.Dock = DockStyle.Fill;
        content.Margin = Padding.Empty;
        layout.Controls.Add(content, 0, 2);
        card.Controls.Add(layout);
        return card;
    }

    private void BuildGrid()
    {
        AddColumn("File", "FileName", 2.3f);
        AddColumn("Profile", "ProfileLabel", 0.9f);
        AddColumn("Source size", "SizeText", 0.8f);
        AddColumn("Resolution", "Resolution", 0.8f);
        AddColumn("FPS", "Fps", 0.55f);
        AddColumn("Duration", "Duration", 0.75f);
        AddColumn("Est. size", "PredictedSize", 0.85f);
        AddColumn("Quality", "QualityText", 0.75f);
        AddColumn("Status", "Status", 1.2f);
    }

    private void AddColumn(string header, string property, float fill)
    {
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = header,
            DataPropertyName = property,
            FillWeight = fill,
            SortMode = DataGridViewColumnSortMode.Automatic
        });
    }

    private static ComboBox MakeCombo(params string[] values)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 195 };
        combo.Items.AddRange(values);
        combo.SelectedIndex = 0;
        return combo;
    }

    private static NumericUpDown MakeNumber(int min, int max, int value) => new() { Minimum = min, Maximum = max, Value = value, Width = 82 };
    private static NumericUpDown MakeDecimalNumber(decimal min, decimal max, decimal value, int decimalPlaces, decimal increment) => new()
    {
        Minimum = min, Maximum = max, Value = value, DecimalPlaces = decimalPlaces, Increment = increment, Width = 92
    };

    private static Control Labeled(string title, Control control)
    {
        var panel = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Width = 228,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(6, 5, 10, 5),
            Padding = Padding.Empty,
            BackColor = Color.White,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var label = new Label
        {
            Text = title,
            AutoSize = true,
            MaximumSize = new Size(218, 0),
            ForeColor = UiTheme.Muted,
            Margin = new Padding(0, 0, 0, 5)
        };
        control.Margin = Padding.Empty;
        if (control is RadioChoiceGroup choices)
        {
            choices.Width = 218;
            choices.Height = 76;
        }

        panel.Controls.Add(label, 0, 0);
        panel.Controls.Add(control, 0, 1);
        return panel;
    }

    private void WireEvents()
    {
        _browseButton.Click += (_, _) => ChooseFolder();
        _scanButton.Click += async (_, _) => await ScanFolderAsync();
        _estimateButton.Click += async (_, _) => await EstimateQueueAsync();
        _benchmarkButton.Click += async (_, _) => await BenchmarkSelectedAsync();
        _compareEncodersButton.Click += async (_, _) => await CompareEncodersSelectedAsync();
        _startButton.Click += async (_, _) => await StartBatchAsync();
        _cancelButton.Click += (_, _) => _operationCts?.Cancel();
        _openOutputButton.Click += (_, _) => OpenOutputFolder();
        _openBatchReportButton.Click += (_, _) => OpenBatchReport();
        _resetCheckpointButton.Click += (_, _) => ResetCheckpoint();
        _perFileSettingsButton.Click += (_, _) => EditSelectedProfile();
        _compareButton.Click += async (_, _) => await CompareSelectedAsync();
        _manageFfmpegButton.Click += async (_, _) => await OpenFfmpegManagerAsync();
        _grid.SelectionChanged += (_, _) => UpdatePerFileSettingsButtonState();
        _resumeBatch.CheckedChanged += (_, _) => SaveSettings();
        _discardIfNotSmaller.CheckedChanged += (_, _) => SaveSettings();
        FormClosing += (_, _) => { _operationCts?.Cancel(); SaveSettings(); };
        Shown += async (_, _) => await CheckFfmpegToolsAsync();
        _encoder.SelectedIndexChanged += (_, _) => { UpdateQualityControlState(); ClearEstimates(); SaveSettings(); };
        _resolution.SelectedIndexChanged += (_, _) => ClearEstimates();
        _fpsMode.SelectedIndexChanged += (_, _) => ClearEstimates();
        _crf.ValueChanged += (_, _) => ClearEstimates();
        _nvencCq.ValueChanged += (_, _) => ClearEstimates();
        _svtAv1Crf.ValueChanged += (_, _) => { ClearEstimates(); SaveSettings(); };
        _svtAv1Preset.ValueChanged += (_, _) => { ClearEstimates(); SaveSettings(); };
        _x265Preset.SelectedIndexChanged += (_, _) => ClearEstimates();
        _x265ContentProfile.SelectedIndexChanged += (_, _) => { ClearEstimates(); SaveSettings(); };
        _nvencPreset.SelectedIndexChanged += (_, _) => ClearEstimates();
        _gop.ValueChanged += (_, _) => ClearEstimates();
        _fastStart.CheckedChanged += (_, _) => ClearEstimates();
        _audioMode.SelectedIndexChanged += (_, _) => { UpdateAudioControlState(); ClearEstimates(); SaveSettings(); };
        _audioGain.ValueChanged += (_, _) => { UpdateAudioControlState(); ClearEstimates(); SaveSettings(); };
        _peakLimiter.CheckedChanged += (_, _) => { UpdateAudioControlState(); ClearEstimates(); SaveSettings(); };
        _loudnessTarget.ValueChanged += (_, _) => { ClearEstimates(); SaveSettings(); };
        _truePeakTarget.ValueChanged += (_, _) => { ClearEstimates(); SaveSettings(); };
        _audioBitrate.ValueChanged += (_, _) => { ClearEstimates(); SaveSettings(); };
        UpdatePerFileSettingsButtonState();
        UpdateQualityControlState();
        UpdateAudioControlState();
    }

    private async Task CheckFfmpegToolsAsync()
    {
        string? ffmpeg = FfTools.ResolveExecutable("ffmpeg");
        string? ffprobe = FfTools.ResolveExecutable("ffprobe");
        if (ffmpeg is null || ffprobe is null)
        {
            string missing = string.Join(" and ", new[] { ffmpeg is null ? "FFmpeg" : null, ffprobe is null ? "FFprobe" : null }.Where(x => x is not null));
            Log($"Dependency check: {missing} not found. The FFmpeg manager can download and verify the recommended Windows Essentials build.");
            _statusLabel.Text = $"Missing: {missing}";
            DialogResult answer = MessageBox.Show(this,
                $"{missing} was not found. Download and install the recommended FFmpeg Essentials build now?\n\nThe download is approximately 113 MB. It is obtained directly from Gyan.dev, verified using SHA-256, and installed for the current Windows user.\n\nThe selected Windows build is GPLv3-licensed; source and license references are shown in the dependency manager.",
                "FFmpeg components missing", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer == DialogResult.Yes)
            {
                await OpenFfmpegManagerAsync();
                ffmpeg = FfTools.ResolveExecutable("ffmpeg");
                ffprobe = FfTools.ResolveExecutable("ffprobe");
            }
            if (ffmpeg is null || ffprobe is null) return;
        }

        try
        {
            ProcessResult version = await FfTools.RunCaptureAsync(ffmpeg, ["-version"], CancellationToken.None);
            string firstLine = version.StandardOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "FFmpeg found";
            Log("Dependency check: " + firstLine);
            Log("FFmpeg path: " + ffmpeg);
            Log("FFprobe path: " + ffprobe);
            bool x265 = await FfTools.HasEncoderAsync(ffmpeg, "libx265", CancellationToken.None);
            bool x264 = await FfTools.HasEncoderAsync(ffmpeg, "libx264", CancellationToken.None);
            bool nvenc = await FfTools.HasEncoderAsync(ffmpeg, "hevc_nvenc", CancellationToken.None);
            bool svtAv1 = await FfTools.HasEncoderAsync(ffmpeg, "libsvtav1", CancellationToken.None);
            bool ffv1 = await FfTools.HasEncoderAsync(ffmpeg, "ffv1", CancellationToken.None);
            HashSet<string> filters = await FfTools.GetAvailableFiltersAsync(ffmpeg, CancellationToken.None);
            Log($"Capabilities: libx265={x265}, libsvtav1={svtAv1}, libx264={x264}, ffv1={ffv1}, hevc_nvenc={nvenc}, libvmaf={filters.Contains("libvmaf")}, ssim={filters.Contains("ssim")} (NVENC device initialization is checked at encode time).");
            _statusLabel.Text = x265
                ? $"FFmpeg ready · x265{(nvenc ? " + NVENC" : "")}{(svtAv1 ? " + SVT-AV1" : "")}"
                : "FFmpeg found · libx265 missing";
        }
        catch (Exception ex)
        {
            Log("Dependency check warning: " + ex.Message);
            _statusLabel.Text = "FFmpeg check warning";
        }
    }

    private async Task OpenFfmpegManagerAsync()
    {
        if (_isBusy) return;
        using var dialog = new FfmpegManagerDialog();
        dialog.ShowDialog(this);
        if (dialog.ToolsChanged)
        {
            Log("FFmpeg dependency manager completed an installation/update. Rechecking tools...");
            await CheckFfmpegToolsAfterManagerAsync();
        }
    }

    private async Task CheckFfmpegToolsAfterManagerAsync()
    {
        string? ffmpeg = FfTools.ResolveExecutable("ffmpeg");
        string? ffprobe = FfTools.ResolveExecutable("ffprobe");
        if (ffmpeg is null || ffprobe is null)
        {
            _statusLabel.Text = "FFmpeg components unavailable";
            Log("FFmpeg manager closed, but FFmpeg and FFprobe are not both available yet.");
            return;
        }
        try
        {
            ProcessResult version = await FfTools.RunCaptureAsync(ffmpeg, ["-version"], CancellationToken.None);
            string firstLine = version.StandardOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "FFmpeg ready";
            bool x265 = await FfTools.HasEncoderAsync(ffmpeg, "libx265", CancellationToken.None);
            bool nvenc = await FfTools.HasEncoderAsync(ffmpeg, "hevc_nvenc", CancellationToken.None);
            bool svtAv1 = await FfTools.HasEncoderAsync(ffmpeg, "libsvtav1", CancellationToken.None);
            Log("Dependency manager: " + firstLine);
            Log("FFmpeg path: " + ffmpeg);
            Log("FFprobe path: " + ffprobe);
            _statusLabel.Text = x265
                ? $"FFmpeg ready · x265{(nvenc ? " + NVENC" : "")}{(svtAv1 ? " + SVT-AV1" : "")}"
                : "FFmpeg found · libx265 missing";
        }
        catch (Exception ex)
        {
            Log("Post-install dependency check warning: " + ex.Message);
            _statusLabel.Text = "FFmpeg check warning";
        }
    }

    private void ChooseFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Choose the folder containing MP4 and TS videos",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };
        if (Directory.Exists(_inputFolder.Text)) dialog.SelectedPath = _inputFolder.Text;
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _inputFolder.Text = dialog.SelectedPath;
            _settings.LastInputFolder = dialog.SelectedPath;
            _ = ScanFolderAsync();
        }
    }

    private async Task ScanFolderAsync()
    {
        if (_isBusy) return;
        string folder = _inputFolder.Text.Trim();
        if (!Directory.Exists(folder))
        {
            MessageBox.Show(this, "Choose an existing input folder first.", "Input folder", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var scanCts = new CancellationTokenSource();
        _operationCts = scanCts;
        SetBusy(true, "Scanning folder...");
        _queue.Clear();
        _grid.Refresh();
        UpdatePerFileSettingsButtonState();
        _fileProgress.Value = 0;
        _batchProgress.Value = 0;
        _fileProgressLabel.Text = "Current file: analyzing metadata";
        try
        {
            string outputName = SanitizeFolderName(_outputFolderName.Text);
            if (string.IsNullOrWhiteSpace(outputName)) outputName = "Compressed";
            string excludedOutputFolder = Path.GetFullPath(Path.Combine(folder, outputName));
            _profileStore = new PerFileProfileStore(folder);
            try { _profileStore.Load(Log); }
            catch (Exception profileEx) { Log("Per-file profile load warning: " + profileEx.Message); }
            string[] files = EnumerateVideoFiles(folder, _recursive.Checked, excludedOutputFolder).ToArray();
            foreach (string file in files)
            {
                var item = new VideoItem { FullPath = file, Status = "Waiting for FFprobe" };
                item.SetCustomOptions(_profileStore.Get(file));
                _queue.Add(item);
            }

            Log($"Found {_queue.Count} video file(s) in {folder}; {_queue.Count(item => item.CustomOptions is not null)} custom profile(s) applied.");
            UpdatePerFileSettingsButtonState();
            _estimateButton.Enabled = _queue.Count > 0;
            if (_queue.Count == 0)
            {
                _statusLabel.Text = "No MP4 or TS files found.";
                return;
            }

            string? ffprobe = FfTools.ResolveExecutable("ffprobe");
            if (ffprobe is null)
            {
                foreach (VideoItem item in _queue) item.Status = "FFprobe missing";
                ShowFfmpegMissingMessage("FFprobe");
                return;
            }

            for (int i = 0; i < _queue.Count; i++)
            {
                VideoItem item = _queue[i];
                _fileProgress.Value = 0;
                _fileProgressLabel.Text = $"Analyzing {i + 1}/{_queue.Count}: {item.FileName}";
                item.Status = "Analyzing";
                try
                {
                    MediaInfo media = await FfTools.ProbeAsync(ffprobe, item.FullPath, scanCts.Token);
                    ApplyMediaInfo(item, media);
                    item.Status = "Ready";
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    item.Status = "Probe failed";
                    Log($"ANALYSIS FAILED: {item.FileName}: {ex.Message}");
                }
                _batchProgress.Value = (int)Math.Round((i + 1d) / _queue.Count * 100d);
            }
            _fileProgress.Value = 100;
            _fileProgressLabel.Text = "Current file: analysis complete";
            _statusLabel.Text = $"Analysis complete: {_queue.Count(item => item.Status == "Ready")} ready, {_queue.Count(item => item.Status == "Probe failed")} failed.";
            Log(_statusLabel.Text);
            _openOutputButton.Enabled = true;
            UpdatePerFileSettingsButtonState();
        }
        catch (OperationCanceledException)
        {
            Log("Folder scan cancelled.");
            foreach (VideoItem item in _queue.Where(item => item.Status is "Waiting for FFprobe" or "Analyzing")) item.Status = "Not analyzed";
            if (!IsDisposed && !Disposing) _statusLabel.Text = "Scan cancelled.";
        }
        catch (Exception ex)
        {
            Log("SCAN ERROR: " + ex);
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, ex.Message, "Folder scan failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            scanCts.Dispose();
            if (ReferenceEquals(_operationCts, scanCts)) _operationCts = null;
            if (!IsDisposed && !Disposing) SetBusy(false, _statusLabel.Text);
        }
    }

    private async Task CompareSelectedAsync()
    {
        if (_isBusy) return;
        VideoItem? item = SelectedVideoItem();
        if (item is null || item.Width <= 0 || item.Height <= 0 || item.DurationSeconds <= 0 || !File.Exists(item.FullPath))
        {
            MessageBox.Show(this, "Select an analyzed video in the queue first.", "Comparison preview", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string? ffmpeg = FfTools.ResolveExecutable("ffmpeg");
        string? ffprobe = FfTools.ResolveExecutable("ffprobe");
        if (ffmpeg is null || ffprobe is null)
        {
            ShowFfmpegMissingMessage(ffmpeg is null ? "FFmpeg" : "FFprobe");
            return;
        }

        using var dialog = new ComparisonPreviewDialog(item.FileName, item.DurationSeconds);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        EncodeOptions effectiveOptions = GetEffectiveOptions(item, GetOptions());
        string previewFolder = Path.Combine(Path.GetTempPath(), "CGVideoCompressor", "Previews");
        string safeName = Path.GetFileNameWithoutExtension(item.FileName);
        foreach (char invalid in Path.GetInvalidFileNameChars()) safeName = safeName.Replace(invalid, '_');
        safeName = safeName.Length > 70 ? safeName[..70] : safeName;
        string outputPath = Path.Combine(previewFolder,
            $"compare_{safeName}_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..6]}.mp4");

        var operationCts = new CancellationTokenSource();
        _operationCts = operationCts;
        SetBusy(true, "Generating comparison preview...");
        _fileProgress.Value = 0;
        _fileProgressLabel.Text = $"Comparison preview: {item.FileName}";
        _batchProgress.Value = 0;
        _batchProgressLabel.Text = "Comparison: 1 selected video";
        Log($"COMPARISON START: {item.FileName}, start={dialog.StartSeconds:0.##}s, duration={dialog.DurationSeconds:0.##}s, profile={(item.CustomOptions is null ? "Global" : "Custom")}, encoder={effectiveOptions.Encoder}, resolution={effectiveOptions.Resolution}.");

        try
        {
            Directory.CreateDirectory(previewFolder);
            CleanupExpiredComparisonPreviews(previewFolder);
            var progress = new Progress<double>(percent =>
            {
                if (IsDisposed || Disposing) return;
                int value = Math.Clamp((int)Math.Round(percent), 0, 100);
                _fileProgress.Value = value;
                _batchProgress.Value = value;
                _fileProgressLabel.Text = $"Building comparison: {value}%";
                _batchProgressLabel.Text = "Comparison preview";
            });
            string resultPath = await FfTools.CreateComparisonPreviewAsync(
                ffmpeg, ffprobe, item.FullPath,
                new MediaInfo
                {
                    VideoCodec = item.VideoCodecName ?? item.Codec,
                    Width = item.Width,
                    Height = item.Height,
                    FrameRate = item.FrameRate,
                    DurationSeconds = item.DurationSeconds,
                    AudioStreamCount = item.AudioStreamCount,
                    AudioStreams = item.AudioStreams.Select(audio => new AudioStreamInfo
                    {
                        AudioOrdinal = audio.AudioOrdinal,
                        SampleRate = audio.SampleRate,
                        Channels = audio.Channels,
                        ChannelLayout = audio.ChannelLayout,
                        BitrateBps = audio.BitrateBps
                    }).ToList()
                },
                effectiveOptions, dialog.StartSeconds, dialog.DurationSeconds, outputPath,
                progress, Log, operationCts.Token);

            if (IsDisposed || Disposing) return;
            _fileProgress.Value = 100;
            _batchProgress.Value = 100;
            _fileProgressLabel.Text = "Comparison preview ready";
            _batchProgressLabel.Text = "Comparison: complete";
            _statusLabel.Text = "Comparison preview ready.";
            Log("COMPARISON READY: " + resultPath);
            try
            {
                Process.Start(new ProcessStartInfo { FileName = resultPath, UseShellExecute = true });
            }
            catch (Exception openEx)
            {
                Log("COMPARISON OPEN WARNING: Preview was created successfully, but Windows could not launch the default video player: " + openEx.Message);
                MessageBox.Show(this, "The comparison preview was created, but Windows could not open the default video player.\n\n" + resultPath,
                    "Preview created", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (OperationCanceledException)
        {
            if (!IsDisposed && !Disposing)
            {
                _statusLabel.Text = "Comparison cancelled.";
                _fileProgressLabel.Text = "Comparison cancelled";
                Log("COMPARISON CANCELLED: temporary files were cleaned up; batch outputs were not changed.");
            }
        }
        catch (Exception ex)
        {
            Log("COMPARISON FAILED: " + ex);
            if (!IsDisposed && !Disposing)
            {
                _statusLabel.Text = "Comparison failed.";
                MessageBox.Show(this, ex.Message, "Comparison preview failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        finally
        {
            operationCts.Dispose();
            if (ReferenceEquals(_operationCts, operationCts)) _operationCts = null;
            if (!IsDisposed && !Disposing) SetBusy(false, _statusLabel.Text);
        }
    }

    private void CleanupExpiredComparisonPreviews(string previewFolder)
    {
        DateTime cutoffUtc = DateTime.UtcNow.AddDays(-14);
        try
        {
            foreach (string preview in Directory.EnumerateFiles(previewFolder, "compare_*.mp4", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(preview) < cutoffUtc)
                    {
                        File.Delete(preview);
                        Log("Removed expired comparison preview: " + Path.GetFileName(preview));
                    }
                }
                catch (Exception ex) { Log($"Could not remove expired preview {Path.GetFileName(preview)}: {ex.Message}"); }
            }
        }
        catch (Exception ex) { Log("Preview cleanup warning: " + ex.Message); }
    }

    private async Task BenchmarkSelectedAsync()
    {
        if (_isBusy) return;
        VideoItem? item = SelectedVideoItem();
        if (item is null || !File.Exists(item.FullPath))
        {
            MessageBox.Show(this, "Select an existing video in the queue first.", "Benchmark / Auto-Tune", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string? ffmpeg = FfTools.ResolveExecutable("ffmpeg");
        string? ffprobe = FfTools.ResolveExecutable("ffprobe");
        if (ffmpeg is null || ffprobe is null)
        {
            ShowFfmpegMissingMessage(ffmpeg is null ? "FFmpeg" : "FFprobe");
            return;
        }

        EncodeOptions effectiveOptions = GetEffectiveOptions(item, GetOptions());
        using var optionsDialog = new AutoTuneOptionsDialog(effectiveOptions);
        if (optionsDialog.ShowDialog(this) != DialogResult.OK || optionsDialog.Configuration is null) return;

        AutoTuneBenchmarkResult? benchmarkResult = null;
        string reportPath = "";
        CancellationTokenSource operationCts = new();
        _operationCts = operationCts;
        SetBusy(true, "Benchmarking selected video...");
        _fileProgress.Value = 0;
        _batchProgress.Value = 0;
        _fileProgressLabel.Text = "Auto-Tune: preparing samples";
        _batchProgressLabel.Text = "Benchmark: 0 / 1";
        Log($"AUTO-TUNE START: {item.FileName}; CRF {optionsDialog.Configuration.StartCrf}–{optionsDialog.Configuration.EndCrf} step {optionsDialog.Configuration.CrfStep}; metric={optionsDialog.Configuration.MetricMode}; samples={optionsDialog.Configuration.SampleCount}; preset={effectiveOptions.X265Preset}; profile={effectiveOptions.X265ContentProfile}.");

        try
        {
            MediaInfo media = await FfTools.ProbeAsync(ffprobe, item.FullPath, operationCts.Token);
            if (media.DurationSeconds <= 0 || media.Width <= 0 || media.Height <= 0)
                throw new InvalidDataException("The selected source does not have valid video dimensions and duration.");

            var progress = new Progress<double>(percent =>
            {
                if (IsDisposed || Disposing) return;
                _fileProgress.Value = Math.Clamp((int)Math.Round(percent), 0, 100);
                _batchProgress.Value = _fileProgress.Value;
                _fileProgressLabel.Text = $"Auto-Tune: {item.FileName} — {_fileProgress.Value}%";
                _batchProgressLabel.Text = "Benchmark: 1 / 1";
            });
            benchmarkResult = await AutoTuneBenchmarkService.RunAsync(
                ffmpeg, ffprobe, item.FullPath, media, effectiveOptions, optionsDialog.Configuration,
                progress, text => Log(text), operationCts.Token);

            string outputFolder = Path.Combine(_inputFolder.Text.Trim(), SanitizeFolderName(_outputFolderName.Text));
            Directory.CreateDirectory(outputFolder);
            string safeName = SanitizeFolderName(Path.GetFileNameWithoutExtension(item.FileName));
            if (string.IsNullOrWhiteSpace(safeName)) safeName = "selected-video";
            reportPath = Path.Combine(outputFolder, $"AutoTune_{safeName}_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            await WriteAutoTuneCsvAsync(reportPath, item, benchmarkResult, effectiveOptions);
            Log("AUTO-TUNE REPORT: " + reportPath);
            _fileProgress.Value = 100;
            _batchProgress.Value = 100;
            _statusLabel.Text = "Auto-Tune benchmark complete.";
        }
        catch (OperationCanceledException)
        {
            Log("AUTO-TUNE CANCELLED: " + item.FileName + ". No settings were changed.");
            MessageBox.Show(this, "The benchmark was cancelled. No compression settings were changed.", "Benchmark cancelled", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            Log($"AUTO-TUNE FAILED: {item.FileName}: {ex.Message}");
            MessageBox.Show(this, "The benchmark could not be completed:\n\n" + ex.Message, "Benchmark failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            operationCts.Dispose();
            if (ReferenceEquals(_operationCts, operationCts)) _operationCts = null;
            if (!IsDisposed && !Disposing)
            {
                SetBusy(false, benchmarkResult is null ? "Ready" : "Benchmark complete.");
                _fileProgressLabel.Text = "Current file: idle";
                _batchProgressLabel.Text = benchmarkResult is null ? "Batch: 0 / 0" : "Benchmark: 1 / 1";
            }
        }

        if (benchmarkResult is null) return;
        using var resultsDialog = new AutoTuneResultsDialog(benchmarkResult, item.FileName);
        if (resultsDialog.ShowDialog(this) != DialogResult.OK || resultsDialog.RecommendedCrf is not int recommendedCrf)
            return;

        try
        {
            EncodeOptions recommendedOptions = AutoTuneBenchmarkService.WithRecommendation(effectiveOptions, recommendedCrf);
            if (item.CustomOptions is not null)
            {
                _profileStore ??= new PerFileProfileStore(_inputFolder.Text.Trim());
                if (_profileStore.Count == 0) _profileStore.Load(Log);
                _profileStore.Set(item.FullPath, recommendedOptions);
                item.SetCustomOptions(recommendedOptions);
                ClearEstimate(item, "Auto-Tune profile applied");
                Log($"AUTO-TUNE APPLIED: {item.FileName} custom profile now uses CPU x265 CRF {recommendedCrf}; preset={recommendedOptions.X265Preset}; profile={recommendedOptions.X265ContentProfile}.");
            }
            else
            {
                _encoder.SelectedIndex = _encoder.IndexOf("CPU x265");
                _crf.Value = Math.Clamp(recommendedCrf, (int)_crf.Minimum, (int)_crf.Maximum);
                SaveSettings();
                ClearEstimates();
                Log($"AUTO-TUNE APPLIED: Global settings now use CPU x265 CRF {recommendedCrf}; preset={recommendedOptions.X265Preset}; profile={recommendedOptions.X265ContentProfile}.");
            }
            item.QualityAssessment = null;
            item.QualityText = "—";
            item.QualityStatus = "Settings changed — reassess after encoding";
            item.Status = "Settings changed — re-encode";
            item.BatchResult = "Not processed";
            item.BatchResultDetails = "Auto-Tune recommendation applied; encode with the updated profile to create a new output.";
            _grid.Refresh();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "The recommendation was measured but could not be saved: " + ex.Message, "Could not apply recommendation", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Log("AUTO-TUNE APPLY FAILED: " + ex.Message);
        }
    }

    private async Task CompareEncodersSelectedAsync()
    {
        if (_isBusy) return;
        VideoItem? item = SelectedVideoItem();
        if (item is null || !File.Exists(item.FullPath))
        {
            MessageBox.Show(this, "Select an existing video in the queue first.", "Encoder comparison", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string? ffmpeg = FfTools.ResolveExecutable("ffmpeg");
        string? ffprobe = FfTools.ResolveExecutable("ffprobe");
        if (ffmpeg is null || ffprobe is null)
        {
            ShowFfmpegMissingMessage(ffmpeg is null ? "FFmpeg" : "FFprobe");
            return;
        }

        EncodeOptions effectiveOptions = GetEffectiveOptions(item, GetOptions());
        using var optionsDialog = new EncoderComparisonOptionsDialog(effectiveOptions);
        if (optionsDialog.ShowDialog(this) != DialogResult.OK || optionsDialog.Configuration is null) return;

        EncoderComparisonBenchmarkResult? benchmarkResult = null;
        using CancellationTokenSource operationCts = new();
        _operationCts = operationCts;
        SetBusy(true, "Comparing video encoders...");
        _fileProgress.Value = 0;
        _batchProgress.Value = 0;
        _fileProgressLabel.Text = "Encoder comparison: preparing samples";
        _batchProgressLabel.Text = "Comparison: 0 / 1";
        EncoderComparisonConfiguration configuration = optionsDialog.Configuration;
        Log($"ENCODER COMPARISON START: {item.FileName}; x265={configuration.IncludeX265} CRF {configuration.X265StartCrf}–{configuration.X265EndCrf}; NVENC={configuration.IncludeNvenc} CQ {configuration.NvencStartCq}–{configuration.NvencEndCq}; SVT-AV1={configuration.IncludeSvtAv1} CRF {configuration.SvtAv1StartCrf}–{configuration.SvtAv1EndCrf}; metric={configuration.MetricMode}; samples={configuration.SampleCount}.");

        try
        {
            MediaInfo media = await FfTools.ProbeAsync(ffprobe, item.FullPath, operationCts.Token);
            if (media.DurationSeconds <= 0 || media.Width <= 0 || media.Height <= 0)
                throw new InvalidDataException("The selected source does not have valid video dimensions and duration.");

            var progress = new Progress<double>(percent =>
            {
                if (IsDisposed || Disposing) return;
                _fileProgress.Value = Math.Clamp((int)Math.Round(percent), 0, 100);
                _batchProgress.Value = _fileProgress.Value;
                _fileProgressLabel.Text = $"Compare encoders: {item.FileName} — {_fileProgress.Value}%";
                _batchProgressLabel.Text = "Comparison: 1 / 1";
            });

            benchmarkResult = await EncoderComparisonBenchmarkService.RunAsync(
                ffmpeg, ffprobe, item.FullPath, media, effectiveOptions, configuration,
                progress, Log, operationCts.Token);

            string outputFolder = Path.Combine(_inputFolder.Text.Trim(), SanitizeFolderName(_outputFolderName.Text));
            Directory.CreateDirectory(outputFolder);
            string safeName = SanitizeFolderName(Path.GetFileNameWithoutExtension(item.FileName));
            if (string.IsNullOrWhiteSpace(safeName)) safeName = "selected-video";
            string reportPath = Path.Combine(outputFolder, $"EncoderComparison_{safeName}_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            await WriteEncoderComparisonCsvAsync(reportPath, item, benchmarkResult, effectiveOptions);
            _openOutputButton.Enabled = true;
            Log("ENCODER COMPARISON REPORT: " + reportPath);
            _fileProgress.Value = 100;
            _batchProgress.Value = 100;
            _statusLabel.Text = "Encoder comparison complete.";
        }
        catch (OperationCanceledException)
        {
            Log("ENCODER COMPARISON CANCELLED: " + item.FileName + ". No compression settings were changed.");
            MessageBox.Show(this, "The encoder comparison was cancelled. No compression settings were changed.", "Comparison cancelled", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            Log($"ENCODER COMPARISON FAILED: {item.FileName}: {ex.Message}");
            MessageBox.Show(this, "The encoder comparison could not be completed:\n\n" + ex.Message, "Encoder comparison failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (ReferenceEquals(_operationCts, operationCts)) _operationCts = null;
            if (!IsDisposed && !Disposing)
            {
                SetBusy(false, benchmarkResult is null ? "Ready" : "Comparison complete.");
                _fileProgressLabel.Text = "Current file: idle";
                _batchProgressLabel.Text = benchmarkResult is null ? "Batch: 0 / 0" : "Comparison: 1 / 1";
            }
        }

        if (benchmarkResult is null) return;
        using var resultsDialog = new EncoderComparisonResultsDialog(benchmarkResult, item.FileName);
        if (resultsDialog.ShowDialog(this) != DialogResult.OK || resultsDialog.SelectedCandidate is null)
            return;

        EncoderComparisonCandidateResult selectedCandidate = resultsDialog.SelectedCandidate;
        try
        {
            EncodeOptions selectedOptions = EncoderComparisonBenchmarkService.WithCandidate(effectiveOptions, selectedCandidate);
            if (item.CustomOptions is not null)
            {
                _profileStore ??= new PerFileProfileStore(_inputFolder.Text.Trim());
                if (_profileStore.Count == 0) _profileStore.Load(Log);
                _profileStore.Set(item.FullPath, selectedOptions);
                item.SetCustomOptions(selectedOptions);
                ClearEstimate(item, "Encoder comparison profile applied");
                Log($"ENCODER COMPARISON APPLIED: {item.FileName} custom profile now uses {selectedCandidate.Encoder} {selectedCandidate.QualityLabel}; preset={selectedCandidate.Preset}.");
            }
            else
            {
                SelectChoice(_encoder, selectedCandidate.Encoder);
                switch (selectedCandidate.Encoder)
                {
                    case "CPU x265":
                        _crf.Value = Math.Clamp(selectedCandidate.QualityValue, (int)_crf.Minimum, (int)_crf.Maximum);
                        break;
                    case "NVIDIA NVENC":
                        _nvencCq.Value = Math.Clamp(selectedCandidate.QualityValue, (int)_nvencCq.Minimum, (int)_nvencCq.Maximum);
                        break;
                    case "CPU SVT-AV1":
                        _svtAv1Crf.Value = Math.Clamp(selectedCandidate.QualityValue, (int)_svtAv1Crf.Minimum, (int)_svtAv1Crf.Maximum);
                        break;
                }
                UpdateQualityControlState();
                SaveSettings();
                ClearEstimates();
                Log($"ENCODER COMPARISON APPLIED: Global settings now use {selectedCandidate.Encoder} {selectedCandidate.QualityLabel}; preset={selectedCandidate.Preset}.");
            }
            item.QualityAssessment = null;
            item.QualityText = "—";
            item.QualityStatus = "Not requested";
            _grid.Refresh();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "The measured candidate could not be applied: " + ex.Message, "Could not apply encoder candidate", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Log("ENCODER COMPARISON APPLY FAILED: " + ex.Message);
        }
    }

    private static async Task WriteEncoderComparisonCsvAsync(
        string path, VideoItem item, EncoderComparisonBenchmarkResult result, EncodeOptions options)
    {
        static string Q(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        var lines = new List<string>
        {
            "Source,Metric,Threshold,Encoder,Quality Setting,Encoder Preset,Resolution,FPS Mode,GOP Seconds,x265 Content Profile,Audio Mode,Audio Gain Percent,AAC Bitrate kbps,Sample Count,Minimum Score,Average Score,Meets Target,Estimated Video Bitrate bps,Estimated Total Bitrate bps,Estimated Total Size Bytes,Encoding Seconds,Realtime Speed,Failure Reason,Recommended"
        };
        EncoderComparisonCandidateResult? recommended = result.Recommendation;
        foreach (EncoderComparisonCandidateResult candidate in result.Candidates)
        {
            string[] fields =
            [
                Q(item.FullPath), Q(candidate.Metric),
                result.Threshold.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture),
                Q(candidate.Encoder), Q(candidate.QualityLabel), Q(candidate.Preset),
                Q(options.Resolution), Q(FrameRateModes.Normalize(options.FrameRateMode)),
                options.GopSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Q(X265ContentProfiles.ReportValue(options.X265ContentProfile, candidate.Encoder)),
                Q(options.AudioMode), options.AudioGainPercent.ToString(System.Globalization.CultureInfo.InvariantCulture),
                options.AudioBitrateKbps.ToString(System.Globalization.CultureInfo.InvariantCulture),
                candidate.SampleCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                candidate.IsValid ? candidate.MinimumScore.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) : "",
                candidate.IsValid ? candidate.AverageScore.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) : "",
                candidate.MeetsTarget ? "true" : "false",
                candidate.EstimatedVideoBitrateBps.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
                candidate.EstimatedTotalBitrateBps.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
                candidate.EstimatedSizeBytes.ToString(System.Globalization.CultureInfo.InvariantCulture),
                candidate.EncodingSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                candidate.RealtimeSpeed.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                Q(candidate.FailureReason), ReferenceEquals(candidate, recommended) ? "true" : "false"
            ];
            lines.Add(string.Join(",", fields));
        }
        await File.WriteAllLinesAsync(path, lines, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static async Task WriteAutoTuneCsvAsync(string path, VideoItem item, AutoTuneBenchmarkResult result, EncodeOptions options)
    {
        static string Q(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        var lines = new List<string>
        {
            "Source,Metric,Threshold,CRF,Preset,x265 Content Profile,Resolution,FPS Mode,GOP Seconds,Sample Count,Minimum Score,Average Score,Meets Target,Estimated Video Bitrate bps,Estimated Total Bitrate bps,Estimated Total Size Bytes,Failure Reason,Recommended"
        };
        int? recommended = result.Recommendation?.Crf;
        foreach (AutoTuneCandidateResult candidate in result.Candidates)
        {
            string[] fields =
            [
                Q(item.FullPath), Q(candidate.Metric),
                result.Threshold.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture),
                candidate.Crf.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Q(options.X265Preset), Q(X265ContentProfiles.Normalize(options.X265ContentProfile)),
                Q(options.Resolution), Q(FrameRateModes.Normalize(options.FrameRateMode)),
                options.GopSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
                candidate.SampleCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                candidate.IsValid ? candidate.MinimumScore.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) : "",
                candidate.IsValid ? candidate.AverageScore.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) : "",
                candidate.MeetsTarget ? "true" : "false",
                candidate.EstimatedVideoBitrateBps.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
                candidate.EstimatedTotalBitrateBps.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
                candidate.EstimatedSizeBytes.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Q(candidate.FailureReason), candidate.Crf == recommended ? "true" : "false"
            ];
            lines.Add(string.Join(",", fields));
        }
        await File.WriteAllLinesAsync(path, lines, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private async Task EstimateQueueAsync()
    {
        if (_isBusy) return;
        if (_queue.Count == 0)
        {
            MessageBox.Show(this, "Scan an input folder before estimating output size.", "Empty queue", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string? ffmpeg = FfTools.ResolveExecutable("ffmpeg");
        string? ffprobe = FfTools.ResolveExecutable("ffprobe");
        if (ffmpeg is null || ffprobe is null)
        {
            ShowFfmpegMissingMessage(ffmpeg is null ? "FFmpeg" : "FFprobe");
            return;
        }

        DialogResult confirmation = MessageBox.Show(this,
            "The estimator encodes samples using each video's effective settings (Custom profile when present, otherwise Global): the full clip up to 12 seconds, up to three 4-second samples for clips up to 24 seconds, or up to five 4-second samples for longer clips. It may take a while for a large queue, especially with x265 Slow. Sample results are approximate and are not a guarantee of final file size. Continue?",
            "Estimate output sizes", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
        if (confirmation != DialogResult.Yes) return;

        EncodeOptions globalOptions = GetOptions();
        var operationCts = new CancellationTokenSource();
        _operationCts = operationCts;
        SetBusy(true, "Estimating output sizes...");
        _fileProgress.Value = 0;
        _batchProgress.Value = 0;
        int completed = 0, estimated = 0, failed = 0, skipped = 0;
        long totalSourceBytes = 0, totalEstimatedBytes = 0, totalLowBytes = 0, totalHighBytes = 0;
        foreach (VideoItem queuedItem in _queue)
        {
            queuedItem.Estimate = null;
            queuedItem.PredictedSize = "—";
            queuedItem.PredictedBitrate = "—";
            queuedItem.EstimateStatus = "Pending";
        }
        var watch = Stopwatch.StartNew();
        Log($"ESTIMATION START: {_queue.Count} item(s), global encoder={globalOptions.Encoder}, resolution={globalOptions.Resolution}, fps={globalOptions.FrameRateMode}; per-file profiles={_queue.Count(item => item.CustomOptions is not null)}");

        try
        {
            for (int i = 0; i < _queue.Count; i++)
            {
                VideoItem item = _queue[i];
                if (operationCts.IsCancellationRequested) break;
                _fileProgress.Value = 0;
                _fileProgressLabel.Text = $"Estimating {i + 1}/{_queue.Count}: {item.FileName}";
                item.EstimateStatus = "Estimating";
                EncodeOptions options = GetEffectiveOptions(item, globalOptions);
                if (!File.Exists(item.FullPath))
                {
                    skipped++;
                    item.EstimateStatus = "Skipped — source missing";
                    item.PredictedSize = "—";
                    item.PredictedBitrate = "—";
                    completed = i + 1;
                    UpdateBatchProgress(completed, _queue.Count);
                    continue;
                }

                try
                {
                    // Re-probe before estimating so a source replaced after folder scanning
                    // cannot leave us using stale duration, FPS, or stream-count metadata.
                    MediaInfo media = await FfTools.ProbeAsync(ffprobe, item.FullPath, operationCts.Token);
                    ApplyMediaInfo(item, media);

                    var progress = new Progress<double>(percent =>
                    {
                        if (!IsDisposed && !Disposing)
                            _fileProgress.Value = Math.Clamp((int)Math.Round(percent), 0, 100);
                    });
                    SampleEstimate estimate = await FfTools.EstimateOutputAsync(
                        ffmpeg, ffprobe, item.FullPath, media, options, progress,
                        message => Log($"ESTIMATE {item.FileName}: {message}"), operationCts.Token);

                    item.Estimate = estimate;
                    item.PredictedSize = estimate.MinimumSizeBytes == estimate.MaximumSizeBytes
                        ? estimate.EstimatedSizeText
                        : $"{estimate.EstimatedSizeText} (sample span {estimate.SizeRangeText})";
                    item.PredictedBitrate = estimate.BitrateText;
                    item.EstimateStatus = $"{estimate.SampleCount} sample(s)" + (estimate.UsedAacFallback ? "; AAC fallback" : "");
                    estimated++;
                    totalSourceBytes += item.FileSize;
                    totalEstimatedBytes += estimate.EstimatedSizeBytes;
                    totalLowBytes += estimate.MinimumSizeBytes;
                    totalHighBytes += estimate.MaximumSizeBytes;

                    string encoderNote = estimate.EncoderUsed.Equals(options.Encoder, StringComparison.OrdinalIgnoreCase)
                        ? estimate.EncoderUsed
                        : $"{estimate.EncoderUsed} (fallback)";
                    Log($"ESTIMATED: {item.FileName} [{(item.CustomOptions is null ? "Global" : "Custom")}] — {estimate.EstimatedSizeText} (sample span {estimate.SizeRangeText}), {estimate.BitrateText}, {estimate.SampleCount} sample(s), {encoderNote}");
                }
                catch (OperationCanceledException)
                {
                    item.EstimateStatus = "Cancelled";
                    item.PredictedSize = "—";
                    item.PredictedBitrate = "—";
                    Log("Estimation cancelled: " + item.FileName);
                    break;
                }
                catch (Exception ex)
                {
                    item.Estimate = null;
                    item.EstimateStatus = "Failed";
                    item.PredictedSize = "Failed";
                    item.PredictedBitrate = "—";
                    failed++;
                    Log($"ESTIMATE FAILED: {item.FileName}: {ex.Message}");
                }

                completed = i + 1;
                UpdateBatchProgress(completed, _queue.Count);
            }
        }
        catch (OperationCanceledException)
        {
            Log("Estimation cancelled.");
        }
        finally
        {
            watch.Stop();
            operationCts.Dispose();
            if (ReferenceEquals(_operationCts, operationCts)) _operationCts = null;

            if (estimated > 0)
            {
                try
                {
                    string root = _inputFolder.Text.Trim();
                    string folderName = SanitizeFolderName(_outputFolderName.Text);
                    if (string.IsNullOrWhiteSpace(folderName)) folderName = "Compressed";
                    string outputFolder = Path.Combine(root, folderName);
                    Directory.CreateDirectory(outputFolder);
                    string csvPath = Path.Combine(outputFolder, "Compression_Estimates.csv");
                    await WriteEstimateCsvAsync(csvPath, globalOptions);
                    if (!IsDisposed && !Disposing) _openOutputButton.Enabled = true;
                    Log("Estimate report saved: " + csvPath);
                }
                catch (Exception ex) { Log("Could not save estimate CSV: " + ex.Message); }
            }

            if (!IsDisposed && !Disposing)
            {
                SetBusy(false, "Estimation finished.");
                _fileProgressLabel.Text = "Current file: idle";
                double savedPercent = totalSourceBytes > 0
                    ? (1d - totalEstimatedBytes / (double)totalSourceBytes) * 100d
                    : 0;
                if (estimated > 0)
                {
                    string summary = $"Estimates complete: {estimated} file(s), {failed} failed, {skipped} skipped. Predicted total: {VideoItem.FormatBytes(totalEstimatedBytes)} (observed sample span {VideoItem.FormatBytes(totalLowBytes)}–{VideoItem.FormatBytes(totalHighBytes)}).";
                    _statusLabel.Text = $"Estimates: {estimated} completed, {failed} failed, {skipped} skipped.";
                    Log(summary + (totalSourceBytes > 0 ? $" Approx. size change vs source: {savedPercent:0.##}%." : ""));
                }
                else
                {
                    _statusLabel.Text = $"No estimates completed. Failed: {failed}; skipped: {skipped}.";
                }
            }
            Log($"ESTIMATION END: estimated={estimated}, failed={failed}, skipped={skipped}, elapsed={watch.Elapsed:c}");
        }
    }

    private async Task WriteEstimateCsvAsync(string csvPath, EncodeOptions globalOptions)
    {
        static string Q(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        var lines = new List<string>
        {
            "File,Profile,Source Size Bytes,Duration Seconds,Encoder,Resolution,FPS Mode,CRF,CQ,SVT-AV1 CRF,SVT-AV1 Preset,x265 Preset,x265 Content Profile,NVENC Preset,GOP Seconds,Fast Start,Audio Mode,Audio Gain Percent,Peak Limiter,Loudness Target LUFS,True Peak Target dBTP,AAC Bitrate kbps,Predicted Total Bitrate bps,Predicted Size Bytes,Observed Sample-Span Low Bytes,Observed Sample-Span High Bytes,Sample Count,Estimate Method,Used AAC Fallback,Estimate Status"
        };
        foreach (VideoItem item in _queue)
        {
            SampleEstimate? estimate = item.Estimate;
            if (estimate is null) continue;
            EncodeOptions options = GetEffectiveOptions(item, globalOptions);
            var fields = new List<string>
            {
                Q(item.FullPath), Q(item.CustomOptions is null ? "Global" : "Custom"), item.FileSize.ToString(System.Globalization.CultureInfo.InvariantCulture),
                item.DurationSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                Q(estimate.EncoderUsed), Q(options.Resolution), Q(options.FrameRateMode),
                options.Crf.ToString(System.Globalization.CultureInfo.InvariantCulture),
                options.NvencCq.ToString(System.Globalization.CultureInfo.InvariantCulture),
                options.SvtAv1Crf.ToString(System.Globalization.CultureInfo.InvariantCulture),
                options.SvtAv1Preset.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Q(options.X265Preset), Q(X265ContentProfiles.ReportValue(options.X265ContentProfile, estimate.EncoderUsed)), Q(options.NvencPreset),
                options.GopSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
                options.FastStart ? "true" : "false",
                Q(options.AudioMode),
                options.AudioGainPercent.ToString(System.Globalization.CultureInfo.InvariantCulture),
                options.PeakLimiterEnabled ? "true" : "false",
                options.LoudnessTargetLufs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                options.TruePeakTargetDbtp.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                options.AudioBitrateKbps.ToString(System.Globalization.CultureInfo.InvariantCulture),
                estimate.EstimatedBitrateBps.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
                estimate.EstimatedSizeBytes.ToString(System.Globalization.CultureInfo.InvariantCulture),
                estimate.MinimumSizeBytes.ToString(System.Globalization.CultureInfo.InvariantCulture),
                estimate.MaximumSizeBytes.ToString(System.Globalization.CultureInfo.InvariantCulture),
                estimate.SampleCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Q(estimate.Method), estimate.UsedAacFallback ? "true" : "false", Q(item.EstimateStatus)
            };
            lines.Add(string.Join(",", fields));
        }
        await File.WriteAllLinesAsync(csvPath, lines, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private void ClearEstimates()
    {
        VideoItem[] affected = _queue.Where(item => item.CustomOptions is null && item.Estimate is not null).ToArray();
        foreach (VideoItem item in affected) ClearEstimate(item, "Global settings changed");
        if (affected.Length > 0)
            Log($"Predictions cleared for {affected.Length} Global-profile file(s) because global encoding settings changed. Custom profiles were left unchanged.");
    }

    private static void ClearEstimate(VideoItem item, string reason)
    {
        item.Estimate = null;
        item.PredictedSize = "—";
        item.PredictedBitrate = "—";
        item.EstimateStatus = reason;
    }

    private async Task StartBatchAsync()
    {
        if (_isBusy) return;
        if (_queue.Count == 0)
        {
            MessageBox.Show(this, "Scan an input folder before starting compression.", "Empty queue", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string? ffmpeg = FfTools.ResolveExecutable("ffmpeg");
        string? ffprobe = FfTools.ResolveExecutable("ffprobe");
        if (ffmpeg is null || ffprobe is null)
        {
            ShowFfmpegMissingMessage(ffmpeg is null ? "FFmpeg" : "FFprobe");
            return;
        }

        EncodeOptions globalOptions = GetOptions();
        bool unprotectedBoost = _queue.Any(item =>
        {
            EncodeOptions effective = GetEffectiveOptions(item, globalOptions);
            return effective.AudioMode == "Gain (%)" && effective.AudioGainPercent > 100 && !effective.PeakLimiterEnabled && item.AudioStreamCount > 0;
        });
        if (unprotectedBoost)
        {
            DialogResult boostChoice = MessageBox.Show(this,
                "At least one file will have its audio boosted above 100% with the peak limiter disabled. Peaks may clip or distort. Continue anyway?",
                "Audio clipping warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (boostChoice != DialogResult.Yes) return;
        }
        bool nvencRequested = _queue.Any(item => GetEffectiveOptions(item, globalOptions).Encoder == "NVIDIA NVENC");
        bool svtAv1Requested = _queue.Any(item => GetEffectiveOptions(item, globalOptions).Encoder == "CPU SVT-AV1");
        bool nvencListed = true;
        bool svtAv1Listed = true;
        if (nvencRequested)
        {
            nvencListed = await FfTools.HasEncoderAsync(ffmpeg, "hevc_nvenc", CancellationToken.None);
            if (!nvencListed)
            {
                DialogResult choice = MessageBox.Show(this,
                    "At least one video profile requests NVIDIA NVENC, but this FFmpeg build does not list hevc_nvenc. Continue and use CPU x265 for those files?",
                    "NVENC unavailable", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (choice != DialogResult.Yes) return;
                Log("NVENC encoder is not listed; all items whose effective profile requests NVENC will use CPU x265 for this batch.");
            }
        }
        if (svtAv1Requested)
        {
            svtAv1Listed = await FfTools.HasEncoderAsync(ffmpeg, "libsvtav1", CancellationToken.None);
            if (!svtAv1Listed)
            {
                DialogResult choice = MessageBox.Show(this,
                    "At least one video profile requests CPU SVT-AV1, but this FFmpeg build does not list libsvtav1. Continue and use CPU x265 for those files?",
                    "SVT-AV1 unavailable", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (choice != DialogResult.Yes) return;
                Log("SVT-AV1 encoder is not listed; files requesting AV1 will use CPU x265 for this batch.");
            }
        }

        string root = _inputFolder.Text.Trim();
        string outputFolderName = SanitizeFolderName(_outputFolderName.Text);
        if (string.IsNullOrWhiteSpace(outputFolderName)) outputFolderName = "Compressed";
        string outputFolder = Path.Combine(root, outputFolderName);
        try { Directory.CreateDirectory(outputFolder); }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Cannot create output folder: " + ex.Message, "Output folder error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        bool qualityEnabled = _qualityAssessmentEnabled.Checked;
        string qualityMode = _qualityMetricMode.SelectedItem?.ToString() ?? "Auto (VMAF → SSIM)";
        HashSet<string> qualityFilters = new(StringComparer.OrdinalIgnoreCase);
        if (qualityEnabled)
        {
            try
            {
                qualityFilters = await FfTools.GetAvailableFiltersAsync(ffmpeg, CancellationToken.None);
                bool canMeasure = qualityMode.StartsWith("Auto", StringComparison.OrdinalIgnoreCase)
                    ? qualityFilters.Contains("libvmaf") || qualityFilters.Contains("ssim")
                    : qualityMode.StartsWith("VMAF", StringComparison.OrdinalIgnoreCase)
                        ? qualityFilters.Contains("libvmaf")
                        : qualityFilters.Contains("ssim");
                if (!canMeasure)
                {
                    string missing = qualityMode.StartsWith("VMAF", StringComparison.OrdinalIgnoreCase)
                        ? "libvmaf"
                        : qualityMode.StartsWith("SSIM", StringComparison.OrdinalIgnoreCase) ? "ssim" : "libvmaf and ssim";
                    DialogResult choice = MessageBox.Show(this,
                        $"The selected quality metric is not available in this FFmpeg build ({missing} filter missing). Continue compression without quality assessment?",
                        "Quality assessment unavailable", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (choice != DialogResult.Yes) return;
                    qualityEnabled = false;
                    Log("Quality assessment disabled for this run because the required FFmpeg filter is unavailable.");
                }
            }
            catch (Exception ex)
            {
                DialogResult choice = MessageBox.Show(this,
                    "Could not inspect FFmpeg quality filters: " + ex.Message + "\n\nContinue compression without quality assessment?",
                    "Quality preflight warning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (choice != DialogResult.Yes) return;
                qualityEnabled = false;
            }
        }

        var checkpointStore = new BatchCheckpointStore(outputFolder, root);
        try { checkpointStore.Load(Log); }
        catch (Exception checkpointEx) { Log("Checkpoint load warning: " + checkpointEx.Message); }
        foreach (VideoItem queued in _queue)
        {
            queued.QualityAssessment = null;
            queued.QualityText = "—";
            queued.QualityStatus = qualityEnabled ? "Pending" : "Not requested";
            queued.OutputPath = "";
            queued.ActualEncoder = "";
            queued.BatchResult = "Not processed";
            queued.BatchResultDetails = "";
            queued.WasResumed = false;
            queued.ProcessingSeconds = 0;
            queued.EncodingSeconds = 0;
            queued.QualityAssessmentSeconds = 0;
            queued.OutputSizeBytes = 0;
            queued.RejectedOutputSizeBytes = 0;
            queued.OutputBitrateBps = 0;
            queued.OutputCodecName = "";
            queued.OutputWidth = 0;
            queued.OutputHeight = 0;
            queued.OutputFrameRate = 0;
            queued.OutputDurationSeconds = 0;
        }
        var operationCts = new CancellationTokenSource();
        _operationCts = operationCts;
        SetBusy(true, "Encoding batch...");
        _fileProgress.Value = 0;
        _batchProgress.Value = 0;
        _openOutputButton.Enabled = true;
        _openBatchReportButton.Enabled = false;
        _lastBatchReportPath = "";
        int completed = -1, success = 0, failed = 0, skipped = 0, resumed = 0;
        DateTimeOffset batchStartedAt = DateTimeOffset.Now;
        var batchWatch = Stopwatch.StartNew();
        Log($"BATCH START: {_queue.Count} item(s), global encoder={globalOptions.Encoder}, resolution={globalOptions.Resolution}, fps={globalOptions.FrameRateMode}, custom profiles={_queue.Count(item => item.CustomOptions is not null)}, quality={(qualityEnabled ? qualityMode : "off")}, audio={DescribeAudioOptions(globalOptions)}, resume={_resumeBatch.Checked}, discard-not-smaller={_discardIfNotSmaller.Checked}");

        try
        {
            for (int i = 0; i < _queue.Count; i++)
            {
                VideoItem item = _queue[i];
                var itemWatch = Stopwatch.StartNew();
                Stopwatch? encodeWatch = null;
                EncodeOptions options = GetEffectiveOptions(item, globalOptions);
                string settingsFingerprint = BatchCheckpointStore.FingerprintSettings(options);
                if (operationCts.IsCancellationRequested) break;
                _fileProgress.Value = 0;
                _fileProgressLabel.Text = $"Current file: {item.FileName}";
                if (item.Status == "Probe failed")
                {
                    skipped++;
                    item.Status = "Skipped — probe failed";
                    item.BatchResult = "Skipped";
                    item.BatchResultDetails = "Source metadata could not be read by FFprobe.";
                    item.ProcessingSeconds = itemWatch.Elapsed.TotalSeconds;
                    completed = i;
                    UpdateBatchProgress(i + 1, _queue.Count);
                    continue;
                }

                if (_resumeBatch.Checked)
                {
                    (BatchCheckpointRecord? savedRecord, MediaInfo? savedOutputInfo, bool recovered) =
                        await TryRestoreCheckpointOutputAsync(checkpointStore, item, settingsFingerprint, ffprobe, operationCts.Token);
                    if (savedRecord is not null && savedOutputInfo is not null)
                    {
                        item.OutputPath = savedRecord.OutputPath;
                        item.ActualEncoder = savedRecord.ActualEncoder;
                        item.Status = recovered ? "Recovered — resumed" : "Skipped — resumed";
                        item.BatchResult = recovered ? "Recovered" : "Resumed";
                        item.BatchResultDetails = "Reused an existing output that passed checkpoint and FFprobe validation.";
                        item.WasResumed = true;
                        CaptureOutputMetrics(item, savedRecord.OutputPath, savedOutputInfo);
                        _fileProgress.Value = 100;
                        resumed++;
                        skipped++;
                        Log($"RESUME: {item.FileName} — reusing validated output {Path.GetFileName(savedRecord.OutputPath)}.");

                        bool resumeQualityCancelled = false;
                        if (qualityEnabled)
                        {
                            var resumeDiagnostics = new StringBuilder();
                            var qualityWatch = Stopwatch.StartNew();
                            resumeQualityCancelled = await AssessQualityForItemAsync(
                                item, ffmpeg, savedRecord.OutputPath, savedOutputInfo, qualityMode, qualityFilters,
                                text => resumeDiagnostics.AppendLine(text), operationCts.Token);
                            qualityWatch.Stop();
                            item.QualityAssessmentSeconds += qualityWatch.Elapsed.TotalSeconds;
                            if (resumeQualityCancelled)
                                item.BatchResultDetails = "Reused validated output; quality assessment was cancelled.";
                        }

                        item.ProcessingSeconds = itemWatch.Elapsed.TotalSeconds;
                        completed = i;
                        UpdateBatchProgress(i + 1, _queue.Count);
                        if (resumeQualityCancelled) break;
                        continue;
                    }
                }

                if (_resumeBatch.Checked && _discardIfNotSmaller.Checked &&
                    checkpointStore.TryGetPreviouslyDiscardedNotSmaller(item.FullPath, settingsFingerprint,
                        out long priorCandidateBytes, out long priorSourceBytes, out string priorActualEncoder, out string priorDiscardDetails) &&
                    string.Equals(priorActualEncoder, options.Encoder, StringComparison.OrdinalIgnoreCase))
                {
                    item.RejectedOutputSizeBytes = priorCandidateBytes;
                    item.ActualEncoder = priorActualEncoder;
                    item.Status = "Skipped — previous output was not smaller";
                    item.BatchResult = "Skipped — not smaller (previously checked)";
                    item.BatchResultDetails = $"{priorDiscardDetails} Resume reused this prior discard decision; no output file was kept.";
                    item.QualityStatus = qualityEnabled ? "Not assessed — output discarded" : "Not requested";
                    item.ProcessingSeconds = itemWatch.Elapsed.TotalSeconds;
                    skipped++;
                    completed = i;
                    _fileProgress.Value = 100;
                    Log($"SKIP: {item.FileName} — previous validated candidate ({VideoItem.FormatBytes(priorCandidateBytes)}) was not smaller than source ({VideoItem.FormatBytes(priorSourceBytes)}). Change encoding settings or reset the checkpoint to try again.");
                    UpdateBatchProgress(i + 1, _queue.Count);
                    continue;
                }

                BatchCheckpointRecord? previousRecord = checkpointStore.Find(item.FullPath, settingsFingerprint);
                if (previousRecord is not null && (previousRecord.Status is "Failed" or "Cancelled" or "Encoding" or "OutputReady"))
                    Log($"RETRY: {item.FileName} — previous checkpoint state was {previousRecord.Status}.");
                if (previousRecord is not null)
                {
                    string? staleTemporaryPath = checkpointStore.GetManagedTemporaryPath(previousRecord);
                    if (!string.IsNullOrWhiteSpace(staleTemporaryPath)) TryDelete(staleTemporaryPath);
                }

                item.Status = "Preparing";
                string tempPath = "";
                var diagnostics = new StringBuilder();
                try
                {
                    MediaInfo media = new()
                    {
                        VideoCodec = item.VideoCodecName ?? "unknown",
                        Width = item.Width,
                        Height = item.Height,
                        FrameRate = item.FrameRate,
                        DurationSeconds = item.DurationSeconds,
                        AudioStreamCount = item.AudioStreamCount,
                        AudioStreams = item.AudioStreams.Select(audio => new AudioStreamInfo
                        {
                            AudioOrdinal = audio.AudioOrdinal,
                            SampleRate = audio.SampleRate,
                            Channels = audio.Channels,
                            ChannelLayout = audio.ChannelLayout,
                        BitrateBps = audio.BitrateBps
                        }).ToList()
                    };
                    if (media.Width <= 0 || media.Height <= 0 || media.DurationSeconds <= 0 ||
                        (media.AudioStreamCount > 0 && media.AudioStreams.Count != media.AudioStreamCount))
                        media = await FfTools.ProbeAsync(ffprobe, item.FullPath, operationCts.Token);

                    string outputPath = MakeUniqueOutputPath(outputFolder, item, options);
                    tempPath = outputPath + ".partial.mp4";
                    TryDelete(tempPath);
                    try
                    {
                        checkpointStore.MarkStarted(item.FullPath, settingsFingerprint, outputPath, tempPath, options.Encoder);
                        SaveCheckpointSafely(checkpointStore, "recording encode start");
                    }
                    catch (Exception checkpointEx) { Log("Checkpoint start-record warning: " + checkpointEx.Message); }
                    Action<string> appendDiagnostic = text =>
                    {
                        if (!string.IsNullOrWhiteSpace(text)) diagnostics.AppendLine(text);
                    };
                    var progress = new Progress<double>(percent =>
                    {
                        if (!IsDisposed && !Disposing) _fileProgress.Value = Math.Clamp((int)Math.Round(percent), 0, 100);
                    });

                    bool encoded = false;
                    string actualEncoder = options.Encoder;
                    Exception? finalError = null;
                    string[] encoderAttempts = options.Encoder switch
                    {
                        "NVIDIA NVENC" when nvencListed => ["NVIDIA NVENC", "CPU x265"],
                        "CPU SVT-AV1" when svtAv1Listed => ["CPU SVT-AV1"],
                        _ => ["CPU x265"]
                    };
                    encodeWatch = Stopwatch.StartNew();
                    foreach (string encoder in encoderAttempts)
                    {
                        bool retryCpu = false;
                        bool retryAudio = false;
                        bool[] audioAttempts = media.AudioStreamCount > 0
                            ? options.RequiresAudioProcessing ? [false] : [true, false]
                            : [false];
                        foreach (bool audioCopy in audioAttempts)
                        {
                            if (!audioCopy && media.AudioStreamCount > 0 && !options.RequiresAudioProcessing && !retryAudio) continue;
                            var effectiveOptions = CloneOptions(options, encoder);
                            TryDelete(tempPath);
                            try
                            {
                                item.Status = encoder switch
                                {
                                    "NVIDIA NVENC" => "Encoding (NVENC)",
                                    "CPU SVT-AV1" => "Encoding (AV1)",
                                    _ => "Encoding (x265)"
                                };
                                Log($"ENCODE: {item.FileName} — profile={(item.CustomOptions is null ? "Global" : "Custom")}, {encoder}, resolution={effectiveOptions.Resolution}, fps={effectiveOptions.FrameRateMode}, audio={DescribeAudioOptions(effectiveOptions)} ({(audioCopy ? "stream copy" : media.AudioStreamCount > 0 ? "AAC processing/encode" : "no audio")})");
                                await FfTools.EncodeAsync(ffmpeg, item.FullPath, tempPath, media, effectiveOptions, audioCopy,
                                    progress, appendDiagnostic, operationCts.Token);
                                encoded = true;
                                actualEncoder = encoder;
                                break;
                            }
                            catch (FfmpegException ex)
                            {
                                finalError = ex;
                                if (audioCopy && media.AudioStreamCount > 0 && FfTools.ShouldRetryAudioAsAac(ex))
                                {
                                    retryAudio = true;
                                    Log($"Audio stream-copy not supported for {item.FileName}; retrying with AAC.");
                                    continue;
                                }
                                if (encoder == "NVIDIA NVENC" && FfmpegShouldFallbackToCpu(ex))
                                {
                                    Log($"NVENC failed for {item.FileName}; retrying with CPU x265.");
                                    retryCpu = true;
                                    break;
                                }
                                throw;
                            }
                        }
                        if (encoded) break;
                        if (!retryCpu && finalError is not null) throw finalError;
                    }
                    if (!encoded) throw finalError ?? new InvalidOperationException("Encoding did not produce an output.");
                    encodeWatch.Stop();
                    item.EncodingSeconds = encodeWatch.Elapsed.TotalSeconds;
                    if (!actualEncoder.Equals(options.Encoder, StringComparison.OrdinalIgnoreCase))
                    {
                        outputPath = MakeUniqueOutputPath(outputFolder, item, CloneOptions(options, actualEncoder));
                        Log($"Output filename uses actual fallback encoder: {actualEncoder}.");
                    }

                    if (!File.Exists(tempPath) || new FileInfo(tempPath).Length < 1024)
                        throw new InvalidDataException("FFmpeg reported success, but the output file is missing or too small.");
                    MediaInfo outputInfo = await FfTools.ProbeAsync(ffprobe, tempPath, operationCts.Token);
                    if (outputInfo.Width <= 0 || outputInfo.Height <= 0 || outputInfo.DurationSeconds <= 0)
                        throw new InvalidDataException("Output validation failed: missing video dimensions or duration.");
                    if (outputInfo.AudioStreamCount != media.AudioStreamCount)
                        throw new InvalidDataException($"Output validation failed: expected {media.AudioStreamCount} audio track(s), but found {outputInfo.AudioStreamCount}.");
                    if (checkpointStore.SourceChangedSinceAttempt(item.FullPath, settingsFingerprint))
                        throw new InvalidDataException("The source file changed while it was being encoded. The temporary output was discarded; scan and retry the source.");

                    // Compare the final MP4 container (video + audio + mux overhead) with the
                    // original source. Only an uncommitted candidate may be discarded here.
                    long sourceBytesForPolicy = new FileInfo(item.FullPath).Length;
                    long candidateBytesForPolicy = new FileInfo(tempPath).Length;
                    if (checkpointStore.SourceChangedSinceAttempt(item.FullPath, settingsFingerprint))
                        throw new InvalidDataException("The source file changed during final size comparison. The temporary output was discarded; scan and retry the source.");
                    if (CompressionOutputPolicy.ShouldDiscardIfNotSmaller(
                        _discardIfNotSmaller.Checked, sourceBytesForPolicy, candidateBytesForPolicy))
                    {
                        string rejectedCandidatePath = tempPath;
                        TryDelete(rejectedCandidatePath);
                        if (File.Exists(rejectedCandidatePath))
                            throw new IOException("The output candidate was not smaller than the source, but Windows could not remove the temporary file. The item is marked Failed so the leftover file can be inspected.");
                        tempPath = "";
                        item.OutputPath = "";
                        item.ActualEncoder = actualEncoder;
                        item.RejectedOutputSizeBytes = candidateBytesForPolicy;
                        item.Status = "Skipped — output not smaller";
                        item.BatchResult = "Skipped — not smaller";
                        item.BatchResultDetails = $"Validated candidate was {VideoItem.FormatBytes(candidateBytesForPolicy)} ({candidateBytesForPolicy:N0} bytes), not smaller than the source at {VideoItem.FormatBytes(sourceBytesForPolicy)} ({sourceBytesForPolicy:N0} bytes). The temporary candidate was discarded; the source and existing outputs were left untouched.";
                        item.QualityStatus = qualityEnabled ? "Not assessed — output discarded" : "Not requested";
                        try
                        {
                            checkpointStore.MarkDiscardedNotSmaller(item.FullPath, settingsFingerprint,
                                candidateBytesForPolicy, sourceBytesForPolicy, actualEncoder, item.BatchResultDetails);
                            SaveCheckpointSafely(checkpointStore, "recording not-smaller discard decision");
                        }
                        catch (Exception checkpointEx)
                        {
                            Log("Checkpoint discard-decision warning: " + checkpointEx.Message);
                        }

                        skipped++;
                        item.ProcessingSeconds = itemWatch.Elapsed.TotalSeconds;
                        completed = i;
                        _fileProgress.Value = 100;
                        Log($"DISCARDED: {item.FileName} — candidate {VideoItem.FormatBytes(candidateBytesForPolicy)} was not smaller than source {VideoItem.FormatBytes(sourceBytesForPolicy)}.");
                        UpdateBatchProgress(i + 1, _queue.Count);
                        continue;
                    }

                    try
                    {
                        if (checkpointStore.MarkOutputReady(item.FullPath, settingsFingerprint, outputPath, actualEncoder))
                            SaveCheckpointSafely(checkpointStore, "recording validated output move");
                        else
                            Log("Checkpoint unavailable for this item; output will still be validated and committed without resume tracking.");
                    }
                    catch (Exception checkpointEx) { Log("Checkpoint pre-commit warning: " + checkpointEx.Message); }
                    File.Move(tempPath, outputPath);
                    try
                    {
                        if (checkpointStore.MarkCompleted(item.FullPath, settingsFingerprint, outputPath, actualEncoder))
                            SaveCheckpointSafely(checkpointStore, "recording completed output");
                        else
                            Log("Output is valid, but no start fingerprint was available; this item will not be resumable.");
                    }
                    catch (Exception checkpointEx) { Log("Output is valid, but its completion checkpoint could not be recorded: " + checkpointEx.Message); }
                    item.OutputPath = outputPath;
                    item.ActualEncoder = actualEncoder;
                    item.Status = "Completed";
                    item.BatchResult = "Completed";
                    item.BatchResultDetails = "Encoded successfully and passed output validation.";
                    CaptureOutputMetrics(item, outputPath, outputInfo);
                    success++;
                    _fileProgress.Value = 100;
                    Log($"SUCCESS: {item.FileName} → {Path.GetFileName(outputPath)} ({VideoItem.FormatBytes(new FileInfo(outputPath).Length)})");

                    bool qualityCancelled = false;
                    if (qualityEnabled)
                    {
                        var qualityWatch = Stopwatch.StartNew();
                        qualityCancelled = await AssessQualityForItemAsync(
                            item, ffmpeg, outputPath, outputInfo, qualityMode, qualityFilters,
                            appendDiagnostic, operationCts.Token);
                        qualityWatch.Stop();
                        item.QualityAssessmentSeconds += qualityWatch.Elapsed.TotalSeconds;
                    }

                    try
                    {
                        string logFolder = Path.Combine(outputFolder, "Logs");
                        Directory.CreateDirectory(logFolder);
                        string logPath = Path.Combine(logFolder, Path.GetFileNameWithoutExtension(outputPath) + ".log");
                        await File.WriteAllTextAsync(logPath, diagnostics.ToString());
                    }
                    catch (Exception logEx) { Log("Could not write diagnostic log: " + logEx.Message); }

                    if (qualityCancelled)
                    {
                        item.BatchResultDetails = "Encoded and validated; quality assessment was cancelled.";
                        item.ProcessingSeconds = itemWatch.Elapsed.TotalSeconds;
                        completed = i;
                        UpdateBatchProgress(i + 1, _queue.Count);
                        break;
                    }
                    item.ProcessingSeconds = itemWatch.Elapsed.TotalSeconds;
                }
                catch (OperationCanceledException)
                {
                    TryDelete(tempPath);
                    if (encodeWatch is { IsRunning: true }) encodeWatch.Stop();
                    item.EncodingSeconds = encodeWatch?.Elapsed.TotalSeconds ?? item.EncodingSeconds;
                    item.Status = "Cancelled";
                    item.BatchResult = "Cancelled";
                    item.BatchResultDetails = "Batch cancellation interrupted this file.";
                    item.ProcessingSeconds = itemWatch.Elapsed.TotalSeconds;
                    try { checkpointStore.MarkAttemptFailed(item.FullPath, settingsFingerprint, "Batch was cancelled during this item.", "Cancelled"); SaveCheckpointSafely(checkpointStore, "recording cancellation"); }
                    catch (Exception checkpointEx) { Log("Checkpoint cancellation warning: " + checkpointEx.Message); }
                    Log("CANCELLED: " + item.FileName);
                    break;
                }
                catch (Exception ex)
                {
                    TryDelete(tempPath);
                    if (encodeWatch is { IsRunning: true }) encodeWatch.Stop();
                    item.EncodingSeconds = encodeWatch?.Elapsed.TotalSeconds ?? item.EncodingSeconds;
                    item.Status = "Failed";
                    item.BatchResult = "Failed";
                    item.BatchResultDetails = ex.Message;
                    item.ProcessingSeconds = itemWatch.Elapsed.TotalSeconds;
                    failed++;
                    try { checkpointStore.MarkAttemptFailed(item.FullPath, settingsFingerprint, ex.Message); SaveCheckpointSafely(checkpointStore, "recording failed item"); }
                    catch (Exception checkpointEx) { Log("Checkpoint failure-record warning: " + checkpointEx.Message); }
                    Log($"FAILED: {item.FileName}: {ex.Message}");
                    try
                    {
                        string logFolder = Path.Combine(outputFolder, "Logs");
                        Directory.CreateDirectory(logFolder);
                        await File.AppendAllTextAsync(Path.Combine(logFolder, "Errors.log"), $"[{DateTimeOffset.Now:O}] {item.FullPath}\n{ex}\n{diagnostics}\n\n");
                        string perFileErrorLog = Path.Combine(logFolder, Path.GetFileNameWithoutExtension(item.FullPath) + ".error.log");
                        await File.WriteAllTextAsync(perFileErrorLog, ex + Environment.NewLine + diagnostics);
                    }
                    catch { }
                }
                completed = i;
                UpdateBatchProgress(i + 1, _queue.Count);
            }
        }
        catch (OperationCanceledException) { Log("Batch cancelled."); }
        finally
        {
            batchWatch.Stop();
            if (qualityEnabled)
            {
                foreach (VideoItem pendingItem in _queue.Where(item => item.QualityStatus == "Pending"))
                    pendingItem.QualityStatus = "Not processed";
                try
                {
                    string qualityCsv = Path.Combine(outputFolder, "Compression_Quality_Report.csv");
                    await WriteQualityCsvAsync(qualityCsv, globalOptions, qualityMode);
                    Log("Quality report saved: " + qualityCsv);
                }
                catch (Exception reportEx) { Log("Could not write quality report: " + reportEx.Message); }
            }
            foreach (VideoItem pendingItem in _queue.Where(item => item.BatchResult == "Not processed"))
            {
                if (pendingItem.Status is "Ready" or "Queued" or "Preparing")
                    pendingItem.BatchResultDetails = "Batch ended before this file was processed.";
                else if (string.IsNullOrWhiteSpace(pendingItem.BatchResultDetails))
                    pendingItem.BatchResultDetails = pendingItem.Status;
            }
            try
            {
                await BatchReportWriter.WriteAsync(outputFolder, _queue, globalOptions, batchStartedAt, batchWatch.Elapsed, _discardIfNotSmaller.Checked);
                _lastBatchReportPath = Path.Combine(outputFolder, "Compression_Report.csv");
                _openBatchReportButton.Enabled = File.Exists(_lastBatchReportPath);
                Log("Batch report saved: " + _lastBatchReportPath);
                Log("Batch summary saved: " + Path.Combine(outputFolder, "Compression_Summary.txt"));
            }
            catch (Exception reportEx) { Log("Could not write batch report: " + reportEx.Message); }
            operationCts.Dispose();
            if (ReferenceEquals(_operationCts, operationCts)) _operationCts = null;
            if (!IsDisposed && !Disposing)
            {
                SetBusy(false, "Batch finished.");
                _fileProgressLabel.Text = "Current file: idle";
                if (completed < _queue.Count - 1 && _queue.Any(item => item.Status == "Queued" || item.Status == "Ready"))
                    foreach (VideoItem item in _queue.Where(item => item.Status is "Ready" or "Queued" or "Preparing")) item.Status = "Not processed";
                _statusLabel.Text = $"Batch finished — {success} encoded, {resumed} resumed, {failed} failed, {skipped - resumed} other skipped.";
            }
            Log($"BATCH END: encoded={success}, resumed={resumed}, failed={failed}, skipped={skipped - resumed}, elapsed={batchWatch.Elapsed:c}");
        }
    }

    private async Task<(BatchCheckpointRecord? Record, MediaInfo? OutputInfo, bool Recovered)> TryRestoreCheckpointOutputAsync(
        BatchCheckpointStore checkpointStore,
        VideoItem item,
        string settingsFingerprint,
        string ffprobe,
        CancellationToken cancellationToken)
    {
        BatchCheckpointRecord? candidate = null;
        bool recovered = false;
        if (checkpointStore.TryGetReusableCompleted(item.FullPath, settingsFingerprint, out BatchCheckpointRecord completedRecord))
        {
            candidate = completedRecord;
        }
        else if (checkpointStore.TryGetRecoverableOutput(item.FullPath, settingsFingerprint, out BatchCheckpointRecord pendingRecord))
        {
            candidate = pendingRecord;
            recovered = true;
        }

        if (candidate is null) return (null, null, false);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            MediaInfo outputInfo = await FfTools.ProbeAsync(ffprobe, candidate.OutputPath, cancellationToken);
            if (outputInfo.Width <= 0 || outputInfo.Height <= 0 || outputInfo.DurationSeconds <= 0)
                throw new InvalidDataException("Saved output failed FFprobe validation.");
            if (outputInfo.AudioStreamCount != item.AudioStreamCount)
                throw new InvalidDataException($"Saved output has {outputInfo.AudioStreamCount} audio track(s); expected {item.AudioStreamCount}.");

            if (recovered)
            {
                try
                {
                    if (checkpointStore.MarkCompleted(item.FullPath, settingsFingerprint, candidate.OutputPath, candidate.ActualEncoder))
                        SaveCheckpointSafely(checkpointStore, "recovering output after an interrupted process");
                }
                catch (Exception checkpointEx)
                {
                    // The MP4 has already passed FFprobe. A checkpoint write failure must
                    // never cause the valid recovered output to be deleted or re-encoded.
                    Log("Recovered output is valid, but its checkpoint could not be updated: " + checkpointEx.Message);
                }
                Log($"CHECKPOINT RECOVERY: {item.FileName} — recovered a valid output committed just before the previous process stopped.");
            }
            return (candidate, outputInfo, recovered);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            Log($"CHECKPOINT VALIDATION: {item.FileName} — saved output cannot be reused ({ex.Message}); it will be encoded again.");
            if (recovered)
            {
                // This file was reserved by an unfinished encode and written after its
                // checkpoint start time, so it is safe to remove when FFprobe rejects it.
                TryDelete(candidate.OutputPath);
            }
            checkpointStore.MarkAttemptFailed(item.FullPath, settingsFingerprint, "Saved output failed resume validation: " + ex.Message);
            SaveCheckpointSafely(checkpointStore, "recording invalid saved output");
            return (null, null, false);
        }
    }

    private async Task<bool> AssessQualityForItemAsync(
        VideoItem item,
        string ffmpeg,
        string outputPath,
        MediaInfo outputInfo,
        string qualityMode,
        HashSet<string> qualityFilters,
        Action<string> appendDiagnostic,
        CancellationToken cancellationToken)
    {
        item.QualityStatus = "Assessing";
        item.QualityText = "Measuring…";
        _fileProgress.Value = 0;
        _fileProgressLabel.Text = "Quality assessment: " + item.FileName;
        var qualityProgress = new Progress<double>(percent =>
        {
            if (!IsDisposed && !Disposing)
                _fileProgress.Value = Math.Clamp((int)Math.Round(percent), 0, 100);
        });
        try
        {
            QualityAssessmentResult measured = await FfTools.MeasureQualityAsync(
                ffmpeg, item.FullPath, outputPath, outputInfo, qualityMode, qualityFilters,
                qualityProgress, appendDiagnostic, cancellationToken);
            item.QualityAssessment = measured;
            item.QualityText = measured.DisplayText;
            item.QualityStatus = "Completed";
            Log($"QUALITY: {item.FileName} — {measured.DisplayText} (metric={measured.Metric}, scale={measured.MetricScale}).");
            return false;
        }
        catch (OperationCanceledException)
        {
            item.QualityText = "—";
            item.QualityStatus = "Cancelled";
            Log($"QUALITY CANCELLED: {item.FileName}. The encoded output remains valid.");
            return true;
        }
        catch (Exception qualityEx)
        {
            item.QualityText = "—";
            item.QualityStatus = "Failed";
            Log($"QUALITY FAILED: {item.FileName}: {qualityEx.Message}. The encoded output remains valid.");
            return false;
        }
    }

    private void SaveCheckpointSafely(BatchCheckpointStore checkpointStore, string context)
    {
        try { checkpointStore.Save(); }
        catch (Exception ex) { Log($"CHECKPOINT WARNING while {context}: {ex.Message}. The current encode will continue, but this progress may not survive a restart."); }
    }

    private void ResetCheckpoint()
    {
        if (_isBusy) return;
        string root = _inputFolder.Text.Trim();
        if (!Directory.Exists(root))
        {
            MessageBox.Show(this, "Choose an input folder first.", "Reset checkpoint", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string folderName = SanitizeFolderName(_outputFolderName.Text);
        if (string.IsNullOrWhiteSpace(folderName)) folderName = "Compressed";
        string outputFolder = Path.Combine(root, folderName);
        string checkpointPath = Path.Combine(outputFolder, BatchCheckpointStore.FileName);
        if (!File.Exists(checkpointPath))
        {
            MessageBox.Show(this, "There is no checkpoint for this input/output folder.", "Reset checkpoint", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        DialogResult confirm = MessageBox.Show(this,
            "Delete the resume checkpoint for this input/output folder?\n\nExisting compressed MP4 files will NOT be deleted. With resume enabled, the next run will encode the queue again because its completion history has been removed.",
            "Reset batch checkpoint", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;

        try
        {
            new BatchCheckpointStore(outputFolder, root).Reset();
            Log("Batch checkpoint deleted. Existing output files were left untouched.");
            _statusLabel.Text = "Checkpoint reset.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not reset checkpoint: " + ex.Message, "Checkpoint error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task WriteQualityCsvAsync(string csvPath, EncodeOptions globalOptions, string metricMode)
    {
        static string Q(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        var lines = new List<string>
        {
            "Source File,Output File,Profile,Requested Encoder,Requested Resolution,FPS Mode,x265 Content Profile,Audio Mode,Audio Gain Percent,Peak Limiter,Loudness Target LUFS,True Peak Target dBTP,AAC Bitrate kbps,Metric,Score,Metric Scale,Assessment Status,Source Resolution,Output Encoder,Output Resolution,Output FPS,Metric Mode,Assessed At"
        };
        foreach (VideoItem item in _queue)
        {
            QualityAssessmentResult? result = item.QualityAssessment;
            EncodeOptions effective = GetEffectiveOptions(item, globalOptions);
            string sourceResolution = item.Width > 0 && item.Height > 0 ? $"{item.Width}x{item.Height}" : "Unknown";
            string outputResolution = "";
            string outputFps = "";
            if (!string.IsNullOrWhiteSpace(item.OutputPath) && File.Exists(item.OutputPath))
            {
                try
                {
                    string? ffprobe = FfTools.ResolveExecutable("ffprobe");
                    if (ffprobe is not null)
                    {
                        MediaInfo outputInfo = await FfTools.ProbeAsync(ffprobe, item.OutputPath, CancellationToken.None);
                        outputResolution = outputInfo.ResolutionText;
                        outputFps = outputInfo.FpsText;
                    }
                }
                catch { }
            }
            var fields = new List<string>
            {
                Q(item.FullPath), Q(item.OutputPath), Q(item.CustomOptions is null ? "Global" : "Custom"),
                Q(effective.Encoder), Q(effective.Resolution), Q(effective.FrameRateMode),
                Q(X265ContentProfiles.ReportValue(effective.X265ContentProfile, string.IsNullOrWhiteSpace(item.ActualEncoder) ? effective.Encoder : item.ActualEncoder)),
                Q(effective.AudioMode), effective.AudioGainPercent.ToString(System.Globalization.CultureInfo.InvariantCulture),
                effective.PeakLimiterEnabled ? "true" : "false",
                effective.LoudnessTargetLufs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                effective.TruePeakTargetDbtp.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                effective.AudioBitrateKbps.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Q(result?.Metric ?? ""),
                result?.Score.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) ?? "",
                Q(result?.MetricScale ?? ""), Q(item.QualityStatus), Q(sourceResolution),
                Q(string.IsNullOrWhiteSpace(item.ActualEncoder) ? effective.Encoder : item.ActualEncoder), Q(outputResolution), Q(outputFps), Q(metricMode),
                Q(DateTimeOffset.Now.ToString("O", System.Globalization.CultureInfo.InvariantCulture))
            };
            lines.Add(string.Join(",", fields));
        }
        await File.WriteAllLinesAsync(csvPath, lines, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private void UpdateBatchProgress(int done, int total)
    {
        _batchProgress.Value = total > 0 ? Math.Clamp((int)Math.Round(done * 100d / total), 0, 100) : 0;
        _batchProgressLabel.Text = $"Batch: {done} / {total}";
    }

    private static bool FfmpegShouldFallbackToCpu(FfmpegException exception) => FfTools.LooksLikeNvencFailure(exception);

    private static EncodeOptions CloneOptions(EncodeOptions source, string encoder) => new()
    {
        Encoder = encoder,
        Resolution = source.Resolution,
        FrameRateMode = source.FrameRateMode,
        Crf = source.Crf,
        NvencCq = source.NvencCq,
        SvtAv1Crf = source.SvtAv1Crf,
        SvtAv1Preset = source.SvtAv1Preset,
        X265Preset = source.X265Preset,
        X265ContentProfile = source.X265ContentProfile,
        NvencPreset = source.NvencPreset,
        GopSeconds = source.GopSeconds,
        FastStart = source.FastStart,
        AudioMode = source.AudioMode,
        AudioGainPercent = source.AudioGainPercent,
        PeakLimiterEnabled = source.PeakLimiterEnabled,
        LoudnessTargetLufs = source.LoudnessTargetLufs,
        TruePeakTargetDbtp = source.TruePeakTargetDbtp,
        AudioBitrateKbps = source.AudioBitrateKbps
    };

    private EncodeOptions GetOptions() => new()
    {
        Encoder = _encoder.SelectedItem?.ToString() ?? "CPU x265",
        Resolution = _resolution.SelectedItem?.ToString() ?? "Original",
        FrameRateMode = _fpsMode.SelectedItem?.ToString() ?? FrameRateModes.Auto,
        Crf = (int)_crf.Value,
        NvencCq = (int)_nvencCq.Value,
        SvtAv1Crf = (int)_svtAv1Crf.Value,
        SvtAv1Preset = (int)_svtAv1Preset.Value,
        X265Preset = _x265Preset.SelectedItem?.ToString() ?? "slow",
        X265ContentProfile = X265ContentProfiles.Normalize(_x265ContentProfile.SelectedItem?.ToString()),
        NvencPreset = _nvencPreset.SelectedItem?.ToString() ?? "p6",
        GopSeconds = (int)_gop.Value,
        FastStart = _fastStart.Checked,
        AudioMode = _audioMode.SelectedItem?.ToString() ?? "Keep original",
        AudioGainPercent = (int)_audioGain.Value,
        PeakLimiterEnabled = _peakLimiter.Checked,
        LoudnessTargetLufs = (double)_loudnessTarget.Value,
        TruePeakTargetDbtp = (double)_truePeakTarget.Value,
        AudioBitrateKbps = (int)_audioBitrate.Value
    };

    private static void CaptureOutputMetrics(VideoItem item, string outputPath, MediaInfo outputInfo)
    {
        long bytes = 0;
        try { if (File.Exists(outputPath)) bytes = new FileInfo(outputPath).Length; } catch { }
        item.OutputSizeBytes = bytes;
        item.OutputDurationSeconds = outputInfo.DurationSeconds;
        item.OutputWidth = outputInfo.Width;
        item.OutputHeight = outputInfo.Height;
        item.OutputFrameRate = outputInfo.FrameRate;
        item.OutputCodecName = outputInfo.VideoCodec;
        item.OutputBitrateBps = outputInfo.DurationSeconds > 0 && bytes > 0
            ? (long)Math.Round(bytes * 8d / outputInfo.DurationSeconds)
            : outputInfo.Bitrate;
    }

    private void ApplyMediaInfo(VideoItem item, MediaInfo media)
    {
        item.VideoCodecName = media.VideoCodec;
        item.SourceBitrateBps = media.Bitrate;
        item.Width = media.Width;
        item.Height = media.Height;
        item.FrameRate = media.FrameRate;
        item.DurationSeconds = media.DurationSeconds;
        item.AudioStreamCount = media.AudioStreamCount;
        item.AudioStreams = media.AudioStreams.Select(audio => new AudioStreamInfo
        {
            AudioOrdinal = audio.AudioOrdinal,
            SampleRate = audio.SampleRate,
            Channels = audio.Channels,
            ChannelLayout = audio.ChannelLayout,
                        BitrateBps = audio.BitrateBps
        }).ToList();
        item.Codec = media.VideoCodec;
        item.Resolution = media.ResolutionText;
        item.Fps = media.FpsText;
        item.Duration = media.DurationText;
        item.Audio = media.AudioStreamCount.ToString();
        item.Bitrate = media.BitrateText;
    }

    private static IEnumerable<string> EnumerateVideoFiles(string root, bool recursive, string excludedOutputFolder)
    {
        var pending = new Stack<string>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        pending.Push(root);
        while (pending.Count > 0)
        {
            string current = pending.Pop();
            string normalizedCurrent;
            try { normalizedCurrent = Path.GetFullPath(current); }
            catch { continue; }
            if (!visited.Add(normalizedCurrent)) continue;
            foreach (string file in SafeEnumerate(current, directories: false))
            {
                string ext = Path.GetExtension(file);
                if (ext.Equals(".mp4", StringComparison.OrdinalIgnoreCase) || ext.Equals(".ts", StringComparison.OrdinalIgnoreCase))
                    yield return file;
            }
            if (!recursive) continue;
            foreach (string directory in SafeEnumerate(current, directories: true))
            {
                string name = Path.GetFileName(directory);
                if (name.Equals(".git", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) continue;
                    if (Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                        .Equals(excludedOutputFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)) continue;
                }
                catch { continue; }
                pending.Push(directory);
            }
        }
    }


    private static IEnumerable<string> SafeEnumerate(string path, bool directories)
    {
        try
        {
            return (directories ? Directory.EnumerateDirectories(path) : Directory.EnumerateFiles(path)).ToArray();
        }
        catch { return Array.Empty<string>(); }
    }

    private static string MakeUniqueOutputPath(string outputFolder, VideoItem item, EncodeOptions options)
    {
        string encoderTag = options.Encoder == "NVIDIA NVENC" ? "NVENC" : "x265";
        string resTag = options.Resolution == "720p" ? "720p" : "Original";
        string baseName = $"{Path.GetFileNameWithoutExtension(item.FullPath)}_HEVC_{encoderTag}_{resTag}";
        string candidate = Path.Combine(outputFolder, baseName + ".mp4");
        int suffix = 2;
        while (File.Exists(candidate) || File.Exists(candidate + ".partial.mp4"))
            candidate = Path.Combine(outputFolder, $"{baseName}_{suffix++}.mp4");
        return candidate;
    }

    private static EncodeOptions GetEffectiveOptions(VideoItem item, EncodeOptions globalOptions)
        => item.CustomOptions ?? globalOptions;

    private VideoItem? SelectedVideoItem()
        => _grid.CurrentRow?.DataBoundItem as VideoItem;

    private void UpdatePerFileSettingsButtonState()
    {
        VideoItem? selected = SelectedVideoItem();
        if (_perFileSettingsButton is not null)
            _perFileSettingsButton.Enabled = !_isBusy && selected is not null;
        if (_benchmarkButton is not null)
            _benchmarkButton.Enabled = !_isBusy && selected is not null && selected.Width > 0 && selected.Height > 0
                && selected.DurationSeconds > 0 && File.Exists(selected.FullPath);
        bool hasUsableSelection = selected is not null && selected.Width > 0 && selected.Height > 0
            && selected.DurationSeconds > 0 && File.Exists(selected.FullPath);
        if (_compareButton is not null)
            _compareButton.Enabled = !_isBusy && hasUsableSelection;
        if (_compareEncodersButton is not null)
            _compareEncodersButton.Enabled = !_isBusy && hasUsableSelection;
    }

    private void EditSelectedProfile()
    {
        if (_isBusy) return;
        VideoItem? item = SelectedVideoItem();
        if (item is null)
        {
            MessageBox.Show(this, "Select a video in the queue first.", "Per-file settings", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        EncodeOptions startingOptions = item.CustomOptions ?? GetOptions();
        using var dialog = new PerFileSettingsDialog(item.FileName, startingOptions);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            _profileStore ??= new PerFileProfileStore(_inputFolder.Text.Trim());
            if (dialog.UseGlobalSettings)
            {
                _profileStore.Remove(item.FullPath);
                item.SetCustomOptions(null);
                ClearEstimate(item, "Profile reset to Global");
                item.QualityAssessment = null;
                item.QualityText = "—";
                item.QualityStatus = "Profile changed";
                item.Status = "Profile changed — re-encode";
                Log($"PROFILE: {item.FileName} now uses Global settings; its previous output remains untouched and will not match the new resume fingerprint.");
            }
            else if (dialog.ResultOptions is not null)
            {
                _profileStore.Set(item.FullPath, dialog.ResultOptions);
                item.SetCustomOptions(dialog.ResultOptions);
                ClearEstimate(item, "Per-file profile changed");
                item.QualityAssessment = null;
                item.QualityText = "—";
                item.QualityStatus = "Profile changed";
                item.Status = "Profile changed — re-encode";
                Log($"PROFILE: saved custom settings for {item.FileName}: {item.ProfileLabel}; the previous output remains untouched and will not match the new resume fingerprint.");
            }
            _grid.Refresh();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not save the per-file profile: " + ex.Message, "Profile save failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Log($"PROFILE ERROR: {item.FileName}: {ex.Message}");
        }
    }

    private void UpdateQualityControlState()
    {
        string encoder = _encoder.SelectedItem?.ToString() ?? "CPU x265";
        bool x265 = encoder == "CPU x265";
        bool nvenc = encoder == "NVIDIA NVENC";
        bool svtAv1 = encoder == "CPU SVT-AV1";
        _crf.Enabled = x265 && !_isBusy;
        _x265Preset.Enabled = x265 && !_isBusy;
        _x265ContentProfile.Enabled = x265 && !_isBusy;
        _nvencCq.Enabled = nvenc && !_isBusy;
        _nvencPreset.Enabled = nvenc && !_isBusy;
        _svtAv1Crf.Enabled = svtAv1 && !_isBusy;
        _svtAv1Preset.Enabled = svtAv1 && !_isBusy;
    }

    private void UpdateAudioControlState()
    {
        string mode = _audioMode.SelectedItem?.ToString() ?? "Keep original";
        bool gainMode = mode == "Gain (%)";
        bool loudnessMode = mode == "EBU R128";
        _audioGain.Enabled = gainMode && !_isBusy;
        _peakLimiter.Enabled = gainMode && _audioGain.Value > 100 && !_isBusy;
        _loudnessTarget.Enabled = loudnessMode && !_isBusy;
        _truePeakTarget.Enabled = (loudnessMode || (gainMode && _audioGain.Value > 100 && _peakLimiter.Checked)) && !_isBusy;
        _audioBitrate.Enabled = ((gainMode && _audioGain.Value != 100) || loudnessMode) && !_isBusy;
    }

    private static decimal SafeDecimal(double value, decimal fallback, decimal minimum, decimal maximum)
    {
        if (!double.IsFinite(value)) return fallback;
        try { return Math.Clamp((decimal)value, minimum, maximum); }
        catch (OverflowException) { return fallback; }
    }

    private static string DescribeAudioOptions(EncodeOptions options) => options.AudioMode switch
    {
        "Gain (%)" => options.AudioGainPercent == 100
            ? "Gain 100% (original audio copy)"
            : $"Gain {options.AudioGainPercent}%" +
              (options.AudioGainPercent > 100 && options.PeakLimiterEnabled ? $", peak limiter target {options.TruePeakTargetDbtp:0.0} dBTP" : "") +
              $", AAC {options.AudioBitrateKbps} kbps/track",
        "EBU R128" => $"EBU R128 {options.LoudnessTargetLufs:0.0} LUFS / {options.TruePeakTargetDbtp:0.0} dBTP, AAC {options.AudioBitrateKbps} kbps/track",
        _ => "Keep original"
    };





    private void SetBusy(bool busy, string status)
    {
        if (IsDisposed || Disposing) return;
        _isBusy = busy;
        _browseButton.Enabled = !busy;
        _scanButton.Enabled = !busy;
        _estimateButton.Enabled = !busy && _queue.Count > 0;
        _benchmarkButton.Enabled = !busy && SelectedVideoItem() is not null && SelectedVideoItem()!.Width > 0 && SelectedVideoItem()!.DurationSeconds > 0;
        _compareEncodersButton.Enabled = !busy && SelectedVideoItem() is not null && SelectedVideoItem()!.Width > 0 && SelectedVideoItem()!.DurationSeconds > 0;
        _startButton.Enabled = !busy;
        _cancelButton.Enabled = busy;
        _manageFfmpegButton.Enabled = !busy;
        _recursive.Enabled = !busy;
        _encoder.Enabled = !busy;
        _resolution.Enabled = !busy;
        _fpsMode.Enabled = !busy;
        _outputFolderName.Enabled = !busy;
        UpdateQualityControlState();
        _gop.Enabled = !busy;
        _fastStart.Enabled = !busy;
        _audioMode.Enabled = !busy;
        UpdateAudioControlState();
        _qualityAssessmentEnabled.Enabled = !busy;
        _qualityMetricMode.Enabled = !busy;
        _resumeBatch.Enabled = !busy;
        _discardIfNotSmaller.Enabled = !busy;
        _resetCheckpointButton.Enabled = !busy;
        _perFileSettingsButton.Enabled = !busy && SelectedVideoItem() is not null;
        _benchmarkButton.Enabled = !busy && SelectedVideoItem() is not null;
        UpdatePerFileSettingsButtonState();
        _statusLabel.Text = status;
    }

    private void LoadSettings()
    {
        try
        {
            if (File.Exists(_settingsPath))
                _settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsPath)) ?? new AppSettings();
        }
        catch (Exception ex) { Log("Settings could not be loaded; using defaults: " + ex.Message); }

        _inputFolder.Text = _settings.LastInputFolder;
        _recursive.Checked = _settings.RecursiveScan;
        _outputFolderName.Text = _settings.OutputFolderName;
        SelectChoice(_encoder, _settings.Encoder);
        SelectChoice(_resolution, _settings.Resolution);
        SelectChoice(_fpsMode, _settings.FrameRateMode);
        _crf.Value = Math.Clamp(_settings.Crf, (int)_crf.Minimum, (int)_crf.Maximum);
        _nvencCq.Value = Math.Clamp(_settings.NvencCq, (int)_nvencCq.Minimum, (int)_nvencCq.Maximum);
        _svtAv1Crf.Value = Math.Clamp(_settings.SvtAv1Crf, (int)_svtAv1Crf.Minimum, (int)_svtAv1Crf.Maximum);
        _svtAv1Preset.Value = Math.Clamp(_settings.SvtAv1Preset, (int)_svtAv1Preset.Minimum, (int)_svtAv1Preset.Maximum);
        SelectCombo(_x265Preset, _settings.X265Preset);
        _settings.X265ContentProfile = X265ContentProfiles.Normalize(_settings.X265ContentProfile);
        SelectChoice(_x265ContentProfile, _settings.X265ContentProfile);
        SelectCombo(_nvencPreset, _settings.NvencPreset);
        _gop.Value = Math.Clamp(_settings.GopSeconds, (int)_gop.Minimum, (int)_gop.Maximum);
        _fastStart.Checked = _settings.FastStart;
        SelectChoice(_audioMode, _settings.AudioMode);
        _audioGain.Value = Math.Clamp(_settings.AudioGainPercent, (int)_audioGain.Minimum, (int)_audioGain.Maximum);
        _peakLimiter.Checked = _settings.PeakLimiterEnabled;
        _loudnessTarget.Value = SafeDecimal(_settings.LoudnessTargetLufs, -16m, _loudnessTarget.Minimum, _loudnessTarget.Maximum);
        _truePeakTarget.Value = SafeDecimal(_settings.TruePeakTargetDbtp, -1.5m, _truePeakTarget.Minimum, _truePeakTarget.Maximum);
        _audioBitrate.Value = Math.Clamp(_settings.AudioBitrateKbps, (int)_audioBitrate.Minimum, (int)_audioBitrate.Maximum);
        _qualityAssessmentEnabled.Checked = _settings.QualityAssessmentEnabled;
        SelectChoice(_qualityMetricMode, _settings.QualityMetricMode);
        _resumeBatch.Checked = _settings.ResumeBatch;
        _discardIfNotSmaller.Checked = _settings.DiscardOutputIfNotSmaller;
        UpdateQualityControlState();
    }

    private void SaveSettings()
    {
        try
        {
            _settings.LastInputFolder = _inputFolder.Text;
            _settings.RecursiveScan = _recursive.Checked;
            _settings.OutputFolderName = _outputFolderName.Text;
            _settings.Encoder = _encoder.SelectedItem?.ToString() ?? "CPU x265";
            _settings.Resolution = _resolution.SelectedItem?.ToString() ?? "Original";
            _settings.FrameRateMode = _fpsMode.SelectedItem?.ToString() ?? FrameRateModes.Auto;
            _settings.Crf = (int)_crf.Value;
            _settings.NvencCq = (int)_nvencCq.Value;
            _settings.SvtAv1Crf = (int)_svtAv1Crf.Value;
            _settings.SvtAv1Preset = (int)_svtAv1Preset.Value;
            _settings.X265Preset = _x265Preset.SelectedItem?.ToString() ?? "slow";
            _settings.X265ContentProfile = X265ContentProfiles.Normalize(_x265ContentProfile.SelectedItem?.ToString());
            _settings.NvencPreset = _nvencPreset.SelectedItem?.ToString() ?? "p6";
            _settings.GopSeconds = (int)_gop.Value;
            _settings.FastStart = _fastStart.Checked;
            _settings.AudioMode = _audioMode.SelectedItem?.ToString() ?? "Keep original";
            _settings.AudioGainPercent = (int)_audioGain.Value;
            _settings.PeakLimiterEnabled = _peakLimiter.Checked;
            _settings.LoudnessTargetLufs = (double)_loudnessTarget.Value;
            _settings.TruePeakTargetDbtp = (double)_truePeakTarget.Value;
            _settings.AudioBitrateKbps = (int)_audioBitrate.Value;
            _settings.QualityAssessmentEnabled = _qualityAssessmentEnabled.Checked;
            _settings.QualityMetricMode = _qualityMetricMode.SelectedItem?.ToString() ?? "Auto (VMAF → SSIM)";
            _settings.ResumeBatch = _resumeBatch.Checked;
            _settings.DiscardOutputIfNotSmaller = _discardIfNotSmaller.Checked;
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
            File.WriteAllText(_settingsPath, JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { Log("Settings could not be saved: " + ex.Message); }
    }

    private void OpenBatchReport()
    {
        if (string.IsNullOrWhiteSpace(_lastBatchReportPath) || !File.Exists(_lastBatchReportPath))
        {
            MessageBox.Show(this, "No batch report is available yet. Run a batch first.", "Batch report", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _openBatchReportButton.Enabled = false;
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo { FileName = _lastBatchReportPath, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not open the batch report: " + ex.Message, "Batch report", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenOutputFolder()
    {
        string root = _inputFolder.Text.Trim();
        string name = SanitizeFolderName(_outputFolderName.Text);
        string path = Path.Combine(root, string.IsNullOrWhiteSpace(name) ? "Compressed" : name);
        try
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Could not open output folder", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void ShowFfmpegMissingMessage(string tool)
    {
        MessageBox.Show(this,
            $"{tool} was not found. Open Manage FFmpeg... to download and verify the recommended Windows Essentials build, or install FFmpeg manually and make sure it is on PATH.",
            $"{tool} not found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void Log(string message)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action<string>(Log), message); } catch { }
            return;
        }
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
    }

    private static void SelectCombo(ComboBox combo, string value)
    {
        int index = combo.Items.IndexOf(value);
        combo.SelectedIndex = index >= 0 ? index : 0;
    }

    private static void SelectChoice(RadioChoiceGroup choices, string value)
    {
        int index = choices.IndexOf(value);
        choices.SelectedIndex = index >= 0 ? index : 0;
    }

    private static string SanitizeFolderName(string value)
    {
        string trimmed = value.Trim();
        foreach (char c in Path.GetInvalidFileNameChars()) trimmed = trimmed.Replace(c, '_');
        return trimmed.Trim('.', ' ');
    }

    private static void TryDelete(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
