using System.Text.Json;

namespace UsageTracker;

public sealed class UsageStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _baseDirectory;
    private readonly string _monthDirectory;
    private readonly string _filePath;
    private readonly string _legacyFilePath;
    private readonly string _legacyMonthlyFilePath;
    private readonly string _dateKey;

    public UsageStore()
        : this(DateTime.Today)
    {
    }

    public UsageStore(DateTime date)
    {
        _dateKey = date.ToString("yyyy-MM-dd");
        _baseDirectory = Path.Combine(AppContext.BaseDirectory, "PcUsageTracker");

        _monthDirectory = Path.Combine(_baseDirectory, "data", date.ToString("yyyy-MM"));
        _filePath = Path.Combine(_monthDirectory, $"usage-{_dateKey}.json");
        var legacyBaseDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PcUsageTracker");
        _legacyMonthlyFilePath = Path.Combine(
            legacyBaseDirectory,
            "data",
            date.ToString("yyyy-MM"),
            $"usage-{_dateKey}.json");
        _legacyFilePath = Path.Combine(legacyBaseDirectory, $"usage-{_dateKey}.json");
    }

    public Dictionary<string, AppUsageRecord> LoadToday()
    {
        var sourcePath = ResolveSourcePath();
        if (sourcePath is null)
        {
            return new Dictionary<string, AppUsageRecord>(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            var json = File.ReadAllText(sourcePath);
            var snapshot = JsonSerializer.Deserialize<UsageSnapshot>(json, JsonOptions);
            if (snapshot is null || snapshot.Date != _dateKey)
            {
                return new Dictionary<string, AppUsageRecord>(StringComparer.OrdinalIgnoreCase);
            }

            return snapshot.Records.ToDictionary(
                r => r.ProcessName,
                StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, AppUsageRecord>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public void SaveToday(IReadOnlyDictionary<string, AppUsageRecord> usage)
    {
        Directory.CreateDirectory(_monthDirectory);

        var snapshot = new UsageSnapshot
        {
            Date = _dateKey,
            Records = usage.Values
                .OrderByDescending(r => r.TotalSeconds)
                .ToList()
        };

        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        File.WriteAllText(_filePath, json);
    }

    public string GetCurrentDataFilePath() => _filePath;

    private string? ResolveSourcePath()
    {
        if (File.Exists(_filePath))
        {
            return _filePath;
        }

        if (File.Exists(_legacyMonthlyFilePath))
        {
            return _legacyMonthlyFilePath;
        }

        if (File.Exists(_legacyFilePath))
        {
            return _legacyFilePath;
        }

        return null;
    }
}
