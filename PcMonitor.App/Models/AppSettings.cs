namespace PcMonitor.App.Models;

public sealed class AppSettings
{
    public bool AlertsEnabled { get; set; } = true;

    public double CpuAlertThresholdCelsius { get; set; } = 85;

    public double GpuAlertThresholdCelsius { get; set; } = 85;

    public bool LaunchToTrayEnabled { get; set; }

    public bool RunAtStartupEnabled { get; set; }
}
