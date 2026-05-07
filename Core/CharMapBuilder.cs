using System.Runtime.InteropServices;
using System.Text;
using PuntoSwitcher.Native;

namespace PuntoSwitcher.Core;

internal static class CharMapBuilder
{
    /// <summary>
    /// Builds a bidirectional character map between two keyboard layouts.
    /// Returns (layout1ToLayout2, layout2ToLayout1).
    /// </summary>
    public static (Dictionary<char, char> Forward, Dictionary<char, char> Reverse) Build(IntPtr hkl1, IntPtr hkl2)
    {
        var forward = new Dictionary<char, char>();
        var reverse = new Dictionary<char, char>();

        // Scan all virtual keys for printable characters
        for (uint vk = 0x20; vk <= 0xDF; vk++)
        {
            // Without shift
            var ch1 = VkToChar(vk, false, hkl1);
            var ch2 = VkToChar(vk, false, hkl2);
            if (ch1.HasValue && ch2.HasValue && ch1.Value != ch2.Value)
            {
                forward.TryAdd(ch1.Value, ch2.Value);
                reverse.TryAdd(ch2.Value, ch1.Value);
            }

            // With shift
            ch1 = VkToChar(vk, true, hkl1);
            ch2 = VkToChar(vk, true, hkl2);
            if (ch1.HasValue && ch2.HasValue && ch1.Value != ch2.Value)
            {
                forward.TryAdd(ch1.Value, ch2.Value);
                reverse.TryAdd(ch2.Value, ch1.Value);
            }
        }

        return (forward, reverse);
    }

    private static char? VkToChar(uint vk, bool shift, IntPtr hkl)
    {
        var scanCode = WinApi.MapVirtualKeyEx(vk, 0, hkl);
        if (scanCode == 0) return null;

        var keyState = new byte[256];
        if (shift)
            keyState[WinApi.VK_SHIFT] = 0x80;

        var sb = new StringBuilder(4);
        int result = WinApi.ToUnicodeEx(vk, scanCode, keyState, sb, sb.Capacity, 0, hkl);

        if (result == 1)
            return sb[0];

        // Dead key — call again to clear internal state
        if (result < 0)
            WinApi.ToUnicodeEx(vk, scanCode, keyState, sb, sb.Capacity, 0, hkl);

        return null;
    }
}
