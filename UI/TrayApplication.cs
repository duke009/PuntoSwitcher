using System.Globalization;
using System.Runtime.InteropServices;
using PuntoSwitcher.Config;
using PuntoSwitcher.Core;
using PuntoSwitcher.Native;

namespace PuntoSwitcher.UI;

internal sealed class TrayApplication : IDisposable
{
    private static readonly UIntPtr TimerId = (UIntPtr)1;

    private IntPtr _hWnd;
    private IntPtr _hMenu;
    private WinApi.WndProc? _wndProc;
    private WinApi.NOTIFYICONDATAW _nid;
    private readonly KeyboardHook _hook;
    private readonly CoreEngine _engine;
    private readonly LayoutSwitcher _layoutSwitcher;
    private readonly FlagIconManager _flagIcons;
    private AppConfig _config;
    private int _lastLangId;
    private bool _disposed;

    public TrayApplication()
    {
        _config = AppConfig.Load();
        _layoutSwitcher = new LayoutSwitcher();
        _engine = new CoreEngine(_layoutSwitcher);
        _flagIcons = new FlagIconManager();
        ConfigureEngine();

        _hook = new KeyboardHook();
        _hook.CapsLockPressed += OnCapsLockPressed;

        _wndProc = WndProcHandler;
        var hInstance = WinApi.GetModuleHandle(null);

        var wc = new WinApi.WNDCLASSEXW
        {
            cbSize = (uint)Marshal.SizeOf<WinApi.WNDCLASSEXW>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = hInstance,
            lpszClassName = "PuntoSwitcherMsg"
        };
        WinApi.RegisterClassExW(ref wc);

        _hWnd = WinApi.CreateWindowExW(
            0, "PuntoSwitcherMsg", "PuntoSwitcher", 0,
            0, 0, 0, 0,
            WinApi.HWND_MESSAGE, IntPtr.Zero, hInstance, IntPtr.Zero);

        _nid = new WinApi.NOTIFYICONDATAW
        {
            cbSize = (uint)Marshal.SizeOf<WinApi.NOTIFYICONDATAW>(),
            hWnd = _hWnd,
            uID = 1,
            uFlags = WinApi.NIF_MESSAGE | WinApi.NIF_ICON | WinApi.NIF_TIP,
            uCallbackMessage = WinApi.WM_TRAYICON,
            hIcon = WinApi.LoadIconW(IntPtr.Zero, WinApi.IDI_APPLICATION),
            szTip = "PuntoSwitcher"
        };
        WinApi.Shell_NotifyIconW(WinApi.NIM_ADD, ref _nid);

        _hMenu = WinApi.CreatePopupMenu();
        WinApi.AppendMenuW(_hMenu, WinApi.MF_STRING, (UIntPtr)WinApi.IDM_SETTINGS, "Settings");
        WinApi.AppendMenuW(_hMenu, WinApi.MF_SEPARATOR, UIntPtr.Zero, null);
        WinApi.AppendMenuW(_hMenu, WinApi.MF_STRING, (UIntPtr)WinApi.IDM_EXIT, "Exit");

        UpdateTrayIcon();
        WinApi.SetTimer(_hWnd, TimerId, 1000, IntPtr.Zero);
    }

    public void Run()
    {
        while (WinApi.GetMessageW(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            WinApi.TranslateMessage(ref msg);
            WinApi.DispatchMessageW(ref msg);
        }
    }

    private IntPtr WndProcHandler(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WinApi.WM_TRAYICON:
                uint trayMsg = (uint)(lParam.ToInt64() & 0xFFFF);
                if (trayMsg == WinApi.WM_RBUTTONUP)
                    ShowContextMenu();
                else if (trayMsg == WinApi.WM_LBUTTONDBLCLK)
                    ShowSettings();
                return IntPtr.Zero;

            case WinApi.WM_TIMER:
                UpdateTrayIcon();
                return IntPtr.Zero;

            case WinApi.WM_DESTROY:
                WinApi.KillTimer(_hWnd, TimerId);
                WinApi.Shell_NotifyIconW(WinApi.NIM_DELETE, ref _nid);
                WinApi.PostQuitMessage(0);
                return IntPtr.Zero;
        }
        return WinApi.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    private void UpdateTrayIcon()
    {
        var hwnd = WinApi.GetForegroundWindow();
        var threadId = WinApi.GetWindowThreadProcessId(hwnd, out _);
        var hkl = WinApi.GetKeyboardLayout(threadId);
        int langId = (int)(hkl.ToInt64() & 0xFFFF);

        if (langId == _lastLangId) return;
        _lastLangId = langId;

        var tag = _flagIcons.GetLanguageTag(langId);
        var name = _flagIcons.GetLanguageName(langId);
        var hIcon = _flagIcons.GetIcon(tag);

        if (hIcon != IntPtr.Zero)
        {
            _nid.hIcon = hIcon;
            _nid.szTip = $"PuntoSwitcher — {name}";
            _nid.uFlags = WinApi.NIF_ICON | WinApi.NIF_TIP;
            WinApi.Shell_NotifyIconW(WinApi.NIM_MODIFY, ref _nid);
        }
    }

    private void ShowContextMenu()
    {
        WinApi.SetForegroundWindow(_hWnd);
        WinApi.GetCursorPos(out var pt);
        int cmd = WinApi.TrackPopupMenuEx(_hMenu,
            WinApi.TPM_RIGHTBUTTON | WinApi.TPM_RETURNCMD | WinApi.TPM_NONOTIFY,
            pt.x, pt.y, _hWnd, IntPtr.Zero);
        WinApi.SendMessageW(_hWnd, WinApi.WM_NULL, IntPtr.Zero, IntPtr.Zero);

        if (cmd == WinApi.IDM_SETTINGS)
            ShowSettings();
        else if (cmd == WinApi.IDM_EXIT)
            ExitApp();
    }

    private void ShowSettings()
    {
        var dlg = new SettingsDialog(_config);
        if (dlg.ShowDialog(_hWnd))
        {
            _config.Save();
            ConfigureEngine();
        }
    }

    private void ConfigureEngine()
    {
        try
        {
            _layoutSwitcher.Configure(_config.Layout1, _config.Layout2);
            _engine.RebuildCharMap();
        }
        catch (Exception ex)
        {
            WinApi.MessageBoxW(IntPtr.Zero,
                $"Failed to configure layouts: {ex.Message}\n\nPlease check Settings.",
                "PuntoSwitcher", WinApi.MB_OK | WinApi.MB_ICONERROR);
        }
    }

    private void ExitApp()
    {
        _hook.Dispose();
        WinApi.DestroyWindow(_hWnd);
    }

    private void OnCapsLockPressed()
    {
        Task.Run(() =>
        {
            try
            {
                var thread = new Thread(() => _engine.OnCapsLockPressed());
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                thread.Join(3000);
            }
            catch { }
        });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        WinApi.KillTimer(_hWnd, TimerId);
        WinApi.Shell_NotifyIconW(WinApi.NIM_DELETE, ref _nid);
        WinApi.DestroyMenu(_hMenu);
        _hook.Dispose();
        _flagIcons.Dispose();
    }
}
