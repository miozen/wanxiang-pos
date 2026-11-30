using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace PoC3.WpfHardware;

public sealed record WindowsPrinterSummary(string Name, bool IsDefault);

/// <summary>
/// 对齐旧版 PosPrinterService：通过 Windows 打印队列发送 GBK 编码 RAW ESC/POS 指令与开钱箱脉冲。
/// </summary>
public static class WindowsRawPrinterService
{
    static WindowsRawPrinterService()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static byte[] EscPosInit => [0x1B, 0x40];
    public static byte[] EscPosAlignCenter => [0x1B, 0x61, 0x01];
    public static byte[] EscPosAlignLeft => [0x1B, 0x61, 0x00];
    public static byte[] EscPosBoldOn => [0x1B, 0x45, 0x01];
    public static byte[] EscPosBoldOff => [0x1B, 0x45, 0x00];
    public static byte[] EscPosCutPaper => [0x1D, 0x56, 0x42, 0x00];
    /// <summary>ESC p m t1 t2 (Pin 2, 50ms on, 500ms off)</summary>
    public static byte[] EscPosOpenCashDrawer => [0x1B, 0x70, 0x00, 0x19, 0xFA];

    public static byte[] BuildSampleReceiptBytes(string shopName, string orderNo, decimal totalPay, bool openDrawer)
    {
        var gbk = Encoding.GetEncoding("GBK");
        using var ms = new MemoryStream();
        ms.Write(EscPosInit);
        if (openDrawer) ms.Write(EscPosOpenCashDrawer);

        ms.Write(EscPosAlignCenter);
        ms.Write(EscPosBoldOn);
        ms.Write(gbk.GetBytes($"{shopName}\n"));
        ms.Write(EscPosBoldOff);
        ms.Write(EscPosAlignLeft);
        ms.Write(gbk.GetBytes($"单号: {orderNo}\n"));
        ms.Write(gbk.GetBytes($"时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n"));
        ms.Write(gbk.GetBytes("--------------------------------\n"));
        ms.Write(gbk.GetBytes($"实付合计: ￥{totalPay:F2}\n"));
        ms.Write(gbk.GetBytes("谢谢惠顾，欢迎下次光临！\n\n\n"));
        ms.Write(EscPosCutPaper);
        return ms.ToArray();
    }

    public static byte[] BuildOpenCashDrawerOnlyBytes()
    {
        using var ms = new MemoryStream();
        ms.Write(EscPosInit);
        ms.Write(EscPosOpenCashDrawer);
        return ms.ToArray();
    }

    private const int PRINTER_ENUM_LOCAL = 0x00000002;
    private const int PRINTER_ENUM_CONNECTIONS = 0x00000004;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PRINTER_INFO_4
    {
        public string pPrinterName;
        public string pServerName;
        public uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DOCINFO
    {
        public string pDocName;
        public string? pOutputFile;
        public string pDataType;
    }

    [DllImport("winspool.Drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool EnumPrinters(uint Flags, string? Name, uint Level, IntPtr pPrinterEnum, uint cbBuf, out uint pcbNeeded, out uint pcReturned);

    [DllImport("winspool.Drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetDefaultPrinter(StringBuilder? pszBuffer, ref int pcchBuffer);

    [DllImport("winspool.Drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool OpenPrinter(string szPrinter, out IntPtr hPrinter, IntPtr pd);

    [DllImport("winspool.Drv", SetLastError = true)]
    private static extern bool ClosePrinter(IntPtr hPrinter);

    [DllImport("winspool.Drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool StartDocPrinter(IntPtr hPrinter, int level, ref DOCINFO di);

    [DllImport("winspool.Drv", SetLastError = true)]
    private static extern bool EndDocPrinter(IntPtr hPrinter);

    [DllImport("winspool.Drv", SetLastError = true)]
    private static extern bool StartPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.Drv", SetLastError = true)]
    private static extern bool EndPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.Drv", SetLastError = true)]
    private static extern bool WritePrinter(IntPtr hPrinter, byte[] pBytes, int dwCount, out int dwWritten);

    public static string? GetDefaultPrinterName()
    {
        int size = 0;
        GetDefaultPrinter(null, ref size);
        if (size <= 0) return null;
        var sb = new StringBuilder(size);
        return GetDefaultPrinter(sb, ref size) ? sb.ToString() : null;
    }

    public static IReadOnlyList<WindowsPrinterSummary> ListWindowsPrinters()
    {
        string? defaultName = GetDefaultPrinterName();
        EnumPrinters(PRINTER_ENUM_LOCAL | PRINTER_ENUM_CONNECTIONS, null, 4, IntPtr.Zero, 0, out uint needed, out _);
        if (needed == 0) return [];

        IntPtr buffer = Marshal.AllocHGlobal((int)needed);
        try
        {
            if (!EnumPrinters(PRINTER_ENUM_LOCAL | PRINTER_ENUM_CONNECTIONS, null, 4, buffer, needed, out _, out uint count))
            {
                return [];
            }

            var list = new List<WindowsPrinterSummary>((int)count);
            int structSize = Marshal.SizeOf<PRINTER_INFO_4>();
            for (int i = 0; i < count; i++)
            {
                var info = Marshal.PtrToStructure<PRINTER_INFO_4>(IntPtr.Add(buffer, i * structSize));
                if (!string.IsNullOrWhiteSpace(info.pPrinterName))
                {
                    list.Add(new WindowsPrinterSummary(
                        info.pPrinterName,
                        string.Equals(info.pPrinterName, defaultName, StringComparison.OrdinalIgnoreCase)));
                }
            }
            return list;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public static int SendRawBytes(string printerName, byte[] bytes, string documentName = "WanxiangPOS-PoC3-Receipt")
    {
        if (string.IsNullOrWhiteSpace(printerName))
            throw new ArgumentException("Printer name cannot be empty.", nameof(printerName));

        if (!OpenPrinter(printerName, out IntPtr hPrinter, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to open printer '{printerName}'.");

        try
        {
            var di = new DOCINFO
            {
                pDocName = documentName,
                pDataType = "RAW"
            };
            if (!StartDocPrinter(hPrinter, 1, ref di))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "StartDocPrinter failed.");
            try
            {
                if (!StartPagePrinter(hPrinter))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "StartPagePrinter failed.");
                try
                {
                    if (!WritePrinter(hPrinter, bytes, bytes.Length, out int written))
                        throw new Win32Exception(Marshal.GetLastWin32Error(), "WritePrinter failed.");
                    return written;
                }
                finally
                {
                    EndPagePrinter(hPrinter);
                }
            }
            finally
            {
                EndDocPrinter(hPrinter);
            }
        }
        finally
        {
            ClosePrinter(hPrinter);
        }
    }
}
