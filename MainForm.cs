using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;

namespace UsageTracker;

public sealed class MainForm : Form
{
    private const string IdleCategoryName = "__IDLE__";

    private readonly Dictionary<string, AppUsageRecord> _usage;
    private readonly System.Windows.Forms.Timer _trackingTimer;
    private readonly DataGridView _grid;
    private readonly Button _toggleTrackingButton;
    private readonly Button _resetButton;
    private readonly Button _exportButton;
    private readonly Button _settingsButton;
    private readonly CheckBox _excludeSelfCheckBox;
    private readonly Panel _headerPanel;
    private readonly Label _headerSubtitleLabel;

    private readonly StatusStrip _statusBar;
    private readonly ToolStripStatusLabel _trackingStateLabel;
    private readonly ToolStripStatusLabel _idleStateLabel;
    private readonly ToolStripStatusLabel _totalTimeLabel;
    private readonly ToolStripStatusLabel _activeProcessLabel;
    private readonly ToolStripStatusLabel _dataFileLabel;

    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _trayToggleTrackingItem;

    private readonly string _selfProcessName;
    private readonly SettingsStore _settingsStore;

    private UsageStore _store;
    private AppSettings _settings;
    private DateTime _activeDate;

    private bool _isTracking;
    private bool _isExiting;
    private bool _wasIdle;
    private int _ticksSinceSave;

    private string? _lastForegroundProcessName;
    private readonly Dictionary<string, Bitmap> _processIconCache;
    private readonly Dictionary<string, string> _processDisplayNameCache;
    private readonly Bitmap _defaultProcessIcon;
    private readonly Bitmap _idleProcessIcon;
    private readonly Icon _appIcon;
    private DateTime _lastGridRefreshUtc;
    private bool _gridDirty;
    private static readonly TimeSpan GridRefreshInterval = TimeSpan.FromSeconds(2);

    public MainForm(bool launchSilent)
    {
        Text = "PC 软件使用时长统计";
        Width = 980;
        Height = 620;
        MinimumSize = new Size(860, 560);
        StartPosition = FormStartPosition.CenterScreen;

        _selfProcessName = Process.GetCurrentProcess().ProcessName;

        _settingsStore = new SettingsStore();
        _settings = _settingsStore.Load();
        _settingsStore.ApplyStartup(_settings);

        _activeDate = DateTime.Today;
        _store = new UsageStore(_activeDate);
        _usage = _store.LoadToday();
        _processIconCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        _processDisplayNameCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using (var appBitmap = SystemIcons.Application.ToBitmap())
        {
            _defaultProcessIcon = CreateScaledBitmap(appBitmap, 18);
        }

        using (var idleBitmap = SystemIcons.Information.ToBitmap())
        {
            _idleProcessIcon = CreateScaledBitmap(idleBitmap, 18);
        }
        _appIcon = CreateBrandAppIcon(64);
        Icon = _appIcon;

        _trackingTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _trackingTimer.Tick += OnTrackingTimerTick;

        _grid = BuildGrid();
        _toggleTrackingButton = BuildButton("暂停统计", OnToggleTrackingClicked);
        _resetButton = BuildButton("清零", OnResetClicked);
        _exportButton = BuildButton("导出 CSV", OnExportClicked);
        _settingsButton = BuildButton("设置", OnSettingsClicked);
        _headerPanel = UiTheme.BuildHeader("PC 软件使用时长统计", "正在初始化...");
        _headerSubtitleLabel = _headerPanel.Controls
            .Find("HeaderSubtitle", searchAllChildren: true)
            .OfType<Label>()
            .First();

        _excludeSelfCheckBox = new CheckBox
        {
            Text = "排除本程序",
            Checked = _settings.ExcludeSelfProcess,
            AutoSize = true,
            Margin = new Padding(10, 8, 0, 0)
        };
        _excludeSelfCheckBox.CheckedChanged += (_, _) =>
        {
            _settings.ExcludeSelfProcess = _excludeSelfCheckBox.Checked;
            PersistSettingsSilently();
        };

        _trackingStateLabel = new ToolStripStatusLabel();
        _idleStateLabel = new ToolStripStatusLabel();
        _totalTimeLabel = new ToolStripStatusLabel();
        _activeProcessLabel = new ToolStripStatusLabel();
        _dataFileLabel = new ToolStripStatusLabel();
        _statusBar = BuildStatusBar();

        _trayToggleTrackingItem = new ToolStripMenuItem();
        _notifyIcon = BuildNotifyIcon();

        BuildLayout();
        ApplyVisualTheme();

        _isTracking = true;
        _trackingTimer.Start();

        Resize += OnMainFormResize;
        FormClosing += OnMainFormClosing;

        Shown += (_, _) =>
        {
            if (launchSilent)
            {
                HideToTray(showTip: false);
                return;
            }

            if (_settings.StartHiddenToTray)
            {
                HideToTray(showTip: true);
            }
        };

        RefreshGrid();
        UpdateStatusBar();
        UpdateTrayState();
    }

