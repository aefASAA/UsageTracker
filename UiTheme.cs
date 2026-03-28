namespace UsageTracker;

public static class UiTheme
{
    public static readonly Color AppBackground = Color.FromArgb(245, 247, 250);
    public static readonly Color Surface = Color.White;
    public static readonly Color SurfaceMuted = Color.FromArgb(237, 241, 246);
    public static readonly Color Border = Color.FromArgb(214, 221, 230);
    public static readonly Color Text = Color.FromArgb(33, 43, 54);
    public static readonly Color TextSecondary = Color.FromArgb(95, 110, 126);

    public static readonly Color Primary = Color.FromArgb(39, 110, 241);
    public static readonly Color PrimaryHover = Color.FromArgb(28, 94, 216);
    public static readonly Color Danger = Color.FromArgb(217, 74, 74);
    public static readonly Color DangerHover = Color.FromArgb(191, 59, 59);

    public static readonly Font TitleFont = new("Microsoft YaHei UI", 15f, FontStyle.Bold);
    public static readonly Font BodyFont = new("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
    public static readonly Font BodyBoldFont = new("Microsoft YaHei UI", 9.5f, FontStyle.Bold);

    public static void ApplyForm(Form form)
    {
        form.BackColor = AppBackground;
        form.Font = BodyFont;
        form.ForeColor = Text;
    }

    public static Panel BuildHeader(string title, string subtitle)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 78,
            BackColor = Surface,
            Padding = new Padding(16, 12, 16, 10)
        };

        var titleLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 32,
            Text = title,
            Font = TitleFont,
            ForeColor = Text,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var subtitleLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = subtitle,
            Font = BodyFont,
            ForeColor = TextSecondary,
            TextAlign = ContentAlignment.MiddleLeft,
            Name = "HeaderSubtitle"
        };

        panel.Controls.Add(subtitleLabel);
        panel.Controls.Add(titleLabel);
        return panel;
    }

    public static void StyleToolbar(FlowLayoutPanel toolbar)
    {
        toolbar.BackColor = Surface;
    }

    public static void StylePrimaryButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.BackColor = Primary;
        button.ForeColor = Color.White;
        button.Font = BodyBoldFont;
        button.Cursor = Cursors.Hand;
        button.Padding = new Padding(0, 1, 0, 0);

        button.MouseEnter += (_, _) => button.BackColor = PrimaryHover;
        button.MouseLeave += (_, _) => button.BackColor = Primary;
    }

    public static void StyleSecondaryButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = Border;
        button.FlatAppearance.BorderSize = 1;
        button.BackColor = Surface;
        button.ForeColor = Text;
        button.Font = BodyBoldFont;
        button.Cursor = Cursors.Hand;

        button.MouseEnter += (_, _) => button.BackColor = SurfaceMuted;
        button.MouseLeave += (_, _) => button.BackColor = Surface;
    }

    public static void StyleDangerButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.BackColor = Danger;
        button.ForeColor = Color.White;
        button.Font = BodyBoldFont;
        button.Cursor = Cursors.Hand;

        button.MouseEnter += (_, _) => button.BackColor = DangerHover;
        button.MouseLeave += (_, _) => button.BackColor = Danger;
    }

    public static void StyleCheckBox(CheckBox checkBox)
    {
        checkBox.ForeColor = Text;
        checkBox.Font = BodyFont;
    }

    public static void StyleGrid(DataGridView grid)
    {
        grid.BackgroundColor = Surface;
        grid.BorderStyle = BorderStyle.None;
        grid.GridColor = Border;
        grid.RowTemplate.Height = 30;
        grid.DefaultCellStyle.Font = BodyFont;
        grid.DefaultCellStyle.BackColor = Surface;
        grid.DefaultCellStyle.ForeColor = Text;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(223, 236, 255);
        grid.DefaultCellStyle.SelectionForeColor = Text;
        grid.ColumnHeadersDefaultCellStyle.Font = BodyBoldFont;
        grid.ColumnHeadersDefaultCellStyle.BackColor = SurfaceMuted;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Text;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = SurfaceMuted;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Text;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        grid.EnableHeadersVisualStyles = false;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
    }

    public static void StyleStatusBar(StatusStrip statusBar)
    {
        statusBar.BackColor = Surface;
        statusBar.ForeColor = TextSecondary;
        statusBar.SizingGrip = false;
        statusBar.Font = BodyFont;
    }

    public static void StyleGroupBox(GroupBox box)
    {
        box.ForeColor = Text;
        box.BackColor = Surface;
        box.Font = BodyBoldFont;
    }

    public static void StyleTextBox(TextBox textBox)
    {
        textBox.BorderStyle = BorderStyle.FixedSingle;
        textBox.BackColor = Surface;
        textBox.ForeColor = Text;
        textBox.Font = BodyFont;
    }

    public static void StyleNumeric(NumericUpDown numeric)
    {
        numeric.BorderStyle = BorderStyle.FixedSingle;
        numeric.BackColor = Surface;
        numeric.ForeColor = Text;
        numeric.Font = BodyFont;
    }
}