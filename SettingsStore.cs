using System.Text.Json;
using Microsoft.Win32;

namespace UsageTracker;

public sealed class SettingsStore
{
    private const string StartupValueName = "PcUsageTracker";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _baseDir;
    private readonly string _settingsFilePath;
    private readonly string _legacySettingsFilePath;

    public SettingsStore()
    {
        _baseDir = Path.Combine(AppContext.BaseDirectory, "PcUsageTracker");
        _settingsFilePath = Path.Combine(_baseDir, "settings.json");

        var legacyBaseDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PcUsageTracker");
        _legacySettingsFilePath = Path.Combine(legacyBaseDir, "settings.json");
    }

    public AppSettings Load()
    {
        if (TryLoadFromPath(_settingsFilePath, out var currentSettings))
        {
            return currentSettings;
        }

        if (TryLoadFromPath(_legacySettingsFilePath, out var legacySettings))
        {
            // One-way migrate old settings into install-folder storage.
            Save(legacySettings);
            return legacySettings;
        }

        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        settings.Normalize();
        Directory.CreateDirectory(_baseDir);
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(_settingsFilePath, json);
    }

    public void ApplyStartup(AppSettings settings)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run",
                writable: true);

            if (key is null)
            {
                return;
            }

            if (settings.StartWithWindows)
            {
                var exe = Application.ExecutablePath;
                var args = settings.SilentStartup ? " --silent" : string.Empty;
                key.SetValue(StartupValueName, $"\"{exe}\"{args}");
            }
            else
            {
                key.DeleteValue(StartupValueName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Ignore registry failures on restricted systems.
        }
    }

    public string GetSettingsFilePath() => _settingsFilePath;

    private static bool TryLoadFromPath(string path, out AppSettings settings)
    {
        settings = new AppSettings();

        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            var json = File.ReadAllText(path);
            settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            settings.Normalize();
            return true;
        }
        catch
        {
            settings = new AppSettings();
            return false;
        }
    }
}
