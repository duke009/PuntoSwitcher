using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using PuntoSwitcher.Native;

namespace PuntoSwitcher.UI;

internal sealed class FlagIconManager : IDisposable
{
    private const int IconSize = 16;
    private readonly Dictionary<string, IntPtr> _cache = new(StringComparer.OrdinalIgnoreCase);
    private IntPtr _gdipToken;
    private bool _disposed;

    public FlagIconManager()
    {
        var input = new WinApi.GdiplusStartupInput { GdiplusVersion = 1 };
        WinApi.GdiplusStartup(out _gdipToken, ref input, IntPtr.Zero);
    }

    public IntPtr GetIcon(string languageTag)
    {
        var countryCode = ExtractCountryCode(languageTag);
        if (string.IsNullOrEmpty(countryCode))
            countryCode = languageTag.Length >= 2 ? languageTag[..2] : "??";

        if (_cache.TryGetValue(countryCode, out var cached))
            return cached;

        var icon = TryLoadFlagFromResource(countryCode);
        if (icon == IntPtr.Zero)
            icon = CreateTextIcon(countryCode.ToUpperInvariant());

        _cache[countryCode] = icon;
        return icon;
    }

    public string GetLanguageName(int langId)
    {
        try
        {
            return new CultureInfo(langId).DisplayName;
        }
        catch
        {
            return "Unknown";
        }
    }

    public string GetLanguageTag(int langId)
    {
        try
        {
            return new CultureInfo(langId).Name;
        }
        catch
        {
            return "";
        }
    }

    private static string ExtractCountryCode(string languageTag)
    {
        var idx = languageTag.IndexOf('-');
        if (idx >= 0 && idx + 1 < languageTag.Length)
            return languageTag[(idx + 1)..].ToLowerInvariant();
        return "";
    }

    private IntPtr TryLoadFlagFromResource(string countryCode)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = $"PuntoSwitcher.Resources.Flags.{countryCode}.png";

        using var resStream = assembly.GetManifestResourceStream(resourceName);
        if (resStream == null) return IntPtr.Zero;

        using var ms = new MemoryStream();
        resStream.CopyTo(ms);
        var bytes = ms.ToArray();

        var memStream = WinApi.SHCreateMemStream(bytes, (uint)bytes.Length);
        if (memStream == IntPtr.Zero) return IntPtr.Zero;

        IntPtr srcBitmap = IntPtr.Zero;
        IntPtr dstBitmap = IntPtr.Zero;
        IntPtr graphics = IntPtr.Zero;
        IntPtr hBitmap = IntPtr.Zero;
        IntPtr hMask = IntPtr.Zero;

