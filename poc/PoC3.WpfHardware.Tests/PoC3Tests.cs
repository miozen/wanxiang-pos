using System.Text;
using PoC3.WpfHardware;
using Xunit;
using Xunit.Abstractions;

namespace PoC3.WpfHardware.Tests;

public sealed class PoC3Tests
{
    private readonly ITestOutputHelper _output;

    public PoC3Tests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void InProcessDisplayStateSyncsAllTransitionsAndPropertyNotifications()
    {
        var state = new PosDisplayState();
        var changedProps = new List<string?>();
        state.PropertyChanged += (_, e) => changedProps.Add(e.PropertyName);

        Assert.Equal(CustomerDisplayMode.Idle, state.Mode);

        state.AddOrIncrementSampleItem("商品A", 12.50m);
        state.AddOrIncrementSampleItem("商品A", 12.50m);
        state.AddOrIncrementSampleItem("商品B", 5.00m);

        Assert.Equal(CustomerDisplayMode.CashierUpdate, state.Mode);
        Assert.Equal(2, state.CartLines.Count);
        Assert.Equal(30.00m, state.TotalAmount);
        Assert.Equal(30.00m, state.FinalPayAmount);

        state.AdjustSelectedQuantity(-1); // 删除数量为1的商品B
        Assert.Single(state.CartLines);
        Assert.Equal(25.00m, state.FinalPayAmount);

        state.OpenCheckout();
        Assert.Equal(CustomerDisplayMode.CheckoutOpen, state.Mode);

        state.CompleteCashPayment(50.00m);
        Assert.Equal(CustomerDisplayMode.PaySuccess, state.Mode);
        Assert.Equal(50.00m, state.PaidAmount);
        Assert.Equal(25.00m, state.ChangeAmount);
        Assert.Contains(nameof(PosDisplayState.Mode), changedProps);
        Assert.Contains(nameof(PosDisplayState.ChangeAmount), changedProps);

        state.ResetToIdle();
        Assert.Equal(CustomerDisplayMode.Idle, state.Mode);
        Assert.Empty(state.CartLines);
        Assert.Equal(0m, state.FinalPayAmount);
    }

    [Fact]
    public void ScannerCoordinatorDistinguishesFastScannerBurstFromSlowHumanTypingAndEmptyEnter()
    {
        var scanner = new ScannerInputCoordinator(maxInterKeyDelayMs: 50);

        // 模拟扫码枪每隔 8ms 输入 "69012345" 后按 Enter
        long t = 1000;
        foreach (char ch in "69012345")
        {
            var step = scanner.ProcessKey(ch, isEnter: false, targetTextBoxHasText: false, nowMs: t);
            Assert.Equal(ScannerEnterResultKind.None, step.Kind);
            t += 8;
        }
        var scanResult = scanner.ProcessKey(null, isEnter: true, targetTextBoxHasText: false, nowMs: t);
        Assert.Equal(ScannerEnterResultKind.BarcodeScanned, scanResult.Kind);
        Assert.Equal("69012345", scanResult.Barcode);

        // 模拟人类慢速输入（间隔 120ms）后按 Enter：缓冲应被清空并判定为空缓冲结算触发
        scanner.ProcessKey('A', false, false, 2000);
        scanner.ProcessKey('B', false, false, 2120);
        var slowEnter = scanner.ProcessKey(null, true, false, 2240);
        Assert.Equal(ScannerEnterResultKind.ConfirmCheckout, slowEnter.Kind);

        // 输入框内已有文本时让位于输入框自身编辑逻辑
        var passthrough = scanner.ProcessKey(null, true, targetTextBoxHasText: true, nowMs: 3000);
        Assert.Equal(ScannerEnterResultKind.None, passthrough.Kind);
    }

    [Fact]
    public void MonitorTopologyDetectsMonitorsAndDegradesGracefullyWhenSingleMonitor()
    {
        var monitors = MonitorLayoutService.GetMonitors();
        Assert.NotEmpty(monitors);
        _output.WriteLine($"Detected {monitors.Count} monitor(s):");
        foreach (var m in monitors)
        {
            _output.WriteLine($"  {m.DeviceName} Primary={m.IsPrimary} Bounds=({m.LeftPx},{m.TopPx},{m.WidthPx}x{m.HeightPx})");
        }

        // 模拟单屏与双屏降级选择
        var single = new[] { new MonitorBounds("\\\\.\\DISPLAY1", true, 0, 0, 1920, 1080) };
        Assert.Null(MonitorLayoutService.SelectSecondaryMonitor(single));

        var dual = new[]
        {
            new MonitorBounds("\\\\.\\DISPLAY1", true, 0, 0, 1920, 1080),
            new MonitorBounds("\\\\.\\DISPLAY2", false, 1920, 0, 1280, 720)
        };
        var sec = MonitorLayoutService.SelectSecondaryMonitor(dual);
        Assert.NotNull(sec);
        Assert.Equal("\\\\.\\DISPLAY2", sec.DeviceName);
    }

    [Fact]
    public void WindowsPrintQueueEnumeratesAndEscPosBuilderProducesValidGbkAndDrawerCommands()
    {
        var printers = WindowsRawPrinterService.ListWindowsPrinters();
        _output.WriteLine($"Detected {printers.Count} Windows printer queue(s): {string.Join(", ", printers.Select(p => p.Name + (p.IsDefault ? "*" : "")))}");

        byte[] receipt = WindowsRawPrinterService.BuildSampleReceiptBytes("万象收银系统", "POC-001", 88.50m, openDrawer: true);
        // 校验 ESC @ 初始化、ESC p 开钱箱、切纸指令及 GBK 文本编码存在
        Assert.Equal(0x1B, receipt[0]);
        Assert.Equal(0x40, receipt[1]);
        Assert.Equal(0x1B, receipt[2]);
        Assert.Equal(0x70, receipt[3]);
        Assert.Equal(0x00, receipt[4]);
        Assert.Equal(0x19, receipt[5]);
        Assert.Equal(0xFA, receipt[6]);

        byte[] drawerOnly = WindowsRawPrinterService.BuildOpenCashDrawerOnlyBytes();
        Assert.Equal([0x1B, 0x40, 0x1B, 0x70, 0x00, 0x19, 0xFA], drawerOnly);

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        string gbkText = Encoding.GetEncoding("GBK").GetString(receipt);
        Assert.Contains("万象收银系统", gbkText);
        Assert.Contains("POC-001", gbkText);
        Assert.Contains("88.50", gbkText);
    }
}
