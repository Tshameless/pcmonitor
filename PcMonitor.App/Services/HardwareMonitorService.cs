using System.Diagnostics;
using System.Management;
using System.Net.NetworkInformation;
using LibreHardwareMonitor.Hardware;
using PcMonitor.App.Models;

namespace PcMonitor.App.Services;

public sealed class HardwareMonitorService : IDisposable
{
    private readonly Computer _computer;
    private readonly PerformanceCounter _cpuUsageCounter;
    private readonly Dictionary<string, NetworkInterfaceState> _networkStates = [];
    private readonly IAmdCpuMetricsReader _amdCpuMetricsReader;

    public HardwareMonitorService()
    {
        _amdCpuMetricsReader = CreateAmdCpuMetricsReader();
        _computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true
        };
        _computer.Open();

        _cpuUsageCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
        _ = _cpuUsageCounter.NextValue();
    }

    public SystemSnapshot Capture()
    {
        var cpuUsage = Math.Round(_cpuUsageCounter.NextValue(), 1);
        var totalMemoryGb = GetTotalPhysicalMemoryGb();
        var memoryUsedGb = GetUsedPhysicalMemoryGb(totalMemoryGb);
        var networkSample = SampleNetwork();

        var amdCpuMetrics = _amdCpuMetricsReader.TryRead();
        double? cpuTemp = amdCpuMetrics?.TemperatureCelsius;
        double? cpuClock = amdCpuMetrics?.FrequencyMhz;
        double gpuUsage = 0;
        double? gpuTemp = null;
        double? gpuMemory = null;

        foreach (var hardware in _computer.Hardware)
        {
            hardware.Update();
            foreach (var subHardware in hardware.SubHardware)
            {
                subHardware.Update();
            }

            var sensors = EnumerateSensors(hardware).ToList();

            if (hardware.HardwareType == HardwareType.Cpu)
            {
                cpuTemp ??= ReadPreferredSensorValue(
                    sensors,
                    SensorType.Temperature,
                    "Package",
                    "Tctl",
                    "Tdie",
                    "CPU Package",
                    "Core Max",
                    "CCD1",
                    "CPU");

                cpuTemp ??= ReadAverageSensorValue(sensors, SensorType.Temperature, "Core");

                cpuClock ??= ReadPreferredSensorValue(
                    sensors,
                    SensorType.Clock,
                    "Core Average",
                    "CPU Core",
                    "Core Effective");

                cpuClock ??= ReadAverageSensorValue(sensors, SensorType.Clock, "Core #");
            }

            if (hardware.HardwareType is HardwareType.GpuAmd or HardwareType.GpuIntel or HardwareType.GpuNvidia)
            {
                gpuUsage = Math.Max(
                    gpuUsage,
                    ReadPreferredSensorValue(sensors, SensorType.Load, "Core", "D3D 3D", "GPU Core") ?? 0);

                gpuTemp ??= ReadPreferredSensorValue(
                    sensors,
                    SensorType.Temperature,
                    "Core",
                    "Hot Spot",
                    "GPU Core");

                gpuMemory ??= ReadPreferredSensorValue(
                    sensors,
                    SensorType.SmallData,
                    "GPU Memory Used",
                    "D3D Dedicated Memory Used");
            }
        }

        return new SystemSnapshot
        {
            Timestamp = DateTime.Now,
            CpuUsagePercent = cpuUsage,
            CpuTemperatureCelsius = cpuTemp,
            CpuFrequencyMhz = cpuClock,
            GpuUsagePercent = Math.Round(gpuUsage, 1),
            GpuTemperatureCelsius = gpuTemp,
            GpuMemoryUsedMb = gpuMemory,
            DownloadBytesPerSecond = networkSample.DownloadBytesPerSecond,
            UploadBytesPerSecond = networkSample.UploadBytesPerSecond,
            TotalDownloadedBytes = networkSample.TotalDownloadedBytes,
            TotalUploadedBytes = networkSample.TotalUploadedBytes,
            NetworkAdapterName = networkSample.AdapterName,
            MemoryUsedGb = memoryUsedGb,
            MemoryTotalGb = totalMemoryGb,
            Status = BuildStatus(cpuTemp, gpuTemp),
            StatusDetail = BuildStatusDetail(cpuTemp, gpuTemp)
        };
    }

    public void Dispose()
    {
        _cpuUsageCounter.Dispose();
        _computer.Close();
    }

    private static IAmdCpuMetricsReader CreateAmdCpuMetricsReader()
    {
        if (AmdCpuMetricsReader.HasAmdCpuDriver())
        {
            return new AmdCpuMetricsReader();
        }

        return new UnavailableAmdCpuMetricsReader();
    }

    private static IEnumerable<ISensor> EnumerateSensors(IHardware hardware)
    {
        foreach (var sensor in hardware.Sensors)
        {
            yield return sensor;
        }

        foreach (var subHardware in hardware.SubHardware)
        {
            foreach (var sensor in subHardware.Sensors)
            {
                yield return sensor;
            }
        }
    }

    private static double? ReadPreferredSensorValue(
        IEnumerable<ISensor> sensors,
        SensorType sensorType,
        params string[] nameFragments)
    {
        foreach (var fragment in nameFragments)
        {
            var value = sensors
                .Where(sensor =>
                    sensor.SensorType == sensorType &&
                    sensor.Name.Contains(fragment, StringComparison.OrdinalIgnoreCase) &&
                    sensor.Value.HasValue)
                .Select(sensor => Convert.ToDouble(sensor.Value!.Value))
                .FirstOrDefault();

            if (value > 0)
            {
                return value;
            }
        }

        return null;
    }

    private static double? ReadAverageSensorValue(
        IEnumerable<ISensor> sensors,
        SensorType sensorType,
        string nameFragment)
    {
        var values = sensors
            .Where(sensor =>
                sensor.SensorType == sensorType &&
                sensor.Name.Contains(nameFragment, StringComparison.OrdinalIgnoreCase) &&
                sensor.Value.HasValue)
            .Select(sensor => Convert.ToDouble(sensor.Value!.Value))
            .Where(value => value > 0)
            .ToList();

        return values.Count == 0 ? null : values.Average();
    }

    private static double GetTotalPhysicalMemoryGb()
    {
        using var searcher = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize FROM Win32_OperatingSystem");
        using var results = searcher.Get();
        var totalKb = results.Cast<ManagementObject>()
            .Select(item => Convert.ToDouble(item["TotalVisibleMemorySize"]))
            .FirstOrDefault();

        return totalKb / 1024 / 1024;
    }

    private static double GetUsedPhysicalMemoryGb(double totalMemoryGb)
    {
        using var searcher = new ManagementObjectSearcher("SELECT FreePhysicalMemory FROM Win32_OperatingSystem");
        using var results = searcher.Get();
        var freeKb = results.Cast<ManagementObject>()
            .Select(item => Convert.ToDouble(item["FreePhysicalMemory"]))
            .FirstOrDefault();

        var freeGb = freeKb / 1024 / 1024;
        return Math.Max(0, totalMemoryGb - freeGb);
    }

    private NetworkSample SampleNetwork()
    {
        var interfaces = NetworkInterface.GetAllNetworkInterfaces()
            .Where(item =>
                item.OperationalStatus == OperationalStatus.Up &&
                item.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                item.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
            .ToList();

        if (interfaces.Count == 0)
        {
            return new NetworkSample();
        }

        var primaryInterface = interfaces
            .OrderByDescending(item => item.Speed)
            .First();

        var stats = primaryInterface.GetIPv4Statistics();
        var now = DateTime.UtcNow;

        if (!_networkStates.TryGetValue(primaryInterface.Id, out var previousState))
        {
            previousState = new NetworkInterfaceState(now, stats.BytesReceived, stats.BytesSent);
            _networkStates[primaryInterface.Id] = previousState;

            return new NetworkSample
            {
                AdapterName = primaryInterface.Name,
                TotalDownloadedBytes = stats.BytesReceived,
                TotalUploadedBytes = stats.BytesSent
            };
        }

        var seconds = Math.Max((now - previousState.TimestampUtc).TotalSeconds, 1);
        var downloadPerSecond = Math.Max(0, stats.BytesReceived - previousState.BytesReceived) / seconds;
        var uploadPerSecond = Math.Max(0, stats.BytesSent - previousState.BytesSent) / seconds;

        _networkStates[primaryInterface.Id] = new NetworkInterfaceState(now, stats.BytesReceived, stats.BytesSent);

        return new NetworkSample
        {
            AdapterName = primaryInterface.Name,
            DownloadBytesPerSecond = downloadPerSecond,
            UploadBytesPerSecond = uploadPerSecond,
            TotalDownloadedBytes = stats.BytesReceived,
            TotalUploadedBytes = stats.BytesSent
        };
    }

    private static string BuildStatus(double? cpuTemp, double? gpuTemp)
    {
        var maxTemp = new[] { cpuTemp ?? 0, gpuTemp ?? 0 }.Max();
        if (maxTemp >= 90)
        {
            return "\u8B66\u544A";
        }

        if (maxTemp >= 80)
        {
            return "\u504F\u9AD8";
        }

        return "\u6B63\u5E38";
    }

    private static string BuildStatusDetail(double? cpuTemp, double? gpuTemp)
    {
        if (!cpuTemp.HasValue && !gpuTemp.HasValue)
        {
            return "\u6682\u672A\u8BFB\u53D6\u5230\u6E29\u5EA6\u4F20\u611F\u5668\uFF0C\u5176\u4ED6\u7CFB\u7EDF\u6307\u6807\u5DF2\u6B63\u5E38\u5DE5\u4F5C\u3002";
        }

        return $"\u5904\u7406\u5668 {FormatTemperature(cpuTemp)}\uFF0C\u663E\u5361 {FormatTemperature(gpuTemp)}";
    }

    private static string FormatTemperature(double? value)
    {
        return value.HasValue ? $"{value.Value:F1} C" : "\u6682\u65E0";
    }

    private readonly record struct NetworkInterfaceState(DateTime TimestampUtc, long BytesReceived, long BytesSent);

    private sealed class NetworkSample
    {
        public string AdapterName { get; init; } = "\u672A\u8BC6\u522B";

        public double DownloadBytesPerSecond { get; init; }

        public double UploadBytesPerSecond { get; init; }

        public double TotalDownloadedBytes { get; init; }

        public double TotalUploadedBytes { get; init; }
    }
}
