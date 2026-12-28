using System.Runtime.InteropServices;

namespace LiveStatus;

/// <summary>The small window over the tray: a row for each tool. Closes as soon as something else is clicked.</summary>
public sealed class Popup : Form
{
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
        _cards = Painter.Shown(cards);
        AccessibleDescription = Painter.InWords(_cards);
        if (!Visible) return;
        // More or fewer steps: it grows away from the taskbar.
        if (ClientSize.Height != Painter.Tall(_cards, DeviceDpi)) { Fit(); Place(); }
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
        var gap = Painter.Px(10, DeviceDpi);
        Location = new(Math.Clamp(at.X - Width / 2, screen.Left + gap, Math.Max(screen.Left + gap, screen.Right - Width - gap)),
            at.Y < screen.Top + screen.Height / 2 ? screen.Top + gap : Math.Max(screen.Top + gap, screen.Bottom - Height - gap));
    }

    public void Fit()
    {
        BackColor = _theme.Back;
        ClientSize = new(Painter.Px(Painter.Wide, DeviceDpi), Math.Max(Painter.Px(64, DeviceDpi), Painter.Tall(_cards, DeviceDpi)));
        var round = 2;
        DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
    }

    protected override void OnPaint(PaintEventArgs e) => Painter.Draw(e.Graphics, _cards, _theme, ClientSize.Width, 0, DeviceDpi);

    // Not shown among the windows of Alt+Tab.
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80; p.ClassStyle |= 0x20000; return p; } }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
}
