using System.Windows;

namespace PoC3.WpfHardware;

public partial class CustomerDisplayWindow : Window
{
    public bool IsManualPreview { get; }

    public CustomerDisplayWindow(PosDisplayState state, bool isManualPreview)
    {
        InitializeComponent();
        IsManualPreview = isManualPreview;
        DataContext = state;
    }
}
