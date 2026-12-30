using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace LiveStatus;

/// <summary>Puts the emberjar program where a command line finds it, for as long as this PC is in the vault.</summary>
public static class Cli
{
    public static string Folder() => Path.Combine(Path.GetDirectoryName(Settings.Path)!, "bin");
    /// <summary>The person's own PATH, letter by letter. Null: there is none.</summary>
    public interface IPath { string? Value { get; set; } }
    sealed class Own : IPath
    {
        public string? Value
        {
            get { using var key = Registry.CurrentUser.OpenSubKey("Environment"); return key?.GetValue("Path", null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string; }
            set
            {
                using var key = Registry.CurrentUser.CreateSubKey("Environment");
                key.SetValue("Path", value!, RegistryValueKind.ExpandString);
                // So that programs started from now on have it.
                SendMessageTimeoutW(0xffff, 0x1a, 0, "Environment", 2, 1000, out _);
            }
        }
    }

    public static void Install(string folder, IPath? path = null)
    {
        Directory.CreateDirectory(folder);
        using var from = typeof(Cli).Assembly.GetManifestResourceStream("emberjar.exe")!;
        var program = new byte[from.Length];
        from.ReadExactly(program);
        var at = Path.Combine(folder, "emberjar.exe");
        // One that runs right now can't be replaced: the next start does it.
        try { if (!File.Exists(at) || !File.ReadAllBytes(at).AsSpan().SequenceEqual(program)) File.WriteAllBytes(at, program); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException && File.Exists(at)) { }
        path ??= new Own();
        var now = path.Value ?? "";
        if (!Has(now, folder)) path.Value = now.TrimEnd(';') is { Length: > 0 } had ? $"{had};{folder}" : folder;
    }
    public static void Remove(string folder, IPath? path = null)
    {
        path ??= new Own();
        if (path.Value is { } now && Has(now, folder)) path.Value = string.Join(';', now.Split(';').Where(p => !Is(p, folder)));
        try { File.Delete(Path.Combine(folder, "emberjar.exe")); if (Directory.Exists(folder)) Directory.Delete(folder); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    static bool Is(string part, string folder) => part.Trim().TrimEnd('\\').Equals(folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
    static bool Has(string all, string folder) => all.Split(';').Any(p => Is(p, folder));

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeoutW(IntPtr window, int message, IntPtr a, string b, int how, int wait, out IntPtr result);
}
