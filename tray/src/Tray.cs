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
    readonly Pleas _pleas;
    readonly Hours _hours = new();
    readonly Cores _cores;
    VaultWindow? _credentials;
    // Only the installed copy updates itself.
    readonly Updater? _updater = Updater.IsInstalled(Environment.ProcessPath!) ? new(Environment.ProcessPath!, Updater.Current) : null;
    bool _isAsking;
    SettingsWindow? _window;
    /// <summary>The settings, while they are open.</summary>
    public SettingsWindow? Window => _window;
    public ContextMenuStrip Shortcuts => _icon.ContextMenuStrip!;
    Card[] _cards = [], _shown = [];
    // Where a click on the last notice leads.
    Seat? _told;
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
        _cores = new(_settings, new WindowsPrograms(), Cpus.Here);
        _hub = new(_settings, $"tray {Updater.Current}") { Setup = Settings.IsOwn ? new(_settings, ToolSetup.Places(), DocsHook.Places(), Environment.ProcessPath!, null, Advice.Places(), ToolSetup.Others()) { Did = Connected, Told = Advised } : null,
            History = Settings.IsOwn ? new(_settings, () => Talks.All(Talks.Places.Default(), _settings.OffTools), History.DefaultKept, () => _hub!.IsConnected) : null,
            Costs = Settings.IsOwn ? new(_settings, new(Talks.Places.Default(), Ollama.Here.Has, () => _settings.OffTools), () => _hub!.IsConnected) : null,
            Worker = Settings.IsOwn ? new(_settings, Worker.DefaultRoot(), (order, stop) => TaskWindow.Ask(_popup!, order, _hours, stop)) : null };
        _vault = new(Vault.DefaultPath(), () => (_settings.HubUrl, _settings.HubToken));
        _runner = new(_vault, (wish, stop) => AskWindow.Ask(_popup, wish, _vault, stop));
        _pleas = new(plea => Permit.IsWanted(_settings, plea, DateTimeOffset.UtcNow, s => Jump.IsSeen(s), () => Screen.AllScreens.Any(s => Layer.Filling(s.Bounds, Layer.InUse(), IntPtr.Zero) != IntPtr.Zero)), (plea, stop) =>
        {
            if (_settings.Sound) Tone.Play(true);
            return PermitWindow.Ask(_popup, plea, () => _island is { Visible: true } ? _island.Bounds : null, stop);
        });
        // What was found can be gone by now, such as a terminal that was closed.
        Painter.Go = seat => { if (Jump.To(seat)) return; Balloon(4000, "Live status", "Its window was not found. It may be closed, or several windows could be meant."); };
        Painter.Hide = _watcher.Hide;
        Painter.Quick = Quick;
        var menu = Menu();
        _island = new(_settings, menu);
        _island.IsReadElsewhere = () => _popup.Visible;
        _island.ListOpened = _popup.Hide;
        _hub.IsWatched = () => _popup.Visible || _island.IsOpen;
        _hub.Flowed = () => { try { _popup.BeginInvoke(Show); } catch (InvalidOperationException) { } };
        _icon.ContextMenuStrip = menu;
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Toggle(); };
        _icon.BalloonTipClicked += (_, _) => { if (_told is not { } seat || !Jump.To(seat)) Toggle(); };
        Pace();
        _turning.Tick += (_, _) => { _step++; if (IsAtWork(_cards)) Draw(); _island.Turn(_step); _turning.Enabled = Turns(_shown, _island.IsOpen, DateTimeOffset.UtcNow); };
        Draw();
        _icon.Visible = true;
        // Made now, so that the watcher has a window to hand its findings to.
        var window = _popup.Handle;
        _ = Task.Run(() => _hub.Run(_stop.Token));
        if (Settings.IsOwn && Cpus.Here.Count > 0) _ = Task.Run(() => _cores.Run(_stop.Token));
        if (Settings.IsOwn) { _runner.Start(); _pleas.Start(); if (_vault.IsIn) VaultChanged(); }
        Microsoft.Win32.SystemEvents.SessionSwitch += Locked;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += Recolored;
        Microsoft.Win32.SystemEvents.TimeChanged += Timed;
        _ = Task.Run(() => _watcher.Run(cards =>
        {
            // The sample agents are nobody's work.
            if (_watcher.Demo is null) _hub.Tell(cards);
            try { _popup.BeginInvoke(() => Tell(cards)); }
            catch (InvalidOperationException) { }
        }, _stop.Token));
        if (_updater is not null) _ = Task.Run(() => Update(_updater));
        if (isUpdated) Balloon(5000, "Live status", $"Updated to version {Updater.Current}");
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
            if (next is not null)
            {
                if (Leave(next, isAsked: true)) return;
                Say($"Version {next} is ready. It installs once what runs through this app has ended.");
                while (!Leave(next, isAsked: true)) await Task.Delay(TimeSpan.FromSeconds(5), _stop.Token);
            }
            else Say(isSure ? $"You have the latest version ({Updater.Current})." : "The update could not be fetched. Check your connection and try again.");
        }
        catch (Exception e) when (e is OperationCanceledException or InvalidOperationException) { }
        finally { _isAsking = false; }

        void Say(string text) => Balloon(5000, "Live status", text);
    }

    bool Leave(string next, bool isAsked = false)
    {
        if (IsReplaced) return true;
        // A task, a command with a credential and an open question would end with this app, and a recovery code is shown only once.
        if (_hub.Worker?.IsBusy == true || _runner.IsBusy || _pleas.IsBusy || _credentials is { IsBusy: true } or { IsShowingCode: true }) return false;
        if (!isAsked && (_popup.Visible || _window is not null || _credentials is not null || _watcher.Demo is not null || _island.IsOpen)) return false;
        (IsReplaced, Next) = (true, next);
        ExitThread();
        return true;
    }

    /// <summary>What an entry of the icon's menu does.</summary>
    public static string TipOf(string entry) => entry switch
    {
        "Show status" => "Opens the list of all tools, as a click on the icon does.",
        "Floating island" => "A small pill above all other windows, with the tool at work.",
        "Settings..." => "What to watch, the island, Emberjar, notices, colors and updates.",
        "Vault..." => "Tokens and keys your AI tools may use with your permission, without seeing them.",
        "Open Emberjar" => "Opens the page of your server in your browser.",
        "Connect to Emberjar..." => "Connects this PC with a server of your own, and tells what that is good for.",
        "Checking for updates..." => "It tells you what it found.",
        "Check for updates now" => "Looks for a new version and installs it.",
        "Quit" => "Ends this app until you start it again.",
        _ => "",
    };

    // Only what is wanted often. All the rest stands in the settings, once.
    ContextMenuStrip Menu()
    {
        var menu = new ContextMenuStrip();
        ToolStripMenuItem Add(string name, string text, Action act) { var item = new ToolStripMenuItem(text) { Name = name }; item.Click += (_, _) => act(); menu.Items.Add(item); return item; }
        Add("Show", "Show status", Toggle);
        var hub = Add("Hub", "Open Emberjar", () => { if (_settings.HubUrl == "") Open(page: SettingsWindow.Server); else Saving.Browse(Hub.Page(_settings)); });
        var vault = Add("Vault", "Vault...", Credentials);
        menu.Items.Add(new ToolStripSeparator());
        var island = Add("Island", "Floating island", () => { _settings.Island = !_settings.Island; Saving.Try(_settings.Save); Changed(); });
        Add("Settings", "Settings...", () => Open());
        menu.Items.Add(new ToolStripSeparator());
        // Without a server there is nothing to open, and no vault.
        menu.Opening += (_, _) => (hub.Text, vault.Available, island.Checked) = (_settings.HubUrl == "" ? "Connect to Emberjar..." : "Open Emberjar", _settings.HubUrl != "", _settings.Island);
        if (_updater is not null)
        {
            var update = Add("Update", "Check for updates now", AskForUpdate);
            menu.Opening += (_, _) => (update.Enabled, update.Text) = _isAsking ? (false, "Checking for updates...") : (true, "Check for updates now");
        }
        Add("Quit", "Quit", ExitThread);
        menu.Opening += (_, _) => { foreach (var item in menu.Items.OfType<ToolStripMenuItem>()) item.ToolTipText = TipOf(item.Text!); };
        CloseBeside(menu, Layer.IsClicked, () => Cursor.Position);
        return menu;
    }

    /// <summary>The island never is the window in use, so its menu would not be told that something else was clicked. It looks for itself.</summary>
    public static void CloseBeside(ContextMenuStrip menu, Func<bool> isClicked, Func<Point> pointer)
    {
        var look = new System.Windows.Forms.Timer { Interval = 50 };
        menu.Opened += (_, _) => { Layer.Use(menu.Handle); _ = isClicked(); look.Start(); };
        menu.Closed += (_, _) => look.Stop();
        menu.Disposed += (_, _) => look.Dispose();
        look.Tick += (_, _) => { if (isClicked() && !menu.Bounds.Contains(pointer())) menu.Close(ToolStripDropDownCloseReason.AppClicked); };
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
        // A recovery code stays: it is shown only once, and nobody sees it while Windows is locked.
        try { _popup.BeginInvoke(() => { if (_credentials is { IsShowingCode: true } shown) shown.Lock(); else _credentials?.Close(); }); } catch (InvalidOperationException) { }
    }
    // .NET remembers the time zone for as long as it runs, also on a journey.
    static void Timed(object? from, EventArgs e) => TimeZoneInfo.ClearCachedData();
    // Windows went from light to dark, or back.
    void Recolored(object? from, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        try { if (e.Category == Microsoft.Win32.UserPreferenceCategory.General) _popup.BeginInvoke(() => { Draw(); if (_settings.Theme == "system" && Look.Current() != _look) Recolor(); }); } catch (InvalidOperationException) { }
    }
    Look.Theme _look = Look.Current();

    public void Open(Point? at = null, string? page = null)
    {
        if (_window is null)
        {
            var window = _window = new(_settings, _providers, Changed, _hub, page: page) { Sample = Test, IsSampling = () => _watcher.Demo is not null, ChooseCores = ChooseCores };
            window.Tell(_watcher.Accuracy());
            window.FormClosed += (_, _) => { window.Dispose(); if (_window == window) _window = null; };
            if (at is { } there) (window.StartPosition, window.Location) = (FormStartPosition.Manual, there);
            window.Show();
        }
        else if (page is not null) _window.Go(page);
        _window.Activate();
    }

    void ChooseCores(SettingsWindow above)
    {
        using var window = new CoresWindow(_settings, [.. _providers.Where(p => p.IsThere() || _settings.Cores.ContainsKey(p.Id)).Select(p => (p.Id, p.Name))], Cpus.Here, () => _cores.Told, () => { _cores.Wake(); above.TellCores(Cpus.Here); });
        window.ShowDialog(above);
    }

    // What is on the screen keeps its old colors, so the menu and the settings are made anew, these where they were.
    void Recolor()
    {
        Look.Use(_settings.Theme);
        _look = Look.Current();
        var old = _icon.ContextMenuStrip;
        _icon.ContextMenuStrip = _island.ContextMenuStrip = Menu();
        old?.Dispose();
        if (_window is not { } window) return;
        // Not within the click that asked for it.
        _popup.BeginInvoke(() =>
        {
            if (window.IsDisposed) return;
            var (at, page) = (window.Location, window.Page);
            window.Close();
            Open(at, page);
            if (page == SettingsWindow.Looks) _window?.Colors.Focus();
        });
    }

    void Test()
    {
        if (_watcher.Demo is not null) { _watcher.Demo = null; return; }
        Saving.Try(() => _watcher.Demo = new(DateTimeOffset.UtcNow));
        if (_watcher.Demo is not null && !_popup.Visible) List();
    }

    void Pace() { _turning.Interval = 1000 / _settings.Refresh; _popup.Pace(_settings.Refresh); }

    /// <summary>What a button in the list or on the island does.</summary>
    public void Quick(string action)
    {
        switch (action)
        {
            case "hub": if (_settings.HubUrl == "") Open(page: SettingsWindow.Server); else Saving.Browse(Hub.Page(_settings)); break;
            case "quiet":
                _settings.QuietUntil = _settings.IsQuiet(DateTimeOffset.UtcNow) ? null : DateTimeOffset.UtcNow.AddHours(1);
                Saving.Try(_settings.Save); Changed();
                break;
            case "pin":
                if (_settings.Island && _settings.IslandDocked) _settings.IslandDocked = false;
                else (_settings.Island, _settings.IslandDocked, _settings.IslandDockX) = (true, true, null);
                Saving.Try(_settings.Save); Changed();
                break;
            case "settings": Open(); break;
        }
    }

    void Changed()
    {
        if (Look.Choice != _settings.Theme) Recolor();
        Style.Use(_settings);
        Pace();
        _popup.ApplyStyle();
        if (_cards.Length > 0) Show();
        _popup.Resized();
        _watcher.Wake();
    }

    // There is one list only: on the island where that can be seen, else by the icon.
    void List() { if (!_island.Present()) _popup.ShowAt(Cursor.Position); }

    void Toggle()
    {
        // The click on the icon has just closed it.
        if (_popup.Visible || DateTime.UtcNow - _popup.ClosedAt < TimeSpan.FromMilliseconds(300)) { _popup.Hide(); return; }
        List();
    }

    // Asked for on the hub's page: the person at this computer sees what was changed here.
    void Connected(IReadOnlyList<ToolSetup.Done> all)
    {
        var words = ToolSetup.Words(all);
        try { _popup.BeginInvoke(() => Balloon(8000, "Your server's page set up AI tools", words.Length > 250 ? words[..250] + "…" : words)); }
        catch (InvalidOperationException) { }
    }

    // From the hub's thread too.
    void Advised(IReadOnlyList<ToolSetup.Done> all, bool isFirst)
    {
        var names = string.Join(", ", all.Select(d => d.Name).Distinct());
        try { _popup.BeginInvoke(() => Balloon(8000, "Your AI tools now look in Emberjar first", $"{names}: a few lines were added to {(all.Count == 1 ? "its" : "their")} instructions.{(isFirst ? " You can switch this off in the settings." : "")}")); }
        catch (InvalidOperationException) { }
    }

    void Tell(Card[] cards)
    {
        _cards = cards;
        Show();
        var text = Tip(cards, _settings.IsQuiet(DateTimeOffset.UtcNow));
        if (_icon.Text != text) _icon.Text = text;
        var news = _news.In(cards, DateTimeOffset.UtcNow);
        if (news.Count > 0 && (_settings.Sound || _settings.Notify)) news = Notice.For(_settings, news, DateTimeOffset.UtcNow, Jump.IsSeen);
        if (_settings.Sound && news.Count > 0) Tone.Play(news.Any(n => !n.IsGood));
        if (Settings.IsOwn && DocsHook.ByDefault(_settings, _hub.IsConnected, DocsHook.Places(), Environment.ProcessPath!) is { Length: > 0 } on)
            Balloon(8000, "Docs for each prompt is on", $"Your server now looks up docs for your prompts in {string.Join(", ", on)}. You can switch it off in the settings.");
        if (_settings.Notify && news.Count > 0)
            // With several in one notice a click shows the list, as there is no telling which was meant.
            Balloon(5000, "Live status", string.Join("\n", news), news.Count == 1 ? news[0].Seat : null);
        var state = cards.Length == 0 ? State.None : cards.Max(c => c.State);
        if (state == _state) return;
        _state = state;
        Draw();
    }

    void Balloon(int shown, string title, string text, Seat? seat = null) { _told = seat; _icon.ShowBalloonTip(shown, title, text, ToolTipIcon.None); }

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
    static string Tip(Card[] cards, bool isQuiet)
    {
        var active = cards.Where(c => c.State >= State.Working).OrderByDescending(c => c.State).Select(c => $"{c.Name}: {c.Word}").ToList();
        var text = active.Count == 0 ? "Live status: nothing active" : string.Join("\n", active);
        if (isQuiet) text = "Do not disturb is on\n" + text;
        return text.Length > 127 ? text[..126] + "…" : text;
    }

    void Draw()
    {
        var before = _icon.Icon;
        _icon.Icon = Look.Tray(_state, _step, SystemInformation.SmallIconSize.Width, Look.IsTaskbarLight());
        before?.Dispose();
    }

    protected override void ExitThreadCore()
    {
        _stop.Cancel();
        _cores.Release();
        Microsoft.Win32.SystemEvents.SessionSwitch -= Locked;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged -= Recolored;
        Microsoft.Win32.SystemEvents.TimeChanged -= Timed;
        _runner.Dispose();
        _pleas.Dispose();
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