    private void OnTrackingTimerTick(object? sender, EventArgs e)
    {
        RotateToNewDayIfNeeded();

        var active = ForegroundProcessReader.GetActiveAppInfo();
        _lastForegroundProcessName = active?.ProcessName;

        var idleDuration = IdleStateReader.GetIdleDuration();
        var isIdle = _settings.EnableIdleDetection &&
                     idleDuration >= TimeSpan.FromMinutes(_settings.IdleThresholdMinutes);

        if (_isTracking)
        {
            if (isIdle)
            {
                if (_settings.CountIdleAsSeparateCategory)
                {
                    AddUsage(IdleCategoryName);
                }
            }
            else
            {
                TrackForegroundProcess(active);
            }

            if (++_ticksSinceSave >= 10)
            {
                _ticksSinceSave = 0;
                PersistUsageSilently();
            }
        }

        _wasIdle = isIdle;

        RefreshGridIfNeeded();
        UpdateStatusBarIfNeeded();
        UpdateTrayState();
    }

    private void RotateToNewDayIfNeeded()
    {
        var nowDate = DateTime.Today;
        if (nowDate == _activeDate)
        {
            return;
        }

        PersistUsageSilently();

        _usage.Clear();
        ClearProcessIconCache();
        ClearProcessDisplayNameCache();
        MarkGridDirty();
        _activeDate = nowDate;
        _store = new UsageStore(_activeDate);
        _ticksSinceSave = 0;
    }

    private void TrackForegroundProcess(ActiveAppInfo? active)
    {
        if (active is null || string.IsNullOrWhiteSpace(active.ProcessName))
        {
            return;
        }

        if (ShouldSkipProcess(active))
        {
            return;
        }

        AddUsage(active.ProcessName, active.ExecutablePath);
    }

