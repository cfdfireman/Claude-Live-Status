using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;

namespace LiveStatus;

/// <summary>
/// A little figure for each tool that acts out its state. Claude's, the laptop and the nightcap are those of the panel
/// (hooks/agents.ts, MIT, by Cyberbot); the others are drawn for this app in the same manner, and are nobody's logo.
/// </summary>
public static class Figures
{
    public enum Mood { Works, Asks, Done, Failed, Sleeps }

    /// <summary>Switched off in the settings, plain signs take their place.</summary>
    public static bool AreOn { get; set; } = true;

    const string Clay = "d97757", Ink = "1f1e1d", Paper = "f4f1ea", Gold = "f2bd4b", Red = "c8323c", Violet = "5d54c4";

    // On a grid of 49 by 32: the head's top edge is at 11, its middle at 22, the feet stand at 31. Each piece: x y width height color.
    sealed record Look(string Color, string Body, string Wears, string Eyes = Ink, float ArmLeft = 9, float ArmRight = 32);

    static readonly Dictionary<string, Look> All = new()
    {
        ["claude"] = new(Clay, $"12 11 20 14 {Clay}", $"16 8 12 3 {Gold};16 5 2 3 {Gold};21 5 2 3 {Gold};26 5 2 3 {Gold};21 9 2 1 {Red}"),
        // A robot with a screen for a face.
        ["codex"] = new("7488a3", "12 11 20 14 7488a3;14 13 16 8 171a21;10 14 2 4 56677f;32 14 2 4 56677f;19 23 6 1 56677f", "21.5 6 1 5 8d94a3;20.5 4 3 3 5fcb98", "8fe3bd", 8, 33),
        // A star.
        ["gemini"] = new("8f8cf4", "21 3 2 4 b9c6ff;19 6 6 4 a7b1fb;16 9 12 3 9b9ef8;12 12 20 3 8f8cf4;9 14 26 6 8f8cf4;12 20 20 3 807be8;16 23 12 2 7670dc", "6 5 1 3 cfd8ff;5 6 3 1 cfd8ff;36 3 1 3 cfd8ff;35 4 3 1 cfd8ff", Ink, 6, 35),
        // A pilot: cap, goggles, scarf.
        ["copilot"] = new("4aa3a8", "12 11 20 14 4aa3a8", $"12 7 20 5 6e4f35;15 6 14 1 6e4f35;10 10 3 8 6e4f35;31 10 3 8 6e4f35;14 7 7 5 3a3f4a;23 7 7 5 3a3f4a;15 8 5 3 bfe6ff;24 8 5 3 bfe6ff;21 9 2 1 3a3f4a;12 22 20 3 {Red};28 24 3 4 a3252f"),
        // A mouse pointer, its tip at the top left.
        ["cursor"] = new("aeb6c6", "12 3 3 3 e6e9ef;12 6 7 3 e6e9ef;12 9 13 2 e6e9ef;12 11 20 14 dfe3ea;30 13 2 12 aeb6c6;12 23 20 2 c3cad6", ""),
        // A box between two brackets.
        ["opencode"] = new("d9a441", $"12 11 20 14 454b58;12 11 20 2 {Gold};12 13 20 1 343944", $"6 8 2 14 {Gold};6 8 4 2 {Gold};6 20 4 2 {Gold};36 8 2 14 {Gold};34 8 4 2 {Gold};34 20 4 2 {Gold}", Paper, 9, 32),
        // A kangaroo with its pouch.
        ["cline"] = new("b98252", "12 11 20 14 b98252;14 3 3 9 b98252;27 3 3 9 b98252;15 4 1 7 ecc7a0;28 4 1 7 ecc7a0;18 19 8 3 ecc7a0;21 19 2 1 1f1e1d;16 23 12 2 8f5f36", ""),
        // A weight with its handle.
        ["kilo"] = new("e0b13a", "16 4 12 2 7d8799;16 4 2 7 7d8799;26 4 2 7 7d8799;14 9 16 3 e0b13a;12 11 20 14 e0b13a;10 20 24 5 c4952a", "", Ink, 7, 34),
        // A messenger with wings on the helmet.
        ["hermes"] = new("5fbf8f", "12 11 20 14 5fbf8f", $"13 8 18 4 {Gold};17 6 10 2 {Gold};12 11 20 1 d99c22;5 3 6 2 {Paper};6 5 6 2 {Paper};8 7 5 2 {Paper};33 3 6 2 {Paper};32 5 6 2 {Paper};31 7 5 2 {Paper}"),
        // A snail: its house is always with it.
        ["ollama"] = new("a9b7a0", "12 11 20 14 a9b7a0;15 4 2 7 a9b7a0;27 4 2 7 a9b7a0;14 2 4 3 8b9b82;26 2 4 3 8b9b82", "34 10 9 13 c58b62;36 8 5 2 c58b62;36 13 5 7 9a6846;38 15 2 3 e6b48c", Ink, 9, 31),
        // A house with a chimney.
        ["lmstudio"] = new("7c86d9", "12 11 20 14 7c86d9;10 9 24 3 4d55a8;14 6 16 3 4d55a8;18 3 8 3 4d55a8;27 2 3 5 8d94a3", $"19 21 6 4 {Gold}", Paper),
        // A lantern.
        ["jan"] = new("e2a74c", "12 11 20 14 e2a74c;14 8 16 3 5b4a3a;17 6 10 2 5b4a3a;13 23 18 2 5b4a3a", "17 1 10 2 8d94a3;16 2 2 5 8d94a3;26 2 2 5 8d94a3"),
    };

