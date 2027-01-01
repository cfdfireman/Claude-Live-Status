using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace LiveStatus;

/// <summary>Colors and the drawn tray icon.</summary>
public static class Look
{
    public sealed record Theme(Color Back, Color Text, Color Soft, Color Line)
    {
        /// <summary>What words stand on at the worst: what is behind the glass can shine through. Without glass this is Back.</summary>
        public Color Under { get => field.A == 0 ? Back : field; init; }
        /// <summary>A color for words, changed just as much as it takes to be read here. On a patch of its own color, tint says how strong that is.</summary>
        public Color Ink(Color color, double tint = 0) => Look.Ink(color, Mix(Under, color, tint), Text.R > 128);
    }
    /// <summary>The contrast that small words need (WCAG 2.2, 1.4.3).</summary>
    public const double Enough = 4.5;
    public static Color Ink(Color color, Color on, bool isDark)
    {
        var (c, part) = (color, 0.0);
        while (Contrast(c, on) < Enough && part < 1) c = Mix(color, isDark ? Color.White : Color.Black, part += .05);
        return c;
    }
    public static Color Mix(Color a, Color b, double part)
    {
        int One(int x, int y) => (int)Math.Round(x + (y - x) * Math.Clamp(part, 0, 1));
        return Color.FromArgb(One(a.R, b.R), One(a.G, b.G), One(a.B, b.B));
    }
    public static double Contrast(Color a, Color b)
    {
        static double One(int v) => v / 255.0 is var s && s <= .04045 ? s / 12.92 : Math.Pow((s + .055) / 1.055, 2.4);
        static double Light(Color c) => .2126 * One(c.R) + .7152 * One(c.G) + .0722 * One(c.B);
        var (x, y) = (Light(a) + .05, Light(b) + .05);
        return x > y ? x / y : y / x;
    }
    public static readonly Theme Light = new(Color.FromArgb(250, 249, 246), Color.FromArgb(28, 27, 25), Color.FromArgb(103, 100, 94), Color.FromArgb(226, 223, 216));
    public static readonly Theme Dark = new(Color.FromArgb(38, 37, 35), Color.FromArgb(242, 240, 235), Color.FromArgb(170, 166, 158), Color.FromArgb(62, 60, 57));
    /// <summary>Optional warm plum-espresso palette matching Emberjar's web UI.</summary>
    public static readonly Theme Warm = new(Color.FromArgb(33, 21, 27), Color.FromArgb(251, 238, 232), Color.FromArgb(195, 164, 166), Color.FromArgb(75, 50, 60));
    public static readonly Theme WarmPill = new(Color.FromArgb(29, 18, 23), Color.FromArgb(251, 238, 232), Color.FromArgb(195, 164, 166), Color.FromArgb(75, 50, 60));

    /// <summary>Emberjar's coral accent color for tabs, links and emphasized controls.</summary>
    public static Color Accent(bool isDark) => isDark ? Color.FromArgb(255, 122, 82) : Color.FromArgb(201, 49, 29);

    /// <summary>light, dark, emberjar, or system.</summary>
    public static string Choice { get; private set; } = "system";
    /// <summary>From now on in these colors. Windows that are open already have to be made anew.</summary>
    public static void Use(string choice)
    {
        Choice = choice;
        Application.SetColorMode(choice switch { "light" => SystemColorMode.Classic, "dark" or "emberjar" => SystemColorMode.Dark, _ => SystemColorMode.System });
    }

    public static Theme Current()
    {
        if (Choice == "emberjar") return Warm;
        if (Choice != "system") return Choice == "dark" ? Dark : Light;
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is 0 ? Dark : Light;
    }

