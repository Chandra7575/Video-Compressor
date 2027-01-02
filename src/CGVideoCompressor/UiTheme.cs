namespace CGVideoCompressor;

internal static class UiTheme
{
    public static readonly Color Canvas = Color.FromArgb(244, 247, 251);
    public static readonly Color Surface = Color.White;
    public static readonly Color DropDownSurface = Color.FromArgb(224, 237, 253);
    public static readonly Color DropDownBorder = Color.FromArgb(111, 145, 190);
    public static readonly Color DropDownHover = Color.FromArgb(208, 226, 249);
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
                    StyleComboBox(comboBox);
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

    private static void StyleComboBox(ComboBox comboBox)
    {
        comboBox.ForeColor = Ink;
        comboBox.BackColor = DropDownSurface;
        comboBox.Font = new Font("Segoe UI", 9.5f);
        comboBox.FlatStyle = FlatStyle.Standard;

        // Windows can ignore BackColor for a themed native ComboBox.
        // Owner drawing makes the collapsed selection field visibly distinct.
        comboBox.DrawMode = DrawMode.OwnerDrawFixed;
        comboBox.ItemHeight = 23;
        comboBox.DrawItem -= DrawComboBoxItem;
        comboBox.DrawItem += DrawComboBoxItem;
    }

    private static void DrawComboBoxItem(object? sender, DrawItemEventArgs e)
    {
        if (sender is not ComboBox comboBox || e.Bounds.Width <= 0 || e.Bounds.Height <= 0)
            return;

        bool isEditField = (e.State & DrawItemState.ComboBoxEdit) != 0;
        bool isSelected = (e.State & DrawItemState.Selected) != 0;

        Color background = isEditField
            ? DropDownSurface
            : isSelected ? Accent : Surface;
        Color foreground = isEditField
            ? Navy
            : isSelected ? Color.White : Ink;

        using (var backgroundBrush = new SolidBrush(background))
            e.Graphics.FillRectangle(backgroundBrush, e.Bounds);

        // The collapsed field gets a left accent rail and a defined outline.
        // The actual arrow button remains native, so mouse, keyboard and popup
        // behavior continue to be provided by the Windows Forms ComboBox.
        if (isEditField)
        {
            using (var accentBrush = new SolidBrush(Accent))
                e.Graphics.FillRectangle(accentBrush, e.Bounds.Left, e.Bounds.Top, 4, e.Bounds.Height);

            Color borderColor = comboBox.Focused ? Accent : DropDownBorder;
            float borderWidth = comboBox.Focused ? 2f : 1f;
            using var borderPen = new Pen(borderColor, borderWidth);
            e.Graphics.DrawRectangle(
                borderPen,
                e.Bounds.Left,
                e.Bounds.Top,
                Math.Max(0, e.Bounds.Width - 1),
                Math.Max(0, e.Bounds.Height - 1));
        }
        else if (isSelected)
        {
            using var markerBrush = new SolidBrush(Color.White);
            e.Graphics.FillRectangle(markerBrush, e.Bounds.Left, e.Bounds.Top, 3, e.Bounds.Height);
        }

        string itemText = e.Index >= 0 && e.Index < comboBox.Items.Count
            ? comboBox.GetItemText(comboBox.Items[e.Index])
            : comboBox.Text;

        var textBounds = Rectangle.Inflate(e.Bounds, -10, 0);
        if (isEditField)
        {
            textBounds.X += 3;
            textBounds.Width = Math.Max(0, textBounds.Width - 3);
        }

        TextRenderer.DrawText(
            e.Graphics,
            itemText,
            comboBox.Font,
            textBounds,
            foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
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
        // Preserve margins chosen by the parent layout. Several buttons are docked
        // into compact table cells; forcing a 4px margin there clips the button face.
        button.Padding = new Padding(8, 2, 8, 2);
        button.MinimumSize = new Size(Math.Max(76, button.MinimumSize.Width), 30);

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
