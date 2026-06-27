using System.IO;

namespace PcMonitor.App;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        if (e.Args.Any(arg => string.Equals(arg, "--probe-sensors", StringComparison.OrdinalIgnoreCase)))
        {
            var output = Diagnostics.SensorProbe.DumpHardwareSensors();
            var outputPath = Path.Combine(AppContext.BaseDirectory, "sensor-probe.txt");
            File.WriteAllText(outputPath, output);
            Shutdown(0);
            return;
        }

        base.OnStartup(e);
    }
}
