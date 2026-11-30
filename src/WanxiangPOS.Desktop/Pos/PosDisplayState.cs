using CommunityToolkit.Mvvm.ComponentModel;

namespace WanxiangPOS.Desktop.Pos;

/// <summary>
/// 进程内主副屏共享状态模型：MainWindow 与 CustomerDisplayWindow 绑定同一实例，不走本地网络端口。
/// </summary>
public sealed partial class PosDisplayState : ObservableObject
{
    [ObservableProperty]
    private string _storeName = "万象门店";

    [ObservableProperty]
    private string _storeCode = "store-01";

    [ObservableProperty]
    private string _environmentName = "Production";

    [ObservableProperty]
    private string _databasePath = string.Empty;

    [ObservableProperty]
    private string _backupDirectory = string.Empty;

    [ObservableProperty]
    private string _logsDirectory = string.Empty;

    [ObservableProperty]
    private string _journalMode = string.Empty;

    [ObservableProperty]
    private int _synchronousMode;

    [ObservableProperty]
    private string _currentMigration = string.Empty;

    [ObservableProperty]
    private bool _hasSecondaryDisplay;

    [ObservableProperty]
    private string _displayTopologySummary = "正在探测显示拓扑...";

    [ObservableProperty]
    private bool _isManualPreviewOpen;

    [ObservableProperty]
    private int _schedulerTickCount;

    [ObservableProperty]
    private string _lastHeartbeatText = "尚未触发";

    [ObservableProperty]
    private string _statusBanner = "运行底座已就绪";

    public string CustomerGreeting => $"欢迎光临 {StoreName}";

    partial void OnStoreNameChanged(string value)
    {
        OnPropertyChanged(nameof(CustomerGreeting));
    }
}
