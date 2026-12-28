namespace LiveStatus;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var only = new Mutex(true, @"Local\LiveStatusTray", out var isFirst);
        if (!isFirst) return;
        ApplicationConfiguration.Initialize();
        Application.Run(new Tray());
    }
}

sealed class Tray : ApplicationContext
{
    readonly NotifyIcon _icon = new() { Text = "Live status", Visible = false };
    readonly Popup _popup = new();
    readonly System.Windows.Forms.Timer _turning = new() { Interval = 250 };
    readonly CancellationTokenSource _stop = new();
    readonly Settings _settings = Settings.Load();
    readonly News _news = new();
    State _state = State.None;
    int _step;

    public Tray()
    {
        _icon.ContextMenuStrip = Menu();
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Toggle(); };
        _icon.BalloonTipClicked += (_, _) => Toggle();
        _turning.Tick += (_, _) => { _step++; Draw(); };
        Draw();
        _icon.Visible = true;
        // Made now, so that the watcher has a window to hand its findings to.
        var window = _popup.Handle;
        _ = Task.Run(() => Watcher.Default().Run(cards =>
        {
            try { _popup.BeginInvoke(() => Tell(cards)); }
            catch (InvalidOperationException) { }
        }, _stop.Token));
    }

    ContextMenuStrip Menu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Show status", null, (_, _) => Toggle());
        menu.Items.Add(new ToolStripSeparator());
        var notify = new ToolStripMenuItem("Notify me when a tool is done or needs me") { Checked = _settings.Notify, CheckOnClick = true };
        notify.CheckedChanged += (_, _) => { _settings.Notify = notify.Checked; Try(_settings.Save); };
        var start = new ToolStripMenuItem("Start with Windows");
        start.Click += (_, _) => Try(() => Settings.StartsWithWindows = !start.Checked);
        menu.Opening += (_, _) => start.Checked = Settings.StartsWithWindows;
        menu.Items.Add(notify);
        menu.Items.Add(start);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit", null, (_, _) => ExitThread());
        return menu;
    }

    static void Try(Action act)
    {
        try { act(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        { MessageBox.Show($"That could not be saved: {e.Message}", "Live status"); }
    }

    void Toggle()
    {
        // The click on the icon has just closed it.
        if (_popup.Visible || DateTime.UtcNow - _popup.ClosedAt < TimeSpan.FromMilliseconds(300)) { _popup.Hide(); return; }
        _popup.ShowAt(Cursor.Position);
    }

    void Tell(Card[] cards)
    {
        _popup.Tell(cards);
        var text = string.Join("\n", cards.Select(c => $"{c.Name}: {(c.Word == "" ? "not active" : c.Word)}"));
        if (_icon.Text != text) _icon.Text = text;
        var news = _news.In(cards, DateTimeOffset.UtcNow);
        if (_settings.Notify && news.Count > 0) _icon.ShowBalloonTip(5000, "Live status", string.Join("\n", news), ToolTipIcon.None);
        var state = cards.Max(c => c.State);
        if (state == _state) return;
        _state = state;
        _turning.Enabled = state == State.Working;
        Draw();
    }

    void Draw()
    {
        var before = _icon.Icon;
        _icon.Icon = Look.Tray(_state, _step, SystemInformation.SmallIconSize.Width);
        before?.Dispose();
    }

    protected override void ExitThreadCore()
    {
        _stop.Cancel();
        _turning.Dispose();
        _icon.Visible = false;
        _icon.Icon?.Dispose();
        _icon.Dispose();
        _popup.Dispose();
        base.ExitThreadCore();
    }
}
