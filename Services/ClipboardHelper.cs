using System.Runtime.InteropServices;
using System.Threading;

namespace TaskbarTimer.Services;

/// <summary>
/// 原生 Win32 剪贴板写入助手。
///
/// 不使用 System.Windows.Clipboard：WPF 的实现基于 OLE 剪贴板（OleSetClipboard），
/// 在装有剪贴板监听器（剪贴板管理器、微信/QQ、截图工具、远程桌面、输入法等）的系统上
/// 非常容易抛 CLIPBRD_E_CANT_OPEN，而且一次失败后 OLE 内部状态残留会让后续重试连环失败。
/// 浏览器 / Office / WPS 等程序走的是原生 OpenClipboard + SetClipboardData，
/// 所以它们从不会弹「剪贴板被占用」。这里与它们对齐。
///
/// 另外不做「回读比对」：监听器改写内容、换行符规范化、回读时剪贴板被短暂打开等
/// 都会让回读误判为失败，而原生 API 的返回值本身就是权威结果。
/// </summary>
public static class ClipboardHelper
{
    private const uint CF_UNICODETEXT = 13;
    private const uint GMEM_MOVEABLE = 0x0002;

    /// <summary>剪贴板瞬时占用是 Windows 常态，由代码静默重试消化，不打扰用户。</summary>
    private const int MaxAttempts = 25;
    private const int RetryDelayMs = 20;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalFree(IntPtr hMem);

    /// <summary>
    /// 把文本写入剪贴板（UTF-16 / CF_UNICODETEXT，粘贴到 WPS/Excel 自动分列）。
    /// 打开剪贴板遇到瞬时占用时短间隔重试；成功返回 true，最终失败返回 false，不抛异常。
    /// </summary>
    public static bool TrySetText(string text)
    {
        if (text is null) return false;

        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            if (!OpenClipboard(IntPtr.Zero))
            {
                Thread.Sleep(RetryDelayMs);
                continue;
            }

            IntPtr hGlobal = IntPtr.Zero;
            bool handedOff = false;
            try
            {
                // CF_UNICODETEXT 必须是 UTF-16LE，且以单个 '\0' 结尾
                byte[] bytes = System.Text.Encoding.Unicode.GetBytes(text + "\0");
                hGlobal = GlobalAlloc(GMEM_MOVEABLE, new UIntPtr((uint)bytes.Length));
                if (hGlobal == IntPtr.Zero) return false;

                IntPtr ptr = GlobalLock(hGlobal);
                if (ptr == IntPtr.Zero) return false;
                try
                {
                    Marshal.Copy(bytes, 0, ptr, bytes.Length);
                }
                finally
                {
                    GlobalUnlock(hGlobal);
                }

                EmptyClipboard();
                // 成功后 hGlobal 的所有权移交给系统，绝不能再 GlobalFree
                IntPtr result = SetClipboardData(CF_UNICODETEXT, hGlobal);
                if (result != IntPtr.Zero)
                {
                    handedOff = true;
                    return true;
                }
            }
            finally
            {
                if (!handedOff && hGlobal != IntPtr.Zero) GlobalFree(hGlobal);
                CloseClipboard();
            }

            Thread.Sleep(RetryDelayMs);
        }
        return false;
    }
}
