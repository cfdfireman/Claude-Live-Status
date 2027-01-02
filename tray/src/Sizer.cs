namespace LiveStatus;

[Flags] public enum Edges { None = 0, Left = 1, Right = 2, Top = 4, Bottom = 8 }

/// <summary>Makes the list wider and higher by its edges, for the popup and the opened island alike. Both have the same size.</summary>
public static class Sizer
{
    /// <summary>At 100 %, without which the list can't be read.</summary>
    public const int Narrowest = 300, Lowest = 140;

    /// <summary>The edges a pointer there has hold of. A corner reaches further than an edge, as it is round.</summary>
    public static Edges At(Point p, Size size, Edges may, int dpi)
    {
        var (near, corner) = (Painter.Px(6, dpi), Painter.Px(18, dpi));
        Edges Within(int by) => ((p.X < by ? Edges.Left : p.X >= size.Width - by ? Edges.Right : 0) | (p.Y < by ? Edges.Top : p.Y >= size.Height - by ? Edges.Bottom : 0)) & may;
        var wide = Within(corner);
        var isCorner = (wide & (Edges.Left | Edges.Right)) != 0 && (wide & (Edges.Top | Edges.Bottom)) != 0;
        return isCorner ? wide : Within(near);
    }

    public static Cursor? CursorFor(Edges at) => at switch
    {
        Edges.None => null,
        Edges.Left or Edges.Right => Cursors.SizeWE,
        Edges.Top or Edges.Bottom => Cursors.SizeNS,
        Edges.Left | Edges.Top or Edges.Right | Edges.Bottom => Cursors.SizeNWSE,
        _ => Cursors.SizeNESW,
    };

    /// <summary>Where the window stands once these edges were dragged so far. The others stay, and so does the least size.</summary>
    public static Rectangle Drag(Rectangle from, Edges edges, int dx, int dy, Rectangle screen, int dpi)
    {
        var (l, t, r, b) = (from.Left, from.Top, from.Right, from.Bottom);
        var (wide, high) = (Painter.Px(Narrowest, dpi), Painter.Px(Lowest, dpi));
        if (edges.HasFlag(Edges.Left)) l = Math.Min(Math.Max(l + dx, screen.Left), r - wide);
        if (edges.HasFlag(Edges.Right)) r = Math.Max(Math.Min(r + dx, screen.Right), l + wide);
        if (edges.HasFlag(Edges.Top)) t = Math.Min(Math.Max(t + dy, screen.Top), b - high);
        if (edges.HasFlag(Edges.Bottom)) b = Math.Max(Math.Min(b + dy, screen.Bottom), t + high);
        return Rectangle.FromLTRB(l, t, r, b);
    }

    public static int Wide(Settings s, Rectangle screen, int dpi) => Math.Min(Painter.Px(s.ListWide > 0 ? s.ListWide : Math.Max(Narrowest, Painter.Wide * s.TextSize / 100), dpi), screen.Width);
    /// <summary>As high as the list needs, or as the person made it, but never higher than fits.</summary>
    public static int High(Settings s, int need, int most, int dpi) => Math.Min(s.ListHigh > 0 ? Painter.Px(s.ListHigh, dpi) : need, most);

    /// <summary>Only what was dragged is kept: one made wider still grows and shrinks with its steps.</summary>
    public static void Keep(Settings s, Edges edges, Size size, int dpi)
    {
        if ((edges & (Edges.Left | Edges.Right)) != 0) s.ListWide = (int)Math.Round(size.Width * 96f / dpi);
        if ((edges & (Edges.Top | Edges.Bottom)) != 0) s.ListHigh = (int)Math.Round(size.Height * 96f / dpi);
    }

    /// <summary>The middle of the upper edge of the list, where the person put it, or null: then it stands by the icon or the taskbar.</summary>
    public static Point? Spot(Settings s) => s.ListX is { } x && s.ListY is { } y ? new(x, y) : null;
    /// <summary>It was let go there. Close to where it stands anyway, it stands there again.</summary>
    public static void Put(Settings s, Rectangle at, Point? usual, int near) =>
        (s.ListX, s.ListY) = usual is { } u && Math.Abs(at.X - u.X) <= near && Math.Abs(at.Y - u.Y) <= near ? ((int?)null, (int?)null) : (at.X + at.Width / 2, at.Y);

    /// <summary>A double click on an edge gives that side back its own size.</summary>
    public static void Forget(Settings s, Edges edges)
    {
        if ((edges & (Edges.Left | Edges.Right)) != 0) s.ListWide = 0;
        if ((edges & (Edges.Top | Edges.Bottom)) != 0) s.ListHigh = 0;
    }
}
