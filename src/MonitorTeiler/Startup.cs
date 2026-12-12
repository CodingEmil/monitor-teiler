using Microsoft.Win32;

namespace MonitorTeiler;

internal static class Startup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "MonitorTeiler";

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue(Name, $"\"{Application.ExecutablePath}\" --autostart");
        else
            key.DeleteValue(Name, throwOnMissingValue: false);
    }
}
