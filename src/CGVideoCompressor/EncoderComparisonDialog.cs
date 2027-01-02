namespace CGVideoCompressor;

internal sealed class EncoderComparisonOptionsDialog : Form
{
    private readonly RadioChoiceGroup _metricMode = new("Auto (VMAF → SSIM)", "VMAF only", "SSIM only") { Width = 290 };
    private readonly RadioChoiceGroup _sampleCount = new("1 sample (quick)", "2 samples", "3 samples") { Width = 290 };
    private readonly NumericUpDown _vmafThreshold = new() { Minimum = 80, Maximum = 100, DecimalPlaces = 1, Increment = 0.5m, Value = 95, Width = 86 };
    private readonly NumericUpDown _ssimThreshold = new() { Minimum = 0.9000m, Maximum = 1.0000m, DecimalPlaces = 4, Increment = 0.0025m, Value = 0.9850m, Width = 92 };

    private readonly CheckBox _includeX265 = new() { Text = "CPU x265", Checked = true, AutoSize = true };
    private readonly CheckBox _includeNvenc = new() { Text = "NVIDIA NVENC", Checked = true, AutoSize = true };
    private readonly CheckBox _includeSvtAv1 = new() { Text = "CPU SVT-AV1", Checked = true, AutoSize = true };
    private readonly NumericUpDown _x265Start = Number(15, 38, 24, 2);
    private readonly NumericUpDown _x265End = Number(17, 40, 28, 2);
    private readonly NumericUpDown _nvencStart = Number(15, 33, 22, 2);
    private readonly NumericUpDown _nvencEnd = Number(17, 35, 26, 2);
    private readonly NumericUpDown _av1Start = Number(0, 59, 26, 4);
    private readonly NumericUpDown _av1End = Number(4, 63, 34, 4);
    private readonly ToolTip _toolTip = new();

    public EncoderComparisonConfiguration? Configuration { get; private set; }

    public EncoderComparisonOptionsDialog(EncodeOptions current)
    {
        Text = "Compare video encoders";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(760, 620);
        Font = new Font("Segoe UI", 9f);

        _x265Start.Value = Math.Clamp(current.Crf - 2, (int)_x265Start.Minimum, (int)_x265Start.Maximum);
        _x265End.Value = Math.Clamp((int)_x265Start.Value + 4, (int)_x265End.Minimum, (int)_x265End.Maximum);
        _nvencStart.Value = Math.Clamp(current.NvencCq - 2, (int)_nvencStart.Minimum, (int)_nvencStart.Maximum);
        _nvencEnd.Value = Math.Clamp((int)_nvencStart.Value + 4, (int)_nvencEnd.Minimum, (int)_nvencEnd.Maximum);
        _av1Start.Value = Math.Clamp(current.SvtAv1Crf - 4, (int)_av1Start.Minimum, (int)_av1Start.Maximum);
        _av1End.Value = Math.Clamp((int)_av1Start.Value + 8, (int)_av1End.Minimum, (int)_av1End.Maximum);

        _metricMode.SelectedIndex = 0;
        _sampleCount.SelectedIndex = 1;
        _metricMode.SetOptionToolTips(_toolTip, SettingHelp.QualityMetricOptions);
        _toolTip.SetToolTip(_x265Start, "Lower x265 CRF means higher quality and typically a larger file. The benchmark tests three values in steps of 2.");
        _toolTip.SetToolTip(_x265End, "Higher x265 CRF means lower quality and typically a smaller file. The start/end values must form a range divisible by 2.");
        _toolTip.SetToolTip(_nvencStart, "Lower NVENC CQ means higher quality and typically a larger file. CQ is not numerically equivalent to x265 or AV1 CRF.");
        _toolTip.SetToolTip(_av1Start, "SVT-AV1 CRF uses its own 0–63 scale. Lower values target higher quality. The benchmark tests values in steps of 4.");

        var intro = new Label
        {
            Text = "The benchmark encodes identical timeline samples with each available encoder, measures VMAF or SSIM, and estimates full-file size and encoding speed. Each encoder uses its own quality scale; the numeric settings are not directly equivalent.",
            AutoSize = true,
            MaximumSize = new Size(720, 0),
            Margin = new Padding(0, 0, 0, 8)
        };

        var common = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, RowCount = 2, Padding = new Padding(0, 4, 0, 8)
        };
        common.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        common.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        common.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        common.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        common.Controls.Add(Labeled("Quality metric", _metricMode), 0, 0);
        common.Controls.Add(Labeled("Sample count", _sampleCount), 1, 0);
        common.Controls.Add(Labeled("Minimum VMAF score (0–100)", _vmafThreshold), 0, 1);
        common.Controls.Add(Labeled("Minimum SSIM score (0–1)", _ssimThreshold), 1, 1);

