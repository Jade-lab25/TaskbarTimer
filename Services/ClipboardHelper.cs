using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace TaskbarTimer.Services;

/// <summary>
/// 剪贴板写入助手：处理「剪贴板被其他程序占用」导致的异常。
/// 剪贴板管理工具、微信/QQ 剪贴板监听、远程桌面、某些输入法等会短暂锁定剪贴板，
/// 此时 <see cref="Clipboard.SetText(string)"/> 会抛 <see cref="ExternalException"/>
/// （典型 HRESULT CLIPBRD_E_CANT_OPEN，0x800401D0），若不处理会变成未处理异常导致程序崩溃。
/// </summary>
public static class ClipboardHelper
{
    /// <summary>把文本写入剪贴板，自动重试若干次；成功返回 true，最终失败返回 false 且不抛异常。</summary>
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
                // 剪贴板被占用（CLIPBRD_E_CANT_OPEN），短暂等待后重试，等待时间逐次加长
                Thread.Sleep(attempt * 60);
            }
            catch
            {
                // 其余任何异常都视为失败，绝不向上抛出导致崩溃
                return false;
            }
        }
        return false;
    }
}
