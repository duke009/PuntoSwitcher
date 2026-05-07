using System.Runtime.InteropServices;
using System.Text;
using PuntoSwitcher.Native;

namespace PuntoSwitcher.Core;

/// <summary>
/// Raw Win32 clipboard wrapper. Deliberately avoids System.Windows.Forms.Clipboard
/// because it requires an OLE-initialized STA thread with a pumping message loop —
/// a guarantee we can't give from a background worker thread. The Win32 APIs work
/// from any thread as long as OpenClipboard succeeds.
/// </summary>
internal sealed class ClipboardManager
{
    private const int RetryCount = 10;
    private const int RetryDelayMs = 20;

    private string? _savedText;
    private bool _hadText;

    public void Save()
    {
        _savedText = ReadText();
        _hadText = _savedText != null;
    }

    public void Restore()
    {
        if (_hadText && _savedText != null)
            WriteText(_savedText);
        else
            ClearInternal();
    }

    public void Clear() => ClearInternal();

    public string? GetText() => ReadText();

    public void SetText(string text) => WriteText(text);

    private static string? ReadText()
    {
        for (int attempt = 0; attempt < RetryCount; attempt++)
        {
            if (!WinApi.OpenClipboard(IntPtr.Zero))
            {
                Thread.Sleep(RetryDelayMs);
                continue;
            }
            try
            {
                var hData = WinApi.GetClipboardData(WinApi.CF_UNICODETEXT);
                if (hData == IntPtr.Zero) return null;

                var pData = WinApi.GlobalLock(hData);
                if (pData == IntPtr.Zero) return null;
                try
                {
                    return Marshal.PtrToStringUni(pData);
                }
                finally
                {
                    WinApi.GlobalUnlock(hData);
                }
            }
            finally
            {
                WinApi.CloseClipboard();
            }
        }
        return null;
    }

    private static void WriteText(string text)
    {
        for (int attempt = 0; attempt < RetryCount; attempt++)
        {
            if (!WinApi.OpenClipboard(IntPtr.Zero))
            {
                Thread.Sleep(RetryDelayMs);
                continue;
            }
            try
            {
                WinApi.EmptyClipboard();

                var bytes = Encoding.Unicode.GetBytes(text + '\0');
                var hMem = WinApi.GlobalAlloc(WinApi.GMEM_MOVEABLE, (UIntPtr)bytes.Length);
                if (hMem == IntPtr.Zero) return;

                var pMem = WinApi.GlobalLock(hMem);
                if (pMem == IntPtr.Zero) return;
                try
                {
                    Marshal.Copy(bytes, 0, pMem, bytes.Length);
                }
                finally
                {
                    WinApi.GlobalUnlock(hMem);
                }
                WinApi.SetClipboardData(WinApi.CF_UNICODETEXT, hMem);
                return;
            }
            finally
            {
                WinApi.CloseClipboard();
            }
        }
    }

    private static void ClearInternal()
    {
        for (int attempt = 0; attempt < RetryCount; attempt++)
        {
            if (!WinApi.OpenClipboard(IntPtr.Zero))
            {
                Thread.Sleep(RetryDelayMs);
                continue;
            }
            try
            {
                WinApi.EmptyClipboard();
                return;
            }
            finally
            {
                WinApi.CloseClipboard();
            }
        }
    }
}
