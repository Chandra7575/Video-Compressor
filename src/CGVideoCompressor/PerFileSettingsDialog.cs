namespace CGVideoCompressor;

internal sealed class PerFileSettingsDialog : Form
{
    private readonly ComboBox _encoder = MakeCombo("CPU x265", "NVIDIA NVENC");
    private readonly ComboBox _resolution = MakeCombo("Original", "720p");
    private readonly ComboBox _fpsMode = MakeCombo(FrameRateModes.Auto, FrameRateModes.KeepSource, FrameRateModes.Force2997);
    private readonly NumericUpDown _crf = MakeNumber(15, 40);
    private readonly NumericUpDown _nvencCq = MakeNumber(15, 35);
    private readonly ComboBox _x265Preset = MakeCombo("ultrafast", "superfast", "veryfast", "faster", "fast", "medium", "slow", "slower", "veryslow");
    private readonly ComboBox _x265ContentProfile = MakeCombo(X265ContentProfiles.Standard, X265ContentProfiles.CgLineArt, X265ContentProfiles.DarkScenes);
    private readonly ComboBox _nvencPreset = MakeCombo("p1", "p2", "p3", "p4", "p5", "p6", "p7");
    private readonly NumericUpDown _gop = MakeNumber(1, 10);
    private readonly CheckBox _fastStart = new() { Text = "MP4 Fast Start", AutoSize = true };
    private readonly ComboBox _audioMode = MakeCombo("Keep original", "Gain (%)", "EBU R128");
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
        ClientSize = new Size(790, 690);
        Font = new Font("Segoe UI", 9f);

        Select(_encoder, initial.Encoder);
        Select(_resolution, initial.Resolution);
        Select(_fpsMode, FrameRateModes.Normalize(initial.FrameRateMode));
        _toolTip.SetToolTip(_fpsMode, "Keep source FPS preserves the source frame timestamps/cadence, including VFR timing. Auto changes sources above 30 FPS to 29.97. 29.97 FPS always forces 30000/1001 CFR.");
        _crf.Value = Math.Clamp(initial.Crf, (int)_crf.Minimum, (int)_crf.Maximum);
        _nvencCq.Value = Math.Clamp(initial.NvencCq, (int)_nvencCq.Minimum, (int)_nvencCq.Maximum);
        Select(_x265Preset, initial.X265Preset);
        Select(_x265ContentProfile, X265ContentProfiles.Normalize(initial.X265ContentProfile));
        _toolTip.SetToolTip(_x265ContentProfile, "CG / line art uses x265 AQ mode 4 (edge-aware). Dark scenes / 8-bit sources use AQ mode 3 (dark-scene bias). Standard keeps x265 defaults. Use the comparison preview to judge your own source clips. Ignored by NVIDIA NVENC.");
        Select(_nvencPreset, initial.NvencPreset);
        _gop.Value = Math.Clamp(initial.GopSeconds, (int)_gop.Minimum, (int)_gop.Maximum);
        _fastStart.Checked = initial.FastStart;
        Select(_audioMode, initial.AudioMode);
        _audioGain.Value = Math.Clamp(initial.AudioGainPercent, (int)_audioGain.Minimum, (int)_audioGain.Maximum);
        _peakLimiter.Checked = initial.PeakLimiterEnabled;
        _loudnessTarget.Value = Math.Clamp((decimal)initial.LoudnessTargetLufs, _loudnessTarget.Minimum, _loudnessTarget.Maximum);
        _truePeakTarget.Value = Math.Clamp((decimal)initial.TruePeakTargetDbtp, _truePeakTarget.Minimum, _truePeakTarget.Maximum);
        _audioBitrate.Value = Math.Clamp(initial.AudioBitrateKbps, (int)_audioBitrate.Minimum, (int)_audioBitrate.Maximum);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

        var heading = new Label
        {
            Text = "Video: " + fileName + Environment.NewLine + "These settings are a saved snapshot for this file; global changes will not alter this profile.",
            Dock = DockStyle.Fill,
            AutoEllipsis = true
        };
        root.Controls.Add(heading, 0, 0);

        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 9, Padding = new Padding(0, 8, 0, 0) };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int i = 0; i < 9; i++) fields.RowStyles.Add(new RowStyle(SizeType.Percent, 11.111f));
        fields.Controls.Add(Labeled("Encoder", _encoder), 0, 0);
        fields.Controls.Add(Labeled("Output resolution", _resolution), 1, 0);
        fields.Controls.Add(Labeled("Frame rate mode", _fpsMode), 0, 1);
        fields.Controls.Add(Labeled("GOP seconds", _gop), 1, 1);
        fields.Controls.Add(Labeled("x265 CRF", _crf), 0, 2);
        fields.Controls.Add(Labeled("NVIDIA CQ", _nvencCq), 1, 2);
        fields.Controls.Add(Labeled("x265 preset", _x265Preset), 0, 3);
        fields.Controls.Add(Labeled("NVENC preset", _nvencPreset), 1, 3);
        fields.Controls.Add(Labeled("x265 content profile", _x265ContentProfile), 0, 4);
        fields.Controls.Add(_fastStart, 1, 4);
        fields.Controls.Add(Labeled("Audio mode", _audioMode), 0, 5);
        fields.Controls.Add(Labeled("Gain (%)", _audioGain), 1, 5);
        fields.Controls.Add(_peakLimiter, 0, 6);
        fields.Controls.Add(Labeled("Target LUFS", _loudnessTarget), 1, 6);
        fields.Controls.Add(Labeled("True peak dBTP", _truePeakTarget), 0, 7);
        fields.Controls.Add(Labeled("AAC bitrate kbps", _audioBitrate), 1, 7);
        fields.Controls.Add(_encoderHelp, 0, 8);
        fields.SetColumnSpan(_encoderHelp, 2);
        root.Controls.Add(fields, 0, 1);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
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
        root.Controls.Add(new Label { Text = "Tip: 720p fits landscape into 1280×720 or portrait into 720×1280, preserving aspect ratio and never enlarging smaller sources.", Dock = DockStyle.Fill, ForeColor = Color.DimGray }, 0, 3);
        Controls.Add(root);

        _encoder.SelectedIndexChanged += (_, _) => UpdateEncoderControls();
        _x265ContentProfile.SelectedIndexChanged += (_, _) => UpdateEncoderControls();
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
        bool cpu = _encoder.SelectedItem?.ToString() != "NVIDIA NVENC";
        _crf.Enabled = cpu;
        _x265Preset.Enabled = cpu;
        _x265ContentProfile.Enabled = cpu;
        _nvencCq.Enabled = !cpu;
        _nvencPreset.Enabled = !cpu;
        string profileNote = X265ContentProfiles.Normalize(_x265ContentProfile.SelectedItem?.ToString()) switch
        {
            var p when p == X265ContentProfiles.CgLineArt => "CG/line art: AQ mode 4 uses edge information.",
            var p when p == X265ContentProfiles.DarkScenes => "Dark scenes: AQ mode 3 biases allocation toward dark areas.",
            _ => "Standard retains x265 default AQ behavior."
        };
        _encoderHelp.Text = cpu
            ? "CRF controls x265 quality. " + profileNote
            : "CQ controls NVENC quality. The x265 content profile is ignored by NVENC.";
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
        var panel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(4, 2, 8, 2) };
        panel.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = Color.DimGray });
        panel.Controls.Add(control);
        return panel;
    }

    private static void Select(ComboBox combo, string value)
    {
        int index = combo.Items.IndexOf(value);
        combo.SelectedIndex = index >= 0 ? index : 0;
    }
}
