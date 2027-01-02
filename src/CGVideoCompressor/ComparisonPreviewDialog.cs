namespace CGVideoCompressor;

internal sealed class ComparisonPreviewDialog : Form
{
    private readonly NumericUpDown _start = new()
    {
        DecimalPlaces = 2,
        Increment = 1m,
        Minimum = 0m,
        Width = 130,
        ThousandsSeparator = false
    };
    private readonly NumericUpDown _duration = new()
    {
        DecimalPlaces = 2,
        Increment = 1m,
        Minimum = 0.10m,
        Width = 130,
        ThousandsSeparator = false
    };
    private readonly double _sourceDuration;

    public double StartSeconds => (double)_start.Value;
    public double DurationSeconds => (double)_duration.Value;

    public ComparisonPreviewDialog(string fileName, double sourceDuration)
    {
        _sourceDuration = Math.Max(0.10, sourceDuration);
        Text = "Create before / after comparison";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(540, 300);
        Font = new Font("Segoe UI", 9f);

        decimal maxStart = (decimal)Math.Max(0, _sourceDuration - 0.10);
        _start.Maximum = maxStart;
        _start.Value = 0;
        _duration.Maximum = (decimal)Math.Min(30, _sourceDuration);
        _duration.Value = Math.Min(10m, _duration.Maximum);
        _start.ValueChanged += (_, _) => UpdateDurationLimit();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            ColumnCount = 1,
            RowCount = 5
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        TimeSpan sourceTime = TimeSpan.FromSeconds(_sourceDuration);
        string sourceDurationText = sourceTime.TotalHours >= 1
            ? $"{(int)sourceTime.TotalHours:00}:{sourceTime.Minutes:00}:{sourceTime.Seconds:00}"
            : $"{sourceTime.Minutes:00}:{sourceTime.Seconds:00}";
        root.Controls.Add(new Label
        {
            Text = $"Video: {fileName}\nSource duration: {sourceDurationText}",
            Dock = DockStyle.Fill,
            AutoEllipsis = true
        }, 0, 0);

        var startPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 8, 0, 0) };
        startPanel.Controls.Add(new Label { Text = "Start time (seconds):", Width = 210, Margin = new Padding(0, 6, 0, 0) });
        startPanel.Controls.Add(_start);
        root.Controls.Add(startPanel, 0, 1);

        var durationPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 8, 0, 0) };
        durationPanel.Controls.Add(new Label { Text = "Preview duration (seconds):", Width = 210, Margin = new Padding(0, 6, 0, 0) });
        durationPanel.Controls.Add(_duration);
        root.Controls.Add(durationPanel, 0, 2);

        root.Controls.Add(new Label
        {
            Text = "Creates one MP4 with Original on the left and Compressed on the right.\nBoth sides share one timeline. Maximum preview duration: 30 seconds.\nThe preview uses this video's effective Global or Custom settings and does not change batch outputs.",
            Dock = DockStyle.Fill,
            ForeColor = Color.DimGray
        }, 0, 3);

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
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        var create = new Button { Text = "Create preview", AutoSize = true, DialogResult = DialogResult.OK };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(create);
        root.Controls.Add(buttons, 0, 4);
        Controls.Add(root);
        UiTheme.Apply(this);
        AcceptButton = create;
        CancelButton = cancel;
    }

    private void UpdateDurationLimit()
    {
        decimal remaining = Math.Max(0.10m, (decimal)_sourceDuration - _start.Value);
        decimal max = Math.Min(30m, remaining);
        _duration.Maximum = max;
        if (_duration.Value > max) _duration.Value = max;
    }
}
