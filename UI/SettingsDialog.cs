using System.Globalization;
using System.Runtime.InteropServices;
using PuntoSwitcher.Config;
using PuntoSwitcher.Native;

namespace PuntoSwitcher.UI;

internal sealed class SettingsDialog
{
    private IntPtr _hWnd;
    private IntPtr _hCombo1;
    private IntPtr _hCombo2;
    private IntPtr _hCheck;
    private IntPtr _hBtnSave;
    private IntPtr _hBtnCancel;
    private WinApi.WndProc? _wndProc;
    private readonly AppConfig _config;
    private readonly List<LayoutItem> _layouts = new();
    private bool _result;
    private bool _closed;
    private static bool _classRegistered;

    public SettingsDialog(AppConfig config)
    {
        _config = config;
    }

    public bool ShowDialog(IntPtr ownerHwnd)
    {
        _wndProc = WndProcHandler;
        var hInstance = WinApi.GetModuleHandle(null);

        if (!_classRegistered)
        {
            var wc = new WinApi.WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WinApi.WNDCLASSEXW>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
                hInstance = hInstance,
                hbrBackground = (IntPtr)6, // COLOR_WINDOW + 1
                lpszClassName = "PuntoSettingsDlg"
            };
            WinApi.RegisterClassExW(ref wc);
            _classRegistered = true;
        }

        int screenW = WinApi.GetSystemMetrics(WinApi.SM_CXSCREEN);
        int screenH = WinApi.GetSystemMetrics(WinApi.SM_CYSCREEN);
        int dlgW = 380, dlgH = 220;

        _hWnd = WinApi.CreateWindowExW(
            WinApi.WS_EX_DLGMODALFRAME,
            "PuntoSettingsDlg",
            "PuntoSwitcher — Settings",
            WinApi.WS_OVERLAPPED | WinApi.WS_CAPTION | WinApi.WS_SYSMENU,
            (screenW - dlgW) / 2, (screenH - dlgH) / 2, dlgW, dlgH,
            ownerHwnd, IntPtr.Zero, hInstance, IntPtr.Zero);

        CreateControls(hInstance);
        PopulateLayouts();

        if (ownerHwnd != IntPtr.Zero)
            WinApi.EnableWindow(ownerHwnd, false);

        WinApi.ShowWindow(_hWnd, WinApi.SW_SHOW);
        WinApi.UpdateWindow(_hWnd);

        while (!_closed && WinApi.GetMessageW(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            if (!WinApi.IsDialogMessageW(_hWnd, ref msg))
            {
                WinApi.TranslateMessage(ref msg);
                WinApi.DispatchMessageW(ref msg);
            }
        }

        if (ownerHwnd != IntPtr.Zero)
        {
            WinApi.EnableWindow(ownerHwnd, true);
            WinApi.SetForegroundWindow(ownerHwnd);
        }

        return _result;
    }

    private void CreateControls(IntPtr hInstance)
    {
        var font = WinApi.GetStockObject(WinApi.DEFAULT_GUI_FONT);

        var lblLayout1 = CreateChild("STATIC", "Layout 1:", 0, 20, 20, 80, 20, 0, hInstance);
        _hCombo1 = CreateChild("COMBOBOX", "",
            WinApi.CBS_DROPDOWNLIST | WinApi.CBS_HASSTRINGS | WinApi.WS_VSCROLL | WinApi.WS_TABSTOP,
            120, 17, 230, 200, WinApi.IDC_COMBO1, hInstance);

        var lblLayout2 = CreateChild("STATIC", "Layout 2:", 0, 20, 55, 80, 20, 0, hInstance);
        _hCombo2 = CreateChild("COMBOBOX", "",
            WinApi.CBS_DROPDOWNLIST | WinApi.CBS_HASSTRINGS | WinApi.WS_VSCROLL | WinApi.WS_TABSTOP,
            120, 52, 230, 200, WinApi.IDC_COMBO2, hInstance);

        _hCheck = CreateChild("BUTTON", "Start with Windows",
            WinApi.BS_AUTOCHECKBOX | WinApi.WS_TABSTOP,
            20, 90, 200, 20, WinApi.IDC_CHECK, hInstance);

        _hBtnSave = CreateChild("BUTTON", "Save",
            WinApi.BS_DEFPUSHBUTTON | WinApi.WS_TABSTOP,
            155, 140, 85, 28, WinApi.IDC_BTNSAVE, hInstance);

        _hBtnCancel = CreateChild("BUTTON", "Cancel",
            WinApi.WS_TABSTOP,
            255, 140, 85, 28, WinApi.IDC_BTNCANCEL, hInstance);

        foreach (var h in new[] { lblLayout1, _hCombo1, lblLayout2, _hCombo2, _hCheck, _hBtnSave, _hBtnCancel })
            WinApi.SendMessageW(h, WinApi.WM_SETFONT, font, (IntPtr)1);

        if (_config.AutoStart)
            WinApi.SendMessageW(_hCheck, WinApi.BM_SETCHECK, (IntPtr)WinApi.BST_CHECKED, IntPtr.Zero);
    }

