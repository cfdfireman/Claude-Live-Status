using System.Drawing.Drawing2D;

namespace LiveStatus;

/// <summary>Draws the rows of the tools, for the popup and the opened island alike.</summary>
public static class Painter
{
    public const int Wide = 400, Edge = 16;
    const int Row = 64, SubRow = 20, SubEnd = 8, Step = 16, Head = 40, Agent = 66, Meter = 30, Strip = 8, Fine = 5, Pad = 8, Gap = 8, Stream = 70, Cross = 18;
    public const TextFormatFlags Left = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;

    /// <summary>The lists a person has opened, in the popup or on the island.</summary>
    public static HashSet<string> Opened { get; } = [];
    public static void Toggle(string key)
    {
        if (key.StartsWith(Copying, StringComparison.Ordinal)) { if (Copy(key[Copying.Length..])) _copied = key[Copying.Length..]; }
        else if (!Opened.Remove(key)) Opened.Add(key);
    }

    const string Copying = "copy:", Going = "go:", Hiding = "hide:", Quicks = "quick:";
    /// <summary>Height of the slim quick-action footer bar at 100 % scaling.</summary>
    public const int BarHigh = 30;
    /// <summary>Leads to a session's window, puts one away, or runs a quick action. The tray says how.</summary>
    public static Action<Seat> Go { get; set; } = seat => Jump.To(seat);
    public static Action<string> Hide { get; set; } = _ => { };
    public static Action<string> Quick { get; set; } = _ => { };
    /// <summary>What a click on what At found does.</summary>
    public static void Press(string key, Sub? hit)
    {
        if (Leads(key)) { if (hit?.Seat is { } seat) Go(seat); }
        else if (key.StartsWith(Hiding, StringComparison.Ordinal)) Hide(key[Hiding.Length..]);
        else if (key.StartsWith(Quicks, StringComparison.Ordinal)) Quick(key[Quicks.Length..]);
        else if (key != "") Toggle(key);
    }
    public static bool Leads(string key) => key.StartsWith(Going, StringComparison.Ordinal);
    public static string HintOf(string key) => Leads(key) ? "Goes to the window this runs in." : key.StartsWith(Hiding, StringComparison.Ordinal) ? "Puts it away until something new happens in it."
        : key.StartsWith(Copying, StringComparison.Ordinal) ? "Copies it."
        : key switch { "quick:hub" => "Opens Emberjar in your browser, or server settings if not connected.", "quick:quiet" => "Toggles Do not disturb for an hour.", "quick:pin" => "Pins or unpins the island on the taskbar.", "quick:settings" => "Opens Settings.", _ => "" };

    static readonly string[] QuickIds = ["hub", "quiet", "pin", "settings"];
    /// <summary>Hit-tests the four compact quick-action buttons aligned to the right of a strip.</summary>
    public static string QuickAt(Rectangle area, Point p, int dpi)
    {
        if (!area.Contains(p)) return "";
        var slot = Px(24, dpi);
        var gap = Px(3, dpi);
        var right = area.Right - Px(8, dpi);
        for (var i = QuickIds.Length - 1; i >= 0; i--)
        {
            var r = new Rectangle(right - slot, area.Y + (area.Height - Px(20, dpi)) / 2, slot, Px(20, dpi));
            if (r.Contains(p)) return Quicks + QuickIds[i];
            right -= slot + gap;
        }
        return "";
    }

