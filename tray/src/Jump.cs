using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace LiveStatus;

/// <summary>A window on the screen, and which program it belongs to.</summary>
public sealed record Pane(IntPtr Handle, int Pid, string Title);

/// <summary>
/// Brings the window of a session to the front, and opens the very chat where its program has an address for it. Where several windows could be meant
/// and none of them names the project, nothing is done: the wrong window would be worse than none.
/// </summary>
public static class Jump
{
    /// <summary>All windows a person could see, the front one first.</summary>
    public static Func<IReadOnlyList<Pane>> Panes { get; set; } = Shown;
    public static Func<int, IReadOnlyList<(int Pid, string Name)>> Line { get; set; } = Host.Line;
    public static Func<string, int[]> Running { get; set; } = PidsOf;
    public static Func<IntPtr, bool> Front { get; set; } = ToFront;
    public static Func<IntPtr> InUse { get; set; } = Layer.InUse;
    public static Func<string, bool> Open { get; set; } = Start;

    // Without .exe. Only programs that have a window of their own.
    static string[] ProgramsOf(string app) => app switch
    {
        Apps.Desktop => ["claude", "codex", "chatgpt"],
        Apps.Code => ["code", "code - insiders", "vscodium"],
        Apps.Cursor => ["cursor"],
        Apps.Studio => ["studio64"],
        Apps.JetBrains => ["idea64", "pycharm64", "webstorm64", "rider64", "goland64", "clion64", "phpstorm64", "rubymine64", "rustrover64", "datagrip64"],
        Apps.Terminal => ["windowsterminal", "wezterm-gui", "alacritty"],
        _ => [],
    };

    /// <summary>The window a session is in, or null where that is not certain.</summary>
    public static Pane? WindowOf(Seat seat)
    {
        var panes = Panes();
        if (seat.Pid > 0)
            foreach (var (pid, _) in Line(seat.Pid))
                // All of these belong to the program it runs in. The one in front is the best guess where none names the project.
                if (panes.Where(p => p.Pid == pid).ToList() is { Count: > 0 } own) return Named(own, seat.Folder) ?? own[0];
        // A program for the terminal has no window itself: the one it runs in counts.
        var all = seat.Exe != "" ? [.. Running(seat.Exe).Select(pid => Line(pid).Select(at => panes.FirstOrDefault(p => p.Pid == at.Pid)).FirstOrDefault(p => p is not null)).OfType<Pane>().Distinct()]
            : ProgramsOf(seat.App).SelectMany(Running).ToHashSet() is var pids ? panes.Where(p => pids.Contains(p.Pid)).ToList() : [];
        return all.Count == 1 ? all[0] : Named(all, seat.Folder);
    }

    static Pane? Named(List<Pane> all, string folder)
    {
        if (folder == "") return null;
        var fits = all.Where(p => Names(p.Title, folder)).ToList();
        return fits.Count == 1 ? fits[0] : null;
    }

    /// <summary>Whether a title has this name in it, as a name of its own: app is not in "my-apple".</summary>
    public static bool Names(string title, string name)
    {
        for (var at = title.IndexOf(name, StringComparison.OrdinalIgnoreCase); at >= 0; at = title.IndexOf(name, at + 1, StringComparison.OrdinalIgnoreCase))
            if ((at == 0 || !IsPart(title[at - 1])) && (at + name.Length == title.Length || !IsPart(title[at + name.Length]))) return true;
        return false;
        static bool IsPart(char c) => char.IsLetterOrDigit(c) || c is '-' or '_';
    }

    /// <summary>False where there is no such window.</summary>
    public static bool To(Seat seat)
    {
        // These open the chat in the app of the tool itself, wherever that is.
        if (seat.Link != "" && seat.App == Apps.Desktop && Open(seat.Link)) return true;
        if (WindowOf(seat) is not { } pane || !Front(pane.Handle)) return false;
        // An editor takes such an address in the window it likes best: with one window only, it is the right one.
        if (seat.Link != "" && seat.App == Apps.Code && Panes().Count(p => p.Pid == pane.Pid) == 1) Open(seat.Link);
        return true;
    }

    /// <summary>Whether the person has it before them. Of an app that holds many chats nobody can say which one is open.</summary>
    public static bool IsSeen(Seat? seat) => seat is not null && seat.App != Apps.Desktop && WindowOf(seat) is { } pane && pane.Handle == InUse();

    // ---- Windows ----

    static IReadOnlyList<Pane> Shown()
    {
        List<Pane> all = [];
        EnumWindows((window, _) =>
        {
            // Not those within another one, without a name, or kept out of sight by Windows.
            if (!IsWindowVisible(window) || GetWindow(window, 4) != IntPtr.Zero || (GetWindowLongW(window, -20) & 0x80) != 0) return true;
            if (DwmGetWindowAttribute(window, 14, out var cloaked, sizeof(int)) == 0 && cloaked == 1) return true;
            var title = new StringBuilder(512);
            if (GetWindowTextW(window, title, title.Capacity) == 0) return true;
            _ = GetWindowThreadProcessId(window, out var pid);
            all.Add(new(window, pid, title.ToString()));
            return true;
        }, IntPtr.Zero);
        return all;
    }

    static int[] PidsOf(string program)
    {
        var all = Process.GetProcessesByName(program);
        try { return [.. all.Select(p => p.Id)]; }
        finally { foreach (var p in all) p.Dispose(); }
    }

    static bool ToFront(IntPtr window)
    {
        if (IsIconic(window)) ShowWindow(window, 9);
        // A click on this app has just given it the right to do so.
        SetForegroundWindow(window);
        if (GetForegroundWindow() == window) return true;
        // Windows did not hand it the keyboard, and would only let its button blink: then it at least comes before the others.
        Layer.Front(window);
        return BringWindowToTop(window);
    }

    static bool Start(string link)
    {
        // For one that no program takes, Windows would open a window of its own to choose one.
        var size = 0;
        if (AssocQueryStringW(0x1000, 20, link.Split(':')[0], null, null, ref size) < 0) return false;
        // The program that takes it may come to the front by itself.
        AllowSetForegroundWindow(-1);
        try { Process.Start(new ProcessStartInfo(link) { UseShellExecute = true })?.Dispose(); return true; }
        // No program for such an address.
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    delegate bool Each(IntPtr window, IntPtr with);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each, IntPtr with);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, int which);
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr window, int which);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr window, StringBuilder title, int most);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr window, out int pid);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int how);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int AssocQueryStringW(int flags, int what, string of, string? more, StringBuilder? to, ref int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int what, out int value, int size);
}
