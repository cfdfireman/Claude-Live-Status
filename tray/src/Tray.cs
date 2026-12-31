namespace LiveStatus;

/// <summary>The icon by the clock, and what belongs to it.</summary>
sealed class Tray : ApplicationContext
{
    readonly NotifyIcon _icon = new() { Text = "Live status", Visible = false };
    readonly Popup _popup;
    readonly System.Windows.Forms.Timer _turning = new();
    readonly CancellationTokenSource _stop = new();
    readonly Settings _settings = Settings.Load();
    readonly News _news = new();
    readonly IReadOnlyList<Provider> _providers = Tools.All();
    readonly Watcher _watcher;
    readonly Island _island;
    readonly Hub _hub;
    readonly Vault _vault;
    readonly Runner _runner;
    readonly Hours _hours = new();
    VaultWindow? _credentials;
    // Only the installed copy updates itself.
    readonly Updater? _updater = Updater.IsInstalled(Environment.ProcessPath!) ? new(Environment.ProcessPath!, Updater.Current) : null;
    bool _isAsking;
    SettingsWindow? _window;
    /// <summary>The settings, while they are open.</summary>
    public SettingsWindow? Window => _window;
    public ContextMenuStrip Shortcuts => _icon.ContextMenuStrip!;
    Card[] _cards = [], _shown = [];
    State _state = State.None;
    int _step;

    /// <summary>It ends only to make room for a newer version.</summary>
    public bool IsReplaced { get; private set; }
    public string Next { get; private set; } = "";

