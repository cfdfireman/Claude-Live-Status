namespace LiveStatus;

/// <summary>
/// The small pill, where it stays on the taskbar while the island is open elsewhere as the full list. So whoever pinned it always finds it there.
/// A click on it is one on the head of the list.
/// </summary>
public sealed class Pin : Form
{
    readonly Hint _hint;
    readonly Func<string> _words;
    readonly Action _clicked;

    public Pin(ContextMenuStrip? menu, Func<string> words, Action clicked)
    {
        (_hint, _words, _clicked) = (new(this), words, clicked);
        (FormBorderStyle, ShowInTaskbar, StartPosition, AutoScaleMode, Cursor, ContextMenuStrip) = (FormBorderStyle.None, false, FormStartPosition.Manual, AutoScaleMode.None, Cursors.Hand, menu);
        Text = AccessibleName = "Live status on the taskbar";
        // Alt+F4 would end this window for good.
        FormClosing += (_, e) => { if (e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
        Disposed += (_, _) => _hint.Dispose();
    }

    public void ShowAt(Bitmap image, Point at)
    {
        Layer.Paint(this, image, at);
        if (Visible) return;
        Show();
        Layer.Above(Handle);
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); _hint.Say(_words()); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (e.Button == MouseButtons.Left) _clicked(); }
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= Layer.Floating; return p; } }
    protected override void WndProc(ref Message m)
    {
        // A click on it leaves the keyboard where it is.
        if (m.Msg == 0x21) { m.Result = 3; return; }
        base.WndProc(ref m);
    }
}
