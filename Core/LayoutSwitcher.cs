using PuntoSwitcher.Native;

namespace PuntoSwitcher.Core;

internal class LayoutSwitcher
{
    private IntPtr _hkl1;
    private IntPtr _hkl2;

    public IntPtr Layout1 => _hkl1;
    public IntPtr Layout2 => _hkl2;

    public void Configure(string tag1, string tag2)
    {
        _hkl1 = FindLayoutByTag(tag1);
        _hkl2 = FindLayoutByTag(tag2);

        if (_hkl1 == IntPtr.Zero)
            throw new InvalidOperationException($"Keyboard layout '{tag1}' not found on this system.");
        if (_hkl2 == IntPtr.Zero)
            throw new InvalidOperationException($"Keyboard layout '{tag2}' not found on this system.");
    }

    public IntPtr GetCurrentLayout()
    {
        var hwnd = WinApi.GetForegroundWindow();
        var threadId = WinApi.GetWindowThreadProcessId(hwnd, out _);
        return WinApi.GetKeyboardLayout(threadId);
    }

    /// <summary>
    /// Returns true if the current layout is one of the two configured layouts.
    /// </summary>
    public bool IsConfiguredLayout()
    {
        var current = GetCurrentLayout();
        return LayoutsMatch(current, _hkl1) || LayoutsMatch(current, _hkl2);
    }

    /// <summary>
    /// Toggles to the other configured layout. Returns the new layout HKL.
    /// If current layout is not one of the two, switches to Layout1.
    /// </summary>
    public IntPtr Toggle()
    {
        var current = GetCurrentLayout();
        var target = LayoutsMatch(current, _hkl1) ? _hkl2 : _hkl1;
        SwitchTo(target);
        return target;
    }

    /// <summary>
    /// Determines the conversion direction: returns the "from" layout.
    /// If current is Layout1, text was typed in Layout1 so convert to Layout2 (and vice versa).
    /// </summary>
    public (IntPtr from, IntPtr to) GetConversionDirection()
    {
        var current = GetCurrentLayout();
        if (LayoutsMatch(current, _hkl1))
            return (_hkl1, _hkl2);
        else
            return (_hkl2, _hkl1);
    }

    private void SwitchTo(IntPtr hkl)
    {
        var hwnd = WinApi.GetForegroundWindow();
        WinApi.PostMessage(hwnd, WinApi.WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, hkl);
    }

    private static bool LayoutsMatch(IntPtr a, IntPtr b)
    {
        // Compare lower 16 bits (language ID) — the upper bits can vary
        return (a.ToInt64() & 0xFFFF) == (b.ToInt64() & 0xFFFF);
    }

    private static IntPtr FindLayoutByTag(string tag)
    {
        int count = WinApi.GetKeyboardLayoutList(0, null);
        if (count <= 0) return IntPtr.Zero;

        var layouts = new IntPtr[count];
        WinApi.GetKeyboardLayoutList(count, layouts);

        foreach (var hkl in layouts)
        {
            int langId = (int)(hkl.ToInt64() & 0xFFFF);
            try
            {
                var culture = new System.Globalization.CultureInfo(langId);
                if (culture.Name.Equals(tag, StringComparison.OrdinalIgnoreCase))
                    return hkl;
            }
            catch { }
        }
        return IntPtr.Zero;
    }
}
