namespace CGVideoCompressor;

/// <summary>
/// A compact, visible choice group for settings with only a few mutually exclusive options.
/// The underlying controls are standard WinForms RadioButtons.
/// </summary>
internal sealed class RadioChoiceGroup : UserControl
{
    private readonly FlowLayoutPanel _layout;
    private readonly List<RadioButton> _buttons = [];
    private bool _changingSelection;

    internal event EventHandler? SelectedIndexChanged;

    internal object? SelectedItem => SelectedIndex >= 0 ? _buttons[SelectedIndex].Text : null;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int SelectedIndex
    {
        get => _buttons.FindIndex(button => button.Checked);
        set
        {
            if (_buttons.Count == 0)
                return;

            int next = Math.Clamp(value, 0, _buttons.Count - 1);
            int current = SelectedIndex;
            if (current == next)
                return;

            _changingSelection = true;
            _buttons[next].Checked = true;
            _changingSelection = false;
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public RadioChoiceGroup(params string[] choices)
    {
        if (choices is null || choices.Length < 2)
            throw new ArgumentException("A radio choice group requires at least two options.", nameof(choices));

        SetStyle(ControlStyles.ContainerControl, true);
        BackColor = Color.White;
        ForeColor = UiTheme.Ink;
        Font = new Font("Segoe UI", 9f);
        Width = 270;
        Height = 76;
        Margin = Padding.Empty;
        TabStop = false;

        _layout = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.White,
            AutoScroll = false,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };
        Controls.Add(_layout);

        foreach (string choice in choices)
        {
            var radio = new RadioButton
            {
                Text = choice,
                AutoSize = true,
                UseVisualStyleBackColor = true,
                ForeColor = UiTheme.Ink,
                Font = Font,
                Margin = new Padding(0, 2, 10, 3),
                Padding = new Padding(0, 1, 0, 0),
                FlatStyle = FlatStyle.Standard
            };
            radio.CheckedChanged += (_, _) =>
            {
                if (!_changingSelection && radio.Checked)
                    SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            };
            _buttons.Add(radio);
            _layout.Controls.Add(radio);
        }

        _buttons[0].Checked = true;
    }

    internal int IndexOf(string value)
        => _buttons.FindIndex(button => string.Equals(button.Text, value, StringComparison.Ordinal));

    internal void SetOptionToolTips(ToolTip toolTip, IReadOnlyDictionary<string, string> descriptions)
    {
        ArgumentNullException.ThrowIfNull(toolTip);
        ArgumentNullException.ThrowIfNull(descriptions);

        foreach (RadioButton button in _buttons)
        {
            if (descriptions.TryGetValue(button.Text, out string? description)
                && !string.IsNullOrWhiteSpace(description))
            {
                toolTip.SetToolTip(button, description);
            }
        }
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate(true);
    }
}
