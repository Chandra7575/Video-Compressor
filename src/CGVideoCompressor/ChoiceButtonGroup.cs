namespace CGVideoCompressor;

/// <summary>
/// A compact segmented choice-button control. Each option is a full rectangular button;
/// the selected button uses the accent fill.
/// </summary>
internal sealed class ChoiceButtonGroup : UserControl
{
    private readonly TableLayoutPanel _layout;
    private readonly List<Button> _buttons = [];
    private readonly string[] _choices;
    private int _selectedIndex;
    private int _hoverIndex = -1;

    internal event EventHandler? SelectedIndexChanged;

    internal object? SelectedItem => _selectedIndex >= 0 && _selectedIndex < _choices.Length
        ? _choices[_selectedIndex]
        : null;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (_choices.Length == 0)
                return;

            int next = Math.Clamp(value, 0, _choices.Length - 1);
            if (_selectedIndex == next)
                return;

            _selectedIndex = next;
            UpdateButtonStyles();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public ChoiceButtonGroup(params string[] choices)
    {
        if (choices is null || choices.Length < 2)
            throw new ArgumentException("A choice group requires at least two options.", nameof(choices));

        _choices = choices.ToArray();
        _selectedIndex = 0;

        SetStyle(ControlStyles.ContainerControl, true);
        BackColor = Color.White;
        ForeColor = UiTheme.Ink;
        Font = new Font("Segoe UI", 8.5f);
        Width = 270;
        Height = 64;
        Margin = Padding.Empty;
        TabStop = false;

        _layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            ColumnCount = _choices.Length,
            RowCount = 1,
            BackColor = Color.White,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };
        _layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (int index = 0; index < _choices.Length; index++)
        {
            _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / _choices.Length));
            int optionIndex = index;
            var button = new Button
            {
                Text = FormatChoiceLabel(_choices[index], _choices.Length),
                Tag = _choices[index],
                AccessibleName = _choices[index],
                Dock = DockStyle.Fill,
                AutoSize = false,
                UseVisualStyleBackColor = false,
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Font,
                Padding = new Padding(3, 2, 3, 2),
                Margin = new Padding(2),
                MinimumSize = new Size(0, 58),
                TabStop = true
            };
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.MouseDownBackColor = UiTheme.Selection;
            button.Click += (_, _) => SelectedIndex = optionIndex;
            button.MouseEnter += (_, _) =>
            {
                _hoverIndex = optionIndex;
                UpdateButtonStyles();
            };
            button.MouseLeave += (_, _) =>
            {
                if (_hoverIndex == optionIndex)
                    _hoverIndex = -1;
                UpdateButtonStyles();
            };
            button.GotFocus += (_, _) => UpdateButtonStyles();
            button.LostFocus += (_, _) => UpdateButtonStyles();
            button.KeyDown += (_, e) => HandleNavigationKey(optionIndex, e);
            _buttons.Add(button);
            _layout.Controls.Add(button, index, 0);
        }

        Controls.Add(_layout);
        UpdateButtonStyles();
    }

    private static string FormatChoiceLabel(string choice, int optionCount)
    {
        return choice switch
        {
            "Keep original" => "Keep\noriginal",
            "Gain (%)" => "Gain\n(%)",
            "Auto (VMAF → SSIM)" => "Auto\n(VMAF → SSIM)",
            "1 sample (quick)" => "1 sample\n(quick)",
            "3 samples (recommended)" => "3 samples\n(recommended)",
            _ => WrapAtWordBoundary(choice, optionCount >= 3 ? 12 : 18)
        };
    }

    private static string WrapAtWordBoundary(string value, int maxCharacters)
    {
        string[] words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 2)
            return value;

        var lines = new List<string>();
        string line = words[0];
        foreach (string word in words.Skip(1))
        {
            if (line.Length + 1 + word.Length > maxCharacters)
            {
                lines.Add(line);
                line = word;
            }
            else
            {
                line += " " + word;
            }
        }
        lines.Add(line);
        return string.Join(Environment.NewLine, lines);
    }

    private void UpdateButtonStyles()
    {
        for (int index = 0; index < _buttons.Count; index++)
        {
            Button button = _buttons[index];
            bool selected = index == _selectedIndex;
            bool hovered = index == _hoverIndex;
            bool focused = button.Focused;

            button.BackColor = !Enabled
                ? Color.FromArgb(242, 244, 247)
                : selected
                    ? (hovered ? UiTheme.AccentHover : UiTheme.Accent)
                    : hovered ? UiTheme.Selection : Color.FromArgb(248, 250, 253);
            button.ForeColor = !Enabled
                ? UiTheme.Muted
                : selected ? Color.White : UiTheme.Ink;
            button.FlatAppearance.BorderColor = focused
                ? UiTheme.Navy
                : selected ? UiTheme.Accent : UiTheme.Border;
            button.FlatAppearance.BorderSize = focused ? 2 : 1;
            button.FlatAppearance.MouseOverBackColor = selected ? UiTheme.AccentHover : UiTheme.Selection;
        }
    }

    private void HandleNavigationKey(int currentIndex, KeyEventArgs e)
    {
        int next = e.KeyCode switch
        {
            Keys.Left or Keys.Up => Math.Max(0, currentIndex - 1),
            Keys.Right or Keys.Down => Math.Min(_buttons.Count - 1, currentIndex + 1),
            Keys.Home => 0,
            Keys.End => _buttons.Count - 1,
            _ => currentIndex
        };

        if (next == currentIndex)
            return;

        SelectedIndex = next;
        _buttons[next].Focus();
        e.Handled = true;
        e.SuppressKeyPress = true;
    }

    internal int IndexOf(string value)
        => Array.FindIndex(_choices, choice => string.Equals(choice, value, StringComparison.Ordinal));

    internal void SetOptionToolTip(ToolTip toolTip, string text)
    {
        ArgumentNullException.ThrowIfNull(toolTip);
        toolTip.SetToolTip(this, text);
        foreach (Button button in _buttons)
            toolTip.SetToolTip(button, text);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        UpdateButtonStyles();
    }
}
