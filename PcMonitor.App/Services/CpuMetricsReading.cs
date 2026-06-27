namespace PcMonitor.App.Services;

public sealed class CpuMetricsReading
{
    public double? TemperatureCelsius { get; init; }

    public double? FrequencyMhz { get; init; }

    public string? Source { get; init; }
}
