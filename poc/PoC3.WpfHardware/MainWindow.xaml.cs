using System.Diagnostics;
using System.Windows;
using System.Windows.Input;

namespace PoC3.WpfHardware;

public partial class MainWindow : Window
{
    private readonly PosDisplayState _state;
    private readonly Action _refreshDisplays;
    private readonly Action _togglePreview;
    private readonly ScannerInputCoordinator _scanner = new(50);
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    public MainWindow(PosDisplayState state, Action refreshDisplays, Action togglePreview)
    {
        InitializeComponent();
        _state = state;
        _refreshDisplays = refreshDisplays;
        _togglePreview = togglePreview;
        DataContext = _state;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        LoadPrinters();
        FocusScannerBox();
    }

    private void LoadPrinters()
    {
        var printers = WindowsRawPrinterService.ListWindowsPrinters();
        PrinterComboBox.ItemsSource = printers;
        PrinterComboBox.SelectedItem = printers.FirstOrDefault(p => p.IsDefault) ?? printers.FirstOrDefault();
        AppendLog($"枚举 Windows 打印队列完成，共 {printers.Count} 个。默认：{WindowsRawPrinterService.GetDefaultPrinterName() ?? "(无)"}");
    }

    private void FocusScannerBox()
    {
        ScanTextBox.Focus();
        Keyboard.Focus(ScanTextBox);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            ScanTextBox.Clear();
            _scanner.Reset();
            FocusScannerBox();
            AppendLog("Esc：已重置扫码缓冲并回焦扫码框。");
            e.Handled = true;
            return;
        }

        // 若焦点不在扫码框（例如操作按钮区），仍允许全局扫码枪 50ms 缓冲捕获
        if (!ScanTextBox.IsKeyboardFocusWithin)
        {
            bool isEnter = e.Key == Key.Enter || e.Key == Key.Return;
            char? ch = KeyToChar(e.Key);
            var action = _scanner.ProcessKey(ch, isEnter, targetTextBoxHasText: false, _clock.ElapsedMilliseconds);
            if (action.Kind == ScannerEnterResultKind.BarcodeScanned && action.Barcode is not null)
            {
                _state.AddOrIncrementSampleItem($"扫码[{action.Barcode}]", 9.90m);
                AppendLog($"全局扫码加购：{action.Barcode}");
                e.Handled = true;
                return;
            }
            if (action.Kind == ScannerEnterResultKind.ConfirmCheckout)
            {
                _state.OpenCheckout();
                AppendLog("全局空缓冲回车：打开结算确认。");
                e.Handled = true;
                return;
            }
        }

        // 购物车快捷键：↑/↓ 选行，+/- 改数量，空格结算
        if (e.Key == Key.Up && _state.CartLines.Count > 0)
        {
            _state.SelectedIndex = Math.Max(0, _state.SelectedIndex - 1);
            e.Handled = true;
        }
        else if (e.Key == Key.Down && _state.CartLines.Count > 0)
        {
            _state.SelectedIndex = Math.Min(_state.CartLines.Count - 1, _state.SelectedIndex + 1);
            e.Handled = true;
        }
        else if ((e.Key == Key.Add || e.Key == Key.OemPlus) && string.IsNullOrEmpty(ScanTextBox.Text))
        {
            _state.AdjustSelectedQuantity(1);
            e.Handled = true;
        }
        else if ((e.Key == Key.Subtract || e.Key == Key.OemMinus) && string.IsNullOrEmpty(ScanTextBox.Text))
        {
            _state.AdjustSelectedQuantity(-1);
            e.Handled = true;
        }
        else if (e.Key == Key.Space && string.IsNullOrEmpty(ScanTextBox.Text))
        {
            _state.OpenCheckout();
            AppendLog("空格键：触发结算确认视图。");
            e.Handled = true;
        }
    }

    private void ScanTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Return) return;
        string code = ScanTextBox.Text.Trim();
        ScanTextBox.Clear();
        if (code.Length > 0)
        {
            _state.AddOrIncrementSampleItem($"扫码[{code}]", 15.00m);
            AppendLog($"扫码框加购：{code}");
        }
        else
        {
            _state.OpenCheckout();
            AppendLog("扫码框空回车：进入结算确认。");
        }
        e.Handled = true;
    }

    private static char? KeyToChar(Key key)
    {
        if (key >= Key.D0 && key <= Key.D9) return (char)('0' + (key - Key.D0));
        if (key >= Key.NumPad0 && key <= Key.NumPad9) return (char)('0' + (key - Key.NumPad0));
        if (key >= Key.A && key <= Key.Z) return (char)('A' + (key - Key.A));
        return null;
    }

    private void BtnRefreshDisplays_Click(object sender, RoutedEventArgs e) => _refreshDisplays();
    private void BtnToggleCustomerPreview_Click(object sender, RoutedEventArgs e) => _togglePreview();
    private void BtnAddSampleA_Click(object sender, RoutedEventArgs e) { _state.AddOrIncrementSampleItem("示例商品A", 12.50m); FocusScannerBox(); }
    private void BtnCashPay_Click(object sender, RoutedEventArgs e) { _state.CompleteCashPayment(50.00m); FocusScannerBox(); }
    private void BtnReset_Click(object sender, RoutedEventArgs e) { _state.ResetToIdle(); FocusScannerBox(); }
    private void BtnRefreshPrinters_Click(object sender, RoutedEventArgs e) => LoadPrinters();

    private void BtnPrintSample_Click(object sender, RoutedEventArgs e)
    {
        if (PrinterComboBox.SelectedItem is not WindowsPrinterSummary printer)
        {
            AppendLog("未选择打印队列。");
            return;
        }
        try
        {
            byte[] payload = WindowsRawPrinterService.BuildSampleReceiptBytes("万象收银系统", $"POC-{DateTime.Now:HHmmss}", _state.FinalPayAmount > 0 ? _state.FinalPayAmount : 12.50m, openDrawer: true);
            int written = WindowsRawPrinterService.SendRawBytes(printer.Name, payload);
            AppendLog($"已向 [{printer.Name}] 发送 RAW ESC/POS 测试小票（{written}/{payload.Length} 字节）。");
        }
        catch (Exception ex)
        {
            AppendLog($"打印失败：{ex.Message}");
        }
        FocusScannerBox();
    }

    private void BtnOpenDrawer_Click(object sender, RoutedEventArgs e)
    {
        if (PrinterComboBox.SelectedItem is not WindowsPrinterSummary printer)
        {
            AppendLog("未选择打印队列。");
            return;
        }
        try
        {
            byte[] payload = WindowsRawPrinterService.BuildOpenCashDrawerOnlyBytes();
            int written = WindowsRawPrinterService.SendRawBytes(printer.Name, payload, "WanxiangPOS-PoC3-Drawer");
            AppendLog($"已向 [{printer.Name}] 发送开钱箱指令 ESC p（{written}/{payload.Length} 字节）。");
        }
        catch (Exception ex)
        {
            AppendLog($"开钱箱失败：{ex.Message}");
        }
        FocusScannerBox();
    }

    private void AppendLog(string msg)
    {
        LogTextBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}{Environment.NewLine}");
        LogTextBox.ScrollToEnd();
    }
}
