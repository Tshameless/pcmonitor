using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using PcMonitor.App.Models;
using PcMonitor.App.Services;

namespace PcMonitor.App.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged, IDisposable
{
    private const int HistoryCapacity = 60;
    private const double ChartWidth = 320;
    private const double ChartHeight = 126;
    private const double AlertResetDeltaCelsius = 3;

    private readonly DispatcherTimer _timer;
    private readonly HardwareMonitorService _hardwareMonitorService;
    private readonly SettingsService _settingsService;
    private readonly StartupService _startupService;
    private readonly HistoryService _historyService;
    private readonly AppSettings _settings;
    private readonly List<HistoryRecord> _historyRecords;
    private readonly Queue<double> _cpuHistory = [];
    private readonly Queue<double> _networkHistory = [];

    private string _cpuUsageText = "--";
    private string _cpuTemperatureText = "温度 --";
    private string _cpuFrequencyText = "频率 --";
    private string _gpuUsageText = "--";
    private string _gpuTemperatureText = "温度 --";
    private string _gpuMemoryText = "显存 --";
    private string _downloadSpeedText = "--";
    private string _uploadSpeedText = "--";
    private string _networkAdapterText = "网卡 --";
    private string _totalTransferredText = "累计流量 --";
    private string _memoryUsageText = "--";
    private string _memoryDetailText = "占用率 --";
    private string _statusText = "采集中";
    private string _statusDetailText = "正在初始化硬件监控。";
    private string _lastUpdatedText = "等待首个采样结果...";
    private string _cpuTrendSummaryText = "近 60 秒";
    private string _networkTrendSummaryText = "近 60 秒";
    private string _cpuAlertThresholdText = "处理器提醒温度：85 C";
    private string _gpuAlertThresholdText = "显卡提醒温度：85 C";
    private string _settingsPathText = string.Empty;
    private string _historyPathText = string.Empty;
    private string _runAtStartupStatusText = "未启用开机自启动。";
    private string _traySummaryText = "电脑监控";
    private string _historySummaryText = "暂无历史数据";
    private string _historyDetailText = "开始采样后会在这里显示最近 24 小时概览。";
    private PointCollection _cpuHistoryPoints = [];
    private PointCollection _networkHistoryPoints = [];
    private bool _alertsEnabled;
    private bool _launchToTrayEnabled;
    private bool _runAtStartupEnabled;
    private double _cpuAlertThresholdCelsius;
    private double _gpuAlertThresholdCelsius;
    private bool _cpuAlertActive;
    private bool _gpuAlertActive;

