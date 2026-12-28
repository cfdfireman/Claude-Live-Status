namespace LiveStatus;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args is [CursorHooks.Argument])
        {
            CursorHooks.Run(Console.OpenStandardInput(), Console.OpenStandardOutput(), CursorHooks.DefaultNotes(), DateTimeOffset.UtcNow);
            return;
        }
        var only = new Mutex(true, @"Local\LiveStatusTray", out var isFirst);
        if (!isFirst) return;
        ApplicationConfiguration.Initialize();
        // The menu and the settings follow Windows' light or dark.
        Application.SetColorMode(SystemColorMode.System);
        var tray = new Tray(args is [Updater.Argument]);
        Application.Run(tray);
        only.Dispose();
        if (!tray.IsReplaced || Updater.Apply(Environment.ProcessPath!, Updater.Start)) return;
        // Not that one again.
        var settings = Settings.Load();
        settings.SkipVersion = tray.Next;
        try { settings.Save(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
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
    readonly IReadOnlyList<Provider> _providers = Tools.All();
    readonly Watcher _watcher;
    readonly Island _island;
    SettingsWindow? _window;
    Card[] _cards = [];
    State _state = State.None;
    int _step;

    /// <summary>It ends only to make room for a newer version.</summary>
    public bool IsReplaced { get; private set; }
    public string Next { get; private set; } = "";

    public Tray(bool isUpdated = false)
    {
        _watcher = new(_providers, _settings);
        var menu = Menu();
        _island = new(_settings, menu);
        _icon.ContextMenuStrip = menu;
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Toggle(); };
        _icon.BalloonTipClicked += (_, _) => Toggle();
        _turning.Tick += (_, _) => { _step++; Draw(); _island.Turn(_step); };
        Draw();
        _icon.Visible = true;
        // Made now, so that the watcher has a window to hand its findings to.
        var window = _popup.Handle;
        _ = Task.Run(() => _watcher.Run(cards =>
        {
            try { _popup.BeginInvoke(() => Tell(cards)); }
            catch (InvalidOperationException) { }
        }, _stop.Token));
        if (Updater.IsInstalled(Environment.ProcessPath!)) _ = Task.Run(() => Update(new(Environment.ProcessPath!, Updater.Current)));
        if (isUpdated) _icon.ShowBalloonTip(5000, "Live status", $"Updated to version {Updater.Current}", ToolTipIcon.None);
    }

    async Task Update(Updater updater)
    {
        try
        {
            await Task.Delay(Updater.First, _stop.Token);
            updater.Tidy();
            while (true)
            {
                if (_settings.AutoUpdate && await updater.Fetch(_settings.SkipVersion, _stop.Token) is { } next)
                {
                    // Not while the person is looking at it.
                    while (!_popup.Invoke(() => Leave(next))) await Task.Delay(TimeSpan.FromSeconds(5), _stop.Token);
                    return;
                }
                await Task.Delay(Updater.Every, _stop.Token);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or InvalidOperationException) { }
    }

    bool Leave(string next)
    {
        if (_popup.Visible || _window is not null || _watcher.Demo is not null || _island.IsOpen) return false;
        (IsReplaced, Next) = (true, next);
        ExitThread();
        return true;
    }

    ContextMenuStrip Menu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Show status", null, (_, _) => Toggle());
        var island = new ToolStripMenuItem("Floating island");
        island.Click += (_, _) => { _settings.Island = !_settings.Island; Saving.Try(_settings.Save); Changed(); };
        menu.Items.Add(island);
        menu.Items.Add(new ToolStripSeparator());
        var notify = new ToolStripMenuItem("Notify me when a tool is done or needs me");
        notify.Click += (_, _) => { _settings.Notify = !_settings.Notify; Saving.Try(_settings.Save); };
        var start = new ToolStripMenuItem("Start with Windows");
        start.Click += (_, _) => Saving.Try(() => Settings.StartsWithWindows = !start.Checked);
        menu.Opening += (_, _) => (island.Checked, notify.Checked, start.Checked) = (_settings.Island, _settings.Notify, Settings.StartsWithWindows);
        menu.Items.Add(notify);
        menu.Items.Add(start);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Settings...", null, (_, _) => Open());
        var sample = new ToolStripMenuItem("Test with sample agents");
        sample.Click += (_, _) => Test();
        menu.Opening += (_, _) => sample.Checked = _watcher.Demo is not null;
        menu.Items.Add(sample);
        menu.Items.Add("Quit", null, (_, _) => ExitThread());
        return menu;
    }

    void Open()
    {
        if (_window is null)
        {
            _window = new(_settings, _providers, Changed);
            _window.FormClosed += (_, _) => { _window.Dispose(); _window = null; };
            _window.Show();
        }
        _window.Activate();
    }

    void Test()
    {
        if (_watcher.Demo is not null) { _watcher.Demo = null; return; }
        Saving.Try(() => _watcher.Demo = new(DateTimeOffset.UtcNow));
        if (_watcher.Demo is not null && !_popup.Visible) _popup.ShowAt(Cursor.Position);
    }

    void Changed()
    {
        if (_cards.Length > 0) _island.Tell(_cards);
        _watcher.Wake();
    }

    void Toggle()
    {
        // The click on the icon has just closed it.
        if (_popup.Visible || DateTime.UtcNow - _popup.ClosedAt < TimeSpan.FromMilliseconds(300)) { _popup.Hide(); return; }
        _popup.ShowAt(Cursor.Position);
    }

    void Tell(Card[] cards)
    {
        _cards = cards;
        Cards.MostSubs = Painter.Room(cards, Screen.PrimaryScreen?.WorkingArea.Height ?? 800, _popup.DeviceDpi);
        _popup.Tell(cards);
        _island.Tell(cards);
        var text = Tip(cards);
        if (_icon.Text != text) _icon.Text = text;
        var news = _news.In(cards, DateTimeOffset.UtcNow);
        if (_settings.Notify && news.Count > 0) _icon.ShowBalloonTip(5000, "Live status", string.Join("\n", news), ToolTipIcon.None);
        _turning.Enabled = cards.Any(c => c.State == State.Working);
        var state = cards.Length == 0 ? State.None : cards.Max(c => c.State);
        if (state == _state) return;
        _state = state;
        Draw();
    }

    /// <summary>Windows takes 127 letters at most.</summary>
    static string Tip(Card[] cards)
    {
        var active = cards.Where(c => c.State >= State.Working).OrderByDescending(c => c.State).Select(c => $"{c.Name}: {c.Word}").ToList();
        var text = active.Count == 0 ? "Live status: nothing active" : string.Join("\n", active);
        return text.Length > 127 ? text[..126] + "…" : text;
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
        _watcher.Demo?.Dispose();
        _turning.Dispose();
        _icon.Visible = false;
        _icon.Icon?.Dispose();
        _icon.Dispose();
        _window?.Dispose();
        _island.Dispose();
        _popup.Dispose();
        base.ExitThreadCore();
    }
}
