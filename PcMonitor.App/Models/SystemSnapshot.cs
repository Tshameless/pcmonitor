namespace PcMonitor.App.Models;

public sealed class SystemSnapshot
{
    public DateTime Timestamp { get; init; }

    public double CpuUsagePercent { get; init; }

    public double? CpuTemperatureCelsius { get; init; }

    public double? CpuFrequencyMhz { get; init; }

    public double GpuUsagePercent { get; init; }

    public double? GpuTemperatureCelsius { get; init; }

    public double? GpuMemoryUsedMb { get; init; }

    public double DownloadBytesPerSecond { get; init; }

    public double UploadBytesPerSecond { get; init; }

    public double TotalDownloadedBytes { get; init; }

    public double TotalUploadedBytes { get; init; }

    public string NetworkAdapterName { get; init; } = "\u672A\u8BC6\u522B";

    public double MemoryUsedGb { get; init; }

    public double MemoryTotalGb { get; init; }

    public string Status { get; init; } = "\u91C7\u96C6\u4E2D";

    public string StatusDetail { get; init; } = "\u7B49\u5F85\u9996\u4E2A\u91C7\u6837\u7ED3\u679C\u3002";
}
