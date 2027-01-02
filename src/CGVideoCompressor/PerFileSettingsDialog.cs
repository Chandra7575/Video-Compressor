namespace CGVideoCompressor;

internal sealed class PerFileSettingsDialog : Form
{
    private readonly RadioChoiceGroup _encoder = new("CPU x265", "NVIDIA NVENC", "CPU SVT-AV1");
    private readonly RadioChoiceGroup _resolution = new("Original", "720p");
    private readonly RadioChoiceGroup _fpsMode = new(FrameRateModes.Auto, FrameRateModes.KeepSource, FrameRateModes.Force2997);
    private readonly NumericUpDown _crf = MakeNumber(15, 40);
    private readonly NumericUpDown _nvencCq = MakeNumber(15, 35);
    private readonly NumericUpDown _svtAv1Crf = MakeNumber(0, 63);
    private readonly NumericUpDown _svtAv1Preset = MakeNumber(0, 11);
    private readonly ComboBox _x265Preset = MakeCombo("ultrafast", "superfast", "veryfast", "faster", "fast", "medium", "slow", "slower", "veryslow");
    private readonly RadioChoiceGroup _x265ContentProfile = new(X265ContentProfiles.Standard, X265ContentProfiles.CgLineArt, X265ContentProfiles.DarkScenes);
    private readonly ComboBox _nvencPreset = MakeCombo("p1", "p2", "p3", "p4", "p5", "p6", "p7");
    private readonly NumericUpDown _gop = MakeNumber(1, 10);
    private readonly CheckBox _fastStart = new() { Text = "MP4 Fast Start", AutoSize = true };
    private readonly RadioChoiceGroup _audioMode = new("Keep original", "Gain (%)", "EBU R128");
    private readonly NumericUpDown _audioGain = MakeNumber(0, 200);
    private readonly CheckBox _peakLimiter = new() { Text = "Peak limiter when boosting", AutoSize = true };
    private readonly NumericUpDown _loudnessTarget = MakeDecimalNumber(-24m, -10m, 1, 0.5m);
    private readonly NumericUpDown _truePeakTarget = MakeDecimalNumber(-9m, 0m, 1, 0.5m);
    private readonly NumericUpDown _audioBitrate = MakeNumber(64, 512);
    private readonly Label _encoderHelp = new() { AutoSize = true, ForeColor = Color.DimGray };
    private readonly ToolTip _toolTip = new();

    public EncodeOptions? ResultOptions { get; private set; }
    public bool UseGlobalSettings { get; private set; }

