using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LiveStatus;

/// <summary>Designs for the icon by the clock, for its person to choose from. Nothing of this is in the app.</summary>
static class Icons
{
    public static readonly string[] Names = ["A  Ember ball", "B  Ember jar", "C  Flame", "D  Live bars"];
    static readonly State[] States = [State.Working, State.Waiting, State.Maybe, State.Error, State.Idle, State.None];
    static readonly string[] Words = ["working", "needs you", "may need you", "stopped", "idle", "nothing"];
    static Color Mix(Color a, Color b, float part) => Color.FromArgb((int)(a.A + (b.A - a.A) * part), (int)(a.R + (b.R - a.R) * part), (int)(a.G + (b.G - a.G) * part), (int)(a.B + (b.B - a.B) * part));
    static Color See(Color c, int alpha) => Color.FromArgb(alpha, c);

    /// <summary>Drawn four times as large and made small again: so soft edges stay clean at 16 pixels.</summary>
    public static Bitmap Draw(int design, bool isGlass, State state, int step, int size)
    {
        const int Times = 4;
        using var large = new Bitmap(size * Times, size * Times, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(large)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.ScaleTransform(size * Times / 16f, size * Times / 16f); (design switch { 0 => (Action<Graphics, bool, State, int>)Ball, 1 => Jar, 2 => Flame, _ => Bars })(g, isGlass, state, step); }
        var small = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; using var edge = new ImageAttributes(); edge.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(large, new Rectangle(0, 0, size, size), 0, 0, large.Width, large.Height, GraphicsUnit.Pixel, edge); }
        return small;
    }

    // ---- Glass: light from above, a glow from within, a bright rim ----

    static void Fill(Graphics g, GraphicsPath shape, Color color, bool isGlass, float strength = 1)
    {
        if (!isGlass) { using var flat = new SolidBrush(color); g.FillPath(flat, shape); return; }
        var at = shape.GetBounds(); at.Inflate(.05f, .05f); color = Strong(color);
        using (var body = new LinearGradientBrush(at, See(Mix(color, Color.White, .10f), (int)(255 * strength)), See(Mix(color, Color.Black, .24f), (int)(255 * strength)), 90f)) g.FillPath(body, shape);
        var before = g.Save(); g.SetClip(shape, CombineMode.Intersect);
        using (var glow = new GraphicsPath())
        {
            glow.AddEllipse(at.X - at.Width * .05f, at.Y + at.Height * .52f, at.Width * 1.1f, at.Height * .9f);
            using var light = new PathGradientBrush(glow) { CenterColor = See(Mix(color, Color.FromArgb(255, 244, 200), .48f), (int)(235 * strength)), SurroundColors = [See(color, 0)] }; g.FillPath(light, glow);
        }
        using (var shine = new GraphicsPath())
        {
            shine.AddEllipse(at.X + at.Width * .12f, at.Y + at.Height * .045f, at.Width * .76f, at.Height * .42f);
            using var light = new LinearGradientBrush(new RectangleF(at.X, at.Y, at.Width, at.Height * .48f), See(Color.White, 165), See(Color.White, 8), 90f); g.FillPath(light, shine);
        }
        g.Restore(before);
        using var rim = new Pen(See(Mix(color, Color.Black, .35f), (int)(200 * strength)), .5f) { Alignment = PenAlignment.Inset }; g.DrawPath(rim, shape);
    }
    /// <summary>Glass takes color away, so it begins with more of it.</summary>
    static Color Strong(Color c)
    {
        var grey = (c.R * .3f + c.G * .59f + c.B * .11f); int More(int v) => (int)Math.Clamp(grey + (v - grey) * 1.3f, 0, 255);
        return Color.FromArgb(c.A, More(c.R), More(c.G), More(c.B));
    }
    static GraphicsPath Oval(float x, float y, float w, float h) { var p = new GraphicsPath(); p.AddEllipse(x, y, w, h); return p; }
    static GraphicsPath Box(float x, float y, float w, float h, float r)
    {
        var p = new GraphicsPath(); var d = r * 2;
        p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90); p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
    static Pen Line(Color c, float w) => new(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
    // The word of each state as a shape, around a middle: nobody has to tell them by color.
    static void Mark(Graphics g, State state, float x, float y, float u, Color ink)
    {
        using var pen = Line(ink, 2f * u); using var dot = new SolidBrush(ink);
        if (state is State.Waiting or State.Maybe) { g.DrawLine(pen, x, y - 3.6f * u, x, y + .5f * u); g.FillEllipse(dot, x - 1.15f * u, y + 2.4f * u, 2.3f * u, 2.3f * u); }
        if (state == State.Error) { g.DrawLine(pen, x - 2.4f * u, y - 2.4f * u, x + 2.4f * u, y + 2.4f * u); g.DrawLine(pen, x + 2.4f * u, y - 2.4f * u, x - 2.4f * u, y + 2.4f * u); }
    }
    // At the foot, for shapes that stay to be seen behind it.
    static void Badge(Graphics g, State state, bool isGlass)
    {
        if (state is not (State.Waiting or State.Maybe or State.Error)) return;
        var color = Look.Of(state); var mode = g.CompositingMode;
        g.CompositingMode = CompositingMode.SourceCopy; using (var gone = new SolidBrush(Color.Transparent)) g.FillEllipse(gone, 6.3f, 6.3f, 10.4f, 10.4f); g.CompositingMode = mode;
        if (state == State.Maybe) { using var thin = new Pen(color, 1.5f); g.DrawEllipse(thin, 8f, 8f, 7.2f, 7.2f); Mark(g, state, 11.6f, 11.3f, .62f, color); return; }
        using var at = Oval(7.2f, 7.2f, 8.8f, 8.8f); Fill(g, at, color, isGlass); Mark(g, state, 11.6f, 11.4f, .72f, Color.White);
    }

    // ---- The four ----

    static void Ball(Graphics g, bool isGlass, State state, int step)
    {
        var color = Look.Of(state);
        using var all = Oval(.7f, .7f, 14.6f, 14.6f);
        if (state is State.None or State.Maybe)
        {
            if (isGlass) Fill(g, all, See(color, 255), true, .38f);
            using var ring = new Pen(color, 1.8f); g.DrawEllipse(ring, 1.7f, 1.7f, 12.6f, 12.6f); if (state == State.Maybe) Mark(g, state, 8, 7.7f, .95f, isGlass ? Color.White : color); return;
        }
        Fill(g, all, color, isGlass);
        if (state == State.Working) { using var arc = Line(Color.White, 1.9f); g.DrawArc(arc, 4.1f, 4.1f, 7.8f, 7.8f, step * 45 % 360, 230); }
        else if (state == State.Idle) { using var calm = Line(Color.White, 1.8f); g.DrawLine(calm, 5.4f, 8.2f, 10.6f, 8.2f); }
        else Mark(g, state, 8, 7.7f, 1, Color.White);
    }

    static void Jar(Graphics g, bool isGlass, State state, int step)
    {
        var color = Look.Of(state == State.Maybe ? State.Waiting : state); var glass = Color.FromArgb(150, 160, 176);
        using var body = Box(2.1f, 3.7f, 11.8f, 11.7f, 3.3f); using var lid = Box(4, .6f, 8, 2.7f, 1.1f);
        using (var inside = new SolidBrush(See(Color.FromArgb(38, 30, 36), isGlass ? 190 : 255))) g.FillPath(inside, body);
        var before = g.Save(); g.SetClip(body, CombineMode.Intersect);
        // The embers glow higher and lower while there is work.
        var high = state switch { State.None => 0f, State.Idle => 4.2f, State.Working => new[] { 6.4f, 7.2f, 8f, 7.2f }[step % 4], _ => 9f };
        if (high > 0)
        {
            using (var coals = new GraphicsPath()) { coals.AddEllipse(.6f, 15.4f - high, 8f, high + 3); coals.AddEllipse(6.8f, 16f - high, 8.4f, high + 3); coals.FillMode = FillMode.Winding; using var hot = new LinearGradientBrush(new RectangleF(0, 15.3f - high, 16, high + 1), Mix(color, Color.White, isGlass ? .5f : .2f), color, 90f); g.FillPath(hot, coals); }
        }
        if (isGlass) { using var shine = new LinearGradientBrush(new RectangleF(3, 4, 3.4f, 10.6f), See(Color.White, 170), See(Color.White, 10), 90f); using var strip = Box(3.5f, 5f, 2f, 7.4f, 1); g.FillPath(shine, strip); }
        g.Restore(before);
        using (var rim = new Pen(isGlass ? Color.FromArgb(198, 208, 222) : glass, isGlass ? 1f : 1.3f)) g.DrawPath(rim, body);
        Fill(g, lid, state == State.None ? glass : Color.FromArgb(196, 110, 62), isGlass);
        Badge(g, state, isGlass);
    }

    static void Flame(Graphics g, bool isGlass, State state, int step)
    {
        var color = Look.Of(state == State.Maybe ? State.Waiting : state); var lean = state == State.Working ? new[] { 0f, .8f, 0f, -.8f }[step % 4] : 0;
        static GraphicsPath Of(float x, float y, float w, float h, float lean)
        {
            // From the tip along the right side to the foot, and back up with a dent on the left.
            var p = new GraphicsPath(); PointF P(float a, float b) => new(x + a * w + lean * (1 - b), y + b * h);
            p.AddBezier(P(.52f, 0), P(.60f, .26f), P(1f, .36f), P(1f, .66f)); p.AddBezier(P(1f, .66f), P(1f, .88f), P(.78f, 1f), P(.5f, 1f)); p.AddBezier(P(.5f, 1f), P(.2f, 1f), P(0, .86f), P(0, .64f)); p.AddBezier(P(0, .64f), P(0, .48f), P(.12f, .38f), P(.18f, .26f)); p.AddBezier(P(.18f, .26f), P(.24f, .36f), P(.28f, .40f), P(.34f, .40f)); p.AddBezier(P(.34f, .40f), P(.46f, .30f), P(.44f, .14f), P(.52f, 0)); p.CloseFigure(); return p;
        }
        using var outer = Of(2f, .5f, 12f, 15f, lean);
        if (state == State.None) { if (isGlass) Fill(g, outer, color, true, .35f); using var thin = Line(color, 1.5f); using var less = Of(2.7f, 1.4f, 10.6f, 13.4f, 0); g.DrawPath(thin, less); return; }
        Fill(g, outer, color, isGlass);
        using (var inner = Of(5.1f, 8f, 5.8f, 6.6f, -lean)) { using var hot = new SolidBrush(isGlass ? See(Color.White, 200) : Mix(color, Color.White, .72f)); g.FillPath(hot, inner); }
        Badge(g, state, isGlass);
    }

    static void Bars(Graphics g, bool isGlass, State state, int step)
    {
        var color = Look.Of(state);
        using var tile = Box(.7f, .7f, 14.6f, 14.6f, 4.2f); var isHollow = state is State.None or State.Maybe;
        if (isHollow) { if (isGlass) Fill(g, tile, color, true, .38f); using var ring = new Pen(color, 1.7f); using var less = Box(1.6f, 1.6f, 12.8f, 12.8f, 3.6f); g.DrawPath(ring, less); }
        else Fill(g, tile, color, isGlass);
        if (state is State.Waiting or State.Maybe or State.Error) { Mark(g, state, 8, 7.7f, state == State.Maybe ? .95f : 1.05f, isHollow && !isGlass ? color : Color.White); return; }
        float[] high = state == State.Working ? (step % 4) switch { 0 => [3.5f, 7.6f, 5f], 1 => [6f, 5f, 7.6f], 2 => [7.6f, 3.5f, 6f], _ => [5f, 6.5f, 3.5f] } : [.01f, .01f, .01f];
        using var bar = Line(isHollow && !isGlass ? color : Color.White, 2f);
        for (var i = 0; i < 3; i++) g.DrawLine(bar, 4.5f + i * 3.5f, 8 + high[i] / 2, 4.5f + i * 3.5f, 8 - high[i] / 2);
    }

    // ---- The picture to choose by ----

    public static void Sheet(string into)
    {
        Directory.CreateDirectory(into);
        foreach (var isDark in new[] { true, false })
        {
            using var image = new Bitmap(1180, 70 + Names.Length * 262); using var g = Graphics.FromImage(image);
            var (back, text, soft) = isDark ? (Color.FromArgb(28, 28, 30), Color.White, Color.FromArgb(170, 170, 170)) : (Color.FromArgb(243, 243, 243), Color.Black, Color.FromArgb(95, 95, 95));
            using var bar = new SolidBrush(isDark ? Color.FromArgb(44, 44, 48) : Color.FromArgb(226, 230, 236)); using var title = new Font("Segoe UI Semibold", 19, GraphicsUnit.Pixel); using var small = new Font("Segoe UI", 13, GraphicsUnit.Pixel);
            g.Clear(back); g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            void Say(string s, Font f, Color c, float x, float y) { using var b = new SolidBrush(c); g.DrawString(s, f, b, x, y); }
            for (var i = 0; i < 6; i++) Say(Words[i], small, soft, 118 + i * 92, 34);
            Say("real size: 16, 20, 24 and 32 pixels, on a taskbar", small, soft, 700, 34);
            for (var d = 0; d < Names.Length; d++)
            {
                var y = 66 + d * 262; Say(Names[d], title, text, 20, y);
                for (var k = 0; k < 2; k++)
                {
                    var top = y + 34 + k * 106; Say(k == 0 ? "plain" : "glass", small, soft, 20, top + 26);
                    for (var i = 0; i < 6; i++) { using var big = Draw(d, k == 1, States[i], 1, 72); g.DrawImageUnscaled(big, 116 + i * 92, top); }
                    g.FillRectangle(bar, 696, top - 4, 464, 88);
                    for (var (r, sizes) = (0, new[] { 16, 20, 24, 32 }); r < 4; r++)
                        for (var i = 0; i < 6; i++) { using var real = Draw(d, k == 1, States[i], 1, sizes[r]); g.DrawImageUnscaled(real, 710 + (r % 2) * 226 + i * 36, top + 4 + r / 2 * 40 + (32 - sizes[r]) / 2); }
                }
            }
            image.Save(Path.Combine(into, $"icons-{(isDark ? "dark" : "light")}.png"), ImageFormat.Png);
        }
    }
}