    /// <summary>Draws four quiet icon buttons (Emberjar, Do not disturb, Pin, Settings) aligned to the right of a strip.</summary>
    public static void DrawQuickBar(Graphics g, Look.Theme theme, Rectangle area, int dpi, bool hasServer, bool isQuiet, bool isPinned, string hover = "", bool withLine = false)
    {
        var isDark = theme.Text.R > 128;
        if (withLine)
        {
            using var sep = new Pen(theme.Line, Px(1, dpi));
            g.DrawLine(sep, area.Left + Px(Edge, dpi), area.Top, area.Right - Px(Edge, dpi), area.Top);
        }
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var slot = Px(24, dpi);
        var high = Px(20, dpi);
        var gap = Px(3, dpi);
        var right = area.Right - Px(8, dpi);
        var u = dpi / 96f;
        for (var i = QuickIds.Length - 1; i >= 0; i--)
        {
            var id = QuickIds[i];
            var key = Quicks + id;
            var r = new Rectangle(right - slot, area.Y + (area.Height - high) / 2, slot, high);
            var isHot = hover == key;
            var isOn = id == "quiet" && isQuiet || id == "pin" && isPinned;
            if (isHot || isOn)
            {
                using var path = Rounded(r, Style.Part(Px(5, dpi)));
                using var bg = new SolidBrush(isOn ? Color.FromArgb(isDark ? 48 : 34, id == "quiet" ? Look.Of(State.Waiting) : Look.Accent(isDark)) : Color.FromArgb(isDark ? 30 : 20, theme.Text));
                g.FillPath(bg, path);
            }
            var inkColor = isOn ? theme.Ink(id == "quiet" ? Look.Of(State.Waiting) : Look.Accent(isDark), .19) : isHot ? theme.Text : id == "hub" && !hasServer ? Color.FromArgb(140, theme.Soft) : theme.Soft;
            using var pen = new Pen(inkColor, 1.4f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            var (cx, cy) = (r.X + r.Width / 2f, r.Y + r.Height / 2f);
            if (id == "hub")
            {
                // Small box with diagonal external arrow.
                g.DrawLines(pen, [new PointF(cx - 1 * u, cy - 4 * u), new(cx - 4.5f * u, cy - 4 * u), new(cx - 4.5f * u, cy + 4.5f * u), new(cx + 4 * u, cy + 4.5f * u), new(cx + 4 * u, cy + 1 * u)]);
                g.DrawLines(pen, [new PointF(cx + 1 * u, cy - 4.5f * u), new(cx + 4.5f * u, cy - 4.5f * u), new(cx + 4.5f * u, cy - 1 * u)]);
                g.DrawLine(pen, cx - 0.5f * u, cy + 0.5f * u, cx + 4.2f * u, cy - 4.2f * u);
            }
            else if (id == "quiet")
            {
                // Crescent moon / quiet bell icon.
                g.DrawArc(pen, cx - 4.2f * u, cy - 4.2f * u, 8.4f * u, 8.4f * u, 35, 250);
                if (isQuiet) g.DrawLine(pen, cx - 4.5f * u, cy - 4.5f * u, cx + 4.5f * u, cy + 4.5f * u);
                else g.DrawArc(pen, cx - 1.5f * u, cy - 3.5f * u, 6.5f * u, 6.5f * u, 110, 140);
            }
            else if (id == "pin")
            {
                // Minimal pushpin.
                g.DrawLine(pen, cx - 3 * u, cy - 3.8f * u, cx + 3 * u, cy - 3.8f * u);
                g.DrawLine(pen, cx - 2 * u, cy - 3.8f * u, cx - 2.6f * u, cy + 0.6f * u);
                g.DrawLine(pen, cx + 2 * u, cy - 3.8f * u, cx + 2.6f * u, cy + 0.6f * u);
                g.DrawLine(pen, cx - 3.8f * u, cy + 0.8f * u, cx + 3.8f * u, cy + 0.8f * u);
                g.DrawLine(pen, cx, cy + 0.8f * u, cx, cy + 4.8f * u);
            }
            else
            {
                // Minimal gear circle with spokes.
                g.DrawEllipse(pen, cx - 2.4f * u, cy - 2.4f * u, 4.8f * u, 4.8f * u);
                for (var a = 0; a < 6; a++)
                {
                    var rad = a * MathF.PI / 3f;
                    g.DrawLine(pen, cx + MathF.Cos(rad) * 3.1f * u, cy + MathF.Sin(rad) * 3.1f * u, cx + MathF.Cos(rad) * 4.8f * u, cy + MathF.Sin(rad) * 4.8f * u);
                }
            }
            right -= slot + gap;
        }
    }

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        var d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
        if (d <= 0.5f) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
    static string _copied = "";
    /// <summary>Puts words on the clipboard, and tells whether that worked: another program may hold on to it.</summary>
    public static Func<string, bool> Copy { get; set; } = words =>
    {
        try { Clipboard.SetText(words); return true; }
        catch (System.Runtime.InteropServices.ExternalException) { return false; }
    };

    /// <summary>Tools that are not set up here only take room, unless there is nothing else to say.</summary>
    public static Card[] Shown(Card[] cards)
    {
        var flow = cards.Where(c => c.Flow is not null);
        var there = cards.Where(c => c.IsThere && c.Flow is null).Select(c => c.All.Count > 0 ? c with { Subs = Cards.Fold(c.All, Opened) } : c).ToArray();
        return there.Length > 0 ? [.. flow, .. there] : [new("Live status", State.None, "", cards.All(c => c.Flow is not null) ? "All tools are switched off in the settings" : "No AI tool found on this computer", "", null)];
    }

    public static int Px(float x, int dpi) => (int)Math.Round(x * dpi / 96f);
    public static int Tall(Card[] cards, int dpi) => cards.Sum(c => Lay(c, dpi).Tall);

    /// <summary>What a click there opens or closes: Top is the row of a tool itself, and Key a line that opens.</summary>
    public static (bool IsTop, string Key, Sub? Hit) At(Card[] cards, int y, int dpi, int x = -1, int wide = 0)
    {
        foreach (var c in cards)
        {
            var (lines, _, tall) = Lay(c, dpi);
            if (y < tall) return (y >= 0 && y < Px(Row, dpi) - Px(4, dpi), Hit() is { } hit ? KeyOf(hit.Sub, y - hit.Y) : "", Hit()?.Sub);
            (Sub Sub, int Y)? Hit() => lines.FirstOrDefault(l => y >= l.Y && y < l.Y + l.High) is { Sub: { } s } l ? (s, l.Y) : null;
            y -= tall;
        }
        return (false, "", null);

        string KeyOf(Sub s, int down) => s.Copy != "" ? Copying + s.Copy : s.Mark != Mark.Head ? s.Key
            : s.CanHide && x >= wide - Px(Edge + 4 + Cross, dpi) && wide > 0 && down < Px(20, dpi) ? Hiding + s.Of : s.Seat is not null ? Going + s.Of : "";
    }

    // Where each line of a tool stands, counted from its top, and the blocks its sessions make.
    static (List<(Sub Sub, int Y, int High, bool IsIn)> Lines, List<(int Y, int High, State State)> Blocks, int Tall) Lay(Card c, int dpi)
    {
        List<(Sub, int, int, bool)> lines = [];
        if (c.Flow is not null) return (lines, [], Px(Stream + (c.Spent == "" ? 0 : SubRow), dpi));
        List<(int, int, State)> blocks = [];
        var y = Px(Row - 4, dpi);
        (int Y, State State)? open = null;
        void Close() { if (open is { } b) { y += Px(Pad, dpi); blocks.Add((b.Y, y - b.Y, b.State)); y += Px(Gap, dpi); open = null; } }
        foreach (var s in c.Subs)
        {
            if (s.Mark == Mark.Head) { Close(); open = (y, s.State); y += Px(Pad - 2, dpi); }
            var high = Px(s.Mark == Mark.Head ? Head : s.Crew is not null ? Agent : s.Gauge is not null ? Meter : SubRow, dpi) + Px(s.Bar != "" ? Strip : s.Share is not null ? Fine : 0, dpi);
            lines.Add((s, y, high, open is not null));
            y += high;
        }
        Close();
        return (lines, blocks, c.Subs.Count > 0 ? y + Px(blocks.Count > 0 ? 4 : SubEnd + 4, dpi) : Px(Row, dpi));
    }

    /// <summary>A thin mark at the right edge for how far down the list is.</summary>
    public static void Bar(Graphics g, Look.Theme theme, Rectangle at, int whole, int scroll, int dpi)
    {
        if (whole <= at.Height) return;
        var high = Math.Max(Px(24, dpi), (int)((long)at.Height * at.Height / whole));
        var y = at.Y + (int)((long)(at.Height - high) * scroll / Math.Max(1, whole - at.Height));
        using var fill = new SolidBrush(Color.FromArgb(150, theme.Soft));
        g.FillRectangle(fill, at.Right - Px(6, dpi), y, Px(3, dpi), high);
    }

    public static void Draw(Graphics g, Card[] cards, Look.Theme theme, int wide, int top, int dpi, int step = 0, string hover = "")
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var isDark = theme.Text.R > 128;
        using var name = Style.Strong(P(15));
        using var title = Style.Strong(P(13));
        using var small = Style.Plain(P(12));
        using var line = new Pen(theme.Line, P(1));
        using var cardBorder = new Pen(Color.FromArgb(isDark ? 95 : 130, theme.Line), 1f);
        using var back = new SolidBrush(Color.FromArgb(isDark ? 22 : 12, theme.Text));
        using var hoverBrush = new SolidBrush(Color.FromArgb(isDark ? 22 : 16, theme.Text));
        using var treePen = new Pen(Color.FromArgb(isDark ? 95 : 110, theme.Line), Math.Max(1f, 1.2f * dpi / 96f));
        var now = DateTimeOffset.UtcNow;
        var end = (int)g.VisibleClipBounds.Bottom;
        for (var i = 0; i < cards.Length; i++)
        {
            var c = cards[i];
            var (lines, blocks, tall) = Lay(c, dpi);
            if (top + tall < 0 || top > end) { top += tall; continue; }
            if (i > 0) g.DrawLine(line, P(Edge), top, wide - P(Edge), top);
            if (c.Flow is { } flow)
            {
                Streams(flow, top);
                if (c.Spent != "") Pair(P(Edge), wide - P(Edge), small, c.Spent, theme.Soft, small, "", theme.Soft, top + P(Stream) - P(6), P(SubRow));
                top += tall;
                continue;
            }
            var from = P(Edge + 28);
            if (Figures.Has(c.Tool))
            {
                Figures.Tile(g, c.Tool, Figures.MoodOf(c, now), step, new(P(Edge - 4), top + P(12), P(52), P(36)));
                // The sign goes along, small: not everybody can tell a figure's mood.
                var sign = new Rectangle(P(Edge + 40), top + P(38), P(12), P(12));
                using (var rim = new SolidBrush(theme.Back)) g.FillEllipse(rim, sign.X - P(2), sign.Y - P(2), sign.Width + P(4), sign.Height + P(4));
                Look.Sign(g, c.State, step, sign);
                from = P(Edge + 58);
            }
            else Look.Sign(g, c.State, step, new(P(Edge), top + P(14), P(16), P(16)));
            // State pill badge on the right when a tool has an active word.
            if (c.Word != "" && c.State >= State.Idle)
            {
                var w = Wide(c.Word, small);
                var pillW = w + P(12);
                var pillR = new Rectangle(wide - P(Edge) - pillW, top + P(12), pillW, P(19));
                var stColor = Look.Of(c.State);
                using var pillPath = Rounded(pillR, Style.Part(P(9)));
                using var pillBg = new SolidBrush(Color.FromArgb(isDark ? 42 : 28, stColor));
                g.FillPath(pillBg, pillPath);
                TextRenderer.DrawText(g, c.Name, name, new Rectangle(from, top + P(11), pillR.Left - from - P(8), P(22)), theme.Text, Left);
                TextRenderer.DrawText(g, c.Word, small, pillR, c.State == State.Idle ? theme.Soft : theme.Ink(stColor, .17), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            else Pair(from, wide - P(Edge), name, c.Name, theme.Text, small, c.Word, theme.Text, top + P(11), P(22));
            var about = c.Source == "" ? c.Main : $"{c.Main} · {c.Source}";
            Pair(from, wide - P(Edge), small, about, theme.Soft, small, Cards.Ago(c.LastAt, now), theme.Soft, top + P(35), P(18));
            // Each session on a softly rounded card of its own, with a clipped state stripe on the left.
            foreach (var (y, high, state) in blocks)
            {
                var cardRect = new RectangleF(P(Edge - 4), top + y, wide - 2 * P(Edge - 4), high);
                using var cardPath = Rounded(cardRect, Style.Part(P(7)));
                g.FillPath(back, cardPath);
                var saved = g.Save();
                g.SetClip(cardPath, CombineMode.Intersect);
                using var bar = new SolidBrush(Look.Of(state));
                g.FillRectangle(bar, cardRect.X, cardRect.Y, P(3.5f), cardRect.Height);
                g.Restore(saved);
                g.DrawPath(cardBorder, cardPath);
            }
            foreach (var (s, y, high, isIn) in lines)
            {
                if (top + y + high < 0 || top + y > end) continue;
                var rowKey = s.Copy != "" ? Copying + s.Copy : s.Mark != Mark.Head ? s.Key : s.Seat is not null ? Going + s.Of : "";
                if (hover != "" && rowKey == hover)
                {
                    using var hp = Rounded(new RectangleF(P(Edge), top + y + 1, wide - 2 * P(Edge), high - 2), Style.Part(P(4)));
                    g.FillPath(hoverBrush, hp);
                }
                if (s.Depth > 0)
                {
                    var gx = P((isIn ? Edge + 18 : Edge + 22) + Step * (s.Depth - 1));
                    g.DrawLine(treePen, gx, top + y, gx, top + y + high);
                }
                if (s.Mark == Mark.Head)
                {
                    Heading(s, P(Edge + 8), wide - P(Edge + 4), top + y);
                    Pair(P(Edge + 8), wide - P(Edge + 4), small, s.About, theme.Soft, small, s.Due, theme.Soft, top + y + P(19), P(16));
                    if (s.Bar != "") Pieces(s.Bar, P(Edge + 8), wide - P(Edge + 4), top + y + P(40));
                }
                else Beneath(s, top + y, isIn);
            }
            top += tall;
        }

        int P(float x) => Px(x, dpi);

        // Its name, an arrow where a click leads to its window, its state, and a cross where it can be put away.
        void Heading(Sub s, int x, int to, int y)
        {
            using var ink = new Pen(theme.Soft, 1.3f * dpi / 96f);
            if (s.CanHide)
            {
                var (cx, cy, r) = (to - P(5), y + P(10), 3.5f * dpi / 96f);
                g.DrawLine(ink, cx - r, cy - r, cx + r, cy + r);
                g.DrawLine(ink, cx - r, cy + r, cx + r, cy - r);
                to -= P(Cross);
            }
            if (s.Seat is null) { Pair(x, to, title, s.Text, theme.Text, small, s.Time, theme.Ink(Look.Of(s.State)), y, P(20)); return; }
            var time = TextRenderer.MeasureText(g, s.Time, small, Size.Empty, TextFormatFlags.NoPadding).Width;
            var end = Math.Min(x + Wide(s.Text, title), to - time - P(8 + 14));
            TextRenderer.DrawText(g, s.Text, title, new Rectangle(x, y, end - x, P(20)), theme.Text, Left);
            TextRenderer.DrawText(g, s.Time, small, new Rectangle(to - time, y, time, P(20)), theme.Ink(Look.Of(s.State)), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
            var (ax, ay, u) = (end + P(6), y + P(14), dpi / 96f);
            g.DrawLines(ink, [new PointF(ax + 1.5f * u, ay - 7 * u), new(ax + 7 * u, ay - 7 * u), new(ax + 7 * u, ay - 1.5f * u)]);
            g.DrawLine(ink, ax, ay, ax + 7 * u, ay - 7 * u);
        }

        void Beneath(Sub s, int y, bool isIn)
        {
            var x = P((isIn ? Edge + 24 : Edge + 28) + Step * s.Depth);
            var to = wide - P(isIn ? Edge + 4 : Edge);
            if (s.Crew is { } crew) { Agents(s, crew, x, to, y); return; }
            if (s.Gauge is { } used) { Gauge(s, used, P(Edge), to, y); return; }
            // An agent has its arrow for a sign.
            var isAgent = s.Text.StartsWith('↳');
            if (s.Key != "")
            {
                // It opens: an arrow to the right, or down once it is open.
                var (ax, ay, u) = (x + P(5.5f), y + P(10), dpi / 96f);
                using var fill = new SolidBrush(theme.Soft);
                g.FillPolygon(fill, s.IsOpen ? [new PointF(ax - 4 * u, ay - 2 * u), new(ax + 4 * u, ay - 2 * u), new(ax, ay + 3 * u)] : [new PointF(ax - 2 * u, ay - 4 * u), new(ax - 2 * u, ay + 4 * u), new(ax + 3 * u, ay)]);
                x += P(16);
            }
            else if (s.Mark == Mark.Warn)
            {
                var (ax, ay, u) = (x + P(5.5f), y + P(10), dpi / 96f);
                using var fill = new SolidBrush(Look.Of(State.Waiting));
                using var ink = new Pen(theme.Back, 1.6f * u);
                g.FillPolygon(fill, [new PointF(ax, ay - 6.5f * u), new(ax + 6.5f * u, ay + 5.5f * u), new(ax - 6.5f * u, ay + 5.5f * u)]);
                g.DrawLine(ink, ax, ay - 2.5f * u, ax, ay + 1.5f * u);
                g.DrawLine(ink, ax, ay + 3 * u, ax, ay + 4.4f * u);
                x += P(16);
            }
            else if (!isAgent && s.Mark != Mark.Note)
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
            Pair(x, to, small, s.Text, s.Mark is Mark.Now or Mark.Warn ? theme.Text : theme.Soft, small, s.Copy == "" || s.Mark == Mark.Note ? s.Time : s.Copy == _copied ? "copied" : "copy", theme.Soft, y, P(SubRow));
            if (s.Share is not { } share) return;
            using var rail = new SolidBrush(Color.FromArgb(50, theme.Soft));
            using var done = new SolidBrush(Look.Of(State.Working));
            g.FillRectangle(rail, x, y + P(SubRow), to - x, P(2));
            if (share > 0) g.FillRectangle(done, x, y + P(SubRow), (float)((to - x) * share), P(2));
        }

        // The task at a glance, as the panel has it: a piece for each step and agent, softly rounded.
        void Pieces(string bar, int x, int to, int y)
        {
            var gap = bar.Length > 20 ? P(1) : P(3);
            var each = (to - x - gap * (bar.Length - 1f)) / bar.Length;
            var h = P(3.5f);
            for (var i = 0; i < bar.Length; i++)
            {
                using var fill = new SolidBrush(bar[i] switch { 'd' => Look.Of(State.Idle), 'x' => Look.Of(State.Error), 'n' => Look.Of(State.Working), _ => Color.FromArgb(50, theme.Soft) });
                using var pill = Rounded(new RectangleF(x + i * (each + gap), y, Math.Max(1.5f, each), h), Style.Part(h / 2f));
                g.FillPath(fill, pill);
            }
        }

        // The internet, the hub and this computer, with a line for each direction. One in use is in color, and dots run along it.
        void Streams(Flow f, int y)
        {
            var (left, right) = (P(Edge), wide - P(Edge));
            var (net, pc) = (Wide("Internet", title), Wide("This PC", title));
            var (a, b) = (left + net + P(8), right - pc - P(8));
            void Name(string s, int x, int w) => TextRenderer.DrawText(g, s, title, new Rectangle(x, y + P(8), w, P(20)), theme.Text, Left);
            Name("Internet", left, net);
            Name("This PC", right - pc, pc);
            if (f.HasHub)
            {
                var hub = Wide("Emberjar", title);
                var mid = (left + right - hub) / 2;
                Name("Emberjar", mid, hub);
                Both(Flow.Net, a, mid - P(8));
                Both(Flow.Pc, mid + hub + P(8), b);
                // Past the hub, beneath its name.
                var (x1, x2, top, foot) = (left + net / 2, right - pc / 2, y + P(29), y + P(40));
                Way(Flow.Web, true, [new(x1 - P(4), top), new(x1 - P(4), foot), new(x2 + P(4), foot), new(x2 + P(4), top + P(2))]);
                Way(Flow.Web, false, [new(x2 - P(4), top), new(x2 - P(4), foot - P(6)), new(x1 + P(4), foot - P(6)), new(x1 + P(4), top + P(2))]);
            }
            else Both(Flow.Web, a, b);
            var (text, when) = f.Words(now);
            Pair(left, right, small, text, theme.Soft, small, when, theme.Soft, y + P(46), P(18));

            void Both(string link, int x1, int x2)
            {
                Way(link, true, [new(x1, y + P(15)), new(x2, y + P(15))]);
                Way(link, false, [new(x2, y + P(22)), new(x1, y + P(22))]);
            }
            void Way(string link, bool isDown, PointF[] way)
            {
                var isOn = f.IsOn(link, isDown, now);
                // That it tells how it is goes on all the time, and is no work.
                var color = isOn && f.IsRoutine(link, isDown, now) ? theme.Soft : isOn ? Look.OfFlow(isDown, theme.Text.R > 128) : theme.Line;
                using var pen = new Pen(color, isOn ? 1.8f * dpi / 96f : P(1.2f));
                using var fill = new SolidBrush(color);
                g.DrawLines(pen, way);
                // The tip points along the last piece.
                var (end, before) = (way[^1], way[^2]);
                var long_ = MathF.Max(1, MathF.Sqrt((end.X - before.X) * (end.X - before.X) + (end.Y - before.Y) * (end.Y - before.Y)));
                var (ux, uy, s) = ((end.X - before.X) / long_, (end.Y - before.Y) / long_, isOn ? 4f * dpi / 96f : 3f * dpi / 96f);
                g.FillPolygon(fill, [new PointF(end.X + ux * s, end.Y + uy * s), new(end.X - ux * s - uy * s, end.Y - uy * s + ux * s), new(end.X - ux * s + uy * s, end.Y - uy * s - ux * s)]);
                if (!isOn) return;
                var gap = P(22);
                var at = (float)(step * P(6) % gap);
                for (var i = 1; i < way.Length; i++)
                {
                    var (p, q) = (way[i - 1], way[i]);
                    var length = MathF.Abs(q.X - p.X) + MathF.Abs(q.Y - p.Y);
                    for (; at < length; at += gap) g.FillEllipse(fill, p.X + (q.X - p.X) * at / length - P(2.5f), p.Y + (q.Y - p.Y) * at / length - P(2.5f), P(5), P(5));
                    at -= length;
                }
            }
        }

        // A limit of the plan: green, yellow from 65 %, and red from 85 %.
        void Gauge(Sub s, int used, int x, int to, int y)
        {
            var color = Look.Of(used >= 85 ? State.Error : used >= 65 ? State.Waiting : State.Idle);
            Pair(x, to, small, s.About == "" ? s.Text : $"{s.Text} · {s.About}", theme.Text, small, s.Time, theme.Text, y, P(19));
            var h = P(4.5f);
            using var rail = new SolidBrush(Color.FromArgb(50, theme.Soft));
            using var fill = new SolidBrush(color);
            using var railP = Rounded(new RectangleF(x, y + P(21), to - x, h), Style.Part(h / 2f));
            g.FillPath(rail, railP);
            if (used > 0)
            {
                using var fillP = Rounded(new RectangleF(x, y + P(21), Math.Max(P(5), (to - x) * Math.Min(100, used) / 100f), h), Style.Part(h / 2f));
                g.FillPath(fill, fillP);
            }
        }

        // An agent as the panel shows it: who it is, what it does, what is left, what it is all for and how far it is.
        void Agents(Sub s, Crew c, int x, int to, int y)
        {
            var color = Look.OfTrade(c.Trade, theme.Text.R > 128);
            var called = $"↳ {c.Name}";
            var clock = Wide(s.Time, small);
            var end = to - clock - P(8);
            var name = Math.Min(Wide(called, title), end - x);
            TextRenderer.DrawText(g, called, title, new Rectangle(x, y + P(3), name, P(18)), theme.Ink(color), Left);
            if (c.Model != "" && x + name + P(8) < end) TextRenderer.DrawText(g, c.Model, small, new Rectangle(x + name + P(8), y + P(3), end - x - name - P(8), P(18)), theme.Soft, Left);
            TextRenderer.DrawText(g, s.Time, small, new Rectangle(to - clock, y + P(3), clock, P(18)), theme.Soft, Left);
            TextRenderer.DrawText(g, c.Doing, small, new Rectangle(x, y + P(21), to - x, P(17)), theme.Text, Left);
            // How long it needs counts for more than its task, which gives way.
            var left = Math.Min(Wide(c.Left, small), to - x);
            TextRenderer.DrawText(g, c.Left, small, new Rectangle(x, y + P(38), left, P(17)), theme.Soft, Left);
            if (to - x - left - P(14) is var room && room > P(50)) TextRenderer.DrawText(g, c.Task, small, new Rectangle(to - room, y + P(38), room, P(17)), theme.Soft, Left | TextFormatFlags.Right);
            using var rail = new SolidBrush(Color.FromArgb(50, theme.Soft));
            using var fill = new SolidBrush(color);
            var (at, high) = (y + P(57), P(4.5f));
            using var railP = Rounded(new RectangleF(x, at, to - x, high), Style.Part(high / 2f));
            g.FillPath(rail, railP);
            using var fillP = Rounded(new RectangleF(x, at, c.Share is { } share ? Math.Max(P(5), (int)((to - x) * Math.Min(1, share))) : P(14), high), Style.Part(high / 2f));
            g.FillPath(fill, fillP);
        }
        int Wide(string s, Font font) => s == "" ? 0 : TextRenderer.MeasureText(g, s, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;

        // What stands at the right is shown whole; what stands at the left gives way.
        void Pair(int from, int to, Font lf, string l, Color lc, Font rf, string r, Color rc, int y, int h)
        {
            var w = r == "" ? 0 : TextRenderer.MeasureText(g, r, rf, Size.Empty, TextFormatFlags.NoPadding).Width;
            TextRenderer.DrawText(g, l, lf, new Rectangle(from, y, to - from - w - (w > 0 ? P(8) : 0), h), lc, Left);
            if (w > 0) TextRenderer.DrawText(g, r, rf, new Rectangle(to - w, y, w, h), rc, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
        }
    }

    public static string InWords(Card[] cards) =>
        string.Join(". ", cards.Select(c => $"{c.Name}: {(c.Word == "" ? c.Main : c.Word)}{string.Concat(c.Subs.Select(s => $", {s.Sign} {s.Text}{(s.Mark == Mark.Head ? $" ({s.About}), {s.Time}{(s.Due == "" ? "" : ", " + s.Due)}" : s.Crew is { } a ? $" ({a.Name}): {a.Doing}, {a.Left}" : s.Gauge is not null ? $" {s.Time}{(s.About == "" ? "" : ", " + s.About)}" : "")}"))}"));
}
