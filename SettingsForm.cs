namespace UsageTracker;

public sealed class SettingsForm : Form
{
    private readonly CheckBox _startWithWindowsCheck;
    private readonly CheckBox _silentStartupCheck;
    private readonly CheckBox _startHiddenCheck;
    private readonly CheckBox _showTrayTooltipCheck;

    private readonly CheckBox _enableIdleCheck;
    private readonly NumericUpDown _idleMinutesNumeric;
    private readonly CheckBox _countIdleSeparatelyCheck;

    private readonly CheckBox _excludeSelfCheck;
    private readonly CheckBox _excludeSystemNoiseCheck;
    private readonly CheckBox _useWhitelistCheck;

    private readonly TextBox _whitelistText;
    private readonly TextBox _excludeNamesText;
    private readonly TextBox _excludePathsText;

    public AppSettings ResultSettings { get; private set; }

    public SettingsForm(AppSettings current)
    {
        ResultSettings = current.Clone();

        Text = "统计设置";
        Width = 760;
        Height = 700;
        MinimumSize = new Size(720, 620);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;

        _startWithWindowsCheck = new CheckBox { Text = "开机自启", AutoSize = true };
        _silentStartupCheck = new CheckBox { Text = "开机静默启动（不弹主界面）", AutoSize = true };
        _startHiddenCheck = new CheckBox { Text = "手动启动时默认最小化到托盘", AutoSize = true };
        _showTrayTooltipCheck = new CheckBox { Text = "托盘显示前台+今日累计提示", AutoSize = true };

        _enableIdleCheck = new CheckBox { Text = "启用空闲检测", AutoSize = true };
        _idleMinutesNumeric = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 120,
            Width = 80
        };
        _countIdleSeparatelyCheck = new CheckBox { Text = "空闲时计入 __IDLE__ 分类（否则不计时）", AutoSize = true };

        _excludeSelfCheck = new CheckBox { Text = "排除本程序进程", AutoSize = true };
        _excludeSystemNoiseCheck = new CheckBox { Text = "排除系统噪音进程", AutoSize = true };
        _useWhitelistCheck = new CheckBox { Text = "启用白名单（仅统计白名单进程）", AutoSize = true };

        _whitelistText = BuildMultiLineTextBox();
        _excludeNamesText = BuildMultiLineTextBox();
        _excludePathsText = BuildMultiLineTextBox();

        ApplySettingsToControls(ResultSettings);

        var content = BuildContent();
        Controls.Add(content);
        UiTheme.ApplyForm(this);
        ApplyVisualTheme(content);

