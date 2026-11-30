using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace PoC3.WpfHardware;

public enum CustomerDisplayMode
{
    Idle,
    CashierUpdate,
    CheckoutOpen,
    PaySuccess
}

public sealed record DisplayCartLine(string GoodsName, decimal UnitPrice, int Quantity, decimal SubTotal);

/// <summary>
/// 进程内主副屏共享状态模型（无需 WebSocket 或本地 HTTP 服务）。
/// </summary>
public sealed class PosDisplayState : INotifyPropertyChanged
{
    private CustomerDisplayMode _mode = CustomerDisplayMode.Idle;
    private string _statusMessage = "欢迎光临 万象收银系统";
    private decimal _totalAmount;
    private decimal _finalPayAmount;
    private decimal _paidAmount;
    private decimal _changeAmount;
    private int _selectedIndex = -1;
    private bool _hasSecondaryDisplay;
    private string _displayTopologySummary = "未检测";

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<DisplayCartLine> CartLines { get; } = [];

    public CustomerDisplayMode Mode
    {
        get => _mode;
        set { if (_mode != value) { _mode = value; OnPropertyChanged(); } }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set { if (_statusMessage != value) { _statusMessage = value; OnPropertyChanged(); } }
    }

    public decimal TotalAmount
    {
        get => _totalAmount;
        set { if (_totalAmount != value) { _totalAmount = value; OnPropertyChanged(); } }
    }

    public decimal FinalPayAmount
    {
        get => _finalPayAmount;
        set { if (_finalPayAmount != value) { _finalPayAmount = value; OnPropertyChanged(); } }
    }

    public decimal PaidAmount
    {
        get => _paidAmount;
        set { if (_paidAmount != value) { _paidAmount = value; OnPropertyChanged(); } }
    }

    public decimal ChangeAmount
    {
        get => _changeAmount;
        set { if (_changeAmount != value) { _changeAmount = value; OnPropertyChanged(); } }
    }

    public int SelectedIndex
    {
        get => _selectedIndex;
        set { if (_selectedIndex != value) { _selectedIndex = value; OnPropertyChanged(); } }
    }

    public bool HasSecondaryDisplay
    {
        get => _hasSecondaryDisplay;
        set { if (_hasSecondaryDisplay != value) { _hasSecondaryDisplay = value; OnPropertyChanged(); } }
    }

    public string DisplayTopologySummary
    {
        get => _displayTopologySummary;
        set { if (_displayTopologySummary != value) { _displayTopologySummary = value; OnPropertyChanged(); } }
    }

    public void AddOrIncrementSampleItem(string name, decimal price)
    {
        int existingIdx = -1;
        for (int i = 0; i < CartLines.Count; i++)
        {
            if (CartLines[i].GoodsName == name) { existingIdx = i; break; }
        }

        if (existingIdx >= 0)
        {
            var old = CartLines[existingIdx];
            int newQty = old.Quantity + 1;
            CartLines[existingIdx] = new DisplayCartLine(old.GoodsName, old.UnitPrice, newQty, old.UnitPrice * newQty);
            SelectedIndex = existingIdx;
        }
        else
        {
            CartLines.Add(new DisplayCartLine(name, price, 1, price));
            SelectedIndex = CartLines.Count - 1;
        }

        Recalculate();
        Mode = CustomerDisplayMode.CashierUpdate;
        StatusMessage = $"已加购：{name}";
    }

    public void AdjustSelectedQuantity(int delta)
    {
        if (SelectedIndex < 0 || SelectedIndex >= CartLines.Count) return;
        var item = CartLines[SelectedIndex];
        int nextQty = item.Quantity + delta;
        if (nextQty <= 0)
        {
            CartLines.RemoveAt(SelectedIndex);
            SelectedIndex = CartLines.Count - 1;
        }
        else
        {
            CartLines[SelectedIndex] = item with { Quantity = nextQty, SubTotal = item.UnitPrice * nextQty };
        }
        Recalculate();
        Mode = CartLines.Count == 0 ? CustomerDisplayMode.Idle : CustomerDisplayMode.CashierUpdate;
    }

    public void OpenCheckout()
    {
        if (CartLines.Count == 0) return;
        Mode = CustomerDisplayMode.CheckoutOpen;
        StatusMessage = $"请核对金额：￥{FinalPayAmount:F2}";
    }

    public void CompleteCashPayment(decimal tendered)
    {
        if (CartLines.Count == 0) return;
        PaidAmount = tendered;
        ChangeAmount = tendered > FinalPayAmount ? tendered - FinalPayAmount : 0m;
        Mode = CustomerDisplayMode.PaySuccess;
        StatusMessage = $"支付成功！找零：￥{ChangeAmount:F2}";
    }

    public void ResetToIdle()
    {
        CartLines.Clear();
        TotalAmount = 0m;
        FinalPayAmount = 0m;
        PaidAmount = 0m;
        ChangeAmount = 0m;
        SelectedIndex = -1;
        Mode = CustomerDisplayMode.Idle;
        StatusMessage = "欢迎光临 万象收银系统";
    }

    private void Recalculate()
    {
        decimal sum = 0m;
        foreach (var line in CartLines) sum += line.SubTotal;
        TotalAmount = sum;
        FinalPayAmount = sum;
        PaidAmount = 0m;
        ChangeAmount = 0m;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
