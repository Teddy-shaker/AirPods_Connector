using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace AirPodsConnector;

internal sealed class Settings
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "AirPodsConnector";

    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AirPodsConnector");
    private static string FilePath => Path.Combine(Folder, "settings.json");

    public bool AutoConnect { get; set; } = true;
    public bool SwitchSound { get; set; } = true;
    public bool KeepPcMicrophone { get; set; } = true;
    public bool PauseWhenRemoved { get; set; } = true;
    public bool ShowPopup { get; set; } = true;

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write($"Settings not saved: {e.Message}"); }
    }

    public static bool StartWithWindows
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(RunName) is string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(RunName, $"\"{Environment.ProcessPath}\" --hidden");
            else key.DeleteValue(RunName, throwOnMissingValue: false);
        }
    }
}
