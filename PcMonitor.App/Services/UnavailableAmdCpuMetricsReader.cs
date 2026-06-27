namespace PcMonitor.App.Services;

public sealed class UnavailableAmdCpuMetricsReader : IAmdCpuMetricsReader
{
    public bool IsSupported => false;

    public CpuMetricsReading? TryRead() => null;
}
