using System.Text.Json;
using Microsoft.Win32;

namespace LiveStatus;

/// <summary>What the person chose in the icon's menu and in the settings window.</summary>
public sealed class Settings
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "LiveStatusTray";
    static readonly string Path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiveStatusTray", "settings.json");

    public bool Notify { get; set; }
    public bool Figures { get; set; } = true;
    /// <summary>How often a second the icon, the island and the figures move, from 1 to 5.</summary>
    public int Refresh { get; set => field = Math.Clamp(value, 1, 5); } = 2;
    public bool AutoUpdate { get; set; } = true;
    /// <summary>A version that did not start here.</summary>
    public string SkipVersion { get; set; } = "";
    // What is off is kept, not what is on: a tool added by an update is then on. Replaced whole, as the watcher reads them too.
    public string[] OffTools { get; set; } = [];
    public string[] OffApps { get; set; } = [];
    public bool Island { get; set; }
    public bool IslandHides { get; set; }
    /// <summary>The middle of the island's upper edge.</summary>
    public int? IslandX { get; set; }
    public int? IslandY { get; set; }

    public static string[] With(string[] off, string id, bool isOn) => isOn ? [.. off.Where(x => x != id)] : [.. off.Where(x => x != id), id];

    public static Settings Load()
    {
        try { return Read(File.ReadAllText(Path)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(); }
    }

    public static Settings Read(string json)
    {
        try
        {
            var s = JsonSerializer.Deserialize<Settings>(json) ?? new();
            s.OffTools ??= [];
            s.OffApps ??= [];
            s.SkipVersion ??= "";
            return s;
        }
        catch (JsonException) { return new(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        File.WriteAllText(Path, JsonSerializer.Serialize(this));
    }

    public static bool StartsWithWindows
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
