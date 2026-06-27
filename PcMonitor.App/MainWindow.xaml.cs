using System.ComponentModel;
using System.Windows;
using PcMonitor.App.Models;
using PcMonitor.App.ViewModels;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace PcMonitor.App;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly Forms.NotifyIcon _notifyIcon;
    private bool _isExitRequested;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainWindowViewModel();
        DataContext = _viewModel;

        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "电脑监控",
            Visible = true,
            Icon = Drawing.SystemIcons.Application,
            ContextMenuStrip = BuildTrayMenu()
        };
        _notifyIcon.DoubleClick += (_, _) => RestoreFromTray();

        StateChanged += OnWindowStateChanged;
        Loaded += OnLoaded;
        _viewModel.AlertRaised += OnAlertRaised;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        UpdateTrayText();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_isExitRequested)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        Loaded -= OnLoaded;
        StateChanged -= OnWindowStateChanged;
        _viewModel.AlertRaised -= OnAlertRaised;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _viewModel.Dispose();
        base.OnClosed(e);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_viewModel.LaunchToTrayEnabled)
        {
            HideToTray(showNotification: false);
        }
    }

    private Forms.ContextMenuStrip BuildTrayMenu()
    {
        var menu = new Forms.ContextMenuStrip();

        menu.Items.Add("打开主界面", null, (_, _) => RestoreFromTray());
        menu.Items.Add("退出", null, (_, _) => ExitApplication());

        return menu;
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized)
        {
            HideToTray();
        }
    }

    private void HideToTray(bool showNotification = true)
    {
        Hide();
        ShowInTaskbar = false;
        if (showNotification)
        {
            _notifyIcon.BalloonTipTitle = "电脑监控";
            _notifyIcon.BalloonTipText = "程序已最小化到托盘，监控仍在继续。";
            _notifyIcon.ShowBalloonTip(2000);
        }
    }

    private void RestoreFromTray()
    {
        Show();
        ShowInTaskbar = true;
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitApplication()
    {
        _isExitRequested = true;
        Close();
    }

    private void OnAlertRaised(object? sender, TemperatureAlertEventArgs e)
    {
        _notifyIcon.BalloonTipTitle = $"{e.Source}温度提醒";
        _notifyIcon.BalloonTipText = $"{e.Source}已达到 {e.TemperatureCelsius:F1} C，阈值为 {e.ThresholdCelsius:F0} C。";
        _notifyIcon.ShowBalloonTip(3000);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.TraySummaryText) or nameof(MainWindowViewModel.StatusText))
        {
            UpdateTrayText();
        }
    }

    private void UpdateTrayText()
    {
        _notifyIcon.Text = _viewModel.TraySummaryText;
    }
}