    private IntPtr CreateChild(string className, string text, uint extraStyle,
        int x, int y, int w, int h, int id, IntPtr hInstance)
    {
        return WinApi.CreateWindowExW(0, className, text,
            WinApi.WS_CHILD | WinApi.WS_VISIBLE | extraStyle,
            x, y, w, h,
            _hWnd, (IntPtr)id, hInstance, IntPtr.Zero);
    }

    private void PopulateLayouts()
    {
        int count = WinApi.GetKeyboardLayoutList(0, null);
        if (count <= 0) return;

        var hkls = new IntPtr[count];
        WinApi.GetKeyboardLayoutList(count, hkls);

        foreach (var hkl in hkls)
        {
            int langId = (int)(hkl.ToInt64() & 0xFFFF);
            try
            {
                var culture = new CultureInfo(langId);
                _layouts.Add(new LayoutItem(culture.Name, culture.DisplayName));
            }
            catch { }
        }

        for (int i = 0; i < _layouts.Count; i++)
        {
            var display = $"{_layouts[i].DisplayName} ({_layouts[i].Tag})";
            WinApi.SendMessageWStr(_hCombo1, WinApi.CB_ADDSTRING, IntPtr.Zero, display);
            WinApi.SendMessageWStr(_hCombo2, WinApi.CB_ADDSTRING, IntPtr.Zero, display);

            if (_layouts[i].Tag.Equals(_config.Layout1, StringComparison.OrdinalIgnoreCase))
                WinApi.SendMessageW(_hCombo1, WinApi.CB_SETCURSEL, (IntPtr)i, IntPtr.Zero);
            if (_layouts[i].Tag.Equals(_config.Layout2, StringComparison.OrdinalIgnoreCase))
                WinApi.SendMessageW(_hCombo2, WinApi.CB_SETCURSEL, (IntPtr)i, IntPtr.Zero);
        }

        if ((int)WinApi.SendMessageW(_hCombo1, WinApi.CB_GETCURSEL, IntPtr.Zero, IntPtr.Zero) < 0 && _layouts.Count > 0)
            WinApi.SendMessageW(_hCombo1, WinApi.CB_SETCURSEL, IntPtr.Zero, IntPtr.Zero);
        if ((int)WinApi.SendMessageW(_hCombo2, WinApi.CB_GETCURSEL, IntPtr.Zero, IntPtr.Zero) < 0 && _layouts.Count > 1)
            WinApi.SendMessageW(_hCombo2, WinApi.CB_SETCURSEL, (IntPtr)1, IntPtr.Zero);
    }

    private IntPtr WndProcHandler(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WinApi.WM_COMMAND:
                int controlId = (int)(wParam.ToInt64() & 0xFFFF);
                if (controlId == WinApi.IDC_BTNSAVE)
                    OnSave();
                else if (controlId == WinApi.IDC_BTNCANCEL)
                    Close();
                return IntPtr.Zero;

            case WinApi.WM_CLOSE:
                Close();
                return IntPtr.Zero;

            case WinApi.WM_DESTROY:
                _closed = true;
                return IntPtr.Zero;
        }
        return WinApi.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    private void OnSave()
    {
        int idx1 = (int)WinApi.SendMessageW(_hCombo1, WinApi.CB_GETCURSEL, IntPtr.Zero, IntPtr.Zero);
        int idx2 = (int)WinApi.SendMessageW(_hCombo2, WinApi.CB_GETCURSEL, IntPtr.Zero, IntPtr.Zero);

        if (idx1 < 0 || idx2 < 0 || idx1 >= _layouts.Count || idx2 >= _layouts.Count)
            return;

        if (_layouts[idx1].Tag == _layouts[idx2].Tag)
        {
            WinApi.MessageBoxW(_hWnd, "Please select two different layouts.",
                "PuntoSwitcher", WinApi.MB_OK | WinApi.MB_ICONWARNING);
            return;
        }

        _config.Layout1 = _layouts[idx1].Tag;
        _config.Layout2 = _layouts[idx2].Tag;
        _config.AutoStart = (int)WinApi.SendMessageW(_hCheck, WinApi.BM_GETCHECK, IntPtr.Zero, IntPtr.Zero) == (int)WinApi.BST_CHECKED;
        _result = true;
        Close();
    }

    private void Close()
    {
        WinApi.DestroyWindow(_hWnd);
    }

    private record LayoutItem(string Tag, string DisplayName);
}
