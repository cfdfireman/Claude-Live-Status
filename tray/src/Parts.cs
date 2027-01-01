using System.Runtime.InteropServices;

namespace LiveStatus;

/// <summary>
/// What lies where on the taskbar. Windows 11 draws it as one surface, without a window for each thing, so this asks what a screen reader
/// would ask. That takes about a tenth of a second and waits for the taskbar: never on the thread of a window.
/// </summary>
public sealed class Parts
{
    public sealed record Part(string Kind, string Id, Rectangle At);
    /// <summary>Where the things by the clock begin, with the arrow for the hidden ones if it is there, and where the buttons of the programs end, or null where that can't be told.</summary>
    public readonly record struct Gap(int Arrow, int? Apps);

    /// <summary>Nobody tells when a program was opened, so it is looked at this often.</summary>
    public static readonly TimeSpan Every = TimeSpan.FromSeconds(10);
    readonly Func<IReadOnlyList<Part>> _read;
    readonly object _lock = new();
    (Taskbar.Bar Bar, Gap Gap)? _known;
    (Rectangle, int) _asked;
    DateTimeOffset _at;
    bool _isReading;
    public Parts(Func<IReadOnlyList<Part>>? read = null) => _read = read ?? Read;

    /// <summary>
    /// The arrow is the first thing by the clock, or that is where it would be. It is told by what it is and not by its name, which is in the
    /// language of Windows. Null where nothing is known by that: another Windows names its parts differently.
    /// </summary>
    public static Gap? Find(IReadOnlyList<Part> parts, Rectangle bar)
    {
        // What is as wide as half the taskbar holds the others.
        var all = parts.Where(p => p.At.Width > 0 && p.At.Width < bar.Width / 2 && p.At.IntersectsWith(bar) && p.At.Left >= bar.Left && p.At.Right <= bar.Right).ToList();
        var tray = all.Where(p => p.Kind.StartsWith("SystemTray.", StringComparison.Ordinal)).ToList();
        if (tray.Count == 0) return null;
        var arrow = tray.Min(p => p.At.Left);
        // Start11 and its like draw buttons of their own in a window over those of Windows, which they squeeze out of sight, and tell nobody where theirs end.
        if (parts.Any(p => p.Kind == "#32770" && p.At.Width >= bar.Width / 2 && p.At.Height > bar.Height / 2 && p.At.IntersectsWith(bar)
            || p.Kind.StartsWith("Taskbar.TaskListButton", StringComparison.Ordinal) && p.At.Width > 0 && p.At.Width < p.At.Height / 2)) return new(arrow, null);
        var apps = all.Where(p => (p.Kind.StartsWith("Taskbar.", StringComparison.Ordinal) || p.Kind.EndsWith("Button", StringComparison.Ordinal)) && p.At.Right <= arrow && !tray.Contains(p)).Select(p => p.At.Right);
        return new(arrow, apps.Append(bar.Left).Max());
    }

    /// <summary>
    /// The taskbar with what was found on it last. Looks again beside, where that is long ago or something moved. Until that is done, what was
    /// known moves along with the icons by the clock, and a taskbar nothing is known of stays as it came.
    /// </summary>
    public Taskbar.Bar On(Taskbar.Bar bar, DateTimeOffset now)
    {
        lock (_lock)
        {
            if (!_isReading && bar.At.Width > bar.At.Height && ((bar.At, bar.Clock) != _asked || now - _at >= Every || now < _at))
            {
                (_isReading, _asked, _at) = (true, (bar.At, bar.Clock), now);
                Task.Run(() =>
                {
                    Gap? gap = null;
                    try { gap = Find(_read(), bar.At); }
                    // The taskbar went away while it was asked, or does not answer.
                    catch (Exception e) when (e is COMException or InvalidCastException or InvalidOperationException or UnauthorizedAccessException or TimeoutException) { }
                    lock (_lock) { _isReading = false; if (gap is { } g) _known = (bar, g); else if (_known?.Bar.At != bar.At) _known = null; }
                });
            }
            if (_known is not { } k || k.Bar.At != bar.At) return bar;
            return bar with { Clock = Math.Clamp(k.Gap.Arrow + bar.Clock - k.Bar.Clock, bar.At.Left, bar.At.Right), Apps = k.Gap.Apps };
        }
    }
    public bool IsReading { get { lock (_lock) return _isReading; } }

    // ---- What Windows tells a screen reader ----

    const int Place = 30001, Id = 30011, Kind = 30012, Descendants = 4;
    public static IReadOnlyList<Part> Read()
    {
        var bar = FindWindowW("Shell_TrayWnd", null);
        if (bar == IntPtr.Zero) return [];
        var ask = (IAutomation)new Automation();
        ask.CreateCacheRequest(out var with);
        foreach (var what in new[] { Place, Id, Kind }) with.AddProperty(what);
        ask.ElementFromHandle(bar, out var top);
        ask.CreateTrueCondition(out var any);
        // All in one go: to ask for each thing by itself would take ten times as long.
        top.FindAllBuildCache(Descendants, any, with, out var found);
        found.Length(out var count);
        List<Part> parts = [];
        for (var i = 0; i < Math.Min(count, 500); i++)
        {
            found.GetElement(i, out var one);
            one.GetCachedPropertyValue(Place, out var at); one.GetCachedPropertyValue(Id, out var id); one.GetCachedPropertyValue(Kind, out var kind);
            if (at is double[] { Length: 4 } r && r.All(double.IsFinite)) parts.Add(new(kind as string ?? "", id as string ?? "", new((int)r[0], (int)r[1], (int)r[2], (int)r[3])));
        }
        return parts;
    }

    // Only what is used has its right form here. The others keep the order, which is what counts.
    [ComImport, Guid("ff48dba4-60ef-4201-aa87-54103eef594e")] class Automation;
    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAutomation
    {
        void CompareElements(); void CompareRuntimeIds(); void GetRootElement();
        void ElementFromHandle(IntPtr window, out IElement found);
        void ElementFromPoint(); void GetFocusedElement(); void GetRootElementBuildCache(); void ElementFromHandleBuildCache(); void ElementFromPointBuildCache(); void GetFocusedElementBuildCache();
        void CreateTreeWalker(); void ControlViewWalker(); void ContentViewWalker(); void RawViewWalker(); void RawViewCondition(); void ControlViewCondition(); void ContentViewCondition();
        void CreateCacheRequest(out ICache made);
        void CreateTrueCondition([MarshalAs(UnmanagedType.IUnknown)] out object made);
    }
    [ComImport, Guid("b32a92b5-bc25-4078-9c08-d7ee95c48e03"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICache { void AddProperty(int what); }
    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IElement
    {
        void SetFocus(); void GetRuntimeId(); void FindFirst(); void FindAll(); void FindFirstBuildCache();
        void FindAllBuildCache(int how, [MarshalAs(UnmanagedType.IUnknown)] object which, ICache with, out IFound found);
        void BuildUpdatedCache(); void GetCurrentPropertyValue(); void GetCurrentPropertyValueEx();
        void GetCachedPropertyValue(int what, [MarshalAs(UnmanagedType.Struct)] out object? value);
    }
    [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFound { void Length(out int count); void GetElement(int at, out IElement one); }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string kind, string? name);
}
