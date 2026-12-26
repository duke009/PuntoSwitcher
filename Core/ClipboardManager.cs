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

    private readonly record struct ClipboardFormat(uint Format, byte[] Data);

    private List<ClipboardFormat>? _saved;
    private bool _savedOk;

    /// <summary>
    /// Snapshots the clipboard (all memory-backed formats, not just text).
    /// Returns false if the clipboard could not be opened at all — callers
    /// must not touch the clipboard in that case.
    /// </summary>
    public bool Save()
    {
        _saved = null;
        _savedOk = false;

        for (int attempt = 0; attempt < RetryCount; attempt++)
        {
            if (!WinApi.OpenClipboard(IntPtr.Zero))
            {
                Thread.Sleep(RetryDelayMs);
                continue;
            }
            try
            {
                _saved = SnapshotClipboard();
                _savedOk = true;
                return true;
            }
            finally
            {
                WinApi.CloseClipboard();
            }
        }
        return false;
    }

    public void Restore()
    {
        if (!_savedOk) return;
        var saved = _saved ?? new List<ClipboardFormat>();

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
                foreach (var item in saved)
                    WriteFormat(item.Format, item.Data);
                return;
            }
            finally
            {
                WinApi.CloseClipboard();
            }
        }
    }

    public string? GetText() => ReadText();

    /// <summary>Replaces the clipboard with the given text. Returns false on failure.</summary>
    public bool SetText(string text) => WriteText(text);

    private static List<ClipboardFormat> SnapshotClipboard()
    {
        var list = new List<ClipboardFormat>();
        uint format = 0;
        while ((format = WinApi.EnumClipboardFormats(format)) != 0)
        {
            if (!IsMemoryBackedFormat(format)) continue;

            var hData = WinApi.GetClipboardData(format);
            if (hData == IntPtr.Zero) continue;

            ulong size = WinApi.GlobalSize(hData).ToUInt64();
            if (size == 0 || size > int.MaxValue) continue;

            var pData = WinApi.GlobalLock(hData);
            if (pData == IntPtr.Zero) continue;
            try
            {
                var data = new byte[(int)size];
                Marshal.Copy(pData, data, 0, data.Length);
                list.Add(new ClipboardFormat(format, data));
            }
            finally
            {
                WinApi.GlobalUnlock(hData);
            }
        }
        return list;
    }

    /// <summary>
    /// Formats whose clipboard handle is a plain HGLOBAL block we can copy
    /// byte-for-byte. GDI/metafile handles and private formats are skipped.
    /// </summary>
    private static bool IsMemoryBackedFormat(uint format)
    {
        if (format == 2 || format == 3 || format == 9 || format == 14) return false; // CF_BITMAP, CF_METAFILEPICT, CF_PALETTE, CF_ENHMETAFILE
        if (format == 0x0080 || format == 0x0082 || format == 0x0083 || format == 0x008E) return false; // CF_OWNERDISPLAY / CF_DSP*
        if (format >= 0x0200 && format <= 0x03FF) return false; // private & GDI object ranges
        return true;
    }

    private static void WriteFormat(uint format, byte[] data)
    {
        var hMem = WinApi.GlobalAlloc(WinApi.GMEM_MOVEABLE, (UIntPtr)data.Length);
        if (hMem == IntPtr.Zero) return;

        var pMem = WinApi.GlobalLock(hMem);
        if (pMem == IntPtr.Zero)
        {
            WinApi.GlobalFree(hMem);
            return;
        }
        try
        {
            Marshal.Copy(data, 0, pMem, data.Length);
        }
        finally
        {
            WinApi.GlobalUnlock(hMem);
        }

        if (WinApi.SetClipboardData(format, hMem) == IntPtr.Zero)
            WinApi.GlobalFree(hMem);
    }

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

    private static bool WriteText(string text)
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
                if (hMem == IntPtr.Zero) return false;

                var pMem = WinApi.GlobalLock(hMem);
                if (pMem == IntPtr.Zero)
                {
                    WinApi.GlobalFree(hMem);
                    return false;
                }
                try
                {
                    Marshal.Copy(bytes, 0, pMem, bytes.Length);
                }
                finally
                {
                    WinApi.GlobalUnlock(hMem);
                }

                if (WinApi.SetClipboardData(WinApi.CF_UNICODETEXT, hMem) == IntPtr.Zero)
                {
                    WinApi.GlobalFree(hMem);
                    return false;
                }
                return true;
            }
            finally
            {
                WinApi.CloseClipboard();
            }
        }
        return false;
    }
}
