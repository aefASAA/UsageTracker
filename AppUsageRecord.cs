namespace UsageTracker;

public sealed class AppUsageRecord
{
    public string ProcessName { get; set; } = string.Empty;
    public string? ProcessPath { get; set; }
    public long TotalSeconds { get; set; }
    public DateTime LastSeenLocal { get; set; }
}

public sealed class UsageSnapshot
{
    public string Date { get; set; } = string.Empty;
    public List<AppUsageRecord> Records { get; set; } = new();
}
