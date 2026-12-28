using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace LiveStatus;

/// <summary>The small window over the tray: a row for each tool. Closes as soon as something else is clicked.</summary>
public sealed class Popup : Form
{
    const int Wide = 320, Row = 64, Edge = 16, SubRow = 20, SubEnd = 8, Step = 16;
    Point _at;
    Card[] _cards = [];
    Look.Theme _theme = Look.Current();
    public DateTime ClosedAt { get; private set; }

    public Popup()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        KeyPreview = true;
        Text = AccessibleName = "Live status";
        Deactivate += (_, _) => Close(quietly: true);
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(quietly: true); };
    }

    void Close(bool quietly) { if (quietly && Visible) { ClosedAt = DateTime.UtcNow; Hide(); } }

    public void Tell(Card[] cards)
    {
        _cards = cards;
        AccessibleDescription = string.Join(". ", cards.Select(c => $"{c.Name}: {(c.Word == "" ? c.Main : c.Word)}{string.Concat(c.Subs.Select(s => $", {s.Sign} {s.Text}"))}"));
        if (!Visible) return;
        // More or fewer steps: it grows away from the taskbar.
        if (ClientSize.Height != Tall()) { Fit(); Place(); }
        Invalidate();
    }

    public void ShowAt(Point at)
    {
        _theme = Look.Current();
        _at = at;
        // Moved there first: the size depends on that screen's scale.
        Location = Screen.FromPoint(at).WorkingArea.Location;
        _ = Handle;
        Fit();
        Place();
        Show();
        Activate();
    }

    void Place()
    {
        var (at, screen) = (_at, Screen.FromPoint(_at).WorkingArea);
        var gap = Px(10);
        Location = new(Math.Clamp(at.X - Width / 2, screen.Left + gap, Math.Max(screen.Left + gap, screen.Right - Width - gap)),
            at.Y < screen.Top + screen.Height / 2 ? screen.Top + gap : Math.Max(screen.Top + gap, screen.Bottom - Height - gap));
    }

    int Tall() => _cards.Length == 0 ? Px(Row) : _cards.Sum(HeightOf);
    int HeightOf(Card c) => Px(Row) + (c.Subs.Count > 0 ? Px(SubRow) * c.Subs.Count + Px(SubEnd) : 0);

    public void Fit()
    {
        BackColor = _theme.Back;
        ClientSize = new(Px(Wide), Tall());
        var round = 2;
        DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
    }

    int Px(float x) => (int)Math.Round(x * DeviceDpi / 96f);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var name = new Font("Segoe UI Semibold", Px(15), GraphicsUnit.Pixel);
        using var small = new Font("Segoe UI", Px(12), GraphicsUnit.Pixel);
        using var line = new Pen(_theme.Line, Px(1));
        var now = DateTimeOffset.UtcNow;
        const TextFormatFlags left = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        var top = 0;
        for (var i = 0; i < _cards.Length; i++)
        {
            var c = _cards[i];
            if (i > 0) g.DrawLine(line, Px(Edge), top, ClientSize.Width - Px(Edge), top);
            using var dot = Look.Tray(c.State, 0, Px(16));
            g.DrawIcon(dot, new Rectangle(Px(Edge), top + Px(14), Px(16), Px(16)));
            Pair(name, c.Name, _theme.Text, small, c.Word, _theme.Text, top + Px(11), Px(22));
            var about = c.Source == "" ? c.Main : $"{c.Main} · {c.Source}";
            Pair(small, about, _theme.Soft, small, Cards.Ago(c.LastAt, now), _theme.Soft, top + Px(35), Px(18));
            for (var k = 0; k < c.Subs.Count; k++) Beneath(c.Subs[k], top + Px(Row - 4) + Px(SubRow) * k);
            top += HeightOf(c);
        }

        void Beneath(Sub s, int y)
        {
            var x = Px(Edge + 28 + Step * s.Depth);
            var to = ClientSize.Width - Px(Edge);
            // An agent has its arrow for a sign.
            var isAgent = s.Text.StartsWith('↳');
            if (!isAgent && s.Mark != Mark.Note)
            {
                var dot = new RectangleF(x + Px(1), y + Px(5), Px(9), Px(9));
                using var fill = new SolidBrush(Look.Of(s.Mark == Mark.Done ? State.Idle : State.Working));
                using var ring = new Pen(_theme.Soft, Px(1.4f));
                if (s.Mark == Mark.Open) g.DrawEllipse(ring, dot);
                else g.FillEllipse(fill, dot);
                if (s.Mark == Mark.Done)
                {
                    using var tick = new Pen(_theme.Back, 1.5f * DeviceDpi / 96f);
                    g.DrawLines(tick, [new PointF(dot.X + dot.Width * .25f, dot.Y + dot.Height * .52f), new(dot.X + dot.Width * .43f, dot.Y + dot.Height * .7f), new(dot.X + dot.Width * .76f, dot.Y + dot.Height * .32f)]);
                }
                x += Px(16);
            }
            TextRenderer.DrawText(g, s.Text, small, new Rectangle(x, y, to - x, Px(SubRow)), s.Mark == Mark.Now ? _theme.Text : _theme.Soft, left | TextFormatFlags.VerticalCenter);
        }

        // What stands at the right is shown whole; what stands at the left gives way.
        void Pair(Font lf, string l, Color lc, Font rf, string r, Color rc, int y, int h)
        {
            var from = Px(Edge + 28);
            var to = ClientSize.Width - Px(Edge);
            var w = r == "" ? 0 : TextRenderer.MeasureText(g, r, rf, Size.Empty, TextFormatFlags.NoPadding).Width;
            TextRenderer.DrawText(g, l, lf, new Rectangle(from, y, to - from - w - (w > 0 ? Px(8) : 0), h), lc, left | TextFormatFlags.VerticalCenter);
            if (w > 0) TextRenderer.DrawText(g, r, rf, new Rectangle(to - w, y, w, h), rc, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
        }
    }

    // Not shown among the windows of Alt+Tab.
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80; p.ClassStyle |= 0x20000; return p; } }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
}
