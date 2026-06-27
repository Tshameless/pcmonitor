using System.Text;
using LibreHardwareMonitor.Hardware;

namespace PcMonitor.App.Diagnostics;

public static class SensorProbe
{
    public static string DumpHardwareSensors()
    {
        var builder = new StringBuilder();
        var computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true
        };

        computer.Open();

        foreach (var hardware in computer.Hardware)
        {
            hardware.Update();
            foreach (var subHardware in hardware.SubHardware)
            {
                subHardware.Update();
            }

            if (hardware.HardwareType is not (HardwareType.Cpu or HardwareType.Motherboard))
            {
                continue;
            }

            builder.AppendLine($"[HW] {hardware.HardwareType} :: {hardware.Name}");

            foreach (var sensor in hardware.Sensors)
            {
                if (sensor.SensorType is SensorType.Temperature or SensorType.Clock or SensorType.Load)
                {
                    builder.AppendLine($"  [S] {sensor.SensorType} :: {sensor.Name} :: {sensor.Value}");
                }
            }

            foreach (var subHardware in hardware.SubHardware)
            {
                builder.AppendLine($"  [SUB] {subHardware.HardwareType} :: {subHardware.Name}");
                foreach (var sensor in subHardware.Sensors)
                {
                    if (sensor.SensorType is SensorType.Temperature or SensorType.Clock or SensorType.Load)
                    {
                        builder.AppendLine($"    [S] {sensor.SensorType} :: {sensor.Name} :: {sensor.Value}");
                    }
                }
            }
        }

        computer.Close();
        return builder.ToString();
    }
}
