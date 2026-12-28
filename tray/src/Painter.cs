using System.Drawing.Drawing2D;

namespace LiveStatus;

/// <summary>Draws the rows of the tools, for the popup and the opened island alike.</summary>
public static class Painter
{
    public const int Wide = 380, Edge = 16;
    const int Row = 64, SubRow = 20, SubEnd = 8, Step = 16;
    public const TextFormatFlags Left = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;

    /// <summary>Tools that are not set up here only take room, unless there is nothing else to say.</summary>
    public static Card[] Shown(Card[] cards)
    {
        var there = cards.Where(c => c.IsThere).ToArray();
        return there.Length > 0 ? there : [new("Live status", State.None, "", cards.Length == 0 ? "All tools are switched off in the settings" : "No AI tool found on this computer", "", null)];
    }

    public static int Px(float x, int dpi) => (int)Math.Round(x * dpi / 96f);
    /// <summary>The lines that fit beneath the tools on a screen this tall.</summary>
    public static int Room(Card[] cards, int screen, int dpi) => Math.Clamp((int)((screen * 96f / dpi - 40 - (Row + SubEnd) * Shown(cards).Length) / SubRow), 10, 36);
    public static int Tall(Card[] cards, int dpi) => cards.Sum(c => HeightOf(c, dpi));
    static int HeightOf(Card c, int dpi) => Px(Row, dpi) + (c.Subs.Count > 0 ? Px(SubRow, dpi) * c.Subs.Count + Px(SubEnd, dpi) : 0);

    public static void Draw(Graphics g, Card[] cards, Look.Theme theme, int wide, int top, int dpi, int step = 0)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var name = new Font("Segoe UI Semibold", P(15), GraphicsUnit.Pixel);
        using var small = new Font("Segoe UI", P(12), GraphicsUnit.Pixel);
        using var line = new Pen(theme.Line, P(1));
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < cards.Length; i++)
        {
            var c = cards[i];
            if (i > 0) g.DrawLine(line, P(Edge), top, wide - P(Edge), top);
            Look.Sign(g, c.State, step, new(P(Edge), top + P(14), P(16), P(16)));
            Pair(name, c.Name, theme.Text, small, c.Word, theme.Text, top + P(11), P(22));
            var about = c.Source == "" ? c.Main : $"{c.Main} · {c.Source}";
            Pair(small, about, theme.Soft, small, Cards.Ago(c.LastAt, now), theme.Soft, top + P(35), P(18));
            for (var k = 0; k < c.Subs.Count; k++) Beneath(c.Subs[k], top + P(Row - 4) + P(SubRow) * k);
            top += HeightOf(c, dpi);
        }

        int P(float x) => Px(x, dpi);

        void Beneath(Sub s, int y)
        {
            var x = P(Edge + 28 + Step * s.Depth);
            var to = wide - P(Edge);
            // An agent has its arrow for a sign.
            var isAgent = s.Text.StartsWith('↳');
            if (!isAgent && s.Mark != Mark.Note)
            {
                var dot = new RectangleF(x + P(1), y + P(5), P(9), P(9));
                using var fill = new SolidBrush(Look.Of(s.Mark == Mark.Done ? State.Idle : State.Working));
                using var ring = new Pen(theme.Soft, P(1.4f));
                if (s.Mark == Mark.Open) g.DrawEllipse(ring, dot);
                else g.FillEllipse(fill, dot);
                if (s.Mark == Mark.Done)
                {
                    using var tick = new Pen(theme.Back, 1.5f * dpi / 96f);
                    g.DrawLines(tick, [new PointF(dot.X + dot.Width * .25f, dot.Y + dot.Height * .52f), new(dot.X + dot.Width * .43f, dot.Y + dot.Height * .7f), new(dot.X + dot.Width * .76f, dot.Y + dot.Height * .32f)]);
                }
                x += P(16);
            }
            if (s.Time != "")
            {
                var w = TextRenderer.MeasureText(g, s.Time, small, Size.Empty, TextFormatFlags.NoPadding).Width;
                TextRenderer.DrawText(g, s.Time, small, new Rectangle(to - w, y, w, P(SubRow)), theme.Soft, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);
                to -= w + P(8);
            }
            TextRenderer.DrawText(g, s.Text, small, new Rectangle(x, y, to - x, P(SubRow)), s.Mark == Mark.Now ? theme.Text : theme.Soft, Left);
        }

        // What stands at the right is shown whole; what stands at the left gives way.
        void Pair(Font lf, string l, Color lc, Font rf, string r, Color rc, int y, int h)
        {
            var from = P(Edge + 28);
            var to = wide - P(Edge);
            var w = r == "" ? 0 : TextRenderer.MeasureText(g, r, rf, Size.Empty, TextFormatFlags.NoPadding).Width;
            TextRenderer.DrawText(g, l, lf, new Rectangle(from, y, to - from - w - (w > 0 ? P(8) : 0), h), lc, Left);
            if (w > 0) TextRenderer.DrawText(g, r, rf, new Rectangle(to - w, y, w, h), rc, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
        }
    }

    public static string InWords(Card[] cards) =>
        string.Join(". ", cards.Select(c => $"{c.Name}: {(c.Word == "" ? c.Main : c.Word)}{string.Concat(c.Subs.Select(s => $", {s.Sign} {s.Text}"))}"));
}
