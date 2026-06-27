namespace PcMonitor.App.Models;

public sealed class HistoryRecord
{
    public DateTime Timestamp { get; init; }

    public double CpuUsagePercent { get; init; }

    public double? CpuTemperatureCelsius { get; init; }

    public double DownloadBytesPerSecond { get; init; }

    public double UploadBytesPerSecond { get; init; }

    public double MemoryUsedGb { get; init; }
}
