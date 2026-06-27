namespace PcMonitor.App.Models;

public sealed class TemperatureAlertEventArgs : EventArgs
{
    public TemperatureAlertEventArgs(string source, double temperatureCelsius, double thresholdCelsius)
    {
        Source = source;
        TemperatureCelsius = temperatureCelsius;
        ThresholdCelsius = thresholdCelsius;
    }

    public string Source { get; }

    public double TemperatureCelsius { get; }

    public double ThresholdCelsius { get; }
}
