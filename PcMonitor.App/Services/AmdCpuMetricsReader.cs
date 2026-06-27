using System.Diagnostics;

namespace PcMonitor.App.Services;

public sealed class AmdCpuMetricsReader : IAmdCpuMetricsReader
{
    public bool IsSupported => false;

    public CpuMetricsReading? TryRead()
    {
        return null;
    }

    public static bool HasAmdCpuDriver()
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "sc.exe",
                    Arguments = "query AMDRyzenMasterDriverV31",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };

            process.Start();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(1500);
            return process.ExitCode == 0 && output.Contains("RUNNING", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