        _enableIdleCheck.CheckedChanged += (_, _) => _idleMinutesNumeric.Enabled = _enableIdleCheck.Checked;
        _idleMinutesNumeric.Enabled = _enableIdleCheck.Checked;
    }

    private Control BuildContent()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 8,
            Padding = new Padding(12),
            AutoScroll = true,
            BackColor = UiTheme.AppBackground
        };

        panel.Controls.Add(BuildSection(
            "启动与托盘",
            _startWithWindowsCheck,
            _silentStartupCheck,
            _startHiddenCheck,
            _showTrayTooltipCheck));

        panel.Controls.Add(BuildIdleSection());

        panel.Controls.Add(BuildSection(
            "过滤策略",
            _excludeSelfCheck,
            _excludeSystemNoiseCheck,
            _useWhitelistCheck));

        panel.Controls.Add(BuildTextSection("白名单（按进程名，一行一个）", _whitelistText));

        panel.Controls.Add(BuildExcludeNamesSection());

        panel.Controls.Add(BuildTextSection("排除路径（完整路径，一行一个）", _excludePathsText));

        panel.Controls.Add(BuildButtonsPanel());

        return panel;
    }

    private Control BuildIdleSection()
    {
        var box = new GroupBox
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Text = "空闲检测"
        };
        UiTheme.StyleGroupBox(box);

        var body = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Padding = new Padding(10)
        };

        body.Controls.Add(_enableIdleCheck);
        body.Controls.Add(new Label { Text = "阈值(分钟):", AutoSize = true, Margin = new Padding(20, 5, 0, 0) });
        body.Controls.Add(_idleMinutesNumeric);
        body.Controls.Add(_countIdleSeparatelyCheck);

        box.Controls.Add(body);
        return box;
    }

    private Control BuildExcludeNamesSection()
    {
        var box = new GroupBox
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Text = "排除进程名（一行一个）"
        };
        UiTheme.StyleGroupBox(box);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1,
            AutoSize = true,
            Padding = new Padding(10)
        };

        root.Controls.Add(_excludeNamesText, 0, 0);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        var applyPreset = new Button
        {
            Text = "导入系统噪音进程",
            AutoSize = true,
            Height = 30
        };
        UiTheme.StyleSecondaryButton(applyPreset);

        applyPreset.Click += (_, _) =>
        {
            var current = ParseLines(_excludeNamesText.Text).ToList();
            current.AddRange(ProcessNoisePresets.CommonSystemProcesses);
            _excludeNamesText.Text = string.Join(Environment.NewLine,
                current.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(v => v, StringComparer.OrdinalIgnoreCase));
        };

        buttons.Controls.Add(applyPreset);
        root.Controls.Add(buttons, 0, 1);

        box.Controls.Add(root);
        return box;
    }

    private static GroupBox BuildSection(string title, params Control[] controls)
    {
        var box = new GroupBox
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Text = title
        };
        UiTheme.StyleGroupBox(box);

        var body = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(10)
        };

        foreach (var control in controls)
        {
            control.Margin = new Padding(0, 0, 0, 8);
            body.Controls.Add(control);
        }

        box.Controls.Add(body);
        return box;
    }

    private static GroupBox BuildTextSection(string title, TextBox textbox)
    {
        var box = new GroupBox
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Text = title
        };
        UiTheme.StyleGroupBox(box);

        var body = new Panel
        {
            Dock = DockStyle.Fill,
            Height = 120,
            Padding = new Padding(10)
        };

        body.Controls.Add(textbox);
        box.Controls.Add(body);
        return box;
    }

    private Control BuildButtonsPanel()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(0, 8, 0, 0)
        };

        var save = new Button { Text = "保存", Width = 90, Height = 32 };
        var cancel = new Button { Text = "取消", Width = 90, Height = 32 };
        UiTheme.StylePrimaryButton(save);
        UiTheme.StyleSecondaryButton(cancel);

        save.Click += (_, _) => OnSave();
        cancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        panel.Controls.Add(save);
        panel.Controls.Add(cancel);

        return panel;
    }

    private void OnSave()
    {
        var updated = ResultSettings.Clone();
        updated.StartWithWindows = _startWithWindowsCheck.Checked;
        updated.SilentStartup = _silentStartupCheck.Checked;
        updated.StartHiddenToTray = _startHiddenCheck.Checked;
        updated.ShowTrayTooltip = _showTrayTooltipCheck.Checked;

        updated.EnableIdleDetection = _enableIdleCheck.Checked;
        updated.IdleThresholdMinutes = (int)_idleMinutesNumeric.Value;
        updated.CountIdleAsSeparateCategory = _countIdleSeparatelyCheck.Checked;

        updated.ExcludeSelfProcess = _excludeSelfCheck.Checked;
        updated.ExcludeSystemNoise = _excludeSystemNoiseCheck.Checked;
        updated.UseWhitelist = _useWhitelistCheck.Checked;

        updated.WhitelistProcessNames = ParseLines(_whitelistText.Text).ToList();
        updated.ExcludeProcessNames = ParseLines(_excludeNamesText.Text).ToList();
        updated.ExcludeProcessPaths = ParseLines(_excludePathsText.Text).ToList();

        updated.Normalize();

        ResultSettings = updated;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void ApplySettingsToControls(AppSettings settings)
    {
        _startWithWindowsCheck.Checked = settings.StartWithWindows;
        _silentStartupCheck.Checked = settings.SilentStartup;
        _startHiddenCheck.Checked = settings.StartHiddenToTray;
        _showTrayTooltipCheck.Checked = settings.ShowTrayTooltip;

        _enableIdleCheck.Checked = settings.EnableIdleDetection;
        _idleMinutesNumeric.Value = settings.IdleThresholdMinutes;
        _countIdleSeparatelyCheck.Checked = settings.CountIdleAsSeparateCategory;

        _excludeSelfCheck.Checked = settings.ExcludeSelfProcess;
        _excludeSystemNoiseCheck.Checked = settings.ExcludeSystemNoise;
        _useWhitelistCheck.Checked = settings.UseWhitelist;

        _whitelistText.Text = string.Join(Environment.NewLine, settings.WhitelistProcessNames);
        _excludeNamesText.Text = string.Join(Environment.NewLine, settings.ExcludeProcessNames);
        _excludePathsText.Text = string.Join(Environment.NewLine, settings.ExcludeProcessPaths);
    }

    private static TextBox BuildMultiLineTextBox()
    {
        var textBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            AcceptsReturn = true,
            AcceptsTab = true,
            Height = 100
        };
        UiTheme.StyleTextBox(textBox);
        return textBox;
    }

    private static IEnumerable<string> ParseLines(string text)
    {
        return text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(v => v.Trim())
            .Where(v => !string.IsNullOrWhiteSpace(v));
    }

    private void ApplyVisualTheme(Control root)
    {
        foreach (Control control in root.Controls)
        {
            switch (control)
            {
                case CheckBox cb:
                    UiTheme.StyleCheckBox(cb);
                    break;
                case NumericUpDown nud:
                    UiTheme.StyleNumeric(nud);
                    break;
                case Label lbl:
                    lbl.ForeColor = UiTheme.TextSecondary;
                    lbl.Font = UiTheme.BodyFont;
                    break;
                case GroupBox gb:
                    UiTheme.StyleGroupBox(gb);
                    break;
                case FlowLayoutPanel flp:
                    flp.BackColor = Color.Transparent;
                    break;
                case Panel p:
                    p.BackColor = UiTheme.Surface;
                    break;
            }

            if (control.HasChildren)
            {
                ApplyVisualTheme(control);
            }
        }
    }
}
