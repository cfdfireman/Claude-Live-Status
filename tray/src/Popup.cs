using System.Runtime.InteropServices;

namespace LiveStatus;

/// <summary>The small window over the tray: a row for each tool. Closes as soon as something else is clicked.</summary>
public sealed class Popup : Form
{
    Point _at;
    Card[] _all = [], _cards = [];
    int _scroll;
    Look.Theme _theme = Look.Current();
    public DateTime ClosedAt { get; private set; }
    // The figures move only while somebody can see them.
    readonly System.Windows.Forms.Timer _moving = new() { Interval = 500 };
    /// <summary>How often a second the figures move.</summary>
    public void Pace(int often) => _moving.Interval = 1000 / often;
    int _step = 6;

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
        _moving.Tick += (_, _) => { _step++; Invalidate(); };
        VisibleChanged += (_, _) => _moving.Enabled = Visible && Figures.MayMove;
        Deactivate += (_, _) => Close(quietly: true);
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(quietly: true); };
    }

    void Close(bool quietly) { if (quietly && Visible) { ClosedAt = DateTime.UtcNow; Hide(); } }

    public void Tell(Card[] cards)
    {
        _cards = Painter.Shown(_all = cards);
        AccessibleDescription = Painter.InWords(_cards);
        if (!Visible) return;
        // More or fewer steps: it grows away from the taskbar.
        if (ClientSize.Height != High()) { Fit(); Place(); }
        Scroll(0);
        Invalidate();
    }

    public void ShowAt(Point at)
    {
        _theme = Look.Current();
        _at = at;
        _scroll = 0;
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
        var gap = Painter.Px(10, DeviceDpi);
        Location = new(Math.Clamp(at.X - Width / 2, screen.Left + gap, Math.Max(screen.Left + gap, screen.Right - Width - gap)),
            at.Y < screen.Top + screen.Height / 2 ? screen.Top + gap : Math.Max(screen.Top + gap, screen.Bottom - Height - gap));
    }

    int High() => Math.Clamp(Painter.Tall(_cards, DeviceDpi), Painter.Px(64, DeviceDpi), Math.Max(200, Screen.FromPoint(_at).WorkingArea.Height - 2 * Painter.Px(10, DeviceDpi)));

    void Scroll(int by)
    {
        _scroll = Math.Clamp(_scroll + by, 0, Math.Max(0, Painter.Tall(_cards, DeviceDpi) - ClientSize.Height));
        Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Scroll(-e.Delta * Painter.Px(60, DeviceDpi) / 120); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = Painter.At(_cards, e.Y + _scroll, DeviceDpi).Key != "" ? Cursors.Hand : Cursors.Default;
    }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left || Painter.At(_cards, e.Y + _scroll, DeviceDpi).Key is not { Length: > 0 } key) return;
        Painter.Toggle(key);
        Tell(_all);
    }

    public void Fit()
    {
        BackColor = _theme.Back;
        ClientSize = new(Painter.Px(Painter.Wide, DeviceDpi), High());
        var round = 2;
        DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Painter.Draw(e.Graphics, _cards, _theme, ClientSize.Width, -_scroll, DeviceDpi, _step);
        Painter.Bar(e.Graphics, _theme, ClientRectangle, Painter.Tall(_cards, DeviceDpi), _scroll, DeviceDpi);
    }

    // Not shown among the windows of Alt+Tab.
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80; p.ClassStyle |= 0x20000; return p; } }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
}
