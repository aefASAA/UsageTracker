namespace UsageTracker;

public sealed class AppSettings
{
    public bool StartWithWindows { get; set; }
    public bool SilentStartup { get; set; } = true;
    public bool StartHiddenToTray { get; set; }
    public bool ShowTrayTooltip { get; set; } = true;

    public bool EnableIdleDetection { get; set; } = true;
    public int IdleThresholdMinutes { get; set; } = 5;
    public bool CountIdleAsSeparateCategory { get; set; }

    public bool ExcludeSelfProcess { get; set; }
    public bool ExcludeSystemNoise { get; set; } = true;

    public bool UseWhitelist { get; set; }
    public List<string> WhitelistProcessNames { get; set; } = new();

    public List<string> ExcludeProcessNames { get; set; } = new();
    public List<string> ExcludeProcessPaths { get; set; } = new();

    public void Normalize()
    {
        IdleThresholdMinutes = Math.Clamp(IdleThresholdMinutes, 1, 120);

        WhitelistProcessNames = NormalizeList(WhitelistProcessNames);
        ExcludeProcessNames = NormalizeList(ExcludeProcessNames);
        ExcludeProcessPaths = NormalizeList(ExcludeProcessPaths);
    }

    public AppSettings Clone()
    {
        return new AppSettings
        {
            StartWithWindows = StartWithWindows,
            SilentStartup = SilentStartup,
            StartHiddenToTray = StartHiddenToTray,
            ShowTrayTooltip = ShowTrayTooltip,
            EnableIdleDetection = EnableIdleDetection,
            IdleThresholdMinutes = IdleThresholdMinutes,
            CountIdleAsSeparateCategory = CountIdleAsSeparateCategory,
            ExcludeSelfProcess = ExcludeSelfProcess,
            ExcludeSystemNoise = ExcludeSystemNoise,
            UseWhitelist = UseWhitelist,
            WhitelistProcessNames = new List<string>(WhitelistProcessNames),
            ExcludeProcessNames = new List<string>(ExcludeProcessNames),
            ExcludeProcessPaths = new List<string>(ExcludeProcessPaths)
        };
    }

    private static List<string> NormalizeList(IEnumerable<string> values)
    {
        return values
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(v => v, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}