    public PerFileSettingsDialog(string fileName, EncodeOptions initial)
    {
        Text = "Per-file compression settings";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(900, 680);
        Font = new Font("Segoe UI", 9f);

        SelectChoice(_encoder, initial.Encoder);
        SelectChoice(_resolution, initial.Resolution);
        SelectChoice(_fpsMode, FrameRateModes.Normalize(initial.FrameRateMode));
        _crf.Value = Math.Clamp(initial.Crf, (int)_crf.Minimum, (int)_crf.Maximum);
        _nvencCq.Value = Math.Clamp(initial.NvencCq, (int)_nvencCq.Minimum, (int)_nvencCq.Maximum);
        _svtAv1Crf.Value = Math.Clamp(initial.SvtAv1Crf, (int)_svtAv1Crf.Minimum, (int)_svtAv1Crf.Maximum);
        _svtAv1Preset.Value = Math.Clamp(initial.SvtAv1Preset, (int)_svtAv1Preset.Minimum, (int)_svtAv1Preset.Maximum);
        Select(_x265Preset, initial.X265Preset);
        SelectChoice(_x265ContentProfile, X265ContentProfiles.Normalize(initial.X265ContentProfile));
        Select(_nvencPreset, initial.NvencPreset);
        _gop.Value = Math.Clamp(initial.GopSeconds, (int)_gop.Minimum, (int)_gop.Maximum);
        _fastStart.Checked = initial.FastStart;
        SelectChoice(_audioMode, initial.AudioMode);
        _audioGain.Value = Math.Clamp(initial.AudioGainPercent, (int)_audioGain.Minimum, (int)_audioGain.Maximum);
        _peakLimiter.Checked = initial.PeakLimiterEnabled;
        _loudnessTarget.Value = Math.Clamp((decimal)initial.LoudnessTargetLufs, _loudnessTarget.Minimum, _loudnessTarget.Maximum);
        _truePeakTarget.Value = Math.Clamp((decimal)initial.TruePeakTargetDbtp, _truePeakTarget.Minimum, _truePeakTarget.Maximum);
        _audioBitrate.Value = Math.Clamp(initial.AudioBitrateKbps, (int)_audioBitrate.Minimum, (int)_audioBitrate.Maximum);

        _toolTip.InitialDelay = 450;
        _toolTip.ReshowDelay = 100;
        _toolTip.AutoPopDelay = 12000;
        _toolTip.ShowAlways = true;
        _encoder.SetOptionToolTips(_toolTip, SettingHelp.EncoderOptions);
        _resolution.SetOptionToolTips(_toolTip, SettingHelp.ResolutionOptions);
        _fpsMode.SetOptionToolTips(_toolTip, SettingHelp.FrameRateOptions);
        _x265ContentProfile.SetOptionToolTips(_toolTip, SettingHelp.X265ContentOptions);
        _audioMode.SetOptionToolTips(_toolTip, SettingHelp.AudioModeOptions);

        _toolTip.SetToolTip(_crf, SettingHelp.Crf);
        _toolTip.SetToolTip(_nvencCq, SettingHelp.NvencCq);
        _toolTip.SetToolTip(_svtAv1Crf, SettingHelp.SvtAv1Crf);
        _toolTip.SetToolTip(_svtAv1Preset, SettingHelp.SvtAv1Preset);
        _toolTip.SetToolTip(_x265Preset, SettingHelp.X265Preset);
        _toolTip.SetToolTip(_nvencPreset, SettingHelp.NvencPreset);
        _toolTip.SetToolTip(_gop, SettingHelp.Gop);
        _toolTip.SetToolTip(_fastStart, SettingHelp.FastStart);
        _toolTip.SetToolTip(_audioGain, SettingHelp.AudioGain);
        _toolTip.SetToolTip(_peakLimiter, SettingHelp.PeakLimiter);
        _toolTip.SetToolTip(_loudnessTarget, SettingHelp.LoudnessTarget);
        _toolTip.SetToolTip(_truePeakTarget, SettingHelp.TruePeakTarget);
        _toolTip.SetToolTip(_audioBitrate, SettingHelp.AudioBitrate);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 4
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(new Label
        {
            Text = "Custom settings for: " + fileName + Environment.NewLine +
                   "This profile is saved for this video. Later global setting changes will not alter it.",
            Dock = DockStyle.Fill, AutoEllipsis = true, MinimumSize = new Size(0, 46),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = UiTheme.Ink
        }, 0, 0);

        var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(16, 7) };
        var videoTab = new TabPage("Video") { Padding = new Padding(12), BackColor = UiTheme.Canvas };
        var audioTab = new TabPage("Audio") { Padding = new Padding(12), BackColor = UiTheme.Canvas };

