using Microsoft.Win32;

namespace LiveStatus;

/// <summary>Whether it starts with Windows. Apart from the other settings, as only this needs the registry.</summary>
public static class Startup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "LiveStatusTray";

    public static bool IsOn
    {
        get { using var key = Registry.CurrentUser.OpenSubKey(RunKey); return key?.GetValue(RunName) is string; }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(RunName, $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue(RunName, throwOnMissingValue: false);
        }
    }
}