        try
        {
            if (WinApi.GdipCreateBitmapFromStream(memStream, out srcBitmap) != 0)
                return IntPtr.Zero;

            // Create a 16x16 ARGB bitmap and draw the flag stretched onto it
            if (WinApi.GdipCreateBitmapFromScan0(IconSize, IconSize, 0,
                    WinApi.PixelFormat32bppARGB, IntPtr.Zero, out dstBitmap) != 0)
                return IntPtr.Zero;

            if (WinApi.GdipGetImageGraphicsContext(dstBitmap, out graphics) != 0)
                return IntPtr.Zero;

            WinApi.GdipSetInterpolationMode(graphics, WinApi.InterpolationModeHighQualityBicubic);
            WinApi.GdipGraphicsClear(graphics, 0xFF000000); // opaque black background
            WinApi.GdipDrawImageRectI(graphics, srcBitmap, 0, 0, IconSize, IconSize);
            WinApi.GdipDeleteGraphics(graphics);
            graphics = IntPtr.Zero;

            if (WinApi.GdipCreateHBITMAPFromBitmap(dstBitmap, out hBitmap, 0) != 0)
                return IntPtr.Zero;

            hMask = WinApi.CreateBitmap(IconSize, IconSize, 1, 1, IntPtr.Zero);
            var iconInfo = new WinApi.ICONINFO
            {
                fIcon = true,
                hbmColor = hBitmap,
                hbmMask = hMask
            };
            return WinApi.CreateIconIndirect(ref iconInfo);
        }
        finally
        {
            if (graphics != IntPtr.Zero) WinApi.GdipDeleteGraphics(graphics);
            if (srcBitmap != IntPtr.Zero) WinApi.GdipDisposeImage(srcBitmap);
            if (dstBitmap != IntPtr.Zero) WinApi.GdipDisposeImage(dstBitmap);
            if (hBitmap != IntPtr.Zero) WinApi.DeleteObject(hBitmap);
            if (hMask != IntPtr.Zero) WinApi.DeleteObject(hMask);
            Marshal.Release(memStream);
        }
    }

    private static IntPtr CreateTextIcon(string text)
    {
        if (text.Length > 2) text = text[..2];

        var hdc = WinApi.CreateCompatibleDC(IntPtr.Zero);
        if (hdc == IntPtr.Zero) return IntPtr.Zero;

        IntPtr hBitmap = IntPtr.Zero;
        IntPtr hFont = IntPtr.Zero;
        IntPtr hMask = IntPtr.Zero;
        IntPtr hBrush = IntPtr.Zero;

        try
        {
            var bmi = new WinApi.BITMAPINFO
            {
                bmiHeader = new WinApi.BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<WinApi.BITMAPINFOHEADER>(),
                    biWidth = IconSize,
                    biHeight = -IconSize,
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0
                }
            };
            hBitmap = WinApi.CreateDIBSection(hdc, ref bmi, WinApi.DIB_RGB_COLORS, out _, IntPtr.Zero, 0);
            if (hBitmap == IntPtr.Zero) return IntPtr.Zero;

            var oldBmp = WinApi.SelectObject(hdc, hBitmap);

            // Dark blue background
            hBrush = WinApi.CreateSolidBrush(0x00993300); // BGR: dark blue
            var rc = new WinApi.RECT { left = 0, top = 0, right = IconSize, bottom = IconSize };
            WinApi.FillRect(hdc, ref rc, hBrush);

            // White bold text
            hFont = WinApi.CreateFontW(
                12, 0, 0, 0, WinApi.FW_BOLD, 0, 0, 0, 0, 0, 0, 0, 0, "Segoe UI");
            var oldFont = WinApi.SelectObject(hdc, hFont);

            WinApi.SetBkMode(hdc, WinApi.TRANSPARENT);
            WinApi.SetTextColor(hdc, 0x00FFFFFF); // BGR: white

            WinApi.DrawTextW(hdc, text, text.Length, ref rc,
                WinApi.DT_CENTER | WinApi.DT_VCENTER | WinApi.DT_SINGLELINE);

            WinApi.SelectObject(hdc, oldFont);
            WinApi.SelectObject(hdc, oldBmp);

            hMask = WinApi.CreateBitmap(IconSize, IconSize, 1, 1, IntPtr.Zero);
            var iconInfo = new WinApi.ICONINFO
            {
                fIcon = true,
                hbmColor = hBitmap,
                hbmMask = hMask
            };
            return WinApi.CreateIconIndirect(ref iconInfo);
        }
        finally
        {
            if (hBrush != IntPtr.Zero) WinApi.DeleteObject(hBrush);
            if (hFont != IntPtr.Zero) WinApi.DeleteObject(hFont);
            if (hMask != IntPtr.Zero) WinApi.DeleteObject(hMask);
            if (hBitmap != IntPtr.Zero) WinApi.DeleteObject(hBitmap);
            WinApi.DeleteDC(hdc);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        foreach (var icon in _cache.Values)
            if (icon != IntPtr.Zero) WinApi.DestroyIcon(icon);
        _cache.Clear();

        if (_gdipToken != IntPtr.Zero)
        {
            WinApi.GdiplusShutdown(_gdipToken);
            _gdipToken = IntPtr.Zero;
        }

    }
}
