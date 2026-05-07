using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace PuntoSwitcher.Config;

[JsonSerializable(typeof(AppConfig))]
[JsonSourceGenerationOptions(WriteIndented = true)]
internal partial class AppConfigJsonContext : JsonSerializerContext;

public class AppConfig
{
    public string Layout1 { get; set; } = "en-US";
    public string Layout2 { get; set; } = "ru-RU";
    public bool AutoStart { get; set; } = false;

    private static readonly string ConfigDir = AppContext.BaseDirectory;
    private static readonly string ConfigPath = Path.Combine(ConfigDir, "config.json");

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "PuntoSwitcher";

    public static AppConfig Load()
    {
        if (!File.Exists(ConfigPath))
            return new AppConfig();

        try
        {
            var json = File.ReadAllText(ConfigPath);
            return JsonSerializer.Deserialize(json, AppConfigJsonContext.Default.AppConfig) ?? new AppConfig();
        }
        catch
        {
            return new AppConfig();
        }
    }

    public void Save()
    {
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, AppConfigJsonContext.Default.AppConfig));
        UpdateAutoStart();
    }

    private void UpdateAutoStart()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
            if (key == null) return;

            if (AutoStart)
            {
                var exePath = Environment.ProcessPath
                    ?? System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName
                    ?? string.Empty;
                key.SetValue(AppName, $"\"{exePath}\"");
            }
            else
            {
                key.DeleteValue(AppName, false);
            }
        }
        catch
        {
            // Silently ignore registry errors
        }
    }
}
