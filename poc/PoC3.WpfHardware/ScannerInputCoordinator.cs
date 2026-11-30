using System.Text;

namespace PoC3.WpfHardware;

public enum ScannerEnterResultKind
{
    None,
    BarcodeScanned,
    ConfirmCheckout
}

public sealed record ScannerAction(ScannerEnterResultKind Kind, string? Barcode = null);

/// <summary>
/// 兼容旧版 useScanner.js 键盘模拟扫码逻辑：
/// 按键间隔 <= 50ms 归为扫码枪高速输入缓冲；> 50ms 视为人工输入并清空扫码缓冲；
/// Enter 时若缓冲长度 > 3 触发扫码加购，若缓冲为空则触发确认/结算语义。
/// </summary>
public sealed class ScannerInputCoordinator
{
    private readonly StringBuilder _buffer = new();
    private long _lastKeyTimestampMs = -1;
    public int MaxInterKeyDelayMs { get; }

    public ScannerInputCoordinator(int maxInterKeyDelayMs = 50)
    {
        MaxInterKeyDelayMs = maxInterKeyDelayMs;
    }

    public ScannerAction ProcessKey(
        char? printableChar,
        bool isEnter,
        bool targetTextBoxHasText,
        long nowMs)
    {
        if (targetTextBoxHasText)
        {
            // 当扫码输入框已有人工输入文字时，交由输入框自带 Enter/编辑逻辑处理
            _buffer.Clear();
            _lastKeyTimestampMs = nowMs;
            return new ScannerAction(ScannerEnterResultKind.None);
        }

        if (_lastKeyTimestampMs >= 0 && (nowMs - _lastKeyTimestampMs) > MaxInterKeyDelayMs)
        {
            _buffer.Clear();
        }
        _lastKeyTimestampMs = nowMs;

        if (isEnter)
        {
            if (_buffer.Length > 3)
            {
                string code = _buffer.ToString();
                _buffer.Clear();
                return new ScannerAction(ScannerEnterResultKind.BarcodeScanned, code);
            }

            _buffer.Clear();
            return new ScannerAction(ScannerEnterResultKind.ConfirmCheckout);
        }

        if (printableChar.HasValue && !char.IsControl(printableChar.Value))
        {
            _buffer.Append(printableChar.Value);
        }

        return new ScannerAction(ScannerEnterResultKind.None);
    }

    public void Reset()
    {
        _buffer.Clear();
        _lastKeyTimestampMs = -1;
    }
}