    /// <summary>The colors of the taskbar: Windows has a choice of its own for it.</summary>
    public static Theme OfTaskbar(Theme dark)
    {
        if (Choice == "emberjar") return WarmPill;
        if (Choice != "system") return Choice == "dark" ? dark : Light;
        return IsTaskbarLight() ? Light : dark;
    }
    /// <summary>As Windows has it, whatever was chosen for this app: the icon lies on the real taskbar.</summary>
    public static bool IsTaskbarLight()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("SystemUsesLightTheme") is 1;
    }

    public static Color Of(State state) => state switch
    {
        State.Waiting or State.Maybe => Color.FromArgb(229, 165, 10),
        State.Error => Color.FromArgb(208, 69, 63),
        State.Working => Color.FromArgb(217, 119, 87),
        State.Idle => Color.FromArgb(79, 168, 122),
        _ => Color.FromArgb(139, 137, 131),
    };

    /// <summary>Data on its way to this computer is blue, and what leaves it orange, as on the hub's page.</summary>
    public static Color OfFlow(bool isDown, bool isDark) => Color.FromArgb(255, Color.FromArgb(isDown ? isDark ? 0x74b3f2 : 0x2472c8 : isDark ? 0xf0906b : 0xc4572f));

    /// <summary>The color of an agent's trade, that of the panel (ROLE in hooks/agents.ts).</summary>
    public static Color OfTrade(string trade, bool isDark)
    {
        var (light, dark) = trade switch
        {
            "suche" => (0x12806f, 0x58c9b6), "code" => (0x2472c8, 0x74b3f2), "test" => (0x1f8a5b, 0x5fcb98), "plan" => (0xa36500, 0xf2bc4b),
            "design" => (0xa8437f, 0xec92c5), "grafik" => (0x66770f, 0xc3d45a), "ton" => (0x94551a, 0xe0a56a), "text" => (0x6a5fd8, 0xaba4ff),
            "daten" => (0x1b7fa6, 0x66c3e6), "spiel" => (0x8a3fc4, 0xcf9cf5), "technik" => (0x5d6470, 0xaab2bf), _ => (0xc4572f, 0xf0906b),
        };
        return Color.FromArgb(255, Color.FromArgb(isDark ? dark : light));
    }

    static readonly Dictionary<(State, int), byte[]> _jars = [];
    static (int, bool) _jarsOf;

    /// <summary>The icon by the clock, a jar of embers. Each picture of it is drawn once and kept, as it moves all the time while a tool works. Only for the window's thread.</summary>
    public static Icon Tray(State state, int step, int size, bool isLight)
    {
        // Another scaling or another color of the taskbar: what was kept is of no use any more.
        if (_jarsOf != (size, isLight)) { _jars.Clear(); _jarsOf = (size, isLight); }
        var key = (state, state == State.Working ? step % Jar.Steps : 0);
        if (!_jars.TryGetValue(key, out var file))
        {
            using var image = Jar.Draw(state, step, size, isLight);
            file = _jars[key] = AsIcon(image);
        }
        return new(new MemoryStream(file), size, size);
    }

    /// <summary>A picture as the file of an icon. Bitmap.GetHicon would be shorter, but makes every soft edge darker than it was drawn.</summary>
    public static byte[] AsIcon(Bitmap image)
    {
        var (wide, tall) = (image.Width, image.Height);
        // Behind the picture Windows wants a mask of one bit for each pixel, in rows of whole 4 bytes. How clear a pixel is stands in the picture, so it stays empty.
        var mask = (wide + 31) / 32 * 4 * tall;
        using var file = new MemoryStream();
        using var to = new BinaryWriter(file);
        foreach (var n in new short[] { 0, 1, 1 }) to.Write(n);
        to.Write((byte)wide); to.Write((byte)tall); to.Write((short)0); to.Write((short)1); to.Write((short)32); to.Write(40 + wide * tall * 4 + mask); to.Write(22);
        to.Write(40); to.Write(wide); to.Write(tall * 2); to.Write((short)1); to.Write((short)32);
        for (var n = 0; n < 6; n++) to.Write(0);
        for (var y = tall - 1; y >= 0; y--) for (var x = 0; x < wide; x++) to.Write(image.GetPixel(x, y).ToArgb());
        to.Write(new byte[mask]);
        return file.ToArray();
    }

    /// <summary>
    /// The sign of a state in the list and on the island, told apart by shape as well as by color: a turning arc works, "!" needs you, a hollow
    /// one may, a cross failed, a full disc is idle, a ring has nothing to show.
    /// </summary>
    public static void Sign(Graphics g, State state, int step, Rectangle at)
    {
        var before = g.Save();
        g.TranslateTransform(at.X, at.Y);
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var u = at.Width / 16f;
            var color = Of(state);
            using var fill = new SolidBrush(color);
            using var ring = new Pen(color, 2.4f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var white = new Pen(Color.White, 2f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            var all = new RectangleF(1 * u, 1 * u, 14 * u, 14 * u);
            var inner = new RectangleF(2.4f * u, 2.4f * u, 11.2f * u, 11.2f * u);
            switch (state)
            {
                case State.Working:
                    g.DrawArc(ring, inner, step * 45 % 360, 250);
                    g.FillEllipse(fill, 5.8f * u, 5.8f * u, 4.4f * u, 4.4f * u);
                    break;
                case State.Waiting:
                    g.FillEllipse(fill, all);
                    g.DrawLine(white, 8 * u, 4.4f * u, 8 * u, 8.6f * u);
                    g.FillEllipse(Brushes.White, 6.9f * u, 10.6f * u, 2.2f * u, 2.2f * u);
                    break;
                case State.Maybe:
                    // The same sign, but hollow.
                    using (var thin = new Pen(color, 1.8f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawEllipse(thin, 1.9f * u, 1.9f * u, 12.2f * u, 12.2f * u);
                        g.DrawLine(thin, 8 * u, 5 * u, 8 * u, 8.4f * u);
                    }
                    g.FillEllipse(fill, 7f * u, 10.2f * u, 2f * u, 2f * u);
                    break;
                case State.Error:
                    g.FillEllipse(fill, all);
                    g.DrawLine(white, 5.5f * u, 5.5f * u, 10.5f * u, 10.5f * u);
                    g.DrawLine(white, 10.5f * u, 5.5f * u, 5.5f * u, 10.5f * u);
                    break;
                case State.Idle:
                    g.FillEllipse(fill, 2.5f * u, 2.5f * u, 11 * u, 11 * u);
                    break;
                default:
                    g.DrawEllipse(ring, inner);
                    break;
            }
        }
        g.Restore(before);
    }
}