    public Tray(bool isUpdated = false)
    {
        Figures.AreOn = _settings.Figures;
        _popup = new(_settings);
        _watcher = new(_providers, _settings);
        _hub = new(_settings, $"tray {Updater.Current}") { Setup = Settings.IsOwn ? new(_settings, ToolSetup.Places(), DocsHook.Places(), Environment.ProcessPath!, null, Advice.Places(), ToolSetup.Others()) { Did = Connected, Told = Advised } : null,
            History = Settings.IsOwn ? new(_settings, () => Talks.All(Talks.Places.Default(), _settings.OffTools), History.DefaultKept, () => _hub!.IsConnected) : null,
            Costs = Settings.IsOwn ? new(_settings, new(Talks.Places.Default(), Ollama.Here.Has, () => _settings.OffTools), () => _hub!.IsConnected) : null,
            Worker = Settings.IsOwn ? new(_settings, Worker.DefaultRoot(), (order, stop) => TaskWindow.Ask(_popup!, order, _hours, stop)) : null };
        _vault = new(Vault.DefaultPath(), () => (_settings.HubUrl, _settings.HubToken));
        _runner = new(_vault, (wish, stop) => AskWindow.Ask(_popup, wish, _vault, stop));
        var menu = Menu();
        _island = new(_settings, menu);
        _hub.IsWatched = () => _popup.Visible || _island.IsOpen;
        _hub.Flowed = () => { try { _popup.BeginInvoke(Show); } catch (InvalidOperationException) { } };
        _icon.ContextMenuStrip = menu;
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Toggle(); };
        _icon.BalloonTipClicked += (_, _) => Toggle();
        Pace();
        _turning.Tick += (_, _) => { _step++; if (IsAtWork(_cards)) Draw(); _island.Turn(_step); _turning.Enabled = Turns(_shown, _island.IsOpen, DateTimeOffset.UtcNow); };
        Draw();
        _icon.Visible = true;
        // Made now, so that the watcher has a window to hand its findings to.
        var window = _popup.Handle;
        _ = Task.Run(() => _hub.Run(_stop.Token));
        if (Settings.IsOwn) { _runner.Start(); if (_vault.IsIn) VaultChanged(); }
        Microsoft.Win32.SystemEvents.SessionSwitch += Locked;
        _ = Task.Run(() => _watcher.Run(cards =>
        {
            // The sample agents are nobody's work.
            if (_watcher.Demo is null) _hub.Tell(cards);
            try { _popup.BeginInvoke(() => Tell(cards)); }
            catch (InvalidOperationException) { }
        }, _stop.Token));
        if (_updater is not null) _ = Task.Run(() => Update(_updater));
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
                var isSure = true;
                if (_settings.AutoUpdate)
                {
                    (var next, isSure) = await updater.Fetch(_settings.SkipVersion, _stop.Token);
                    if (next is not null)
                    {
                        // Not while the person is looking at it.
                        while (!_popup.Invoke(() => Leave(next))) await Task.Delay(TimeSpan.FromSeconds(5), _stop.Token);
                        return;
                    }
                }
                // Just after Windows has started there may be no net yet.
                await Task.Delay(isSure ? Updater.Every : Updater.Again, _stop.Token);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or InvalidOperationException) { }
    }

    // The person asks: at once, also with automatic updates off, and also for a version that did not start before.
    async void AskForUpdate()
    {
        if (_updater is null || _isAsking) return;
        _isAsking = true;
        try
        {
            var (next, isSure) = await Task.Run(() => _updater.Fetch("", _stop.Token, v => _popup.BeginInvoke(() => Say($"Downloading version {v}. It restarts by itself."))));
            if (next is not null) Leave(next, isAsked: true);
            else Say(isSure ? $"You have the latest version ({Updater.Current})." : "The update could not be fetched. Check your connection and try again.");
        }
        catch (Exception e) when (e is OperationCanceledException or InvalidOperationException) { }
        finally { _isAsking = false; }

        void Say(string text) => _icon.ShowBalloonTip(5000, "Live status", text, ToolTipIcon.None);
    }

    bool Leave(string next, bool isAsked = false)
    {
        if (IsReplaced) return true;
        if (!isAsked && (_popup.Visible || _window is not null || _watcher.Demo is not null || _island.IsOpen)) return false;
        (IsReplaced, Next) = (true, next);
        ExitThread();
        return true;
    }

    /// <summary>What an entry of the icon's menu does.</summary>
    public static string TipOf(string entry) => entry switch
    {
        "Show status" => "Opens the list of all tools, as a click on the icon does.",
        "Floating island" => "A small pill above all other windows, with the tool at work.",
        "Pin island to taskbar" => "The island then sits on the taskbar.",
        "Reset list size" => "Gives the list its usual size back.",
        "Notify me when a tool is done or needs me" => "Shows a Windows notification.",
        "Start with Windows" => "Starts this app when you sign in to Windows.",
        "Settings..." => "What to watch, the island, your hub, colors and updates.",
        "Credentials..." => "Tokens and keys your AI tools may use with your permission, without seeing them.",
        "About Emberjar hub..." => "The hub's page, or how to set one up.",
        "Test with sample agents" => "Plays about a minute and a half of made-up work. No AI is used.",
        "Check for updates now" => "Looks for a new version and installs it.",
        "Quit" => "Ends this app until you start it again.",
        _ => "",
    };

    ContextMenuStrip Menu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Show status", null, (_, _) => Toggle());
        var island = new ToolStripMenuItem("Floating island");
        island.Click += (_, _) => { _settings.Island = !_settings.Island; Saving.Try(_settings.Save); Changed(); };
        menu.Items.Add(island);
        // Whoever pins it wants to see it.
        var dock = new ToolStripMenuItem("Pin island to taskbar") { Name = "Dock" };
        dock.Click += (_, _) => { _settings.IslandDocked = !dock.Checked; if (_settings.IslandDocked) (_settings.Island, _settings.IslandDockX) = (true, null); Saving.Try(_settings.Save); Changed(); };
        menu.Items.Add(dock);
        var size = new ToolStripMenuItem("Reset list size") { Name = "Size" };
        size.Click += (_, _) => { Sizer.Forget(_settings, Edges.Left | Edges.Top); Saving.Try(_settings.Save); Changed(); };
        menu.Opening += (_, _) => (dock.Checked, size.Enabled) = (_settings.Island && _settings.IslandDocked, _settings.ListWide + _settings.ListHigh > 0);
        menu.Items.Add(size);
        menu.Items.Add(new ToolStripSeparator());
        var notify = new ToolStripMenuItem("Notify me when a tool is done or needs me");
        notify.Click += (_, _) => { _settings.Notify = !_settings.Notify; Saving.Try(_settings.Save); };
        var start = new ToolStripMenuItem("Start with Windows");
        start.Click += (_, _) => Saving.Try(() => Startup.IsOn = !start.Checked);
        menu.Opening += (_, _) => (island.Checked, notify.Checked, start.Checked) = (_settings.Island, _settings.Notify, Startup.IsOn);
        menu.Items.Add(notify);
        menu.Items.Add(start);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Settings...", null, (_, _) => Open());
        var vault = new ToolStripMenuItem("Credentials...") { Name = "Vault" };
        vault.Click += (_, _) => Credentials();
        menu.Items.Add(vault);
        var hub = new ToolStripMenuItem("About Emberjar hub...") { Name = "Hub" };
        hub.Click += (_, _) => Saving.Browse(Hub.Page(_settings));
        menu.Opening += (_, _) => hub.Text = _settings.HubUrl == "" ? "About Emberjar hub..." : "Open Emberjar hub";
        menu.Items.Add(hub);
        var sample = new ToolStripMenuItem("Test with sample agents");
        sample.Click += (_, _) => Test();
        menu.Opening += (_, _) => sample.Checked = _watcher.Demo is not null;
        menu.Items.Add(sample);
        if (_updater is not null)
        {
            var update = new ToolStripMenuItem("Check for updates now");
            update.Click += (_, _) => AskForUpdate();
            menu.Opening += (_, _) => (update.Enabled, update.Text) = _isAsking ? (false, "Checking for updates...") : (true, "Check for updates now");
            menu.Items.Add(update);
        }
        menu.Items.Add("Quit", null, (_, _) => ExitThread());
        foreach (var item in menu.Items.OfType<ToolStripMenuItem>()) item.ToolTipText = TipOf(item.Text!);
        return menu;
    }

    /// <summary>The credentials, while they are open.</summary>
    public VaultWindow? CredentialsWindow => _credentials;
    public void Credentials()
    {
        if (_credentials is null)
        {
            _credentials = new(_vault, VaultChanged);
            _credentials.FormClosed += (_, _) => { _credentials.Dispose(); _credentials = null; };
            _credentials.Show();
        }
        _credentials.Activate();
    }
    // The emberjar program is there as long as there is a vault to use it with.
    void VaultChanged()
    {
        _runner.Forget();
        if (Settings.IsOwn) Saving.Try(() => { if (_vault.IsIn) Cli.Install(Cli.Folder()); else Cli.Remove(Cli.Folder()); });
    }
    void Locked(object? from, Microsoft.Win32.SessionSwitchEventArgs e)
    {
        if (e.Reason != Microsoft.Win32.SessionSwitchReason.SessionLock) return;
        _runner.Forget();
        _hours.Forget();
        try { _popup.BeginInvoke(() => _credentials?.Close()); } catch (InvalidOperationException) { }
    }

    public void Open(Point? at = null)
    {
        if (_window is null)
        {
            var window = _window = new(_settings, _providers, Changed, _hub);
            window.FormClosed += (_, _) => { window.Dispose(); if (_window == window) _window = null; };
            if (at is { } there) (window.StartPosition, window.Location) = (FormStartPosition.Manual, there);
            window.Show();
        }
        _window.Activate();
    }

    // What is on the screen keeps its old colors, so the menu and the settings are made anew, these where they were.
    void Recolor()
    {
        Look.Use(_settings.Theme);
        var old = _icon.ContextMenuStrip;
        _icon.ContextMenuStrip = _island.ContextMenuStrip = Menu();
        old?.Dispose();
        if (_window is not { } window) return;
        // Not within the click that asked for it.
        _popup.BeginInvoke(() =>
        {
            if (window.IsDisposed) return;
            var at = window.Location;
            window.Close();
            Open(at);
            _window?.Colors.Focus();
        });
    }

    void Test()
    {
        if (_watcher.Demo is not null) { _watcher.Demo = null; return; }
        Saving.Try(() => _watcher.Demo = new(DateTimeOffset.UtcNow));
        if (_watcher.Demo is not null && !_popup.Visible) _popup.ShowAt(Cursor.Position);
    }

    void Pace() { _turning.Interval = 1000 / _settings.Refresh; _popup.Pace(_settings.Refresh); }

    void Changed()
    {
        if (Look.Choice != _settings.Theme) Recolor();
        Pace();
        if (_cards.Length > 0) Show();
        _popup.Resized();
        _watcher.Wake();
    }

    void Toggle()
    {
        // The click on the icon has just closed it.
        if (_popup.Visible || DateTime.UtcNow - _popup.ClosedAt < TimeSpan.FromMilliseconds(300)) { _popup.Hide(); return; }
        _popup.ShowAt(Cursor.Position);
        _island.ComeForward();
    }

    // Asked for on the hub's page: the person at this computer sees what was changed here.
    void Connected(IReadOnlyList<ToolSetup.Done> all)
    {
        var words = ToolSetup.Words(all);
        try { _popup.BeginInvoke(() => _icon.ShowBalloonTip(8000, "Your hub's page set up AI tools", words.Length > 250 ? words[..250] + "…" : words, ToolTipIcon.None)); }
        catch (InvalidOperationException) { }
    }

    // From the hub's thread too.
    void Advised(IReadOnlyList<ToolSetup.Done> all, bool isFirst)
    {
        var names = string.Join(", ", all.Select(d => d.Name).Distinct());
        try { _popup.BeginInvoke(() => _icon.ShowBalloonTip(8000, "Your AI tools now look in Emberjar first", $"{names}: a few lines were added to {(all.Count == 1 ? "its" : "their")} instructions.{(isFirst ? " You can switch this off in the settings." : "")}", ToolTipIcon.None)); }
        catch (InvalidOperationException) { }
    }

    void Tell(Card[] cards)
    {
        _cards = cards;
        Show();
        var text = Tip(cards);
        if (_icon.Text != text) _icon.Text = text;
        var news = _news.In(cards, DateTimeOffset.UtcNow);
        if (_settings.Sound && news.Count > 0) Tone.Play(news.Any(Tone.IsAsking));
        if (Settings.IsOwn && DocsHook.ByDefault(_settings, _hub.IsConnected, DocsHook.Places(), Environment.ProcessPath!) is { Length: > 0 } on)
            _icon.ShowBalloonTip(8000, "Docs for each prompt is on", $"Your hub now looks up docs for your prompts in {string.Join(", ", on)}. You can switch it off in the settings.", ToolTipIcon.None);
        if (_settings.Notify && news.Count > 0) _icon.ShowBalloonTip(5000, "Live status", string.Join("\n", news), ToolTipIcon.None);
        var state = cards.Length == 0 ? State.None : cards.Max(c => c.State);
        if (state == _state) return;
        _state = state;
        Draw();
    }

    static bool IsAtWork(Card[] cards) => cards.Any(c => c.State == State.Working);
    /// <summary>Something has to move: a tool at work, or data on its way in the open island, which comes from other computers too.</summary>
    public static bool Turns(Card[] cards, bool isOpen, DateTimeOffset now) => IsAtWork(cards) || isOpen && cards.Any(c => c.Flow?.IsMoving(now) == true);

    // The sample agents have nothing to do with the real data.
    void Show()
    {
        Card[] all = _watcher.Demo is null && Flow.Row(_hub.IsConnected, _hub.Lanes, _cards, DateTimeOffset.UtcNow, _hub.Costs?.Spent) is { } row ? [row, .. _cards] : _cards;
        _shown = all;
        _popup.Tell(all);
        _island.Tell(all);
        _turning.Enabled = Turns(all, _island.IsOpen, DateTimeOffset.UtcNow);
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
        Microsoft.Win32.SystemEvents.SessionSwitch -= Locked;
        _runner.Dispose();
        _credentials?.Dispose();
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