    public static bool Has(string tool) => AreOn && All.ContainsKey(tool);
    public static IReadOnlyCollection<string> Tools => All.Keys;

    /// <summary>A turn that has just ended is a reason to be glad; after that there is time to sleep.</summary>
    public static Mood MoodOf(Card c, DateTimeOffset now) => c.State switch
    {
        State.Working => Mood.Works,
        State.Waiting or State.Maybe => Mood.Asks,
        State.Error => Mood.Failed,
        State.Idle when now - c.LastAt < TimeSpan.FromSeconds(30) => Mood.Done,
        _ => Mood.Sleeps,
    };

    /// <summary>The figure at its work on a tile. How long a step is, is set by the person.</summary>
    public static void Tile(Graphics g, string tool, Mood mood, int step, Rectangle at)
    {
        var look = All[tool];
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var tint = new SolidBrush(Color.FromArgb(42, Of(look.Color))))
        using (var shape = Round(at, at.Height * .19f)) g.FillPath(tint, shape);
        var u = at.Width / 49f;
        var p = new Brush_(g, at.X - u, at.Y + (at.Height - 33 * u) / 2, u);
        p.Put("4 31 38 1 28000000");
        if (mood is not (Mood.Sleeps or Mood.Done))
        {
            // The laptop: its lines are written one after the other.
            p.Put("35 20 14 10 3a3f4a;36 21 12 8 171a21;33 30 17 1 8d94a3");
            var t = mood == Mood.Works ? step % 14 : 14;
            var dim = mood == Mood.Failed ? "70" : "";
            p.Put($"37 22 {N(Math.Min(9, t * 3))} 1 {dim}{look.Color};37 24 {N(Math.Clamp((t - 3) * 3, 0, 7))} 1 {dim}aab2bf;37 26 {N(Math.Clamp((t - 6) * 3, 0, 8))} 1 {dim}aab2bf");
        }
        Body(p, look, mood, step);
        switch (mood)
        {
            case Mood.Asks:
                var up = step % 4 < 2 ? 0 : -1;
                p.Put($"3 {4 + up} 2 6 {Gold};3 {11 + up} 2 2 {Gold}");
                break;
            case Mood.Done:
                string[] colors = [Gold, "74b3f2", "ec92c5", "5fcb98"];
                for (var i = 0; i < 7; i++) p.Put($"{N(new[] { 4, 10, 35, 39, 44, 47, 2 }[i])} {N((i * 5 + step * 2) % 24)} 1.5 1.5 {colors[i % 4]}");
                break;
            case Mood.Failed:
                p.Put($"33 {N(12 + step % 6 * 1.5f)} 1.5 3 6aabf1");
                break;
            case Mood.Sleeps:
                var z = step / 2 % 6;
                Z(p, 37 + z * .5f, 12 - z, 1);
                if (z > 2) Z(p, 42 + z * .5f, 8 - z, .7f);
                break;
        }
    }

    /// <summary>The figure alone, small, for the island.</summary>
    public static void Small(Graphics g, string tool, Mood mood, int step, Rectangle at)
    {
        var u = at.Height / 30f;
        Body(new(g, at.X + at.Width / 2f - 22 * u, at.Y - 2 * u, u), All[tool], mood, step);
    }

    static void Body(Brush_ p, Look look, Mood mood, int step)
    {
        foreach (var x in new[] { 14, 17, 25, 28 }) p.Put($"{x} 25 2 6 {look.Color}");
        var dy = mood switch { Mood.Works or Mood.Asks => step % 4 < 2 ? 0 : -1, Mood.Done => step % 2 == 0 ? 0 : -3, Mood.Sleeps => step % 16 < 8 ? 0 : 1, _ => 0 };
        p = p with { Y = p.Y + dy * p.Unit };
        p.Put(look.Body);
        p.Put(mood switch
        {
            Mood.Sleeps => $"15 17 4 1 {look.Eyes};25 17 4 1 {look.Eyes}",
            Mood.Done => $"15 16 1 2 {look.Eyes};16 15 2 1 {look.Eyes};18 16 1 2 {look.Eyes};25 16 1 2 {look.Eyes};26 15 2 1 {look.Eyes};28 16 1 2 {look.Eyes}",
            Mood.Failed => string.Join(";", new[] { 15, 25 }.Select(x => $"{x} 15 1 1 {look.Eyes};{x + 1} 16 1 1 {look.Eyes};{x + 2} 17 1 1 {look.Eyes};{x + 2} 15 1 1 {look.Eyes};{x} 17 1 1 {look.Eyes}")),
            // They blink now and then.
            _ when step % 17 == 16 => $"16 16 2 1 {look.Eyes};26 16 2 1 {look.Eyes}",
            _ => $"16 15 2 3 {look.Eyes};26 15 2 3 {look.Eyes}",
        });
        // Asleep the crown is off: under the nightcap it has no room.
        if (mood != Mood.Sleeps || look != All["claude"]) p.Put(look.Wears);
        if (mood == Mood.Sleeps) p.Put($"14 8 16 3 {Violet};18 6 12 2 {Violet};27 5 6 2 {Violet};32 6 3 3 {Paper};13 10 18 1 {Paper}");
        var (l, r) = mood switch { Mood.Works => (step % 2 == 0 ? 17 : 15.5f, step % 2 == 0 ? 15.5f : 17), Mood.Done => (10, 10), _ => (17f, 17f) };
        var arm = mood == Mood.Done ? 5 : 4;
        p.Put($"{N(look.ArmLeft)} {N(l)} 3 {arm} {look.Color};{N(look.ArmRight)} {N(r)} 3 {arm} {look.Color}");
    }

    static void Z(Brush_ p, float x, float y, float k)
    {
        string At(float dx, float dy, float w, float h) => $"{N(x + dx * k)} {N(y + dy * k)} {N(w * k)} {N(h * k)} aba4ff";
        p.Put($"{At(0, 0, 4, 1)};{At(2, 1, 1.4f, 1)};{At(1, 2, 1.4f, 1)};{At(0, 3, 4, 1)}");
    }

    static string N(float x) => x.ToString(CultureInfo.InvariantCulture);
    static Color Of(string hex)
    {
        var n = uint.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return Color.FromArgb(unchecked((int)(hex.Length > 6 ? n : n | 0xFF000000)));
    }

    sealed record Brush_(Graphics G, float X, float Y, float Unit)
    {
        /// <summary>Both edges of a piece go to whole pixels, so that pieces side by side show no seam.</summary>
        public void Put(string pieces)
        {
            var before = G.SmoothingMode;
            G.SmoothingMode = SmoothingMode.None;
            foreach (var piece in pieces.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var v = piece.Split(' ');
                float F(int i) => float.Parse(v[i], CultureInfo.InvariantCulture);
                if (F(2) <= 0) continue;
                int l = (int)MathF.Round(X + F(0) * Unit), t = (int)MathF.Round(Y + F(1) * Unit);
                int r = Math.Max(l + 1, (int)MathF.Round(X + (F(0) + F(2)) * Unit)), b = Math.Max(t + 1, (int)MathF.Round(Y + (F(1) + F(3)) * Unit));
                using var fill = new SolidBrush(Of(v[4]));
                G.FillRectangle(fill, l, t, r - l, b - t);
            }
            G.SmoothingMode = before;
        }
    }

    static GraphicsPath Round(Rectangle at, float r)
    {
        var path = new GraphicsPath();
        path.AddArc(at.X, at.Y, 2 * r, 2 * r, 180, 90);
        path.AddArc(at.Right - 2 * r, at.Y, 2 * r, 2 * r, 270, 90);
        path.AddArc(at.Right - 2 * r, at.Bottom - 2 * r, 2 * r, 2 * r, 0, 90);
        path.AddArc(at.X, at.Bottom - 2 * r, 2 * r, 2 * r, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Whether Windows is set to show animations.</summary>
    public static bool MayMove => !SystemParametersInfoW(0x1042, 0, out var on, 0) || on != 0;
    [DllImport("user32.dll")] static extern bool SystemParametersInfoW(uint what, uint a, out int value, uint how);
}
