using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace LiveStatus;

/// <summary>How the person wants the list and the island: how round their corners are, how large their words, and in which font.</summary>
public static class Style
{
    public static int Corners { get; private set; } = Settings.Usual;
    public static int Text { get; private set; } = 100;
    /// <summary>Empty: the font of Windows.</summary>
    public static string Face { get; private set; } = "";

    /// <summary>From now on so. A font that is not on this PC any more, or never was, gives way to the one of Windows.</summary>
    public static void Use(Settings s) => (Corners, Text, Face) = (s.Corners, s.TextSize, Faces.Value.Any(f => f.Name == s.Face) ? s.Face : "");

    /// <summary>The scaling for all that grows with the words: they, their rows, and the figures and signs beside them.</summary>
    public static int Dpi(int dpi) => Math.Max(1, (int)Math.Round(dpi * Text / 100.0));
    /// <summary>A corner inside the list, such as that of a card, as round for its size as the list is.</summary>
    public static float Part(float usual) => usual * Corners / Settings.Usual;

    public static Font Plain(float pixels) => new(Face == "" ? "Segoe UI" : Face, pixels, GraphicsUnit.Pixel);
    public static Font Strong(float pixels) => Face == "" ? new("Segoe UI Semibold", pixels, GraphicsUnit.Pixel) : new(Face, pixels, FontStyle.Bold, GraphicsUnit.Pixel);

    /// <summary>The fonts on this PC that words can be read in: first those with letters of one width, then the others.</summary>
    public static readonly Lazy<IReadOnlyList<(string Name, bool IsFixed)>> Faces = new(Find);
    static IReadOnlyList<(string, bool)> Find()
    {
        // Windows says which of them have the letters of the alphabet, and which have one width. Those made of signs would show riddles.
        var found = new Dictionary<string, bool>();
        var screen = GetDC(IntPtr.Zero);
        try
        {
            var all = new LogFont { Name = "" };
            _ = EnumFontFamiliesExW(screen, ref all, (ref LogFont font, IntPtr _, int _, IntPtr _) => { found[font.Name] = (font.Pitch & 3) == 1; return 1; }, IntPtr.Zero, 0);
        }
        finally { _ = ReleaseDC(IntPtr.Zero, screen); }
        using var installed = new InstalledFontCollection();
        return [.. installed.Families.Where(f => found.ContainsKey(f.Name) && !f.Name.Contains("MDL2") && !f.Name.Contains("Icons") && f.IsStyleAvailable(FontStyle.Regular) && f.IsStyleAvailable(FontStyle.Bold))
            .Select(f => (f.Name, found[f.Name])).OrderBy(f => !f.Item2).ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    delegate int Each(ref LogFont font, IntPtr measures, int kind, IntPtr more);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct LogFont
    {
        public int High, Wide, Slant, Turn, Weight;
        public byte Italic, Underline, StrikeOut, Letters, Out, Clip, Quality, Pitch;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
    }
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern int EnumFontFamiliesExW(IntPtr dc, ref LogFont which, Each each, IntPtr more, int flags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
}
