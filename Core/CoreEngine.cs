using System.Diagnostics;
using System.Runtime.InteropServices;
using PuntoSwitcher.Native;

namespace PuntoSwitcher.Core;

internal sealed class CoreEngine
{
    private readonly LayoutSwitcher _layoutSwitcher;
    private readonly ClipboardManager _clipboard = new();
    private Dictionary<char, char> _mapForward = new();
    private Dictionary<char, char> _mapReverse = new();
    private int _busy;

    public CoreEngine(LayoutSwitcher layoutSwitcher)
    {
        _layoutSwitcher = layoutSwitcher;
    }

    public void RebuildCharMap()
    {
        var (forward, reverse) = CharMapBuilder.Build(
            _layoutSwitcher.Layout1,
            _layoutSwitcher.Layout2);
        _mapForward = forward;
        _mapReverse = reverse;
        Logger.Log($"CharMap rebuilt: forward={forward.Count} reverse={reverse.Count}");
    }

    public void OnCapsLockPressed()
    {
        // Only one conversion at a time. Key auto-repeat and fast double
        // presses used to spawn overlapping runs that fought over the
        // clipboard and injected duplicate text.
        if (Interlocked.Exchange(ref _busy, 1) != 0)
        {
            Logger.Log("engine busy — press ignored");
            return;
        }

        try
        {
            ProcessCapsLock();
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private void ProcessCapsLock()
    {
        Logger.Log("=== OnCapsLockPressed ===");

        if (!_layoutSwitcher.IsConfiguredLayout())
        {
            Logger.Log("current layout is not one of the configured pair — ignoring");
            return;
        }

        // Before every Ctrl+C the clipboard is primed with this unique string.
        // If Ctrl+C does not change the clipboard (no selection, app ignores
        // Ctrl+C, clipboard was locked), we see the sentinel and know nothing
        // was copied. Without it, stale clipboard text could be mistaken for
        // the selection and pasted back into the document.
        string sentinel = "__PS_SENTINEL__" + Guid.NewGuid().ToString("N");
        bool saved = false;

        try
        {
            saved = _clipboard.Save();
            if (!saved)
            {
                Logger.Log("clipboard could not be opened — toggling layout only");
                _layoutSwitcher.Toggle();
                return;
            }
            Logger.Log("clipboard saved");

            var selectedText = CopySelection(sentinel);
            Logger.Log($"selection copy result: {Quote(selectedText)} (len={selectedText?.Length ?? 0})");

            // Notepad++, VS Code, and many editors fire "copy current line" when
            // Ctrl+C is pressed with no selection — the line lands on the
            // clipboard ending with \n or \r\n. A genuine user selection almost
            // never includes a trailing newline, so treat trailing-newline
            // copies as "no real selection" and fall through to last-word mode.
            bool looksLikeLineCopy =
                !string.IsNullOrEmpty(selectedText) &&
                (selectedText!.EndsWith("\n") || selectedText.EndsWith("\r"));

            if (!string.IsNullOrEmpty(selectedText) && !looksLikeLineCopy)
            {
                Logger.Log("-> Mode 1 (selection)");
                ConvertAndReplaceSelection(selectedText);
            }
            else
            {
                if (looksLikeLineCopy)
                    Logger.Log("selection ends with newline — treating as line-copy, falling to word mode");
                var charBefore = CopyCharBeforeCaret(sentinel);
                Logger.Log($"char-before-caret: {Quote(charBefore)}");

                if (IsWhitespaceOrEmpty(charBefore))
                {
                    Logger.Log("-> Mode 3 (whitespace/empty)");
                    if (!string.IsNullOrEmpty(charBefore))
                        SendRight(); // collapse the Shift+Left selection
                    _layoutSwitcher.Toggle();
                }
                else
                {
                    // The probe above (Shift+Left) left the last character
                    // selected, with the caret sitting at the start of the
                    // word. Collapse that selection back to the original caret
                    // first: otherwise, for a one-character word, the next
                    // Ctrl+Shift+Left is measured from the word start and jumps
                    // to the PREVIOUS word, selecting both words at once.
                    SendRight();
                    Thread.Sleep(20);

                    var word = ExtendSelectionAndCopyWord(sentinel);
                    Logger.Log($"word copy result: {Quote(word)} (len={word?.Length ?? 0})");
                    if (!string.IsNullOrEmpty(word))
                    {
                        Logger.Log("-> Mode 2 (word)");
                        ConvertAndReplaceSelection(word);
                    }
                    else
                    {
                        Logger.Log("-> Mode 2 fallback: word copy empty, toggle only");
                        _layoutSwitcher.Toggle();
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Log($"EXCEPTION: {ex.GetType().Name}: {ex.Message}");
            try { _layoutSwitcher.Toggle(); } catch { }
        }
        finally
        {
            if (saved)
            {
                _clipboard.Restore();
                Logger.Log("clipboard restored");
            }
        }
    }

    private string? CopySelection(string sentinel)
    {
        if (!_clipboard.SetText(sentinel)) return null;
        SendCtrlC();
        return WaitForClipboardChange(sentinel, 500);
    }

    private string? CopyCharBeforeCaret(string sentinel)
    {
        if (!_clipboard.SetText(sentinel)) return null;
        SendShiftLeft();
        Thread.Sleep(30);
        SendCtrlC();
        return WaitForClipboardChange(sentinel, 300);
    }

    private string? ExtendSelectionAndCopyWord(string sentinel)
    {
        if (!_clipboard.SetText(sentinel)) return null;
        SendCtrlShiftLeft();
        Thread.Sleep(30);
        SendCtrlC();
        return WaitForClipboardChange(sentinel, 300);
    }

    /// <summary>
    /// Polls the clipboard until it differs from the sentinel (i.e. Ctrl+C
    /// copied something) or the timeout expires. Returns null when nothing
    /// was copied. Replaces fixed sleeps, which were both slow and racy on
    /// slower applications.
    /// </summary>
    private string? WaitForClipboardChange(string sentinel, int timeoutMs)
    {
        var sw = Stopwatch.StartNew();
        do
        {
            var text = _clipboard.GetText();
            if (text != null && text != sentinel)
                return text;
            Thread.Sleep(10);
        }
        while (sw.ElapsedMilliseconds < timeoutMs);
        return null;
    }

    private void ConvertAndReplaceSelection(string text)
    {
        var current = _layoutSwitcher.GetCurrentLayout();
        var isLayout1 = (current.ToInt64() & 0xFFFF) == (_layoutSwitcher.Layout1.ToInt64() & 0xFFFF);
        var map = isLayout1 ? _mapForward : _mapReverse;

        var converted = ConvertText(text, map);
        Logger.Log($"convert: {Quote(text)} -> {Quote(converted)} (map={(isLayout1 ? "fwd" : "rev")})");

        // Explicitly delete the active selection. We don't rely on "first typed
        // char replaces selection" because some apps (games, custom controls)
        // don't honor it. Backspace deletes the selected range.
        SendBackspace();
        Thread.Sleep(30);

        var typed = TypeUnicode(converted);
        Logger.Log($"TypeUnicode sent {typed}/{converted.Length * 2} events");

        Thread.Sleep(30);
        _layoutSwitcher.Toggle();
        Logger.Log("layout toggled");
    }

    private static bool IsWhitespaceOrEmpty(string? s)
    {
        if (string.IsNullOrEmpty(s)) return true;
        foreach (var c in s)
            if (!char.IsWhiteSpace(c)) return false;
        return true;
    }

    private static string ConvertText(string text, Dictionary<char, char> map)
    {
        var result = new char[text.Length];
        for (int i = 0; i < text.Length; i++)
        {
            result[i] = map.TryGetValue(text[i], out var mapped) ? mapped : text[i];
        }
        return new string(result);
    }

    private static string Quote(string? s)
    {
        if (s == null) return "<null>";
        if (s.Length == 0) return "<empty>";
        return "\"" + s + "\"";
    }

    // --- Simulated keystrokes ---

    private static uint TypeUnicode(string text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var inputs = new WinApi.INPUT[text.Length * 2];
        for (int i = 0; i < text.Length; i++)
        {
            inputs[i * 2]     = WinApi.CreateUnicodeInput(text[i], keyUp: false);
            inputs[i * 2 + 1] = WinApi.CreateUnicodeInput(text[i], keyUp: true);
        }
        return WinApi.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<WinApi.INPUT>());
    }

    private static void SendCtrlC()
    {
        var inputs = new[]
        {
            WinApi.CreateKeyInput((ushort)WinApi.VK_CONTROL, false),
            WinApi.CreateKeyInput(WinApi.VK_C, false),
            WinApi.CreateKeyInput(WinApi.VK_C, true),
            WinApi.CreateKeyInput((ushort)WinApi.VK_CONTROL, true),
        };
        var sent = WinApi.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<WinApi.INPUT>());
        var err = sent < inputs.Length ? Marshal.GetLastWin32Error() : 0;
        Logger.Log($"SendCtrlC -> {sent}/{inputs.Length} err={err}");
    }

    private static void SendCtrlShiftLeft()
    {
        var inputs = new[]
        {
            WinApi.CreateKeyInput((ushort)WinApi.VK_CONTROL, false),
            WinApi.CreateKeyInput((ushort)WinApi.VK_SHIFT, false),
            WinApi.CreateKeyInput((ushort)WinApi.VK_LEFT, false, extendedKey: true),
            WinApi.CreateKeyInput((ushort)WinApi.VK_LEFT, true,  extendedKey: true),
            WinApi.CreateKeyInput((ushort)WinApi.VK_SHIFT, true),
            WinApi.CreateKeyInput((ushort)WinApi.VK_CONTROL, true),
        };
        var sent = WinApi.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<WinApi.INPUT>());
        var err = sent < inputs.Length ? Marshal.GetLastWin32Error() : 0;
        Logger.Log($"SendCtrlShiftLeft -> {sent}/{inputs.Length} err={err}");
    }

    private static void SendShiftLeft()
    {
        var inputs = new[]
        {
            WinApi.CreateKeyInput((ushort)WinApi.VK_SHIFT, false),
            WinApi.CreateKeyInput((ushort)WinApi.VK_LEFT, false, extendedKey: true),
            WinApi.CreateKeyInput((ushort)WinApi.VK_LEFT, true,  extendedKey: true),
            WinApi.CreateKeyInput((ushort)WinApi.VK_SHIFT, true),
        };
        var sent = WinApi.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<WinApi.INPUT>());
        var err = sent < inputs.Length ? Marshal.GetLastWin32Error() : 0;
        Logger.Log($"SendShiftLeft -> {sent}/{inputs.Length} err={err}");
    }

    private static void SendRight()
    {
        var inputs = new[]
        {
            WinApi.CreateKeyInput((ushort)WinApi.VK_RIGHT, false, extendedKey: true),
            WinApi.CreateKeyInput((ushort)WinApi.VK_RIGHT, true,  extendedKey: true),
        };
        WinApi.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<WinApi.INPUT>());
    }

    private static void SendBackspace()
    {
        var inputs = new[]
        {
            WinApi.CreateKeyInput((ushort)WinApi.VK_BACK, false),
            WinApi.CreateKeyInput((ushort)WinApi.VK_BACK, true),
        };
        var sent = WinApi.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<WinApi.INPUT>());
        var err = sent < inputs.Length ? Marshal.GetLastWin32Error() : 0;
        Logger.Log($"SendBackspace -> {sent}/{inputs.Length} err={err}");
    }
}