    public MainWindowViewModel()
    {
        _settingsService = new SettingsService();
        _startupService = new StartupService();
        _historyService = new HistoryService();
        _settings = _settingsService.Load();
        _historyRecords = _historyService.LoadRecent(TimeSpan.FromHours(24)).ToList();
        _hardwareMonitorService = new HardwareMonitorService();
        _alertsEnabled = _settings.AlertsEnabled;
        _launchToTrayEnabled = _settings.LaunchToTrayEnabled;
        _runAtStartupEnabled = _settings.RunAtStartupEnabled;
        _cpuAlertThresholdCelsius = _settings.CpuAlertThresholdCelsius;
        _gpuAlertThresholdCelsius = _settings.GpuAlertThresholdCelsius;
        _cpuAlertThresholdText = BuildThresholdLabel("CPU", _cpuAlertThresholdCelsius);
        _gpuAlertThresholdText = BuildThresholdLabel("GPU", _gpuAlertThresholdCelsius);
        _settingsPathText = _settingsService.GetSettingsPath();
        _historyPathText = _historyService.GetHistoryPath();
        SyncStartupSetting();
        UpdateHistorySummary();
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _timer.Tick += OnTimerTick;
        _timer.Start();

        RefreshIntervalText = "1 秒";
        UpdateSnapshot(_hardwareMonitorService.Capture());
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler<TemperatureAlertEventArgs>? AlertRaised;

    public string CpuUsageText
    {
        get => _cpuUsageText;
        private set => SetField(ref _cpuUsageText, value);
    }

    public string CpuTemperatureText
    {
        get => _cpuTemperatureText;
        private set => SetField(ref _cpuTemperatureText, value);
    }

    public string CpuFrequencyText
    {
        get => _cpuFrequencyText;
        private set => SetField(ref _cpuFrequencyText, value);
    }

    public string GpuUsageText
    {
        get => _gpuUsageText;
        private set => SetField(ref _gpuUsageText, value);
    }

    public string GpuTemperatureText
    {
        get => _gpuTemperatureText;
        private set => SetField(ref _gpuTemperatureText, value);
    }

    public string GpuMemoryText
    {
        get => _gpuMemoryText;
        private set => SetField(ref _gpuMemoryText, value);
    }

    public string DownloadSpeedText
    {
        get => _downloadSpeedText;
        private set => SetField(ref _downloadSpeedText, value);
    }

    public string UploadSpeedText
    {
        get => _uploadSpeedText;
        private set => SetField(ref _uploadSpeedText, value);
    }

    public string NetworkAdapterText
    {
        get => _networkAdapterText;
        private set => SetField(ref _networkAdapterText, value);
    }

    public string TotalTransferredText
    {
        get => _totalTransferredText;
        private set => SetField(ref _totalTransferredText, value);
    }

    public string MemoryUsageText
    {
        get => _memoryUsageText;
        private set => SetField(ref _memoryUsageText, value);
    }

    public string MemoryDetailText
    {
        get => _memoryDetailText;
        private set => SetField(ref _memoryDetailText, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetField(ref _statusText, value);
    }

    public string StatusDetailText
    {
        get => _statusDetailText;
        private set => SetField(ref _statusDetailText, value);
    }

    public string LastUpdatedText
    {
        get => _lastUpdatedText;
        private set => SetField(ref _lastUpdatedText, value);
    }

    public string RefreshIntervalText { get; }

    public bool AlertsEnabled
    {
        get => _alertsEnabled;
        set
        {
            if (!SetField(ref _alertsEnabled, value))
            {
                return;
            }

            _settings.AlertsEnabled = value;
            SaveSettings();
        }
    }

    public bool LaunchToTrayEnabled
    {
        get => _launchToTrayEnabled;
        set
        {
            if (!SetField(ref _launchToTrayEnabled, value))
            {
                return;
            }

            _settings.LaunchToTrayEnabled = value;
            SaveSettings();
        }
    }

    public bool RunAtStartupEnabled
    {
        get => _runAtStartupEnabled;
        set
        {
            if (!SetField(ref _runAtStartupEnabled, value))
            {
                return;
            }

            _settings.RunAtStartupEnabled = value;
            ApplyStartupSetting(value);
            SaveSettings();
        }
    }

    public double CpuAlertThresholdCelsius
    {
        get => _cpuAlertThresholdCelsius;
        set
        {
            var roundedValue = Math.Round(value);
            if (!SetField(ref _cpuAlertThresholdCelsius, roundedValue))
            {
                return;
            }

            CpuAlertThresholdText = BuildThresholdLabel("CPU", roundedValue);
            _settings.CpuAlertThresholdCelsius = roundedValue;
            SaveSettings();
        }
    }

    public double GpuAlertThresholdCelsius
    {
        get => _gpuAlertThresholdCelsius;
        set
        {
            var roundedValue = Math.Round(value);
            if (!SetField(ref _gpuAlertThresholdCelsius, roundedValue))
            {
                return;
            }

            GpuAlertThresholdText = BuildThresholdLabel("GPU", roundedValue);
            _settings.GpuAlertThresholdCelsius = roundedValue;
            SaveSettings();
        }
    }

    public string CpuTrendSummaryText
    {
        get => _cpuTrendSummaryText;
        private set => SetField(ref _cpuTrendSummaryText, value);
    }

    public string NetworkTrendSummaryText
    {
        get => _networkTrendSummaryText;
        private set => SetField(ref _networkTrendSummaryText, value);
    }

    public PointCollection CpuHistoryPoints
    {
        get => _cpuHistoryPoints;
        private set => SetField(ref _cpuHistoryPoints, value);
    }

    public PointCollection NetworkHistoryPoints
    {
        get => _networkHistoryPoints;
        private set => SetField(ref _networkHistoryPoints, value);
    }

    public string CpuAlertThresholdText
    {
        get => _cpuAlertThresholdText;
        private set => SetField(ref _cpuAlertThresholdText, value);
    }

    public string GpuAlertThresholdText
    {
        get => _gpuAlertThresholdText;
        private set => SetField(ref _gpuAlertThresholdText, value);
    }

    public string SettingsPathText
    {
        get => _settingsPathText;
        private set => SetField(ref _settingsPathText, value);
    }

    public string HistoryPathText
    {
        get => _historyPathText;
        private set => SetField(ref _historyPathText, value);
    }

    public string RunAtStartupStatusText
    {
        get => _runAtStartupStatusText;
        private set => SetField(ref _runAtStartupStatusText, value);
    }

    public string TraySummaryText
    {
        get => _traySummaryText;
        private set => SetField(ref _traySummaryText, value);
    }

    public string HistorySummaryText
    {
        get => _historySummaryText;
        private set => SetField(ref _historySummaryText, value);
    }

    public string HistoryDetailText
    {
        get => _historyDetailText;
        private set => SetField(ref _historyDetailText, value);
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
        _hardwareMonitorService.Dispose();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        UpdateSnapshot(_hardwareMonitorService.Capture());
    }

    private void UpdateSnapshot(SystemSnapshot snapshot)
    {
        CpuUsageText = $"{snapshot.CpuUsagePercent:F1}%";
        CpuTemperatureText = $"温度 {FormatTemperature(snapshot.CpuTemperatureCelsius)}";
        CpuFrequencyText = $"频率 {FormatFrequency(snapshot.CpuFrequencyMhz)}";
        GpuUsageText = $"{snapshot.GpuUsagePercent:F1}%";
        GpuTemperatureText = $"温度 {FormatTemperature(snapshot.GpuTemperatureCelsius)}";
        GpuMemoryText = $"显存 {FormatMegabytes(snapshot.GpuMemoryUsedMb)}";
        DownloadSpeedText = FormatSpeed(snapshot.DownloadBytesPerSecond);
        UploadSpeedText = $"上传 {FormatSpeed(snapshot.UploadBytesPerSecond)}";
        NetworkAdapterText = $"网卡 {snapshot.NetworkAdapterName}";
        TotalTransferredText =
            $"累计下载 {FormatBytes(snapshot.TotalDownloadedBytes)}，上传 {FormatBytes(snapshot.TotalUploadedBytes)}";
        MemoryUsageText = $"{snapshot.MemoryUsedGb:F1} / {snapshot.MemoryTotalGb:F1} GB";
        MemoryDetailText = $"占用率 {snapshot.MemoryUsedGb / snapshot.MemoryTotalGb:P0}";
        StatusText = snapshot.Status;
        StatusDetailText = snapshot.StatusDetail;
        LastUpdatedText = $"更新于 {snapshot.Timestamp:yyyy-MM-dd HH:mm:ss}";
        TraySummaryText =
            BuildTraySummary(snapshot.CpuUsagePercent, snapshot.CpuTemperatureCelsius, snapshot.DownloadBytesPerSecond);
        AppendHistory(snapshot);

        EvaluateAlerts(snapshot);
        EnqueueHistory(_cpuHistory, snapshot.CpuUsagePercent);
        EnqueueHistory(_networkHistory, snapshot.DownloadBytesPerSecond / 1024d / 1024d);

        CpuHistoryPoints = BuildHistoryPoints(_cpuHistory, 100);
        NetworkHistoryPoints = BuildHistoryPoints(_networkHistory, GetHistoryUpperBound(_networkHistory));
        CpuTrendSummaryText = $"峰值 {(_cpuHistory.Count > 0 ? _cpuHistory.Max() : 0):F1}%";
        NetworkTrendSummaryText = $"峰值 {(_networkHistory.Count > 0 ? _networkHistory.Max() : 0):F2} MB/s";
    }

    private static string FormatTemperature(double? value)
    {
        return value.HasValue ? $"{value.Value:F1} C" : "暂无";
    }

    private static string FormatFrequency(double? value)
    {
        return value.HasValue ? $"{value.Value:F0} MHz" : "暂无";
    }

    private static string FormatMegabytes(double? value)
    {
        return value.HasValue ? $"{value.Value:F0} MB" : "暂无";
    }

    private static string FormatSpeed(double bytesPerSecond)
    {
        if (bytesPerSecond >= 1024 * 1024)
        {
            return $"{bytesPerSecond / 1024 / 1024:F2} MB/s";
        }

        if (bytesPerSecond >= 1024)
        {
            return $"{bytesPerSecond / 1024:F1} KB/s";
        }

        return $"{bytesPerSecond:F0} B/s";
    }

    private static string FormatBytes(double bytes)
    {
        if (bytes >= 1024 * 1024 * 1024)
        {
            return $"{bytes / 1024 / 1024 / 1024:F2} GB";
        }

        if (bytes >= 1024 * 1024)
        {
            return $"{bytes / 1024 / 1024:F2} MB";
        }

        return $"{bytes / 1024:F0} KB";
    }

    private void EvaluateAlerts(SystemSnapshot snapshot)
    {
        if (!AlertsEnabled)
        {
            _cpuAlertActive = false;
            _gpuAlertActive = false;
            return;
        }

        EvaluateTemperatureAlert("CPU", snapshot.CpuTemperatureCelsius, CpuAlertThresholdCelsius, ref _cpuAlertActive);
        EvaluateTemperatureAlert("GPU", snapshot.GpuTemperatureCelsius, GpuAlertThresholdCelsius, ref _gpuAlertActive);
    }

    private void EvaluateTemperatureAlert(string source, double? temperature, double thresholdCelsius, ref bool alertActive)
    {
        if (!temperature.HasValue)
        {
            return;
        }

        if (!alertActive && temperature.Value >= thresholdCelsius)
        {
            alertActive = true;
            AlertRaised?.Invoke(this, new TemperatureAlertEventArgs(source, temperature.Value, thresholdCelsius));
            return;
        }

        if (alertActive && temperature.Value <= thresholdCelsius - AlertResetDeltaCelsius)
        {
            alertActive = false;
        }
    }

    private static void EnqueueHistory(Queue<double> history, double value)
    {
        history.Enqueue(Math.Max(0, value));
        while (history.Count > HistoryCapacity)
        {
            history.Dequeue();
        }
    }

    private static double GetHistoryUpperBound(IEnumerable<double> history)
    {
        var max = history.DefaultIfEmpty(0).Max();
        return max <= 0 ? 1 : max * 1.1;
    }

    private static PointCollection BuildHistoryPoints(IEnumerable<double> history, double upperBound)
    {
        var values = history.ToArray();
        if (values.Length == 0)
        {
            return [];
        }

        var safeUpperBound = upperBound <= 0 ? 1 : upperBound;
        var stepX = values.Length == 1 ? ChartWidth : ChartWidth / (values.Length - 1d);
        var points = new PointCollection(values.Length);

        for (var i = 0; i < values.Length; i++)
        {
            var x = i * stepX;
            var normalized = Math.Min(values[i] / safeUpperBound, 1);
            var y = ChartHeight - (normalized * ChartHeight);
            points.Add(new System.Windows.Point(x, y));
        }

        return points;
    }

    private static string BuildThresholdLabel(string source, double value)
    {
        return $"{source}提醒温度：{value:F0} C";
    }

    private void AppendHistory(SystemSnapshot snapshot)
    {
        _historyService.Append(snapshot);
        _historyRecords.Add(new HistoryRecord
        {
            Timestamp = snapshot.Timestamp,
            CpuUsagePercent = snapshot.CpuUsagePercent,
            CpuTemperatureCelsius = snapshot.CpuTemperatureCelsius,
            DownloadBytesPerSecond = snapshot.DownloadBytesPerSecond,
            UploadBytesPerSecond = snapshot.UploadBytesPerSecond,
            MemoryUsedGb = snapshot.MemoryUsedGb
        });

        var cutoff = DateTime.Now - TimeSpan.FromHours(24);
        _historyRecords.RemoveAll(item => item.Timestamp < cutoff);
        UpdateHistorySummary();
    }

    private void UpdateHistorySummary()
    {
        if (_historyRecords.Count == 0)
        {
            HistorySummaryText = "暂无历史数据";
            HistoryDetailText = "开始采样后会在这里显示最近 24 小时概览。";
            return;
        }

        var avgCpu = _historyRecords.Average(item => item.CpuUsagePercent);
        var peakCpu = _historyRecords.Max(item => item.CpuUsagePercent);
        var peakDownload = _historyRecords.Max(item => item.DownloadBytesPerSecond);
        var avgMemory = _historyRecords.Average(item => item.MemoryUsedGb);
        var peakCpuTemp = _historyRecords
            .Where(item => item.CpuTemperatureCelsius.HasValue)
            .Select(item => item.CpuTemperatureCelsius!.Value)
            .DefaultIfEmpty()
            .Max();

        HistorySummaryText = $"平均占用 {avgCpu:F1}% | 峰值占用 {peakCpu:F1}%";
        HistoryDetailText =
            $"下载峰值 {FormatSpeed(peakDownload)}，平均内存 {avgMemory:F1} GB，处理器峰值温度 {peakCpuTemp:F1} C";
    }

    private void SyncStartupSetting()
    {
        var registered = _startupService.IsEnabled();
        if (registered != _runAtStartupEnabled)
        {
            _runAtStartupEnabled = registered;
            _settings.RunAtStartupEnabled = registered;
            SaveSettings();
        }

        RunAtStartupStatusText = registered
            ? "已为当前用户启用开机自启动。"
            : "未启用开机自启动。";
    }

    private void ApplyStartupSetting(bool enabled)
    {
        var executablePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            executablePath = Process.GetCurrentProcess().MainModule?.FileName;
        }

        if (string.IsNullOrWhiteSpace(executablePath))
        {
            RunAtStartupStatusText = "无法确定程序路径，未能设置开机自启动。";
            return;
        }

        _startupService.SetEnabled(enabled, executablePath);
        RunAtStartupStatusText = enabled
            ? "已为当前用户启用开机自启动。"
            : "未启用开机自启动。";
    }

    private static string BuildTraySummary(double cpuUsagePercent, double? cpuTempCelsius, double downloadBytesPerSecond)
    {
        var cpuTempText = cpuTempCelsius.HasValue ? $"{cpuTempCelsius.Value:F0}C" : "暂无";
        var networkText = downloadBytesPerSecond >= 1024 * 1024
            ? $"{downloadBytesPerSecond / 1024 / 1024:F1}MB/s"
            : $"{downloadBytesPerSecond / 1024:F0}KB/s";

        var summary = $"电脑监控 | 处理器 {cpuUsagePercent:F0}% | {cpuTempText} | 下载 {networkText}";
        return summary.Length <= 63 ? summary : summary[..63];
    }

    private void SaveSettings()
    {
        _settingsService.Save(_settings);
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}
