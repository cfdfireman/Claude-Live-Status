using System.Runtime.InteropServices;
using System.Text;

namespace LiveStatus;

/// <summary>What lies above what on the screen: the island above all windows, in front until another is clicked, or behind the one in use.</summary>
public static class Layer
{
    public const int TopMost = 0x8, Tool = 0x80, Button = 0x40000;
    /// <summary>Layered, above all at first, not in Alt+Tab, not active by itself.</summary>
    public const int Floating = 0x80000 | TopMost | Tool | 0x8000000;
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

    /// <summary>Shows a picture with soft edges as the whole of a layered window, at this place.</summary>
    public static void Paint(Form window, Bitmap image, Point at)
    {
        _ = window.Handle;
        if (window.Bounds != new Rectangle(at, image.Size)) window.Bounds = new(at, image.Size);
        var screen = GetDC(IntPtr.Zero);
        var memory = CreateCompatibleDC(screen);
        var bits = image.GetHbitmap(Color.FromArgb(0));
        var old = SelectObject(memory, bits);
        try
        {
            var (size, zero) = (image.Size, Point.Empty);
            var blend = new Blend { Alpha = 255, Format = 1 };
            UpdateLayeredWindow(window.Handle, screen, ref at, ref size, memory, ref zero, 0, ref blend, 2);
        }
        finally { SelectObject(memory, old); DeleteObject(bits); DeleteDC(memory); ReleaseDC(IntPtr.Zero, screen); }
    }

    [StructLayout(LayoutKind.Sequential)] struct Blend { public byte Op, Flags, Alpha, Format; }
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, ref Point at, ref Size size, IntPtr from, ref Point fromAt, int key, ref Blend blend, int flags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr what);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr what);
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
