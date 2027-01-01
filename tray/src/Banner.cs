namespace LiveStatus;

/// <summary>Words that are always there in full: what doesn't fit goes on in the next line, also where a name or a path has no spaces.</summary>
public sealed class Words : Label
{
    const TextFormatFlags Whole = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;

    public Words() => (AutoSize, UseMnemonic) = (true, false);

    /// <summary>The room these words take, at most so wide as they may be.</summary>
    public override Size GetPreferredSize(Size proposed)
    {
        var most = MaximumSize.Width > 0 ? MaximumSize.Width : proposed.Width > 1 ? proposed.Width : int.MaxValue;
        var need = TextRenderer.MeasureText(Text == "" ? " " : Text, Font, new(Math.Max(1, most - Padding.Horizontal), int.MaxValue), Whole);
        return new(Math.Max(MinimumSize.Width, Math.Min(most, need.Width + Padding.Horizontal)), Math.Max(MinimumSize.Height, need.Height + Padding.Vertical));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var (high, r) = (GetPreferredSize(Size).Height - Padding.Vertical, ClientRectangle);
        // In the middle where there is more room than it needs, as in a banner of one line.
        var top = TextAlign == ContentAlignment.MiddleLeft ? Math.Max(Padding.Top, (r.Height - high) / 2) : Padding.Top;
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(Padding.Left, top, r.Width - Padding.Horizontal, r.Height - top), ForeColor, Whole);
    }
}

/// <summary>The colored head of a window that asks for a yes: who wants what. It grows with its words, so that nobody agrees to something that was cut off.</summary>
public static class Banner
{
    public static TableLayoutPanel Of(string text, int wide, float size, Color edge, Color back)
    {
        var all = new TableLayoutPanel { Name = "Banner", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new(wide, 44), ColumnCount = 2, RowCount = 1, Margin = new(0, 0, 0, 10), Padding = new(12, 8, 12, 8), BackColor = back };
        all.ColumnStyles.Add(new(SizeType.Absolute, 4));
        all.ColumnStyles.Add(new(SizeType.Percent, 100));
        all.RowStyles.Add(new(SizeType.Percent, 100));
        all.Controls.Add(new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, MinimumSize = new(4, 28), Size = new(4, 28), BackColor = edge }, 0, 0);
        all.Controls.Add(new Words { Text = Wish.Plain(text), Anchor = AnchorStyles.Left, Margin = Padding.Empty, MaximumSize = new(wide - 28, 0), Padding = new(10, 0, 0, 0), TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI Semibold", size) }, 1, 0);
        return all;
    }
}

/// <summary>
/// What a window that asks for a yes holds. The window is as high as that needs, but never higher than its screen: first the boxes that scroll by themselves
/// give way, then all of it scrolls. The buttons are at its end, so they come after everything that has to be read.
/// </summary>
public sealed class Sheet : Panel
{
    readonly Form _window;
    readonly Control _all;
    readonly Func<Size, Size> _framed;
    readonly (TextBox Box, int High)[] _boxes;
    bool _isFitting, _isByKey, _isShown;
    Rectangle? _room;

    /// <param name="framed">The window's own SizeFromClientSize: after Windows held it back at its screen, its height and ClientSize no longer tell the frame.</param>
    public Sheet(Form window, Control all, Func<Size, Size> framed)
    {
        (_window, _all, _framed) = (window, all, framed);
        _boxes = [.. all.Controls.OfType<TextBox>().Where(b => b.Multiline).Select(b => (b, b.Height))];
        Controls.Add(all);
        window.Controls.Add(this);
        all.SizeChanged += (_, _) => Fit();
        window.Shown += (_, _) => { _isShown = true; Fit(); };
        window.ClientSizeChanged += (_, _) => Fill();
        Fit();
    }

    public int Frame => _framed(Size.Empty).Height;

    /// <summary>As if the screen had only this much room.</summary>
    public void Fit(Rectangle room) { _room = room; Fit(); }

    void Fit()
    {
        if (_isFitting) return;
        _isFitting = true;
        try
        {
            var room = _room ?? Screen.FromControl(_window).WorkingArea;
            var most = room.Height - Frame;
            int Full(int high) => high * _window.DeviceDpi / 96;
            var over = _all.PreferredSize.Height + _boxes.Sum(b => Full(b.High) - b.Box.Height) - most;
            foreach (var (box, high) in _boxes.OrderByDescending(b => b.High))
            {
                var less = Math.Clamp(over, 0, Math.Max(0, Full(high) - 3 * box.Font.Height - 8));
                box.Height = Full(high) - less;
                over -= less;
            }
            var need = _all.PreferredSize;
            AutoScroll = need.Height > most;
            _window.ClientSize = new(need.Width + (AutoScroll ? SystemInformation.GetVerticalScrollBarWidthForDpi(_window.DeviceDpi) : 0), Math.Min(need.Height, most));
            if (!_isShown && _window.StartPosition == FormStartPosition.CenterScreen) _window.Location = new(room.X + (room.Width - _window.Width) / 2, room.Y + (room.Height - _window.Height) / 2);
            if (_window.Bottom > room.Bottom) _window.Top = Math.Max(room.Top, room.Bottom - _window.Height);
        }
        finally { _isFitting = false; }
        Fill();
    }

    // Not docked: while a window comes to another scaling, it would keep a size from in between.
    void Fill() => Bounds = new(Point.Empty, _window.ClientSize);
    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Fill(); }

    // It starts at the top and stays where the person has scrolled to: the keyboard waits on a button at the end, and going there by itself would pass over what has to be read.
    protected override Point ScrollToControl(Control on) => _isByKey ? base.ScrollToControl(on) : DisplayRectangle.Location;
    protected override bool ProcessDialogKey(Keys key)
    {
        _isByKey = true;
        try { return base.ProcessDialogKey(key); } finally { _isByKey = false; }
    }
}
