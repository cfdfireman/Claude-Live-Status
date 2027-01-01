using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace LiveStatus;

/// <summary>Colors and the drawn tray icon.</summary>
public static class Look
{
    public sealed record Theme(Color Back, Color Text, Color Soft, Color Line);
    public static readonly Theme Light = new(Color.FromArgb(250, 249, 246), Color.FromArgb(28, 27, 25), Color.FromArgb(103, 100, 94), Color.FromArgb(226, 223, 216));
    public static readonly Theme Dark = new(Color.FromArgb(38, 37, 35), Color.FromArgb(242, 240, 235), Color.FromArgb(170, 166, 158), Color.FromArgb(62, 60, 57));

    /// <summary>light, dark, or system.</summary>
    public static string Choice { get; private set; } = "system";
    /// <summary>From now on in these colors. Windows that are open already have to be made anew.</summary>
    public static void Use(string choice)
    {
        Choice = choice;
        Application.SetColorMode(choice switch { "light" => SystemColorMode.Classic, "dark" => SystemColorMode.Dark, _ => SystemColorMode.System });
    }

    public static Theme Current()
    {
        if (Choice != "system") return Choice == "dark" ? Dark : Light;
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is 0 ? Dark : Light;
    }

    /// <summary>The colors of the taskbar: Windows has a choice of its own for it.</summary>
    public static Theme OfTaskbar(Theme dark)
    {
        if (Choice != "system") return Choice == "dark" ? dark : Light;
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("SystemUsesLightTheme") is 1 ? Light : dark;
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

    /// <summary>
    /// The icon, told apart by shape as well as by color: a turning arc works, "!" needs you, a hollow one may, a cross failed, a full disc is
    /// idle, a ring has nothing to show.
    /// </summary>
    public static Icon Tray(State state, int step, int size)
    {
        using var image = new Bitmap(size, size);
        using (var g = Graphics.FromImage(image)) Sign(g, state, step, new(0, 0, size, size));
        var handle = image.GetHicon();
        // A copy of its own, so that Windows' handle can be given back at once.
        try { using var borrowed = Icon.FromHandle(handle); return (Icon)borrowed.Clone(); }
        finally { DestroyIcon(handle); }
    }

    /// <summary>The same sign, drawn anywhere.</summary>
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

    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
}