        var ranges = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1, RowCount = 3, Padding = new Padding(0, 6, 0, 0)
        };
        ranges.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++) ranges.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        ranges.Controls.Add(BuildRangeGroup(_includeX265, "CRF start", _x265Start, "end", _x265End,
            "Uses the selected x265 preset and content profile."), 0, 0);
        ranges.Controls.Add(BuildRangeGroup(_includeNvenc, "CQ start", _nvencStart, "end", _nvencEnd,
            "Uses the selected NVENC preset. Requires a compatible GPU and driver at encode time."), 0, 1);
        ranges.Controls.Add(BuildRangeGroup(_includeSvtAv1, "CRF start", _av1Start, "end", _av1End,
            $"Uses SVT-AV1 preset {current.SvtAv1Preset}. Requires FFmpeg built with libsvtav1."), 0, 2);

        var warning = new Label
        {
            Text = "The recommendation is the smallest estimated output whose worst tested sample meets the selected threshold. Results are sample-based, not a guarantee for the full video. Benchmarking may take several minutes.",
            AutoSize = true,
            MaximumSize = new Size(720, 0),
            ForeColor = Color.DimGray,
            Margin = new Padding(0, 10, 0, 8)
        };

        var startButton = new Button { Text = "Start comparison", AutoSize = true };
        var cancelButton = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        startButton.Click += (_, _) => StartComparison();
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 6, 0, 0)
        };
        buttons.Controls.Add(cancelButton);
        buttons.Controls.Add(startButton);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 5
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(intro, 0, 0);
        root.Controls.Add(common, 0, 1);
        root.Controls.Add(ranges, 0, 2);
        root.Controls.Add(warning, 0, 3);
        root.Controls.Add(buttons, 0, 4);
        Controls.Add(root);
        UiTheme.Apply(this);
        _metricMode.SelectedIndexChanged += (_, _) => UpdateMetricControls();
        UpdateMetricControls();
        AcceptButton = startButton;
        CancelButton = cancelButton;
    }

    private void StartComparison()
    {
        if ((_includeX265.Checked ? 1 : 0) + (_includeNvenc.Checked ? 1 : 0) + (_includeSvtAv1.Checked ? 1 : 0) < 2)
        {
            MessageBox.Show(this, "Select at least two encoders.", "Encoder comparison", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var configuration = new EncoderComparisonConfiguration
        {
            IncludeX265 = _includeX265.Checked,
            IncludeNvenc = _includeNvenc.Checked,
            IncludeSvtAv1 = _includeSvtAv1.Checked,
            X265StartCrf = (int)_x265Start.Value,
            X265EndCrf = (int)_x265End.Value,
            NvencStartCq = (int)_nvencStart.Value,
            NvencEndCq = (int)_nvencEnd.Value,
            SvtAv1StartCrf = (int)_av1Start.Value,
            SvtAv1EndCrf = (int)_av1End.Value,
            SampleCount = _sampleCount.SelectedIndex + 1,
            MetricMode = _metricMode.SelectedItem?.ToString() ?? "Auto (VMAF → SSIM)",
            VmafThreshold = (double)_vmafThreshold.Value,
            SsimThreshold = (double)_ssimThreshold.Value
        };
        try { _ = configuration.BuildPlans(); }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Invalid benchmark range", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Configuration = configuration;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void UpdateMetricControls()
    {
        string mode = _metricMode.SelectedItem?.ToString() ?? "Auto";
        _vmafThreshold.Enabled = mode.StartsWith("Auto", StringComparison.OrdinalIgnoreCase) || mode.StartsWith("VMAF", StringComparison.OrdinalIgnoreCase);
        _ssimThreshold.Enabled = mode.StartsWith("Auto", StringComparison.OrdinalIgnoreCase) || mode.StartsWith("SSIM", StringComparison.OrdinalIgnoreCase);
    }

    private static GroupBox BuildRangeGroup(CheckBox include, string startLabel, NumericUpDown start, string endLabel, NumericUpDown end, string description)
    {
        var content = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(5, 3, 5, 2)
        };
        content.Controls.Add(include);
        content.Controls.Add(new Label { Text = startLabel, AutoSize = true, Margin = new Padding(12, 5, 3, 0) });
        content.Controls.Add(start);
        content.Controls.Add(new Label { Text = endLabel, AutoSize = true, Margin = new Padding(8, 5, 3, 0) });
        content.Controls.Add(end);
        content.Controls.Add(new Label
        {
            Text = description, AutoSize = true, ForeColor = Color.DimGray,
            Margin = new Padding(12, 5, 3, 0)
        });
        return new GroupBox
        {
            Text = "", Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(5), Margin = new Padding(0, 4, 0, 4), Controls = { content }
        };
    }

    private static NumericUpDown Number(int minimum, int maximum, int value, int increment) => new()
    {
        Minimum = minimum, Maximum = maximum, Value = value, Increment = increment, Width = 76
    };

    private static Control Labeled(string title, Control control)
    {
        var panel = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Width = 310,
            ColumnCount = 1, RowCount = 2, Margin = new Padding(5), Padding = Padding.Empty
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(new Label { Text = title, AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(0, 0, 0, 4) }, 0, 0);
        control.Margin = Padding.Empty;
        if (control is RadioChoiceGroup choices) choices.Height = 76;
        panel.Controls.Add(control, 0, 1);
        return panel;
    }
}

internal sealed class EncoderComparisonResultsDialog : Form
{
    public EncoderComparisonCandidateResult? SelectedCandidate { get; private set; }

    public EncoderComparisonResultsDialog(EncoderComparisonBenchmarkResult result, string fileName)
    {
        Text = "Encoder comparison results";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(1080, 570);
        Font = new Font("Segoe UI", 9f);

        EncoderComparisonCandidateResult? recommended = result.Recommendation;
        string threshold = result.Metric.Equals("VMAF", StringComparison.OrdinalIgnoreCase)
            ? $"VMAF ≥ {result.Threshold:0.0}" : $"SSIM ≥ {result.Threshold:0.0000}";
        var heading = new Label
        {
            Text = recommended is null
                ? $"{fileName}\r\nNo tested candidate met {threshold}. Review the results or rerun with a different quality range."
                : $"{fileName}\r\nSmallest measured candidate meeting {threshold}: {recommended.Encoder} {recommended.QualityLabel} · estimated {recommended.EstimatedSizeText} · {recommended.RealtimeSpeed:0.00}× realtime.",
            Dock = DockStyle.Top, AutoSize = true, MaximumSize = new Size(1030, 0),
            ForeColor = recommended is null ? Color.DarkOrange : Color.DarkGreen
        };

        var grid = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false
        };
        grid.Columns.Add("Encoder", "Encoder");
        grid.Columns.Add("Quality", "Quality setting");
        grid.Columns.Add("Metric", "Metric");
        grid.Columns.Add("Minimum", "Minimum score");
        grid.Columns.Add("Average", "Average score");
        grid.Columns.Add("Size", "Est. total size");
        grid.Columns.Add("Time", "Encode time");
        grid.Columns.Add("Speed", "Realtime speed");
        grid.Columns.Add("Target", "Target");
        int recommendedRow = -1;
        foreach (EncoderComparisonCandidateResult candidate in result.Candidates)
        {
            string minimum = candidate.IsValid
                ? candidate.MinimumScore.ToString(candidate.Metric == "VMAF" ? "0.00" : "0.0000", System.Globalization.CultureInfo.InvariantCulture)
                : candidate.FailureReason;
            string average = candidate.IsValid
                ? candidate.AverageScore.ToString(candidate.Metric == "VMAF" ? "0.00" : "0.0000", System.Globalization.CultureInfo.InvariantCulture)
                : "—";
            string target = candidate.IsValid ? candidate.MeetsTarget ? "Meets" : "Below" : "Failed";
            int row = grid.Rows.Add(candidate.Encoder, candidate.QualityLabel, candidate.Metric, minimum, average,
                candidate.EstimatedSizeText, candidate.IsValid ? $"{candidate.EncodingSeconds:0.0}s" : "—",
                candidate.IsValid ? $"{candidate.RealtimeSpeed:0.00}×" : "—", target);
            grid.Rows[row].Tag = candidate;
            if (!candidate.IsValid || !candidate.MeetsTarget)
                grid.Rows[row].DefaultCellStyle.ForeColor = Color.DimGray;
            if (recommended is not null && ReferenceEquals(candidate, recommended))
            {
                grid.Rows[row].DefaultCellStyle.BackColor = Color.Honeydew;
                recommendedRow = row;
            }
        }

        var note = new Label
        {
            Text = "Each encoder uses its own CRF/CQ scale and preset. Samples are video-only; estimated full-file size adds the selected audio bitrate and container overhead. Realtime speed is measured from sample encoding, not quality analysis. Use representative files before choosing a batch-wide setting.",
            Dock = DockStyle.Top, AutoSize = true, MaximumSize = new Size(1030, 0), ForeColor = Color.DimGray
        };
        var close = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.Cancel };
        var apply = new Button { Text = "Apply selected candidate", AutoSize = true, Enabled = result.Candidates.Any(candidate => candidate.IsValid) };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 7, 0, 0)
        };
        buttons.Controls.Add(close);
        buttons.Controls.Add(apply);
        grid.SelectionChanged += (_, _) => apply.Enabled = grid.CurrentRow?.Tag is EncoderComparisonCandidateResult selected && selected.IsValid;
        apply.Click += (_, _) =>
        {
            if (grid.CurrentRow?.Tag is not EncoderComparisonCandidateResult selected || !selected.IsValid) return;
            SelectedCandidate = selected;
            DialogResult = DialogResult.OK;
            Close();
        };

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
        if (recommendedRow >= 0)
        {
            grid.Rows[recommendedRow].Selected = true;
            grid.CurrentCell = grid.Rows[recommendedRow].Cells[0];
        }
        else
        {
            int firstValid = result.Candidates.FindIndex(candidate => candidate.IsValid);
            if (firstValid >= 0)
            {
                grid.Rows[firstValid].Selected = true;
                grid.CurrentCell = grid.Rows[firstValid].Cells[0];
            }
        }
        AcceptButton = apply;
        CancelButton = close;
    }
}
