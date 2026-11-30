using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace PoC3.WpfHardware;

public partial class App : System.Windows.Application
{
    private readonly PosDisplayState _displayState = new();
    private MainWindow? _mainWindow;
    private CustomerDisplayWindow? _customerWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string? smokeOutPath = null;
        for (int i = 0; i < e.Args.Length - 1; i++)
        {
            if (e.Args[i] == "--smoke-exit")
            {
                smokeOutPath = e.Args[i + 1];
                break;
            }
        }

        _mainWindow = new MainWindow(_displayState, RefreshCustomerDisplayWindow, ToggleCustomerDisplayPreview);
        MainWindow = _mainWindow;

        RefreshCustomerDisplayWindow();
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        if (!string.IsNullOrWhiteSpace(smokeOutPath))
        {
            _mainWindow.Show();
            _displayState.AddOrIncrementSampleItem("冒烟测试商品", 12.50m);
            _displayState.OpenCheckout();
            _displayState.CompleteCashPayment(20.00m);

            var monitors = MonitorLayoutService.GetMonitors();
            var printers = WindowsRawPrinterService.ListWindowsPrinters();
            var receiptBytes = WindowsRawPrinterService.BuildSampleReceiptBytes("万象收银系统PoC", "SMOKE-001", 12.50m, true);

            var smokeReport = new
            {
                StartedAt = DateTime.Now.ToString("O"),
                MonitorCount = monitors.Count,
                HasSecondaryMonitor = _displayState.HasSecondaryDisplay,
                PrinterCount = printers.Count,
                DefaultPrinter = WindowsRawPrinterService.GetDefaultPrinterName(),
                SampleReceiptBytes = receiptBytes.Length,
                StateMode = _displayState.Mode.ToString(),
                ChangeAmount = _displayState.ChangeAmount
            };

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(smokeOutPath))!);
            File.WriteAllText(smokeOutPath, JsonSerializer.Serialize(smokeReport, new JsonSerializerOptions { WriteIndented = true }));
            Shutdown(0);
            return;
        }

        _mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        base.OnExit(e);
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.InvokeAsync(RefreshCustomerDisplayWindow);
    }

    private void RefreshCustomerDisplayWindow()
    {
        var monitors = MonitorLayoutService.GetMonitors();
        var secondary = MonitorLayoutService.SelectSecondaryMonitor(monitors);
        _displayState.HasSecondaryDisplay = secondary is not null;
        _displayState.DisplayTopologySummary = secondary is not null
            ? $"检测到 {monitors.Count} 块屏幕；副屏已定位至 {secondary.DeviceName} ({secondary.WidthPx}x{secondary.HeightPx})"
            : $"检测到 {monitors.Count} 块屏幕；未接入副屏，已启用单屏安全降级";

        if (secondary is not null)
        {
            EnsureCustomerWindowOnMonitor(secondary);
        }
        else if (_customerWindow is not null && !_customerWindow.IsManualPreview)
        {
            _customerWindow.Close();
            _customerWindow = null;
        }
    }

    private void ToggleCustomerDisplayPreview()
    {
        if (_customerWindow is not null)
        {
            _customerWindow.Close();
            _customerWindow = null;
            return;
        }

        var monitors = MonitorLayoutService.GetMonitors();
        var secondary = MonitorLayoutService.SelectSecondaryMonitor(monitors);
        if (secondary is not null)
        {
            EnsureCustomerWindowOnMonitor(secondary);
        }
        else
        {
            // 单屏下允许手动打开预览窗，便于人工验收客显状态同步
            _customerWindow = new CustomerDisplayWindow(_displayState, isManualPreview: true)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Width = 680,
                Height = 460
            };
            _customerWindow.Closed += (_, _) => _customerWindow = null;
            _customerWindow.Show();
        }
    }

    private void EnsureCustomerWindowOnMonitor(MonitorBounds target)
    {
        if (_customerWindow is null)
        {
            _customerWindow = new CustomerDisplayWindow(_displayState, isManualPreview: false);
            _customerWindow.Closed += (_, _) => _customerWindow = null;
        }

        _customerWindow.WindowState = WindowState.Normal;
        _customerWindow.WindowStyle = WindowStyle.None;
        _customerWindow.ResizeMode = ResizeMode.NoResize;
        _customerWindow.Topmost = true;

        // 先显示以获取 PresentationSource 进行物理像素到 WPF DIPs 的 DPI 换算
        if (!_customerWindow.IsVisible)
        {
            _customerWindow.Left = target.LeftPx;
            _customerWindow.Top = target.TopPx;
            _customerWindow.Show();
        }

        var source = PresentationSource.FromVisual(_customerWindow);
        Matrix transform = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        Point topLeft = transform.Transform(new Point(target.LeftPx, target.TopPx));
        Point bottomRight = transform.Transform(new Point(target.LeftPx + target.WidthPx, target.TopPx + target.HeightPx));

        _customerWindow.Left = topLeft.X;
        _customerWindow.Top = topLeft.Y;
        _customerWindow.Width = Math.Max(320, bottomRight.X - topLeft.X);
        _customerWindow.Height = Math.Max(240, bottomRight.Y - topLeft.Y);
    }
}
