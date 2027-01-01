namespace LiveStatus;

/// <summary>The small window over the tray: a row for each tool. Its edges can be dragged. Closes as soon as something else is clicked.</summary>
public sealed class Popup : Form
{
    Point _at;
    Card[] _all = [], _cards = [];
    int _scroll;
    string _hover = "";
    Look.Theme _theme = Look.Current();
    public DateTime ClosedAt { get; private set; }
    // The figures move only while somebody can see them.
    readonly System.Windows.Forms.Timer _moving = new() { Interval = 500 };
    /// <summary>How often a second the figures move.</summary>
    public void Pace(int often) => _moving.Interval = 1000 / often;
    int _step = 6;
    readonly Settings _settings;
    readonly Hint _hint;
    Edges _held;
    Point _pressed;
    Rectangle _from;
    bool _isSized;
    /// <summary>Where the mouse is, on the screen.</summary>
    public Func<Point> Pointer = () => Cursor.Position;
    /// <summary>The window in use, and whether a mouse button is down or was since the last look.</summary>
    public Func<IntPtr> InUse = Layer.InUse;
    public Func<bool> IsClicked = Layer.IsClicked;
    // Opened from the background, as by a click on a notification, Windows may not make it the window in use. Then it is never told
    // that something else was clicked, and would lie above all others for good: so it looks for itself.
    readonly System.Windows.Forms.Timer _leaving = new() { Interval = 100 };
    IntPtr _before;
    DateTimeOffset _openedAt;
    public Func<DateTimeOffset> Now = () => DateTimeOffset.UtcNow;
    /// <summary>So long after it opened Windows may still give the focus back to where it was, as once a notification is gone.</summary>
    public static readonly TimeSpan Settles = TimeSpan.FromSeconds(1);

