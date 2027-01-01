using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LiveStatus;

/// <summary>
/// The icon by the clock: a glass jar with embers in it. They stand high and move while a tool works, and low when all is done. A badge at the
/// foot says the rest by its shape as well as by its color: "!" needs you, a hollow one may, a cross failed. Empty and with a gray lid there is nothing to show.
/// </summary>
public static class Jar
{
    /// <summary>After so many steps the movement begins anew.</summary>
    public const int Steps = 4;
    static readonly float[] Heights = [6.6f, 7.5f, 8.4f, 7.5f];
    static readonly Color Lid = Color.FromArgb(196, 110, 62), Gray = Color.FromArgb(150, 160, 176);

    /// <summary>Drawn several times as large and then made small: so the edges stay clean at 16 pixels too.</summary>
    public static Bitmap Draw(State state, int step, int size, bool isLight)
    {
        var times = size <= 32 ? 4 : 2;
        using var large = new Bitmap(size * times, size * times, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(large))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.ScaleTransform(size * times / 16f, size * times / 16f);
            Draw(g, state, step, size < 24, isLight);
        }
        var small = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(small))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using var edge = new ImageAttributes();
            edge.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(large, new Rectangle(0, 0, size, size), 0, 0, large.Width, large.Height, GraphicsUnit.Pixel, edge);
        }
        return small;
    }

    // In a square of 16 by 16. A tiny one has less glass and a larger badge, or nothing of it can be read.
    static void Draw(Graphics g, State state, int step, bool isTiny, bool isLight)
    {
        var color = Strong(Look.Of(state));
        using var body = Box(1.9f, 3.6f, 12.2f, 11.8f, 3.3f);
        using var lid = Box(3.8f, .5f, 8.4f, 2.8f, 1.1f);
        using (var inside = new SolidBrush(Color.FromArgb(isTiny ? 225 : 200, 38, 30, 36))) g.FillPath(inside, body);
        var before = g.Save();
        g.SetClip(body, CombineMode.Intersect);
        var high = state switch { State.None or State.Quiet => 0, State.Idle => 4.4f, State.Working => Heights[step % Steps], _ => 9.2f };
        if (high > 0)
        {
            using var embers = new GraphicsPath { FillMode = FillMode.Winding };
            embers.AddEllipse(.4f, 15.4f - high, 8.2f, high + 3);
            embers.AddEllipse(6.8f, 16 - high, 8.6f, high + 3);
            // Glowing at the top and deep in color at the foot.
            using var hot = new LinearGradientBrush(new RectangleF(0, 15.2f - high, 16, high + 1.2f), Mix(color, Color.FromArgb(255, 236, 190), isTiny ? .22f : .42f), Mix(color, Color.Black, .1f), 90f);
            g.FillPath(hot, embers);
        }
        using (var shine = new LinearGradientBrush(new RectangleF(3, 4, 3.4f, 10.6f), Color.FromArgb(isTiny ? 105 : 165, Color.White), Color.FromArgb(10, Color.White), 90f))
        using (var strip = Box(3.5f, 5.1f, isTiny ? 1.5f : 2, 7.2f, .7f)) g.FillPath(shine, strip);
        g.Restore(before);
        using (var rim = new Pen(isLight ? Color.FromArgb(104, 117, 138) : Color.FromArgb(198, 208, 222), isTiny ? 1.15f : 1)) g.DrawPath(rim, body);
        Glass(g, lid, state is State.None or State.Quiet ? Gray : Lid);
        if (state is State.Waiting or State.Maybe or State.Error) Badge(g, state, isTiny);
    }

    static void Badge(Graphics g, State state, bool isTiny)
    {
        var (wide, color) = (isTiny ? 9.8f : 8.8f, Look.Of(state));
        var (left, middle) = (16 - wide, 16 - wide / 2);
        // A gap all around sets it off from the jar.
        g.CompositingMode = CompositingMode.SourceCopy;
        g.FillEllipse(Brushes.Transparent, left - .9f, left - .9f, wide + 1.8f, wide + 1.8f);
        g.CompositingMode = CompositingMode.SourceOver;
        var ink = Color.White;
        if (state == State.Maybe)
        {
            using var ring = new Pen(ink = color, 1.5f);
            g.DrawEllipse(ring, left + .75f, left + .75f, wide - 1.5f, wide - 1.5f);
        }
        else
        {
            using var disc = new GraphicsPath();
            disc.AddEllipse(left, left, wide, wide);
            Glass(g, disc, color);
        }
        // Within the ring there is less room.
        var u = wide / (state == State.Maybe ? 15.5f : 12.2f);
        using var pen = new Pen(ink, 2.1f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        if (state == State.Error)
        {
            g.DrawLine(pen, middle - 2.5f * u, middle - 2.5f * u, middle + 2.5f * u, middle + 2.5f * u);
            g.DrawLine(pen, middle + 2.5f * u, middle - 2.5f * u, middle - 2.5f * u, middle + 2.5f * u);
            return;
        }
        using var dot = new SolidBrush(ink);
        g.DrawLine(pen, middle, middle - 3.4f * u, middle, middle + .4f * u);
        g.FillEllipse(dot, middle - 1.2f * u, middle + 2.1f * u, 2.4f * u, 2.4f * u);
    }

    // Light from above, a glow from within and a darker rim.
    static void Glass(Graphics g, GraphicsPath shape, Color color)
    {
        var at = shape.GetBounds();
        at.Inflate(.05f, .05f);
        color = Strong(color);
        using (var body = new LinearGradientBrush(at, Mix(color, Color.White, .1f), Mix(color, Color.Black, .24f), 90f)) g.FillPath(body, shape);
        var before = g.Save();
        g.SetClip(shape, CombineMode.Intersect);
        using (var glow = new GraphicsPath())
        {
            glow.AddEllipse(at.X - at.Width * .05f, at.Y + at.Height * .52f, at.Width * 1.1f, at.Height * .9f);
            using var light = new PathGradientBrush(glow) { CenterColor = Color.FromArgb(235, Mix(color, Color.FromArgb(255, 244, 200), .48f)), SurroundColors = [Color.FromArgb(0, color)] };
            g.FillPath(light, glow);
        }
        using (var light = new LinearGradientBrush(new RectangleF(at.X, at.Y, at.Width, at.Height * .48f), Color.FromArgb(150, Color.White), Color.FromArgb(8, Color.White), 90f))
            g.FillEllipse(light, at.X + at.Width * .12f, at.Y + at.Height * .045f, at.Width * .76f, at.Height * .42f);
        g.Restore(before);
        using var rim = new Pen(Color.FromArgb(200, Mix(color, Color.Black, .35f)), .5f) { Alignment = PenAlignment.Inset };
        g.DrawPath(rim, shape);
    }

    static Color Mix(Color a, Color b, float part) => Color.FromArgb((int)(a.R + (b.R - a.R) * part), (int)(a.G + (b.G - a.G) * part), (int)(a.B + (b.B - a.B) * part));
    /// <summary>Glass takes color away, so it begins with more of it.</summary>
    static Color Strong(Color c)
    {
        var gray = c.R * .3f + c.G * .59f + c.B * .11f;
        int More(int v) => (int)Math.Clamp(gray + (v - gray) * 1.3f, 0, 255);
        return Color.FromArgb(More(c.R), More(c.G), More(c.B));
    }
    static GraphicsPath Box(float x, float y, float w, float h, float r)
    {
        var (p, d) = (new GraphicsPath(), r * 2);
        p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90); p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
