using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace TaskbarTimer.Services;

/// <summary>
/// 剪贴板写入助手：处理「剪贴板被其他程序占用」导致的异常。
/// 剪贴板管理工具、微信/QQ 剪贴板监听、远程桌面、某些输入法等会短暂锁定剪贴板，
/// 此时 <see cref="Clipboard.SetText(string)"/> 可能抛 <see cref="ExternalException"/>
/// （典型 HRESULT CLIPBRD_E_CANT_OPEN，0x800401D0）。
/// 注意：WPF 的 SetText 在少数情况下会「抛异常但数据其实已成功写入」，
/// 因此每次异常后都回读剪贴板校验，避免把「其实已复制成功」误报为失败。
/// </summary>
public static class ClipboardHelper
{
    /// <summary>把文本写入剪贴板，自动重试并回读校验；成功返回 true，最终失败返回 false 且不抛异常。</summary>
    public static bool TrySetText(string text)
    {
        for (int attempt = 1; attempt <= 6; attempt++)
        {
            try
            {
                Clipboard.SetText(text);
                return true;
            }
            catch (ExternalException)
            {
                // 剪贴板被占用：某些情况下数据其实已写入，先回读校验再决定是否重试
                if (VerifyText(text)) return true;
                Thread.Sleep(attempt * 60);
            }
            catch
            {
                // 其余任何异常：回读校验，成功则视为已复制，否则失败
                return VerifyText(text);
            }
        }
        return VerifyText(text);
    }

    /// <summary>回读剪贴板，判断文本是否已等于期望值（回读本身也可能被占用，需兜底）。</summary>
    private static bool VerifyText(string text)
    {
        try
        {
            return Clipboard.ContainsText() && Clipboard.GetText() == text;
        }
        catch
        {
            return false;
        }
    }
}