    public Popup(Settings? settings = null)
    {
        _settings = settings ?? new();
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        KeyPreview = true;
        Text = AccessibleName = "Live status";
        _hint = new(this);
        Disposed += (_, _) => _hint.Dispose();
        _moving.Tick += (_, _) => { _step++; Invalidate(); };
        _leaving.Tick += (_, _) => Leave();
        Disposed += (_, _) => { _leaving.Dispose(); _moving.Dispose(); };
        VisibleChanged += (_, _) =>
        {
            _moving.Enabled = Visible && Figures.MayMove;
            _leaving.Enabled = Visible;
            // Closed while an edge was held: nobody tells it any more that the button was let go.
            if (!Visible) (_held, _isSized) = (Edges.None, false);
        };
        Deactivate += (_, _) => Close(quietly: true);
        // Alt+F4 would end this window for good, and all that goes through it.
        FormClosing += (_, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Close(quietly: true); } };
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(quietly: true); };
    }

    void Close(bool quietly) { if (quietly && Visible) { ClosedAt = DateTime.UtcNow; Hide(); } }

    /// <summary>Closes it once another window than before is in use, or a button was pressed beside it.</summary>
    public new void Leave()
    {
        // Each look takes the click with it, so it comes first.
        var (isClicked, front) = (IsClicked(), InUse());
        if (!Visible || _held != Edges.None) return;
        if (front == Handle || Now() - _openedAt < Settles) _before = front;
        var isLeft = front != IntPtr.Zero && front != _before;
        if (isLeft || isClicked && !Bounds.Contains(Pointer())) Close(quietly: true);
    }

    public void Tell(Card[] cards)
    {
        _cards = Painter.Shown(_all = cards);
        AccessibleDescription = Painter.InWords(_cards);
        if (!Visible) return;
        // More or fewer steps: it grows away from the taskbar.
        if (_held == Edges.None && ClientSize.Height != High()) { Fit(); Place(); }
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
        // The click that opened it is no click beside it.
        (_before, _, _openedAt) = (InUse(), IsClicked(), Now());
    }

    // It stands by the taskbar and grows away from it.
    bool IsBelow { get { var screen = Screen.FromPoint(_at).WorkingArea; return _at.Y >= screen.Top + screen.Height / 2; } }
    Edges Free => Edges.Left | Edges.Right | (IsBelow ? Edges.Top : Edges.Bottom);

    void Place()
    {
        var (at, screen) = (_at, Screen.FromPoint(_at).WorkingArea);
        var gap = Painter.Px(10, DeviceDpi);
        Location = new(Math.Clamp(at.X - Width / 2, screen.Left + gap, Math.Max(screen.Left + gap, screen.Right - Width - gap)),
            !IsBelow ? screen.Top + gap : Math.Max(screen.Top + gap, screen.Bottom - Height - gap));
    }

    int BarHigh => Painter.Px(Painter.BarHigh, DeviceDpi);
    /// <summary>The strip with the four buttons at the foot.</summary>
    public Rectangle BarRect => new(0, ClientSize.Height - BarHigh, ClientSize.Width, BarHigh);
    int High() => Sizer.High(_settings, Math.Max(Painter.Tall(_cards, DeviceDpi), Painter.Px(64, DeviceDpi)) + BarHigh, Math.Max(200, Screen.FromPoint(_at).WorkingArea.Height - 2 * Painter.Px(10, DeviceDpi)), DeviceDpi);

    /// <summary>The size or glass style was changed elsewhere.</summary>
    public void Resized() { if (Visible) { Fit(); Place(); Scroll(0); } else if (IsHandleCreated) ApplyStyle(); }

    public void ApplyStyle()
    {
        _theme = Look.Current();
        BackColor = _theme.Back;
        if (IsHandleCreated) Glass.ApplyBackdrop(Handle, _settings, _theme.Text.R > 128);
        if (Visible) Invalidate();
    }

    new void Scroll(int by)
    {
        _scroll = Math.Clamp(_scroll + by, 0, Math.Max(0, Painter.Tall(_cards, DeviceDpi) - Math.Max(0, ClientSize.Height - BarHigh)));
        Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Scroll(-e.Delta * Painter.Px(60, DeviceDpi) / 120); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_held != Edges.None)
        {
            var (dx, dy) = (Pointer().X - _pressed.X, Pointer().Y - _pressed.Y);
            if (!_isSized && Math.Abs(dx) < 3 && Math.Abs(dy) < 3) return;
            _isSized = true;
            Bounds = Sizer.Drag(_from, _held, dx, dy, Screen.FromPoint(_at).WorkingArea, DeviceDpi);
            Scroll(0);
            return;
        }
        var key = e.Y >= BarRect.Top ? Painter.QuickAt(BarRect, e.Location, DeviceDpi) : Painter.At(_cards, e.Y + _scroll, DeviceDpi, e.X, ClientSize.Width).Key;
        if (key != _hover) { _hover = key; Invalidate(); }
        _hint.Of(key);
        Cursor = Sizer.CursorFor(Sizer.At(e.Location, ClientSize, Free, DeviceDpi)) is { } sizing ? sizing : key != "" ? Cursors.Hand : Cursors.Default;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) (_held, _pressed, _from, _isSized) = (Sizer.At(e.Location, ClientSize, Free, DeviceDpi), Pointer(), Bounds, false);
    }
    // The mouse was taken away in the middle of it, as by a window that came up: no button will be let go here any more.
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && _held != Edges.None && IsHandleCreated) BeginInvoke(() => { if (!Capture) (_held, _isSized) = (Edges.None, false); });
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_held == Edges.None) return;
        if (_isSized)
        {
            Sizer.Keep(_settings, _held, Size, DeviceDpi);
            // It stays where it was dragged to, for as long as it is open.
            _at.X = Left + Width / 2;
            Saving.Try(_settings.Save);
        }
        _held = Edges.None;
        Resized();
    }
    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (Sizer.At(e.Location, ClientSize, Free, DeviceDpi) is var at && at == Edges.None) return;
        Sizer.Forget(_settings, at);
        Saving.Try(_settings.Save);
        Resized();
    }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_held != Edges.None) return;
        if (e.Button != MouseButtons.Left) return;
        if (e.Y >= BarRect.Top)
        {
            var quick = Painter.QuickAt(BarRect, e.Location, DeviceDpi);
            if (quick != "") { Painter.Press(quick, null); Tell(_all); }
            return;
        }
        if (Painter.At(_cards, e.Y + _scroll, DeviceDpi, e.X, ClientSize.Width) is not { Key: { Length: > 0 } key } at) return;
        Painter.Press(key, at.Hit);
        Tell(_all);
    }

    public void Fit()
    {
        _theme = Look.Current();
        BackColor = _theme.Back;
        ClientSize = new(Sizer.Wide(_settings, Screen.FromPoint(_at).WorkingArea, DeviceDpi), High());
        Glass.ApplyBackdrop(Handle, _settings, _theme.Text.R > 128);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (Glass.IsOn(_settings)) return;
        base.OnPaintBackground(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var theme = Glass.Readable(_theme, _theme.Back, _settings);
        void PaintContent(Graphics g)
        {
            var listArea = new Rectangle(0, 0, ClientSize.Width, Math.Max(0, ClientSize.Height - BarHigh));
            var saved = g.Save();
            g.SetClip(listArea);
            Painter.Draw(g, _cards, theme, ClientSize.Width, -_scroll, DeviceDpi, _step, _hover);
            Painter.Bar(g, theme, listArea, Painter.Tall(_cards, DeviceDpi), _scroll, DeviceDpi);
            g.Restore(saved);
            using (var bg = new SolidBrush(theme.Back)) g.FillRectangle(bg, BarRect);
            Painter.DrawQuickBar(g, theme, BarRect, DeviceDpi, _settings.HubUrl != "", _settings.IsQuiet(Now()), _settings.Island && _settings.IslandDocked, _hover, withLine: true);
        }

        if (!Glass.IsOn(_settings))
        {
            PaintContent(e.Graphics);
            return;
        }
        using var surface = Glass.Render(ClientSize.Width, ClientSize.Height, _theme.Back, _settings, _theme.Text.R > 128, DeviceDpi, PaintContent);
        Glass.Blit(e.Graphics, surface);
    }

    // Not shown among the windows of Alt+Tab.
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80; p.ClassStyle |= 0x20000; return p; } }
}
