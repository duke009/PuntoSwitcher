using PuntoSwitcher.Native;

namespace PuntoSwitcher;

static class Program
{
    [STAThread]
    static void Main()
    {
        WinApi.SetProcessDPIAware();

        using var mutex = new Mutex(true, "PuntoSwitcher_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            WinApi.MessageBoxW(IntPtr.Zero, "PuntoSwitcher is already running.",
                "PuntoSwitcher", WinApi.MB_OK | WinApi.MB_ICONINFORMATION);
            return;
        }

        using var app = new UI.TrayApplication();
        app.Run();
    }
}