        var videoFields = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 7,
            BackColor = UiTheme.Canvas,
            Padding = new Padding(4),
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        videoFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        videoFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int i = 0; i < 7; i++)
            videoFields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        videoFields.Controls.Add(Labeled("Encoder", _encoder), 0, 0);
        videoFields.Controls.Add(Labeled("Output resolution", _resolution), 1, 0);
        videoFields.Controls.Add(Labeled("Frame rate", _fpsMode), 0, 1);
        videoFields.Controls.Add(Labeled("GOP length (seconds)", _gop), 1, 1);
        videoFields.Controls.Add(Labeled("x265 quality (CRF)", _crf), 0, 2);
        videoFields.Controls.Add(Labeled("NVIDIA quality (CQ)", _nvencCq), 1, 2);
        videoFields.Controls.Add(Labeled("x265 preset", _x265Preset), 0, 3);
        videoFields.Controls.Add(Labeled("NVENC preset", _nvencPreset), 1, 3);
        videoFields.Controls.Add(Labeled("x265 content profile", _x265ContentProfile), 0, 4);
        videoFields.Controls.Add(_fastStart, 1, 4);
        videoFields.Controls.Add(Labeled("SVT-AV1 quality (CRF)", _svtAv1Crf), 0, 5);
        videoFields.Controls.Add(Labeled("SVT-AV1 preset (0–11)", _svtAv1Preset), 1, 5);
        _encoderHelp.AutoSize = true;
        _encoderHelp.MaximumSize = new Size(800, 0);
        _encoderHelp.Margin = new Padding(6, 4, 6, 4);
        videoFields.Controls.Add(_encoderHelp, 0, 6);
        videoFields.SetColumnSpan(_encoderHelp, 2);
        var videoScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = UiTheme.Canvas };
        videoScroll.Controls.Add(videoFields);
        videoTab.Controls.Add(videoScroll);

        var audioFields = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 4,
            BackColor = UiTheme.Canvas,
            Padding = new Padding(4),
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        audioFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        audioFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int i = 0; i < 4; i++)
            audioFields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        audioFields.Controls.Add(Labeled("Audio handling", _audioMode), 0, 0);
        audioFields.Controls.Add(Labeled("Gain (%)", _audioGain), 1, 0);
        audioFields.Controls.Add(_peakLimiter, 0, 1);
        audioFields.Controls.Add(Labeled("Integrated loudness target (LUFS)", _loudnessTarget), 1, 1);
        audioFields.Controls.Add(Labeled("True peak ceiling (dBTP)", _truePeakTarget), 0, 2);
        audioFields.Controls.Add(Labeled("AAC bitrate per track (kbps)", _audioBitrate), 1, 2);
        var audioHelp = new Label
        {
            Text = "Keep original copies compatible audio streams. Gain and EBU R128 encode audio to AAC when processing is required.",
            Dock = DockStyle.Fill, ForeColor = UiTheme.Muted, AutoEllipsis = true
        };
        audioHelp.AutoSize = true;
        audioHelp.MaximumSize = new Size(800, 0);
        audioHelp.Margin = new Padding(6, 4, 6, 4);
        audioFields.Controls.Add(audioHelp, 0, 3);
        audioFields.SetColumnSpan(audioHelp, 2);
        var audioScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = UiTheme.Canvas };
        audioScroll.Controls.Add(audioFields);
        audioTab.Controls.Add(audioScroll);

        tabs.TabPages.Add(videoTab);
        tabs.TabPages.Add(audioTab);
        root.Controls.Add(tabs, 0, 1);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 7, 0, 0),
            Margin = Padding.Empty
        };
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        var useGlobal = new Button { Text = "Use global settings", AutoSize = true };
        var save = new Button { Text = "Save custom profile", AutoSize = true };
        save.Click += (_, _) => SaveCustom();
        useGlobal.Click += (_, _) =>
        {
            UseGlobalSettings = true;
            ResultOptions = null;
            DialogResult = DialogResult.OK;
            Close();
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(useGlobal);
        buttons.Controls.Add(save);
        root.Controls.Add(buttons, 0, 2);
        root.Controls.Add(new Label
        {
            Text = "720p preserves aspect ratio, fits landscape into 1280×720 or portrait into 720×1280, and never enlarges smaller sources.",
            AutoSize = true,
            MaximumSize = new Size(860, 0),
            ForeColor = UiTheme.Muted,
            Margin = new Padding(0, 4, 0, 0)
        }, 0, 3);
        Controls.Add(root);
        UiTheme.Apply(this);

        _encoder.SelectedIndexChanged += (_, _) => UpdateEncoderControls();
        _x265ContentProfile.SelectedIndexChanged += (_, _) => UpdateEncoderControls();
        _svtAv1Crf.ValueChanged += (_, _) => UpdateEncoderControls();
        _audioMode.SelectedIndexChanged += (_, _) => UpdateAudioControls();
        _audioGain.ValueChanged += (_, _) => UpdateAudioControls();
        _peakLimiter.CheckedChanged += (_, _) => UpdateAudioControls();
        UpdateEncoderControls();
        UpdateAudioControls();
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void SaveCustom()
    {
        ResultOptions = new EncodeOptions
        {
            Encoder = _encoder.SelectedItem?.ToString() ?? "CPU x265",
            Resolution = _resolution.SelectedItem?.ToString() ?? "Original",
            FrameRateMode = FrameRateModes.Normalize(_fpsMode.SelectedItem?.ToString() ?? FrameRateModes.Auto),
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
        UseGlobalSettings = false;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void UpdateEncoderControls()
    {
        string encoder = _encoder.SelectedItem?.ToString() ?? "CPU x265";
        bool x265 = encoder == "CPU x265";
        bool nvenc = encoder == "NVIDIA NVENC";
        bool svtAv1 = encoder == "CPU SVT-AV1";
        _crf.Enabled = x265;
        _x265Preset.Enabled = x265;
        _x265ContentProfile.Enabled = x265;
        _nvencCq.Enabled = nvenc;
        _nvencPreset.Enabled = nvenc;
        _svtAv1Crf.Enabled = svtAv1;
        _svtAv1Preset.Enabled = svtAv1;
        string profileNote = X265ContentProfiles.Normalize(_x265ContentProfile.SelectedItem?.ToString()) switch
        {
            var p when p == X265ContentProfiles.CgLineArt => "CG/line art: AQ mode 4 uses edge information.",
            var p when p == X265ContentProfiles.DarkScenes => "Dark scenes: AQ mode 3 biases allocation toward dark areas.",
            _ => "Standard retains x265 default AQ behavior."
        };
        _encoderHelp.Text = x265
            ? "CRF controls x265 quality. " + profileNote
            : nvenc
                ? "CQ controls NVIDIA HEVC quality. x265 and SVT-AV1 controls are ignored."
                : "SVT-AV1 CRF controls AV1 quality. This CPU encoder may be slower than NVENC; AV1 CRF and presets use a different scale.";
    }

    private void UpdateAudioControls()
    {
        string mode = _audioMode.SelectedItem?.ToString() ?? "Keep original";
        bool gain = mode == "Gain (%)";
        bool loudness = mode == "EBU R128";
        _audioGain.Enabled = gain;
        _peakLimiter.Enabled = gain && _audioGain.Value > 100;
        _loudnessTarget.Enabled = loudness;
        _truePeakTarget.Enabled = loudness || (gain && _audioGain.Value > 100 && _peakLimiter.Checked);
        _audioBitrate.Enabled = (gain && _audioGain.Value != 100) || loudness;
    }

    private static ComboBox MakeCombo(params string[] values)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
        combo.Items.AddRange(values);
        combo.SelectedIndex = 0;
        return combo;
    }

    private static NumericUpDown MakeNumber(int minimum, int maximum) => new()
    {
        Minimum = minimum, Maximum = maximum, Width = 80
    };

    private static NumericUpDown MakeDecimalNumber(decimal minimum, decimal maximum, int decimalPlaces, decimal increment) => new()
    {
        Minimum = minimum, Maximum = maximum, Value = decimalPlaces == 1 && minimum < -10 ? -16m : -1.5m,
        DecimalPlaces = decimalPlaces, Increment = increment, Width = 90
    };

    private static Control Labeled(string label, Control control)
    {
        var panel = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Width = 245,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(6),
            Padding = Padding.Empty,
            BackColor = UiTheme.Canvas,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var labelControl = new Label
        {
            Text = label,
            AutoSize = true,
            MaximumSize = new Size(235, 0),
            ForeColor = UiTheme.Muted,
            Margin = new Padding(0, 0, 0, 5)
        };
        control.Margin = Padding.Empty;
        if (control is RadioChoiceGroup choices)
        {
            choices.Width = 235;
            choices.Height = 76;
        }

        panel.Controls.Add(labelControl, 0, 0);
        panel.Controls.Add(control, 0, 1);
        return panel;
    }

    private static void Select(ComboBox combo, string value)
    {
        int index = combo.Items.IndexOf(value);
        combo.SelectedIndex = index >= 0 ? index : 0;
    }

    private static void SelectChoice(RadioChoiceGroup choices, string value)
    {
        int index = choices.IndexOf(value);
        choices.SelectedIndex = index >= 0 ? index : 0;
    }
}
