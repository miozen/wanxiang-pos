using System.Windows;
using WanxiangPOS.Application.Abstractions;
using WanxiangPOS.Desktop.Pos;

namespace WanxiangPOS.Desktop;

public partial class MainWindow : Window
{
    private readonly PosDisplayState _displayState;
    private readonly IBackupService _backupService;
    private readonly Action _refreshDisplay;
    private readonly Action _toggleCustomerPreview;

    public MainWindow(
        PosDisplayState displayState,
        IBackupService backupService,
        Action refreshDisplay,
        Action toggleCustomerPreview)
    {
        InitializeComponent();
        _displayState = displayState;
        _backupService = backupService;
        _refreshDisplay = refreshDisplay;
        _toggleCustomerPreview = toggleCustomerPreview;
        DataContext = _displayState;
    }

    private void OnRefreshMonitorClick(object sender, RoutedEventArgs e)
    {
        _refreshDisplay();
    }

    private void OnToggleCustomerPreviewClick(object sender, RoutedEventArgs e)
    {
        _toggleCustomerPreview();
    }

    private async void OnCreateBackupClick(object sender, RoutedEventArgs e)
    {
        CreateBackupButton.IsEnabled = false;
        try
        {
            var result = await _backupService.CreateBackupAsync(kind: "Manual");
            ActionStatusText.Text = $"热备成功：{result.ArchivePath}（包含 {result.Manifest.Files.Count} 个校验文件）";
        }
        catch (Exception ex)
        {
            ActionStatusText.Text = $"热备失败：{ex.Message}";
        }
        finally
        {
            CreateBackupButton.IsEnabled = true;
        }
    }
}
