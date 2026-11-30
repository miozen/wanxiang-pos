using System.Windows;
using WanxiangPOS.Desktop.Pos;

namespace WanxiangPOS.Desktop;

public partial class CustomerDisplayWindow : Window
{
    public bool IsManualPreview { get; }

    public CustomerDisplayWindow(PosDisplayState displayState, bool isManualPreview)
    {
        InitializeComponent();
        IsManualPreview = isManualPreview;
        DataContext = displayState;
    }
}
