namespace LiveStatus;

/// <summary>
/// Shows what a tool wants to do, all of it, and takes a yes or a no. It comes to the top without taking the keyboard, no key says yes, and its buttons
/// answer only after a moment: a click that was meant for what lay there before is no answer.
/// </summary>
public sealed class PermitWindow : Form
{
    public static readonly TimeSpan Settles = TimeSpan.FromSeconds(1);
    readonly TaskCompletionSource<Reply> _said = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly System.Windows.Forms.Timer _clock = new() { Interval = 100 };
    readonly ToolTip _tips = new() { AutoPopDelay = 20_000 };
    readonly Plea _plea;
    readonly Func<DateTimeOffset> _now;
    readonly DateTimeOffset _since;
    readonly Panel _timerBar;
    readonly Panel _timerFill;
    bool _isRead;
    public TextBox What { get; }
    public Label Word { get; }
    public Button Allow { get; } = new() { Text = "Allow once" };
    public Button Deny { get; } = new() { Text = "Deny" };
    public Button There { get; } = new() { Text = "Answer there" };
    public Task<Reply> Said => _said.Task;
    protected override bool ShowWithoutActivation => true;
    // Not by TopMost: with that a control in here would take the keyboard from another window of this app.
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= Layer.TopMost; return p; } }

    /// <summary>From any thread. Whoever asked being gone, or the time being up, closes it without an answer.</summary>
    public static Task<Reply> Ask(Control ui, Plea plea, Func<Rectangle?> beside, CancellationToken stop)
    {
        var made = new TaskCompletionSource<Task<Reply>>(TaskCreationOptions.RunContinuationsAsynchronously);
        ui.BeginInvoke(() =>
        {
            var window = new PermitWindow(plea);
            var gone = stop.Register(() => { try { window.BeginInvoke(window.Close); } catch (InvalidOperationException) { } });
            window.FormClosed += (_, _) => { gone.Dispose(); window.Dispose(); };
            window.Location = PlaceOf(window.Size, beside(), beside() is { } at ? Screen.FromRectangle(at).WorkingArea : Screen.PrimaryScreen!.WorkingArea);
            window.Show();
            if (stop.IsCancellationRequested) window.Close();
            made.SetResult(window.Said);
        });
        return made.Task.Unwrap();
    }

    /// <summary>By the island, on the side where there is room; without one where Windows shows its own notices.</summary>
    public static Point PlaceOf(Size size, Rectangle? island, Rectangle screen)
    {
        const int gap = 10;
        if (island is not { } at) return new(screen.Right - size.Width - gap, screen.Bottom - size.Height - gap);
        var y = at.Bottom + gap + size.Height <= screen.Bottom ? at.Bottom + gap : at.Top - gap - size.Height;
        return new(Math.Clamp(at.X + (at.Width - size.Width) / 2, screen.Left, Math.Max(screen.Left, screen.Right - size.Width)), Math.Clamp(y, screen.Top, Math.Max(screen.Top, screen.Bottom - size.Height)));
    }

    public PermitWindow(Plea plea, Func<DateTimeOffset>? now = null)
    {
        (_plea, _now) = (plea, now ?? (() => DateTimeOffset.UtcNow));
        _since = _now();
        Text = $"{plea.By} asks for permission";
        AutoScaleDimensions = new(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        (FormBorderStyle, ShowIcon, ShowInTaskbar, MinimizeBox, MaximizeBox) = (FormBorderStyle.FixedDialog, false, true, false, false);
        Font = new Font("Segoe UI", 9.75f);
        (AutoSize, AutoSizeMode, StartPosition) = (true, AutoSizeMode.GrowAndShrink, FormStartPosition.Manual);
        var isDark = LiveStatus.Look.Current() != LiveStatus.Look.Light;
        var all = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Padding = new(18, 14, 18, 14) };
        Label Say(string text, Font? font = null)
        {
            var l = new Label { Text = Wish.Plain(text), AutoSize = true, MaximumSize = new(500, 0), Margin = new(0, 0, 0, 8), UseMnemonic = false };
            if (font is not null) l.Font = font;
            all.Controls.Add(l);
            return l;
        }
        var banner = new Panel { Size = new(500, 44), Margin = new(0, 0, 0, 10), BackColor = isDark ? Color.FromArgb(56, 42, 24) : Color.FromArgb(253, 242, 220), Padding = new(12, 8, 12, 8) };
        banner.Controls.Add(new Panel { Dock = DockStyle.Left, Width = 4, BackColor = LiveStatus.Look.Of(State.Waiting) });
        banner.Controls.Add(new Label { Text = Wish.Plain($"PERMISSION  ·  {plea.By} wants to use {plea.Tool}"), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new(10, 0, 0, 0), Font = new Font("Segoe UI Semibold", 11), UseMnemonic = false });
        all.Controls.Add(banner);
        Say(plea.Folder == "" ? "It did not say in which folder." : $"In: {plea.Folder}");
        What = new()
        {
            Text = plea.Text.Replace("\n", "\r\n"), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Size = new(500, 150), Font = new Font("Consolas", 10), Margin = new(0, 0, 0, 8),
            AccessibleName = "What it wants to do", MaxLength = 0,
        };
        all.Controls.Add(What);
        _timerBar = new Panel { Size = new(500, 5), Margin = new(0, 0, 0, 6), BackColor = isDark ? Color.FromArgb(62, 58, 55) : Color.FromArgb(228, 224, 218) };
        _timerFill = new Panel { Size = new(500, 5), BackColor = LiveStatus.Look.Of(State.Waiting) };
        _timerBar.Controls.Add(_timerFill);
        all.Controls.Add(_timerBar);
        Word = Say(" ");
        var row = new FlowLayoutPanel { AutoSize = true, Margin = new(0, 2, 0, 0) };
        // The first one is where the keyboard is, should the window get it: that one decides nothing.
        foreach (var b in new[] { There, Deny, Allow }) { (b.AutoSize, b.MinimumSize, b.Margin) = (true, new(110, 32), new(0, 0, 8, 0)); row.Controls.Add(b); }
        Allow.FlatStyle = FlatStyle.Flat;
        Allow.FlatAppearance.BorderColor = LiveStatus.Look.Accent(isDark);
        Allow.FlatAppearance.BorderSize = 1;
        all.Controls.Add(row);
        _tips.SetToolTip(Allow, "It does this once. The next time it asks again.");
        _tips.SetToolTip(Deny, "It does not do this, and is told to ask you what to do instead.");
        _tips.SetToolTip(There, "Closes this and goes to its own window, where it asks as usual.");
        Allow.Click += (_, _) => End(Reply.Allow);
        Deny.Click += (_, _) => End(Reply.Deny);
        There.Click += (_, _) => { Painter.Go(_plea.Seat); Close(); };
        CancelButton = There;
        Controls.Add(all);
        ActiveControl = There;
        _clock.Tick += (_, _) => Look();
        _clock.Start();
        FormClosed += (_, _) => { _clock.Dispose(); _tips.Dispose(); _said.TrySetResult(Reply.None); };
        Look();
    }

    // Twice: a button that is off takes no click, and one that came too soon is none.
    void End(Reply say) { if (!(say == Reply.Allow ? Allow : Deny).Enabled) return; _said.TrySetResult(say); Close(); }

    // By the line at its foot first: Windows tells positions in 16 bits, and far below they would seem to lie above.
    bool IsEndSeen => What.TextLength == 0 || What.GetLineFromCharIndex(What.GetCharIndexFromPosition(new(2, What.ClientSize.Height - 3))) >= What.GetLineFromCharIndex(What.TextLength)
        && What.GetPositionFromCharIndex(What.TextLength - 1).Y + What.Font.Height <= What.ClientSize.Height + 2;

    public void Look()
    {
        var spent = _now() - _since;
        _isRead |= IsHandleCreated && Visible && IsEndSeen;
        Deny.Enabled = spent >= Settles;
        Allow.Enabled = spent >= Settles && _isRead && _plea.IsWhole;
        var left = Math.Max(0, (int)Math.Ceiling((_plea.Patience - spent).TotalSeconds));
        var ratio = _plea.Patience.TotalSeconds > 0 ? Math.Clamp((_plea.Patience - spent).TotalSeconds / _plea.Patience.TotalSeconds, 0, 1) : 0;
        _timerFill.Width = (int)Math.Round(_timerBar.Width * ratio);
        Word.Text = (!_plea.IsWhole ? "This is too long to show all of it, so it can only be allowed there. " : !_isRead ? "There is more: scroll to the end before you can allow it. " : "") + $"Without an answer it asks there in {left} s.";
    }
}
