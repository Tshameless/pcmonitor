using System.IO;
using System.Text.Json;
using PcMonitor.App.Models;

namespace PcMonitor.App.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsPath;

    public SettingsService()
    {
        var settingsDirectory = StoragePathService.GetStorageDirectory();
        Directory.CreateDirectory(settingsDirectory);
        _settingsPath = Path.Combine(settingsDirectory, "settings.json");
        TryMigrateLegacyFile();
    }

    public AppSettings Load()
    {
        if (!File.Exists(_settingsPath))
        {
            return new AppSettings();
        }

        try
        {
            var json = File.ReadAllText(_settingsPath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(_settingsPath, json);
    }

    public string GetSettingsPath()
    {
        return _settingsPath;
    }

    private void TryMigrateLegacyFile()
    {
        if (File.Exists(_settingsPath))
        {
            return;
        }

        var legacyPath = Path.Combine(StoragePathService.GetLegacyDirectory(), "settings.json");
        if (File.Exists(legacyPath))
        {
            File.Copy(legacyPath, _settingsPath, overwrite: false);
        }
    }
}