    private bool ShouldSkipProcess(ActiveAppInfo active)
    {
        if (_settings.ExcludeSelfProcess &&
            active.ProcessName.Equals(_selfProcessName, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (_settings.ExcludeSystemNoise &&
            ContainsIgnoreCase(ProcessNoisePresets.CommonSystemProcesses, active.ProcessName))
        {
            return true;
        }

        if (_settings.UseWhitelist && _settings.WhitelistProcessNames.Count > 0 &&
            !ContainsIgnoreCase(_settings.WhitelistProcessNames, active.ProcessName))
        {
            return true;
        }

        if (ContainsIgnoreCase(_settings.ExcludeProcessNames, active.ProcessName))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(active.ExecutablePath) &&
            ContainsPathIgnoreCase(_settings.ExcludeProcessPaths, active.ExecutablePath))
        {
            return true;
        }

        return false;
    }

    private void AddUsage(string processName, string? executablePath = null)
    {
        if (!_usage.TryGetValue(processName, out var record))
        {
            record = new AppUsageRecord
            {
                ProcessName = processName,
                ProcessPath = executablePath
            };
            _usage[processName] = record;
        }
        else if (!string.IsNullOrWhiteSpace(executablePath) &&
                 !string.Equals(record.ProcessPath, executablePath, StringComparison.OrdinalIgnoreCase))
        {
            record.ProcessPath = executablePath;
            _processIconCache.Remove(processName);
            _processDisplayNameCache.Remove(processName);
        }

        record.TotalSeconds += 1;
        record.LastSeenLocal = DateTime.Now;
        MarkGridDirty();
    }

    private void OnToggleTrackingClicked(object? sender, EventArgs e)
    {
        ToggleTracking();
    }

    private void ToggleTracking()
    {
        _isTracking = !_isTracking;
        _toggleTrackingButton.Text = _isTracking ? "暂停统计" : "继续统计";

        UpdateStatusBar();
        UpdateTrayState();
    }

    private void OnResetClicked(object? sender, EventArgs e)
    {
        var result = MessageBox.Show(
            "确认清空今日所有统计数据？",
            "清零确认",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (result != DialogResult.Yes)
        {
            return;
        }

        _usage.Clear();
        ClearProcessIconCache();
        ClearProcessDisplayNameCache();
        MarkGridDirty();
        PersistUsageSilently();
        RefreshGrid();
        UpdateStatusBar();
        UpdateTrayState();
    }

    private void OnExportClicked(object? sender, EventArgs e)
    {
        if (_usage.Count == 0)
        {
            MessageBox.Show("当前没有可导出的数据。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Filter = "CSV 文件 (*.csv)|*.csv",
            FileName = $"usage-{DateTime.Now:yyyyMMdd-HHmmss}.csv",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };

        if (dialog.ShowDialog() != DialogResult.OK)
        {
            return;
        }

        var lines = new List<string>
        {
            "ProcessName,TotalSeconds,Duration,LastSeen"
        };

        foreach (var record in _usage.Values.OrderByDescending(r => r.TotalSeconds))
        {
            lines.Add(string.Join(",",
                EscapeCsv(record.ProcessName),
                record.TotalSeconds.ToString(),
                EscapeCsv(FormatDuration(record.TotalSeconds)),
                EscapeCsv(record.LastSeenLocal == default ? "" : record.LastSeenLocal.ToString("yyyy-MM-dd HH:mm:ss"))));
        }

        File.WriteAllLines(dialog.FileName, lines, Encoding.UTF8);

        MessageBox.Show($"导出完成：{dialog.FileName}", "导出成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void OnSettingsClicked(object? sender, EventArgs e)
    {
        using var form = new SettingsForm(_settings);
        if (form.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        _settings = form.ResultSettings.Clone();
        _settings.Normalize();

        _excludeSelfCheckBox.Checked = _settings.ExcludeSelfProcess;

        PersistSettingsSilently();
        UpdateStatusBar();
        UpdateTrayState();
    }

    private NotifyIcon BuildNotifyIcon()
    {
        var trayMenu = new ContextMenuStrip();
        trayMenu.Font = UiTheme.BodyFont;

        _trayToggleTrackingItem.Click += (_, _) => ToggleTracking();

        var todaySummaryItem = new ToolStripMenuItem("今日统计", null, (_, _) => ShowTodaySummary());
        var openMainWindowItem = new ToolStripMenuItem("打开主界面", null, (_, _) => ShowMainWindow());
        var exitItem = new ToolStripMenuItem("退出", null, (_, _) => ExitApplication());

        trayMenu.Items.Add(_trayToggleTrackingItem);
        trayMenu.Items.Add(todaySummaryItem);
        trayMenu.Items.Add(openMainWindowItem);
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add(exitItem);

        var notifyIcon = new NotifyIcon
        {
            Icon = _appIcon,
            Visible = true,
            ContextMenuStrip = trayMenu
        };

        notifyIcon.DoubleClick += (_, _) => ShowMainWindow();
        notifyIcon.Text = "PC 软件使用时长统计";

        return notifyIcon;
    }

    private void ShowTodaySummary()
    {
        if (_usage.Count == 0)
        {
            MessageBox.Show("今日暂无统计数据。", "今日统计", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var ordered = _usage.Values.OrderByDescending(r => r.TotalSeconds).Take(15).ToList();
        var lines = new List<string>
        {
            $"日期: {_activeDate:yyyy-MM-dd}",
            $"总计: {FormatDuration(_usage.Values.Sum(v => v.TotalSeconds))}",
            string.Empty,
            "Top 应用:"
        };

        for (var i = 0; i < ordered.Count; i++)
        {
            var record = ordered[i];
            lines.Add($"{i + 1}. {GetProcessDisplayName(record)}  {FormatDuration(record.TotalSeconds)}");
        }

        MessageBox.Show(string.Join(Environment.NewLine, lines), "今日统计", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void OnMainFormResize(object? sender, EventArgs e)
    {
        if (WindowState == FormWindowState.Minimized)
        {
            HideToTray(showTip: true);
        }
    }

    private void OnMainFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_isExiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideToTray(showTip: true);
            return;
        }

        PersistUsageSilently();
        PersistSettingsSilently();

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }

    private void HideToTray(bool showTip)
    {
        ShowInTaskbar = false;
        Hide();

        if (showTip)
        {
            _notifyIcon.BalloonTipTitle = "已最小化到托盘";
            _notifyIcon.BalloonTipText = "右键托盘图标可开始/暂停、查看今日统计、打开主界面或退出。";
            _notifyIcon.ShowBalloonTip(1200);
        }
    }

    private void ShowMainWindow()
    {
        ShowInTaskbar = true;
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        RefreshGrid();
        UpdateStatusBar();
    }

    private void ExitApplication()
    {
        _isExiting = true;
        PersistUsageSilently();
        PersistSettingsSilently();
        Close();
    }

    private void PersistUsageSilently()
    {
        try
        {
            _store.SaveToday(_usage);
        }
        catch
        {
            // Ignore persistence failures in UI loop.
        }
    }

    private void PersistSettingsSilently()
    {
        try
        {
            _settings.Normalize();
            _settingsStore.Save(_settings);
            _settingsStore.ApplyStartup(_settings);
        }
        catch
        {
            // Ignore settings failures in UI loop.
        }
    }

    private void RefreshGrid()
    {
        var ordered = _usage.Values
            .OrderByDescending(r => r.TotalSeconds)
            .ThenBy(r => r.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        _grid.SuspendLayout();
        _grid.Rows.Clear();

        foreach (var record in ordered)
        {
            _grid.Rows.Add(
                GetProcessIcon(record),
                GetProcessDisplayName(record),
                FormatDuration(record.TotalSeconds),
                record.LastSeenLocal == default
                    ? "-"
                    : record.LastSeenLocal.ToString("HH:mm:ss"));
        }

        _grid.ResumeLayout();
        _gridDirty = false;
        _lastGridRefreshUtc = DateTime.UtcNow;
    }

    private void UpdateStatusBar()
    {
        var totalSeconds = _usage.Values.Sum(v => v.TotalSeconds);

        _trackingStateLabel.Text = _isTracking
            ? (_wasIdle ? "状态: 空闲中" : "状态: 统计中")
            : "状态: 已暂停";

        var idleStatus = _settings.EnableIdleDetection
            ? $"空闲阈值: {_settings.IdleThresholdMinutes} 分钟"
            : "空闲检测: 关闭";

        _idleStateLabel.Text = idleStatus;
        _totalTimeLabel.Text = $"总计: {FormatDuration(totalSeconds)}";
        _activeProcessLabel.Text = $"前台: {(string.IsNullOrWhiteSpace(_lastForegroundProcessName) ? "-" : _lastForegroundProcessName)}";
        _dataFileLabel.Text = $"数据文件: {_store.GetCurrentDataFilePath()}";
        _headerSubtitleLabel.Text = $"{_trackingStateLabel.Text} · {_activeProcessLabel.Text} · {_totalTimeLabel.Text}";
    }

    private void RefreshGridIfNeeded()
    {
        if (!_gridDirty)
        {
            return;
        }

        if (!IsMainWindowActive())
        {
            return;
        }

        var now = DateTime.UtcNow;
        if (now - _lastGridRefreshUtc < GridRefreshInterval)
        {
            return;
        }

        RefreshGrid();
    }

    private void UpdateStatusBarIfNeeded()
    {
        if (!IsMainWindowActive())
        {
            return;
        }

        UpdateStatusBar();
    }

    private bool IsMainWindowActive()
    {
        return Visible && WindowState != FormWindowState.Minimized;
    }

    private void MarkGridDirty()
    {
        _gridDirty = true;
    }

    private void UpdateTrayState()
    {
        _trayToggleTrackingItem.Text = _isTracking ? "暂停" : "开始";

        if (_settings.ShowTrayTooltip)
        {
            var totalSeconds = _usage.Values.Sum(v => v.TotalSeconds);
            var active = string.IsNullOrWhiteSpace(_lastForegroundProcessName)
                ? "-"
                : _lastForegroundProcessName;

            var prefix = _wasIdle && _isTracking ? "空闲" : (_isTracking ? "统计中" : "已暂停");
            SetNotifyIconText($"{prefix} | 前台:{active} | 今日:{FormatDuration(totalSeconds)}");
        }
        else
        {
            SetNotifyIconText("PC 软件使用时长统计");
        }
    }

    private void SetNotifyIconText(string text)
    {
        var singleLine = text.Replace('\r', ' ').Replace('\n', ' ').Trim();

        const int maxLength = 63;
        if (singleLine.Length > maxLength)
        {
            singleLine = singleLine[..maxLength];
        }

        try
        {
            _notifyIcon.Text = singleLine;
        }
        catch
        {
            _notifyIcon.Text = "PC 软件使用时长统计";
        }
    }

    private void BuildLayout()
    {
        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 58,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(16, 12, 16, 8),
            WrapContents = false
        };
        UiTheme.StyleToolbar(toolbar);

        toolbar.Controls.Add(_toggleTrackingButton);
        toolbar.Controls.Add(_resetButton);
        toolbar.Controls.Add(_exportButton);
        toolbar.Controls.Add(_settingsButton);
        toolbar.Controls.Add(_excludeSelfCheckBox);

        var gridHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Surface,
            Padding = new Padding(1),
            Margin = new Padding(0)
        };
        gridHost.Controls.Add(_grid);

        var body = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.AppBackground,
            Padding = new Padding(12, 8, 12, 8)
        };
        body.Controls.Add(gridHost);
        body.Controls.Add(toolbar);

        Controls.Add(body);
        Controls.Add(_headerPanel);
        Controls.Add(_statusBar);
    }

    private static DataGridView BuildGrid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ShowCellToolTips = false
        };

        var iconColumn = new DataGridViewImageColumn
        {
            Name = "icon",
            HeaderText = "图标",
            Width = 42,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            ImageLayout = DataGridViewImageCellLayout.Zoom
        };
        grid.Columns.Add(iconColumn);
        grid.Columns.Add("process", "软件名称");
        grid.Columns.Add("duration", "使用时长");
        grid.Columns.Add("lastSeen", "最近活跃");
        grid.Columns["process"]!.FillWeight = 52;
        grid.Columns["duration"]!.FillWeight = 28;
        grid.Columns["lastSeen"]!.FillWeight = 20;

        return grid;
    }

    private static Button BuildButton(string text, EventHandler onClick)
    {
        var button = new Button
        {
            Text = text,
            Width = 116,
            Height = 34,
            Margin = new Padding(0, 0, 8, 0)
        };

        button.Click += onClick;
        return button;
    }

    private StatusStrip BuildStatusBar()
    {
        var statusBar = new StatusStrip();
        statusBar.Items.Add(_trackingStateLabel);
        statusBar.Items.Add(new ToolStripStatusLabel("  |  "));
        statusBar.Items.Add(_idleStateLabel);
        statusBar.Items.Add(new ToolStripStatusLabel("  |  "));
        statusBar.Items.Add(_totalTimeLabel);
        statusBar.Items.Add(new ToolStripStatusLabel("  |  "));
        statusBar.Items.Add(_activeProcessLabel);
        statusBar.Items.Add(new ToolStripStatusLabel("  |  "));
        statusBar.Items.Add(_dataFileLabel);
        return statusBar;
    }

    private void ApplyVisualTheme()
    {
        UiTheme.ApplyForm(this);
        UiTheme.StyleGrid(_grid);
        UiTheme.StylePrimaryButton(_toggleTrackingButton);
        UiTheme.StyleDangerButton(_resetButton);
        UiTheme.StyleSecondaryButton(_exportButton);
        UiTheme.StyleSecondaryButton(_settingsButton);
        UiTheme.StyleCheckBox(_excludeSelfCheckBox);
        UiTheme.StyleStatusBar(_statusBar);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DisposeProcessIcons();
            _appIcon.Dispose();
        }

        base.Dispose(disposing);
    }

    private Bitmap GetProcessIcon(AppUsageRecord record)
    {
        if (record.ProcessName.Equals(IdleCategoryName, StringComparison.OrdinalIgnoreCase))
        {
            return _idleProcessIcon;
        }

        if (_processIconCache.TryGetValue(record.ProcessName, out var cachedIcon))
        {
            return cachedIcon;
        }

        var icon = TryCreateProcessIcon(record.ProcessPath);
        if (icon is null)
        {
            var runningPath = TryResolveRunningProcessPath(record.ProcessName);
            if (!string.IsNullOrWhiteSpace(runningPath))
            {
                record.ProcessPath = runningPath;
                icon = TryCreateProcessIcon(runningPath);
            }
        }

        icon ??= _defaultProcessIcon;
        _processIconCache[record.ProcessName] = icon;
        return icon;
    }

    private string GetProcessDisplayName(AppUsageRecord record)
    {
        if (record.ProcessName.Equals(IdleCategoryName, StringComparison.OrdinalIgnoreCase))
        {
            return "空闲";
        }

        if (_processDisplayNameCache.TryGetValue(record.ProcessName, out var cachedName))
        {
            return cachedName;
        }

        var processPath = record.ProcessPath;
        if (string.IsNullOrWhiteSpace(processPath))
        {
            var resolvedPath = TryResolveRunningProcessPath(record.ProcessName);
            if (!string.IsNullOrWhiteSpace(resolvedPath))
            {
                record.ProcessPath = resolvedPath;
                processPath = resolvedPath;
            }
        }

        var displayName = TryReadProcessDisplayName(processPath) ?? record.ProcessName;
        _processDisplayNameCache[record.ProcessName] = displayName;
        return displayName;
    }

    private static string? TryReadProcessDisplayName(string? processPath)
    {
        var normalizedPath = NormalizePath(processPath ?? string.Empty);
        if (string.IsNullOrEmpty(normalizedPath) || !File.Exists(normalizedPath))
        {
            return null;
        }

        try
        {
            var info = FileVersionInfo.GetVersionInfo(normalizedPath);
            if (!string.IsNullOrWhiteSpace(info.FileDescription))
            {
                return info.FileDescription.Trim();
            }

            if (!string.IsNullOrWhiteSpace(info.ProductName))
            {
                return info.ProductName.Trim();
            }
        }
        catch
        {
            // Ignore invalid file metadata.
        }

        try
        {
            return Path.GetFileNameWithoutExtension(normalizedPath);
        }
        catch
        {
            return null;
        }
    }

    private static Bitmap? TryCreateProcessIcon(string? processPath)
    {
        var normalizedPath = NormalizePath(processPath ?? string.Empty);
        if (string.IsNullOrEmpty(normalizedPath) || !File.Exists(normalizedPath))
        {
            return null;
        }

        try
        {
            using var icon = Icon.ExtractAssociatedIcon(normalizedPath);
            if (icon is null)
            {
                return null;
            }

            using var iconBitmap = icon.ToBitmap();
            return CreateScaledBitmap(iconBitmap, 18);
        }
        catch
        {
            return null;
        }
    }

    private static string? TryResolveRunningProcessPath(string processName)
    {
        Process[] runningProcesses;
        try
        {
            runningProcesses = Process.GetProcessesByName(processName);
        }
        catch
        {
            return null;
        }

        foreach (var process in runningProcesses)
        {
            using (process)
            {
                try
                {
                    var path = process.MainModule?.FileName;
                    if (!string.IsNullOrWhiteSpace(path))
                    {
                        return path;
                    }
                }
                catch
                {
                    // Ignore inaccessible process modules.
                }
            }
        }

        return null;
    }

    private static Bitmap CreateScaledBitmap(Image source, int size)
    {
        var target = new Bitmap(size, size);

        using var graphics = Graphics.FromImage(target);
        graphics.CompositingQuality = CompositingQuality.HighQuality;
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.Clear(Color.Transparent);
        graphics.DrawImage(source, new Rectangle(0, 0, size, size));

        return target;
    }

    private static Icon CreateBrandAppIcon(int size)
    {
        using var bitmap = CreateBrandIconBitmap(size);
        var iconHandle = bitmap.GetHicon();

        try
        {
            using var icon = Icon.FromHandle(iconHandle);
            return (Icon)icon.Clone();
        }
        finally
        {
            _ = DestroyIcon(iconHandle);
        }
    }

    private static Bitmap CreateBrandIconBitmap(int size)
    {
        var bitmap = new Bitmap(size, size);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.CompositingQuality = CompositingQuality.HighQuality;
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.Clear(Color.Transparent);

        var circleRect = new RectangleF(size * 0.05f, size * 0.05f, size * 0.9f, size * 0.9f);
        using (var backgroundBrush = new LinearGradientBrush(
                   new PointF(circleRect.Left, circleRect.Top),
                   new PointF(circleRect.Right, circleRect.Bottom),
                   Color.FromArgb(0xFF, 0x5D, 0x57),
                   Color.FromArgb(0xC6, 0x28, 0x28)))
        {
            graphics.FillEllipse(backgroundBrush, circleRect);
        }

        var frameColor = Color.FromArgb(0xF8, 0xF2, 0xD8);
        var sandColor = Color.FromArgb(0xE7, 0xC6, 0x7A);
        var barWidth = size * 0.28f;
        var barHeight = size * 0.08f;
        var centerX = size * 0.5f;

        using (var frameBrush = new SolidBrush(frameColor))
        {
            FillPillRectangle(
                graphics,
                frameBrush,
                centerX - barWidth / 2f,
                size * 0.18f,
                barWidth,
                barHeight);
            FillPillRectangle(
                graphics,
                frameBrush,
                centerX - barWidth / 2f,
                size * 0.74f,
                barWidth,
                barHeight);
        }

        using (var frameBrush = new SolidBrush(frameColor))
        using (var path = new GraphicsPath())
        {
            path.AddPolygon(new[]
            {
                new PointF(centerX - size * 0.13f, size * 0.26f),
                new PointF(centerX + size * 0.13f, size * 0.26f),
                new PointF(centerX + size * 0.04f, size * 0.42f),
                new PointF(centerX + size * 0.01f, size * 0.48f),
                new PointF(centerX + size * 0.04f, size * 0.54f),
                new PointF(centerX + size * 0.13f, size * 0.70f),
                new PointF(centerX - size * 0.13f, size * 0.70f),
                new PointF(centerX - size * 0.04f, size * 0.54f),
                new PointF(centerX - size * 0.01f, size * 0.48f),
                new PointF(centerX - size * 0.04f, size * 0.42f)
            });
            graphics.FillPath(frameBrush, path);
        }

        using (var sandBrush = new SolidBrush(sandColor))
        {
            graphics.FillPolygon(sandBrush, new[]
            {
                new PointF(centerX - size * 0.08f, size * 0.29f),
                new PointF(centerX + size * 0.08f, size * 0.29f),
                new PointF(centerX, size * 0.43f)
            });
            graphics.FillPolygon(sandBrush, new[]
            {
                new PointF(centerX - size * 0.08f, size * 0.67f),
                new PointF(centerX + size * 0.08f, size * 0.67f),
                new PointF(centerX, size * 0.55f)
            });
            graphics.FillEllipse(sandBrush, centerX - size * 0.014f, size * 0.49f, size * 0.028f, size * 0.028f);
        }

        return bitmap;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);

    private static void FillPillRectangle(Graphics graphics, Brush brush, float x, float y, float width, float height)
    {
        if (width <= 0f || height <= 0f)
        {
            return;
        }

        if (width <= height)
        {
            graphics.FillEllipse(brush, x, y, width, height);
            return;
        }

        graphics.FillEllipse(brush, x, y, height, height);
        graphics.FillEllipse(brush, x + width - height, y, height, height);
        graphics.FillRectangle(brush, x + (height / 2f), y, width - height, height);
    }

    private void ClearProcessIconCache()
    {
        foreach (var icon in _processIconCache.Values.Distinct())
        {
            if (!ReferenceEquals(icon, _defaultProcessIcon) &&
                !ReferenceEquals(icon, _idleProcessIcon))
            {
                icon.Dispose();
            }
        }

        _processIconCache.Clear();
    }

    private void ClearProcessDisplayNameCache()
    {
        _processDisplayNameCache.Clear();
    }

    private void DisposeProcessIcons()
    {
        ClearProcessIconCache();
        ClearProcessDisplayNameCache();
        _defaultProcessIcon.Dispose();
        _idleProcessIcon.Dispose();
    }

    private static string FormatDuration(long totalSeconds)
    {
        var ts = TimeSpan.FromSeconds(totalSeconds);
        return $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}";
    }

    private static string EscapeCsv(string value)
    {
        if (!value.Contains('"') && !value.Contains(',') && !value.Contains('\n') && !value.Contains('\r'))
        {
            return value;
        }

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }

    private static bool ContainsIgnoreCase(IEnumerable<string> list, string value)
    {
        foreach (var item in list)
        {
            if (item.Equals(value, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsPathIgnoreCase(IEnumerable<string> pathRules, string path)
    {
        var normalizedPath = NormalizePath(path);
        if (string.IsNullOrEmpty(normalizedPath))
        {
            return false;
        }

        foreach (var rawRule in pathRules)
        {
            var normalizedRule = NormalizePath(rawRule);
            if (string.IsNullOrEmpty(normalizedRule))
            {
                continue;
            }

            if (normalizedPath.Equals(normalizedRule, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string NormalizePath(string path)
    {
        try
        {
            return Path.GetFullPath(path.Trim().Trim('"'));
        }
        catch
        {
            return string.Empty;
        }
    }
}

