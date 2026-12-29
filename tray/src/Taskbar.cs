using System.Runtime.InteropServices;
using System.Text;

namespace LiveStatus;

/// <summary>
/// Keeps the island on the taskbar. Windows 11 lets no program put anything into it, so the island lies on top, moves with it
/// and gives way to a full screen.
/// </summary>
public static class Taskbar
{
    /// <summary>The main taskbar, where its icons by the clock begin, and the screen it is on.</summary>
    public sealed record Bar(Rectangle At, int Clock, Rectangle Screen, Rectangle Free)
    {
        /// <summary>At the foot or the head of the screen, and not hidden away: only there is room for the pill.</summary>
        public bool HasRoom(int high) => At.Width > At.Height && Screen.Contains(At) && At.Height >= high;
    }

    public static Bar? Find()
    {
        var bar = FindWindowW("Shell_TrayWnd", null);
        if (bar == IntPtr.Zero || !GetWindowRect(bar, out var r)) return null;
        var at = r.Area;
        var icons = FindWindowExW(bar, IntPtr.Zero, "TrayNotifyWnd", null);
        var clock = icons != IntPtr.Zero && GetWindowRect(icons, out var n) && n.Left > at.Left && n.Left < at.Right ? n.Left : at.Right;
        var screen = Screen.FromRectangle(at);
        return new(at, clock, screen.Bounds, screen.WorkingArea);
    }

    /// <summary>
    /// The pill lies in the middle of the taskbar's height, by the icons at the clock or where the person dragged it. The open
    /// list stands beside the taskbar, over the same place. Where there is no room on it, the pill stands beside it too.
    /// </summary>
    public static Point Place(Bar bar, Size size, int? middle, bool isOpen, int gap)
    {
        var last = Math.Max(bar.Screen.Left + gap, bar.Clock - gap - size.Width);
        // By the clock it is held by its right edge: its words change all the time.
        var x = middle is { } m ? m - size.Width / 2 : last;
        if (!isOpen && bar.HasRoom(size.Height)) return new(Math.Clamp(x, bar.At.Left + gap, Math.Max(bar.At.Left + gap, last)), bar.At.Top + (bar.At.Height - size.Height) / 2);
        var isAbove = bar.At.Top + bar.At.Height / 2 < bar.Screen.Top + bar.Screen.Height / 2 && bar.At.Width > bar.At.Height;
        return new(Math.Clamp(x, bar.Free.Left + gap, Math.Max(bar.Free.Left + gap, bar.Free.Right - gap - size.Width)),
            isAbove ? bar.Free.Top + gap : Math.Max(bar.Free.Top, bar.Free.Bottom - gap - size.Height));
    }

    /// <summary>Dropped on the taskbar it stays there. Once it does, it takes a real pull to get it off.</summary>
    public static bool Holds(Bar bar, Rectangle island, bool isDocked, int pull)
    {
        var at = bar.At;
        if (isDocked) at.Inflate(0, pull);
        return bar.At.Width > bar.At.Height && bar.Screen.IntersectsWith(bar.At) && at.IntersectsWith(island);
    }

    /// <summary>A film or a game fills that screen: the taskbar is not to be seen then, and what lies on it should not be either.</summary>
    public static bool IsFull(Rectangle screen)
    {
        var front = GetForegroundWindow();
        if (front == IntPtr.Zero || front == GetShellWindow() || !GetWindowRect(front, out var r)) return false;
        var name = new StringBuilder(64);
        GetClassNameW(front, name, name.Capacity);
        return Fills(r.Area, screen, name.ToString());
    }
    /// <summary>The desktop itself, and what Windows shows over it, are as large as the screen too.</summary>
    public static bool Fills(Rectangle window, Rectangle screen, string kind) =>
        window.Contains(screen) && kind is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "XamlExplorerHostIslandWindow" or "Windows.UI.Core.CoreWindow" or "ForegroundStaging");

    /// <summary>A click on the taskbar brings it before the island. Only then the island is brought forward again, so that menus stay in front.</summary>
    public static void Raise(IntPtr island)
    {
        var bar = FindWindowW("Shell_TrayWnd", null);
        var above = island;
        for (var i = 0; i < 500 && (above = GetWindow(above, 3)) != IntPtr.Zero; i++)
            if (above == bar) { SetWindowPos(island, -1, 0, 0, 0, 0, 0x1 | 0x2 | 0x10); return; }
    }

    [StructLayout(LayoutKind.Sequential)] struct Sides { public int Left, Top, Right, Bottom; public readonly Rectangle Area => Rectangle.FromLTRB(Left, Top, Right, Bottom); }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string kind, string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string kind, string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr window, StringBuilder name, int most);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Sides at);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, int which);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int wide, int high, int how);
}
