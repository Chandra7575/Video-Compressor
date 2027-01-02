namespace CGVideoCompressor;

internal static class UiTheme
{
    public static readonly Color Canvas = Color.FromArgb(244, 247, 251);
    public static readonly Color Surface = Color.White;
    public static readonly Color DropDownSurface = Color.FromArgb(239, 245, 253);
    public static readonly Color Navy = Color.FromArgb(27, 43, 67);
    public static readonly Color Ink = Color.FromArgb(33, 45, 62);
    public static readonly Color Muted = Color.FromArgb(103, 116, 134);
    public static readonly Color Border = Color.FromArgb(219, 226, 235);
    public static readonly Color Accent = Color.FromArgb(39, 100, 181);
    public static readonly Color AccentHover = Color.FromArgb(30, 82, 153);
    public static readonly Color Selection = Color.FromArgb(224, 237, 253);

    public static void Apply(Form form)
    {
        form.BackColor = Canvas;
        form.ForeColor = Ink;
        form.Font = new Font("Segoe UI", 9f);
        ApplyToControls(form.Controls);
    }

    private static void ApplyToControls(Control.ControlCollection controls)
    {
        foreach (Control control in controls)
        {
            switch (control)
            {
                case TabPage tabPage:
                    tabPage.BackColor = Canvas;
                    tabPage.ForeColor = Ink;
                    break;
                case TabControl tabControl:
                    tabControl.BackColor = Canvas;
                    break;
                case Button button:
                    StyleButton(button);
                    break;
                case DataGridView grid:
                    StyleGrid(grid);
                    break;
                case TextBox textBox:
                    textBox.BackColor = Surface;
                    textBox.ForeColor = Ink;
                    textBox.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case ComboBox comboBox:
                    // Keep the native raised edge and dedicated arrow area obvious.
                    // The tinted face separates selectable fields from plain text boxes/cards.
                    comboBox.BackColor = DropDownSurface;
                    comboBox.ForeColor = Ink;
                    comboBox.FlatStyle = FlatStyle.Standard;
                    comboBox.Font = new Font("Segoe UI", 9.5f);
                    break;
                case NumericUpDown numeric:
                    numeric.BackColor = Surface;
                    numeric.ForeColor = Ink;
                    break;
                case Label label:
                    if (label.ForeColor == SystemColors.ControlText)
                        label.ForeColor = Ink;
                    break;
                case GroupBox group:
                    group.ForeColor = Ink;
                    break;
                case TableLayoutPanel table when table.BackColor == SystemColors.Control:
                    table.BackColor = Canvas;
                    break;
                case FlowLayoutPanel flow when flow.BackColor == SystemColors.Control:
                    flow.BackColor = Canvas;
                    break;
                case Panel panel when panel.BackColor == SystemColors.Control:
                    panel.BackColor = Canvas;
                    break;
            }

            if (control.HasChildren)
                ApplyToControls(control.Controls);
        }
    }

    private static void StyleButton(Button button)
    {
        string text = button.Text.Trim();
        bool primary = text.StartsWith("Start compression", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("Save custom profile", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("Apply recommendation", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("Install / repair", StringComparison.OrdinalIgnoreCase);
        bool cancel = text.Equals("Cancel", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("Cancel ", StringComparison.OrdinalIgnoreCase);

        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = primary ? Accent : Border;
        button.UseVisualStyleBackColor = false;
        button.Padding = new Padding(10, 4, 10, 4);
        button.Margin = new Padding(4);
        button.MinimumSize = new Size(Math.Max(76, button.MinimumSize.Width), 34);

        if (primary)
        {
            button.BackColor = Accent;
            button.ForeColor = Color.White;
            button.FlatAppearance.MouseOverBackColor = AccentHover;
        }
        else if (cancel)
        {
            button.BackColor = Color.FromArgb(255, 247, 247);
            button.ForeColor = Color.FromArgb(145, 54, 54);
            button.FlatAppearance.BorderColor = Color.FromArgb(238, 214, 214);
        }
        else
        {
            button.BackColor = Surface;
            button.ForeColor = Ink;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(239, 244, 251);
        }
    }

    private static void StyleGrid(DataGridView grid)
    {
        grid.EnableHeadersVisualStyles = false;
        grid.BorderStyle = BorderStyle.None;
        grid.BackgroundColor = Surface;
        grid.GridColor = Border;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.RowHeadersVisible = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        grid.ColumnHeadersHeight = 38;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(237, 242, 248);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Ink;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(237, 242, 248);
        grid.DefaultCellStyle.BackColor = Surface;
        grid.DefaultCellStyle.ForeColor = Ink;
        grid.DefaultCellStyle.Font = new Font("Segoe UI", 9f);
        grid.DefaultCellStyle.SelectionBackColor = Selection;
        grid.DefaultCellStyle.SelectionForeColor = Ink;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(249, 251, 254);
        grid.RowTemplate.Height = 34;
        grid.RowTemplate.DefaultCellStyle.Padding = new Padding(6, 2, 6, 2);
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
    }
}
