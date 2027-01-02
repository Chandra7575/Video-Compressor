namespace CGVideoCompressor;

internal sealed class AutoTuneOptionsDialog : Form
{
    private readonly RadioChoiceGroup _metricMode = new("Auto (VMAF → SSIM)", "VMAF only", "SSIM only") { Width = 270 };
    private readonly NumericUpDown _startCrf = new() { Minimum = 15, Maximum = 38, Increment = 2, Width = 80, Value = 22 };
    private readonly NumericUpDown _endCrf = new() { Minimum = 17, Maximum = 40, Increment = 2, Width = 80, Value = 28 };
    private readonly RadioChoiceGroup _sampleCount = new("1 sample (quick)", "2 samples", "3 samples (recommended)") { Width = 270 };
    private readonly NumericUpDown _vmafThreshold = new() { Minimum = 80, Maximum = 100, DecimalPlaces = 1, Increment = 0.5m, Width = 90, Value = 95 };
    private readonly NumericUpDown _ssimThreshold = new() { Minimum = 0.9000m, Maximum = 1.0000m, DecimalPlaces = 4, Increment = 0.0025m, Width = 90, Value = 0.9850m };
    private readonly ToolTip _toolTip = new();

    public AutoTuneConfiguration? Configuration { get; private set; }

    public AutoTuneOptionsDialog(EncodeOptions current)
    {
        Text = "Benchmark & Auto-Tune x265";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(720, 570);
        Font = new Font("Segoe UI", 9f);

        _toolTip.InitialDelay = 450;
        _toolTip.ReshowDelay = 100;
        _toolTip.AutoPopDelay = 12000;
        _toolTip.ShowAlways = true;
        _metricMode.SetOptionToolTips(_toolTip, SettingHelp.QualityMetricOptions);
        _sampleCount.SetOptionToolTips(_toolTip, new Dictionary<string, string>
        {
            ["1 sample (quick)"] = "Fastest benchmark with only one timeline window. Useful for a rough check, but it may miss changes between scenes.",
            ["2 samples"] = "Checks two separated timeline windows. A middle ground between speed and source coverage.",
            ["3 samples (recommended)"] = "Checks three separated timeline windows for better coverage across the clip. Takes longer, but is the recommended default."
        });
        _toolTip.SetToolTip(_startCrf, "First x265 CRF candidate to test. Lower CRF means higher quality and typically larger files. The benchmark tests candidates in steps of 2.");
        _toolTip.SetToolTip(_endCrf, "Last x265 CRF candidate to test. Higher CRF means lower quality and typically smaller files. Keep it above the starting CRF.");
        _toolTip.SetToolTip(_vmafThreshold, "Minimum acceptable VMAF score (0–100). Every tested sample window must meet this threshold for a candidate to qualify.");
        _toolTip.SetToolTip(_ssimThreshold, "Minimum acceptable SSIM score (0–1). Every tested sample window must meet this threshold for a candidate to qualify.");

        _metricMode.SelectedIndex = 0;
        _sampleCount.SelectedIndex = 2;

        int baseCrf = Math.Clamp(current.Crf, 15, 40);
        int start = Math.Clamp((int)Math.Floor((baseCrf - 5) / 2d) * 2, 18, 36);
        int end = Math.Clamp(start + 6, start + 2, 40);
        _startCrf.Value = start;
        _endCrf.Value = end;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(new Label
        {
            Text = "Benchmark one selected video using CPU x265. The preset, resolution, FPS mode, GOP, and x265 content profile come from that video's effective settings. Only CRF changes between candidates.",
            Dock = DockStyle.Top,
            AutoSize = true,
            MaximumSize = new Size(680, 0),
            Margin = new Padding(0, 0, 0, 8)
        }, 0, 0);

        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 4,
            Padding = new Padding(0, 8, 0, 0),
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int row = 0; row < 4; row++)
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        fields.Controls.Add(Labeled("Quality metric", _metricMode), 0, 0);
        fields.Controls.Add(Labeled("Sample count", _sampleCount), 1, 0);
        fields.Controls.Add(Labeled("Starting CRF (lower = higher quality)", _startCrf), 0, 1);
        fields.Controls.Add(Labeled("Ending CRF (higher = smaller file)", _endCrf), 1, 1);
        fields.Controls.Add(Labeled("Minimum VMAF score (0–100)", _vmafThreshold), 0, 2);
        fields.Controls.Add(Labeled("Minimum SSIM score (0–1)", _ssimThreshold), 1, 2);
        var info = new Label
        {
            Text = $"Current file profile: {current.Encoder} · {current.Resolution} · {FrameRateModes.Normalize(current.FrameRateMode)} · {current.X265Preset} · {X265ContentProfiles.Normalize(current.X265ContentProfile)}",
            AutoSize = true,
            MaximumSize = new Size(680, 0),
            ForeColor = Color.DimGray
        };
        info.AutoSize = true;
        info.MaximumSize = new Size(680, 0);
        fields.Controls.Add(info, 0, 3);
        fields.SetColumnSpan(info, 2);
        var fieldsHost = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = SystemColors.Control };
        fieldsHost.Controls.Add(fields);
        root.Controls.Add(fieldsHost, 0, 1);

        var warning = new Label
        {
            Text = "Auto-Tune is a sample-based recommendation, not a guarantee. It encodes every candidate and performs VMAF/SSIM comparisons, so it can take several minutes. The minimum score across sample windows must meet the threshold. It does not change your settings unless you choose Apply recommendation.",
            Dock = DockStyle.Top,
            ForeColor = Color.DarkSlateGray,
            AutoSize = true,
            MaximumSize = new Size(680, 0),
            Margin = new Padding(0, 6, 0, 8)
        };
        root.Controls.Add(warning, 0, 2);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        var run = new Button { Text = "Start benchmark", AutoSize = true };
        run.Click += (_, _) => SaveConfiguration();
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(run);
        root.Controls.Add(buttons, 0, 3);
        Controls.Add(root);
        UiTheme.Apply(this);
        _metricMode.SelectedIndexChanged += (_, _) => UpdateThresholdState();
        UpdateThresholdState();
        AcceptButton = run;
        CancelButton = cancel;
    }

    private void SaveConfiguration()
    {
        int start = (int)_startCrf.Value;
        int end = (int)_endCrf.Value;
        if (start >= end || (end - start) % 2 != 0)
        {
            MessageBox.Show(this, "Choose a CRF range with at least two candidates and a difference divisible by 2.", "Invalid CRF range", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        int count = ((end - start) / 2) + 1;
        if (count > 8)
        {
            MessageBox.Show(this, "Choose no more than eight CRF candidates to keep the benchmark manageable.", "Too many candidates", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Configuration = new AutoTuneConfiguration
        {
            StartCrf = start,
            EndCrf = end,
            CrfStep = 2,
            SampleCount = _sampleCount.SelectedIndex + 1,
            MetricMode = _metricMode.SelectedItem?.ToString() ?? "Auto (VMAF → SSIM)",
            VmafThreshold = (double)_vmafThreshold.Value,
            SsimThreshold = (double)_ssimThreshold.Value
        };
        DialogResult = DialogResult.OK;
        Close();
    }

    private void UpdateThresholdState()
    {
        string mode = _metricMode.SelectedItem?.ToString() ?? "Auto";
        _vmafThreshold.Enabled = mode.StartsWith("Auto", StringComparison.OrdinalIgnoreCase) || mode.StartsWith("VMAF", StringComparison.OrdinalIgnoreCase);
        _ssimThreshold.Enabled = mode.StartsWith("Auto", StringComparison.OrdinalIgnoreCase) || mode.StartsWith("SSIM", StringComparison.OrdinalIgnoreCase);
    }

    private static Control Labeled(string title, Control control)
    {
        var panel = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Width = 320,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(4, 4, 8, 6),
            Padding = Padding.Empty,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var label = new Label
        {
            Text = title,
            AutoSize = true,
            MaximumSize = new Size(310, 0),
            ForeColor = Color.DimGray,
            Margin = new Padding(0, 0, 0, 5)
        };
        control.Margin = Padding.Empty;
        if (control is RadioChoiceGroup choices)
        {
            choices.Width = 300;
            choices.Height = 76;
        }

        panel.Controls.Add(label, 0, 0);
        panel.Controls.Add(control, 0, 1);
        return panel;
    }
}

internal sealed class AutoTuneResultsDialog : Form
{
    public int? RecommendedCrf { get; private set; }

    public AutoTuneResultsDialog(AutoTuneBenchmarkResult result, string fileName)
    {
        Text = "Auto-Tune benchmark results";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(900, 510);
        Font = new Font("Segoe UI", 9f);

        AutoTuneCandidateResult? recommended = result.Recommendation;
        string thresholdText = result.Metric.Equals("VMAF", StringComparison.OrdinalIgnoreCase)
            ? $"VMAF ≥ {result.Threshold:0.0}"
            : $"SSIM ≥ {result.Threshold:0.0000}";
        var heading = new Label
        {
            Text = recommended is null
                ? $"{fileName}\r\nNo candidate met {thresholdText}. Review the scores or rerun with a different range/threshold."
                : $"{fileName}\r\nRecommended: CPU x265 CRF {recommended.Crf} · estimated {recommended.EstimatedSizeText} · worst sample {recommended.MinimumScore:0.####} meets {thresholdText}.",
            Dock = DockStyle.Top,
            AutoSize = true,
            MaximumSize = new Size(860, 0),
            ForeColor = recommended is null ? Color.DarkOrange : Color.DarkGreen
        };

        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false
        };
        grid.Columns.Add("Crf", "CRF");
        grid.Columns.Add("Metric", "Metric");
        grid.Columns.Add("Minimum", "Minimum score");
        grid.Columns.Add("Average", "Average score");
        grid.Columns.Add("Samples", "Samples");
        grid.Columns.Add("VideoRate", "Est. video rate");
        grid.Columns.Add("TotalRate", "Est. total rate");
        grid.Columns.Add("Size", "Est. total size");
        grid.Columns.Add("Target", "Target");
        foreach (AutoTuneCandidateResult candidate in result.Candidates)
        {
            string min = candidate.IsValid ? candidate.MinimumScore.ToString(candidate.Metric == "VMAF" ? "0.00" : "0.0000", System.Globalization.CultureInfo.InvariantCulture) : candidate.FailureReason;
            string avg = candidate.IsValid ? candidate.AverageScore.ToString(candidate.Metric == "VMAF" ? "0.00" : "0.0000", System.Globalization.CultureInfo.InvariantCulture) : "—";
            string target = candidate.IsValid ? candidate.MeetsTarget ? "Meets" : "Below" : "Failed";
            int row = grid.Rows.Add(candidate.Crf.ToString(), candidate.Metric, min, avg,
                candidate.SampleCount.ToString(), candidate.IsValid ? SampleEstimate.FormatBitrate(candidate.EstimatedVideoBitrateBps) : "—",
                candidate.IsValid ? SampleEstimate.FormatBitrate(candidate.EstimatedTotalBitrateBps) : "—",
                candidate.EstimatedSizeText, target);
            if (!candidate.IsValid || !candidate.MeetsTarget)
                grid.Rows[row].DefaultCellStyle.ForeColor = Color.DimGray;
            if (recommended is not null && candidate.Crf == recommended.Crf && candidate.IsValid)
                grid.Rows[row].DefaultCellStyle.BackColor = Color.Honeydew;
            grid.Rows[row].Tag = candidate.Crf;
        }

        var note = new Label
        {
            Text = $"Preset: {result.X265Preset} · x265 profile: {result.X265ContentProfile} · {result.SampleCount} sample window(s). Size includes an audio-rate estimate and container overhead; actual full-encode size can differ.",
            Dock = DockStyle.Top,
            AutoSize = true,
            MaximumSize = new Size(860, 0),
            ForeColor = Color.DimGray
        };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0),
            Margin = Padding.Empty
        };
        var close = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.Cancel };
        var apply = new Button { Text = "Apply recommendation", AutoSize = true, Enabled = recommended is not null };
        apply.Click += (_, _) =>
        {
            RecommendedCrf = recommended?.Crf;
            DialogResult = DialogResult.OK;
            Close();
        };
        buttons.Controls.Add(close);
        buttons.Controls.Add(apply);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(heading, 0, 0);
        root.Controls.Add(grid, 0, 1);
        root.Controls.Add(note, 0, 2);
        root.Controls.Add(buttons, 0, 3);
        Controls.Add(root);
        UiTheme.Apply(this);
        AcceptButton = apply.Enabled ? apply : close;
        CancelButton = close;
    }
}
