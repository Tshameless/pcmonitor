namespace PcMonitor.App.Services;

public interface IAmdCpuMetricsReader
{
    bool IsSupported { get; }

    CpuMetricsReading? TryRead();
}
