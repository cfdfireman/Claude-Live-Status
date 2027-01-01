using System.Runtime.InteropServices;
using System.Text;

namespace LiveStatus;

/// <summary>What lies above what on the screen: the island above all windows, in front until another is clicked, or behind the one in use.</summary>
public static class Layer
{
    public const int TopMost = 0x8;
    const int Stay = 0x1 | 0x2 | 0x10, Caption = 0xC00000;

    public static void Above(IntPtr window) => SetWindowPos(window, -1, 0, 0, 0, 0, Stay);
    /// <summary>In front now, but whatever is clicked next may cover it. By way of the top: from the background Windows does not let it past the window in use.</summary>
    public static void Front(IntPtr window) { Above(window); SetWindowPos(window, -2, 0, 0, 0, 0, Stay); }
    /// <summary>Behind the window that is in use, with its dialogs. The desktop is no such window: behind that nobody would find it.</summary>
    public static void Behind(IntPtr window, IntPtr front)
    {
        SetWindowPos(window, -2, 0, 0, 0, 0, Stay);
        if (front == IntPtr.Zero || front == window || IsShell(front)) return;
        // A dialog lies before the window it belongs to. Some windows belong to one that is never seen: that one says nothing.
        for (var i = 0; i < 50 && GetWindow(front, 4) is var owner && owner != IntPtr.Zero && IsWindowVisible(owner); i++) front = owner;
        if (!IsAbove(front)) SetWindowPos(window, front, 0, 0, 0, 0, Stay);
    }
    /// <summary>It gets the keyboard, as far as Windows allows it.</summary>
    public static void Use(IntPtr window) => SetForegroundWindow(window);
    public static bool IsAbove(IntPtr window) => (GetWindowLongW(window, -20) & TopMost) != 0;
    public static IntPtr InUse() => GetForegroundWindow();
    /// <summary>A mouse button is down, or was since this was last asked.</summary>
    public static bool IsClicked() => new[] { 1, 2, 4 }.Select(GetAsyncKeyState).ToList().Any(k => (k & 0x8001) != 0);

    /// <summary>
    /// The window that fills this screen, such as a game or a film: the one in use, or the one that did so last and still can be seen while the person works
    /// on another screen. Zero: none does.
    /// </summary>
    public static IntPtr Filling(Rectangle screen, IntPtr front, IntPtr last)
    {
        if (Fills(front, screen)) return front;
        return last != IntPtr.Zero && last != front && IsWindowVisible(last) && !IsIconic(last) && Fills(last, screen) && !(Of(front) is { } at && at.IntersectsWith(screen)) ? last : IntPtr.Zero;
    }
    // Where the taskbar hides itself, a window that is only made large covers the screen as well. That one still has its title.
    static bool Fills(IntPtr window, Rectangle screen) => Of(window) is { } at && Taskbar.Fills(at, screen, KindOf(window)) && !(IsZoomed(window) && (GetWindowLongW(window, -16) & Caption) == Caption);
    static bool IsShell(IntPtr window) => KindOf(window) is "Progman" or "WorkerW" or "Shell_TrayWnd";
    static string KindOf(IntPtr window) { var name = new StringBuilder(64); _ = GetClassNameW(window, name, name.Capacity); return name.ToString(); }
    static Rectangle? Of(IntPtr window) => window != IntPtr.Zero && GetWindowRect(window, out var r) ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : null;

    [StructLayout(LayoutKind.Sequential)] struct Sides { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int wide, int high, int how);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, int which);
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr window, int which);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Sides at);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr window, StringBuilder name, int most);
}
