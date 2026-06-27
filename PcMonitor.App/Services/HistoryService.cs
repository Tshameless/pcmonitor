using System.IO;
using System.Text.Json;
using PcMonitor.App.Models;

namespace PcMonitor.App.Services;

public sealed class HistoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new();
    private readonly string _historyPath;

    public HistoryService()
    {
        var directory = StoragePathService.GetStorageDirectory();
        Directory.CreateDirectory(directory);
        _historyPath = Path.Combine(directory, "history.jsonl");
        TryMigrateLegacyFile();
    }

    public IReadOnlyList<HistoryRecord> LoadRecent(TimeSpan window)
    {
        if (!File.Exists(_historyPath))
        {
            return [];
        }

        var cutoff = DateTime.Now - window;
        var records = new List<HistoryRecord>();

        foreach (var line in File.ReadLines(_historyPath))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            try
            {
                var record = JsonSerializer.Deserialize<HistoryRecord>(line, JsonOptions);
                if (record is not null && record.Timestamp >= cutoff)
                {
                    records.Add(record);
                }
            }
            catch
            {
            }
        }

        return records;
    }

    public void Append(SystemSnapshot snapshot)
    {
        var record = new HistoryRecord
        {
            Timestamp = snapshot.Timestamp,
            CpuUsagePercent = snapshot.CpuUsagePercent,
            CpuTemperatureCelsius = snapshot.CpuTemperatureCelsius,
            DownloadBytesPerSecond = snapshot.DownloadBytesPerSecond,
            UploadBytesPerSecond = snapshot.UploadBytesPerSecond,
            MemoryUsedGb = snapshot.MemoryUsedGb
        };

        var line = JsonSerializer.Serialize(record, JsonOptions);
        File.AppendAllText(_historyPath, line + Environment.NewLine);
    }

    public string GetHistoryPath()
    {
        return _historyPath;
    }

    private void TryMigrateLegacyFile()
    {
        if (File.Exists(_historyPath))
        {
            return;
        }

        var legacyPath = Path.Combine(StoragePathService.GetLegacyDirectory(), "history.jsonl");
        if (File.Exists(legacyPath))
        {
            File.Copy(legacyPath, _historyPath, overwrite: false);
        }
    }
}
