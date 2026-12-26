using System.Diagnostics;
using System.Runtime.InteropServices;
using PuntoSwitcher.Native;

namespace PuntoSwitcher.Core;

internal sealed class KeyboardHook : IDisposable
{
    private IntPtr _hookId;
    private readonly WinApi.LowLevelKeyboardProc _proc;
    private bool _disposed;
    private bool _processing; // re-entrancy guard
    private bool _capsHeld;   // true between Caps Lock key-down and key-up

    public event Action? CapsLockPressed;

    public KeyboardHook()
    {
        _proc = HookCallback;
        _hookId = SetHook(_proc);
    }

    private static IntPtr SetHook(WinApi.LowLevelKeyboardProc proc)
    {
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule!;
        return WinApi.SetWindowsHookEx(
            WinApi.WH_KEYBOARD_LL,
            proc,
            WinApi.GetModuleHandle(curModule.ModuleName),
            0);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var hookStruct = Marshal.PtrToStructure<WinApi.KBDLLHOOKSTRUCT>(lParam);

            // Always let synthetic events pass through untouched. This prevents
            // our own SendInput-injected Ctrl/C/Shift/arrows from recursing into
            // this hook — Windows would otherwise drop them from the batch,
            // making SendInput return 0 and the engine fall through to Mode 3.
            bool injected = (hookStruct.flags & WinApi.LLKHF_INJECTED) != 0;
            if (injected)
                return WinApi.CallNextHookEx(_hookId, nCode, wParam, lParam);

            if (hookStruct.vkCode == WinApi.VK_CAPITAL)
            {
                // Suppress Caps Lock entirely (only for real user presses)
                int msg = (int)wParam;
                if (msg == WinApi.WM_KEYDOWN || msg == WinApi.WM_SYSKEYDOWN)
                {
                    // Trigger only on the initial key-down. Auto-repeat
                    // key-downs (holding Caps Lock a bit too long) must not
                    // start extra conversions.
                    if (!_capsHeld && !_processing)
                    {
                        _capsHeld = true;
                        _processing = true;
                        try
                        {
                            // Ensure Caps Lock state stays off
                            ForceCapsLockOff();
                            CapsLockPressed?.Invoke();
                        }
                        finally
                        {
                            _processing = false;
                        }
                    }
                }
                else if (msg == WinApi.WM_KEYUP || msg == WinApi.WM_SYSKEYUP)
                {
                    _capsHeld = false;
                }
                return (IntPtr)1; // Suppress the real key
            }
        }

        return WinApi.CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private static void ForceCapsLockOff()
    {
        if ((WinApi.GetKeyState(WinApi.VK_CAPITAL) & 0x0001) != 0)
        {
            // Simulate a Caps Lock press/release to turn it off
            var inputs = new[]
            {
                WinApi.CreateKeyInput((ushort)WinApi.VK_CAPITAL, false),
                WinApi.CreateKeyInput((ushort)WinApi.VK_CAPITAL, true)
            };
            WinApi.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<WinApi.INPUT>());
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            if (_hookId != IntPtr.Zero)
            {
                WinApi.UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
        }
    }
}
