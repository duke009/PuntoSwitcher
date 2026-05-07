namespace PuntoSwitcher.Core;

/// <summary>
/// Minimal file-based logger for debugging. Writes to puntoswitcher.log next to
/// the executable. Thread-safe. Failures are swallowed — logging must never
/// disrupt the main flow.
/// </summary>
internal static class Logger
{
    private static readonly string LogPath =
        Path.Combine(AppContext.BaseDirectory, "puntoswitcher.log");
    private static readonly object _lock = new();

    public static void Log(string message)
    {
        try
        {
            lock (_lock)
            {
                // File.AppendAllText(
                //     LogPath,
                //     $"{DateTime.Now:HH:mm:ss.fff} [T{Environment.CurrentManagedThreadId}] {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // Never disrupt the engine if the log file is unavailable.
        }
    }
}
