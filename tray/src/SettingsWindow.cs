namespace LiveStatus;

/// <summary>Which tools and programs to watch, the island and the rest, each in one place, on five pages. Every change counts at once.</summary>
public sealed class SettingsWindow : Form
{
    public const string AiTools = "AI tools", Floating = "Island", Server = "Emberjar", Looks = "Look", General = "General";
    public static readonly string[] Pages = [AiTools, Floating, Server, Looks, General];
    // As wide as the longest line of text may get, at 100 %.
    const int Wide = 520;

    readonly Settings _settings;
    readonly Action _changed;
    readonly Dictionary<string, (Tab Tab, TableLayoutPanel Page)> _pages = [];
    readonly FlowLayoutPanel _strip = new() { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Padding = new(14, 8, 14, 0), AccessibleRole = AccessibleRole.PageTabList, AccessibleName = "Pages of the settings", TabIndex = 0 };
    readonly Panel _host = new() { Dock = DockStyle.Fill, TabIndex = 1 };
    readonly Panel _foot = new() { Dock = DockStyle.Bottom, Height = 54, TabIndex = 2 };
    Rectangle? _screen;
    bool _isFitting;
    readonly List<Label> _heads = [];

    /// <summary>What each thing here does, where the pointer rests on it.</summary>
    public ToolTip Tips { get; } = new() { AutoPopDelay = 20_000, InitialDelay = 400 };
    /// <summary>Light, dark, Emberjar warm or as Windows is.</summary>
    public ComboBox Colors { get; } = Choice("Colors", 150, "Same as Windows", "Light", "Dark", "Emberjar warm");
    /// <summary>Glass effect style: off, acrylic, mica or clear.</summary>
    public ComboBox GlassStyle { get; } = Choice("Glass effect", 180, "Off", "Frosted (Acrylic)", "Desktop tint (Mica)", "Clear glass");
    /// <summary>The font of the list and the island.</summary>
    public ComboBox Fonts { get; } = Choice("Font", 230, "Segoe UI, as usual");
    public TrackBar TextSize { get; private set; } = null!;
    public TrackBar Corners { get; private set; } = null!;
    public TrackBar GlassOpacity { get; private set; } = null!;
    public TrackBar GlassSheen { get; private set; } = null!;
    public TrackBar GlassBorder { get; private set; } = null!;
    readonly System.Windows.Forms.Timer _saveGlass = new() { Interval = 200 };
    bool _glassDirty;
    /// <summary>How good the guesses at the time left were.</summary>
    public Label Guesses { get; private set; } = null!;
    public void Tell((int Turns, double Close, double Within)? good) => Guesses.Text = "Where a tool keeps no list of steps, the time left is guessed from your earlier turns, and the range beside it is where half of such turns ended. "
        + (good is { } g ? $"Checked against your last {g.Turns} turns: {g.Close:0%} of the guesses were between half and double the real time, and {g.Within:0%} of the turns ended within the range." : "How good that is shows here once there are enough turns to check it with.");
    public ComboBox Quiet { get; } = Choice("Do not disturb", 200, "Off", "For an hour", "Until 8 in the morning", "Until I switch it off");
    /// <summary>The kinds of news, each with its switch.</summary>
    public TableLayoutPanel Kinds { get; private set; } = null!;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<DateTimeOffset> Now { get; set; } = () => DateTimeOffset.UtcNow;
    /// <summary>Docs for each prompt, by the server.</summary>
    public CheckBox Docs { get; }
    /// <summary>The AI tools are told to look in Emberjar first.</summary>
    public CheckBox First { get; }
    /// <summary>What is said with the AI tools, by the server.</summary>
    public ComboBox Talk { get; } = Choice("Keep conversations on my server", 160, "Off", "From now on", "Earlier ones too");
    public CheckBox Counts { get; }
    public CheckBox Starts { get; }
    /// <summary>The projects that tasks may be done in.</summary>
    public ListBox Projects { get; } = new() { Width = 370, Height = 64, Margin = new(0, 2, 8, 0), AccessibleName = "Projects for tasks", HorizontalScrollbar = true };
    public Label TaskWord { get; } = Words("TaskWord");
    /// <summary>Plays the sample agents, or ends them.</summary>
    public Button Samples { get; } = Push("Samples", "Test with sample agents", 180);
    /// <summary>Gives the list its usual size back.</summary>
    public Button Usual { get; } = Push("Usual", "Usual size and place", 150);
    /// <summary>Shows the AI tools that were not found here, to switch them too.</summary>
    public LinkLabel Missing { get; } = Link("Missing", "");
    public Action Sample = () => { };
    /// <summary>Opens the window for the CPUs of the AI tools.</summary>
    public Button PickCores { get; } = Push("PickCores", "Choose CPUs...", 130);
    public Label CoresNow { get; private set; } = null!;
    public Action<SettingsWindow> ChooseCores = _ => { };
    /// <summary>What is chosen, in a line.</summary>
    public void TellCores(IReadOnlyList<Cpu> cpus)
    {
        PickCores.Enabled = cpus.Count > 1;
        var own = _settings.Cores.Keys.Count(k => k != Cores.All);
        CoresNow.Text = cpus.Count == 0 ? "Not possible here: this PC has more than 64 CPUs, or Windows does not tell which."
            : $"All AI tools: {CoresWindow.InWords(_settings, Cores.All, cpus)}{(own == 0 ? "" : own == 1 ? ", one tool has its own" : $", {own} tools have their own")}. This PC has {cpus.Count}.";
    }
    public Func<bool> IsSampling = () => false;
    /// <summary>The page that is open.</summary>
    public string Page { get; private set; } = "";

    static readonly string[] Ways = [History.Off, History.New, History.All];

    public SettingsWindow(Settings settings, IReadOnlyList<Provider> providers, Action changed, Hub hub, IReadOnlyList<DocsHook.Place>? places = null, string? page = null, IReadOnlyList<DocsHook.Place>? permits = null)
    {
        (_settings, _changed) = (settings, changed);
        Text = "Live status settings";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowIcon = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleDimensions = new(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.75f);
        KeyPreview = true;
        KeyDown += (_, e) => { // An open choice closes by itself.
            if (e.KeyCode == Keys.Escape && !Choices(this).Any(c => c.DroppedDown)) Close(); };
        static IEnumerable<ComboBox> Choices(Control on) => on.Controls.Cast<Control>().SelectMany(c => c is ComboBox one ? [one] : Choices(c));

        foreach (var name in Pages)
        {
            var tab = new Tab { Text = name, Name = "Tab" + name.Replace(" ", ""), TabStop = false };
            Tips.SetToolTip(tab, name switch
            {
                AiTools => "Which AI tools to watch, and in which apps.",
                Floating => "The small pill on your desktop or taskbar, and the size of the list.",
                Server => "The connection with your own server, and what goes there.",
                _ => "Notices, colors, start with Windows, and updates.",
            });
            tab.CheckedChanged += (_, _) => { if (tab.Checked) Go(name); };
            _strip.Controls.Add(tab);
            var body = Column();
            (body.Padding, body.Visible, body.AccessibleName, body.AccessibleRole) = (new(20, 4, 20, 8), false, name, AccessibleRole.PropertyPage);
            body.SizeChanged += (_, _) => Fit();
            _host.Controls.Add(body);
            _pages[name] = (tab, body);
        }

        permits ??= Settings.IsOwn ? Permit.Places() : [];
        AddAiTools(_pages[AiTools].Page, providers, permits);
        AddIsland(_pages[Floating].Page);

        // A trial with other settings leaves the real files of the AI tools alone.
        places ??= Settings.IsOwn ? DocsHook.Places() : [];
        _hooks = places;
        Docs = Box("Look up docs for each prompt", DocsHook.On(places).Length > 0, on => { DocsHook.Set(places, on, Environment.ProcessPath!); settings.Docs = on; },
            "On by itself once connected. Name a library your project uses, and docs of it from your server go along with the prompt, in Claude Code, Codex (type /hooks there once to allow it) and Gemini CLI. Where you keep conversations, earlier ones that fit go along too. Switch this off, or disconnect, before you remove this app.");
        First = Box("Tell my AI tools to look in Emberjar first", settings.First != false, on => { if (hub.Setup is { } setup) setup.LookFirst(on); else settings.First = on; },
            "They are told to search the conversation history and the docs there before the web. Off, the lines are taken out again.");
        Counts = Box("Count tokens and costs", settings.Costs, on => settings.Costs = on, "The Costs page of your server adds them up by day, project, tool and computer.");
        Starts = Box("Start AI tools on tasks", settings.Runs, on => settings.Runs = on, "They work on a branch of their own and never merge anything. Your server can't switch this on or change what stands here. It needs https. Switching it off ends the tools that are at work on tasks.");
        AddServer(_pages[Server].Page, hub);
        AddLook(_pages[Looks].Page);
        AddGeneral(_pages[General].Page);

        var close = Push("", "Close", 88);
        (close.Margin, close.Anchor) = (Padding.Empty, AnchorStyles.Right | AnchorStyles.Top);
        Tips.SetToolTip(close, "Every change counts already.");
        close.Click += (_, _) => Close();
        _foot.Controls.Add(close);
        close.Location = new(_foot.Width - 20 - close.Width, 10);
        // What is docked last to the edges is laid out first.
        Controls.AddRange([_host, _strip, _foot]);

        // The list may get another size meanwhile, and the sample agents end by themselves.
        var look = new System.Windows.Forms.Timer { Interval = 1000, Enabled = true };
        look.Tick += (_, _) => Stand();
        _saveGlass.Tick += (_, _) => { _saveGlass.Stop(); if (_glassDirty) { _glassDirty = false; Saving.Try(_settings.Save); } };
        FormClosing += (_, _) => { if (_glassDirty) { _glassDirty = false; _saveGlass.Stop(); Saving.Try(_settings.Save); } };
        Disposed += (_, _) => { look.Dispose(); _saveGlass.Dispose(); Tips.Dispose(); };
        Stand();
        Go(page ?? settings.Page);
    }

    /// <summary>Opens one of the pages. The window opens there the next time.</summary>
    public void Go(string page)
    {
        if (!_pages.ContainsKey(page)) page = AiTools;
        if (page == Page) return;
        var isFirst = Page == "";
        Page = page;
        // The tab first: it tells this method in turn, which then has nothing to do.
        _pages[page].Tab.Checked = true;
        foreach (var (name, (tab, body)) in _pages) (tab.TabStop, body.Visible) = (name == page, name == page);
        _host.AutoScrollPosition = Point.Empty;
        Fit();
        if (isFirst || _settings.Page == page) return;
        _settings.Page = page;
        Saving.Try(_settings.Save);
    }

    /// <summary>Ctrl and Tab goes through the pages, as in other windows.</summary>
    protected override bool ProcessCmdKey(ref Message m, Keys keys)
    {
        if (keys is not (Keys.Control | Keys.Tab) and not (Keys.Control | Keys.Shift | Keys.Tab)) return base.ProcessCmdKey(ref m, keys);
        Turn(keys.HasFlag(Keys.Shift) ? -1 : 1);
        return true;
    }
    public void Turn(int by)
    {
        Go(Pages[(Array.IndexOf(Pages, Page) + by + Pages.Length) % Pages.Length]);
        _pages[Page].Tab.Focus();
    }

    // On a screen with another scaling Windows Forms makes the window's own font larger, but not those of single labels.
    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        foreach (var head in _heads) head.Font = Large();
        Fit();
    }
    Font Large() => new("Segoe UI Semibold", Font.Size * 11 / 9.75f, Font.Unit);

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Fit();
        // Not where it was put back to its old place, as after a change of colors.
        if (StartPosition == FormStartPosition.CenterScreen) CenterToScreen();
        Fit();
    }

    /// <summary>As high as the open page. On a small or a much enlarged screen the page scrolls, between the tabs and Close.</summary>
    public void Fit(Rectangle screen) { _screen = screen; Fit(); }
    void Fit()
    {
        if (_isFitting || !IsHandleCreated || Page == "") return;
        _isFitting = true;
        try
        {
            var screen = _screen ?? Screen.FromControl(this).WorkingArea;
            var body = _pages[Page].Page;
            // Always as wide as the widest page, so that only the lower edge moves.
            var wide = Math.Max(_strip.PreferredSize.Width, _pages.Values.Max(p => p.Page.PreferredSize.Width));
            var (rest, high) = (_strip.Height + _foot.Height, body.PreferredSize.Height);
            // The frame by itself: after Windows held the window back at its screen, ClientSize still says what was asked for.
            var room = screen.Height - SizeFromClientSize(Size.Empty).Height - rest;
            var scrolls = high > room;
            _host.AutoScroll = scrolls;
            // Room for the scroll bar on every page as soon as one of them needs it, or the window would change its width from page to page.
            ClientSize = new(wide + (_pages.Values.Any(p => p.Page.PreferredSize.Height > room) ? SystemInformation.VerticalScrollBarWidth : 0), rest + Math.Min(high, room));
            if (Bottom > screen.Bottom && Top <= screen.Bottom || Top < screen.Top && Bottom > screen.Top) Top = Math.Max(screen.Top, screen.Bottom - Height);
        }
        finally { _isFitting = false; }
    }

    void AddAiTools(TableLayoutPanel page, IReadOnlyList<Provider> providers, IReadOnlyList<DocsHook.Place> permits)
    {
        CheckBox Of(Provider p) => Box(p.Name, !_settings.OffTools.Contains(p.Id), on => _settings.OffTools = Settings.With(_settings.OffTools, p.Id, on), $"Shows what {p.Name} is doing. Off, its files are not read.");
        var here = providers.ToLookup(p => p.IsThere());
        Head(page, "Found on this PC", "Files of a tool that is off are not read.");
        Grid(page, 3, here[true].Select(Of));
        var others = Grid(page, 3, here[false].Select(Of));
        void Fold(bool isOpen) => (others.Visible, Missing.Text) = (isOpen, isOpen ? "Hide those not found" : "Show those not found" + $" ({here[false].Count()})");
        // With none at all found, there is nothing else to see here.
        Fold(!here[true].Any());
        var isShown = !here[true].Any();
        Missing.LinkClicked += (_, _) => Fold(isShown = !isShown);
        Missing.Visible = here[false].Any();
        Tips.SetToolTip(Missing, "AI tools this app knows and did not find here. It looks for them again by itself.");
        page.Controls.Add(Missing);
        page.Controls.SetChildIndex(others, page.Controls.IndexOf(Missing));

        Head(page, "Apps they run in", "Sessions in an app that is off are not shown.");
        Grid(page, 3, Apps.All.Select(a => Box(a.Name, !_settings.OffApps.Contains(a.Id), on => _settings.OffApps = Settings.With(_settings.OffApps, a.Id, on),
            $"Shows AI tools that run in: {a.Name}.{(a.Name.Contains("Android") ? " Agents such as Claude and Codex count there. Its built-in Gemini cannot be seen." : "")}")));

        Head(page, "Processor", null);
        Tips.SetToolTip(PickCores, "Say which CPUs AI tools may use, all together or each tool by itself, so that the others stay free for a game or other work.");
        PickCores.Click += (_, _) => ChooseCores(this);
        var line = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
        CoresNow = new() { Name = "CoresNow", AutoSize = true, MaximumSize = new(Wide - 150, 0), ForeColor = SystemColors.GrayText, Margin = new(10, 12, 0, 0) };
        PickCores.AccessibleDescription = "Which CPUs the AI tools may use";
        line.Controls.AddRange([PickCores, CoresNow]);
        page.Controls.Add(line);
        TellCores(Cpus.Here);

        if (permits.Any(p => p.IsThere()))
        {
            Head(page, "Permissions", null);
            Row(page, Box("Ask me here when a tool needs permission", _settings.Permits && DocsHook.On(permits).Length > 0, on => { _settings.Permits = on; _settings.Save(); DocsHook.Set(permits, on, Environment.ProcessPath!); }, "For Claude Code and Codex. It takes effect in sessions you start from then on. Nothing is ever allowed without your click, and no key allows it."),
                "A window by the island shows all of what the tool wants to do, and you choose Allow once or Deny. Read it first: a yes runs it. Without an answer, or while its own window is in front, the tool asks as usual. Codex wants the new hook confirmed once with /hooks.");
        }

        // Without Cursor there is nothing to switch.
        if (!Directory.Exists(CursorSource.DefaultHome())) return;
        Head(page, "Cursor", null);
        Row(page, Box("Exact status by hooks", CursorHooks.AreOn(CursorSource.DefaultHome()), on => CursorHooks.Set(CursorSource.DefaultHome(), on, Environment.ProcessPath!), "Cursor then tells this app which model is used, when a prompt is sent and when a turn ends."),
            "Adds two entries to Cursor's own hooks.json. Switch it off before you remove this app.");
    }

    void AddIsland(TableLayoutPanel page)
    {
        var hides = Box("Hide it while nothing is working", _settings.IslandHides, on => _settings.IslandHides = on, "It comes back by itself as soon as a tool starts working. Pinned to the taskbar it always stays there.");
        var docks = Box("Pin it to the taskbar", _settings.IslandDocked, on => { if (on != _settings.IslandDocked) (_settings.IslandDocked, _settings.IslandDockX) = (on, null); }, "It then sits small on the taskbar, left of the arrow for hidden icons. Drag it along the taskbar to move it, or close to the arrow to put it back.");
        var yields = Box("Hide it during games and full screens", _settings.IslandYields, on => _settings.IslandYields = on, "It stays away while a game, film or other program fills its screen, and comes back after. The app keeps running.");
        var opens = Choice("When a tool starts working", 230, "Compact", "Expanded");
        Tips.SetToolTip(opens, "Compact stays small. Expanded opens to the full list, and closes 8 seconds after all rest. Pinned to the taskbar it always stays small.");
        Follow(opens, _settings.IslandOpens ? 1 : 0, n => _settings.IslandOpens = n == 1);
        string[] what = ["left", "spent", "steps", "none"];
        var shows = Choice("Beside the step it shows", 230, "Time left", "Time so far", "Steps done", "Nothing");
        Tips.SetToolTip(shows, "For the small pill, while one tool works. With several at work it shows their names, and on the taskbar the most urgent one and how many others.");
        Follow(shows, Array.IndexOf(what, _settings.IslandShows), n => _settings.IslandShows = what[n]);
        var hovers = Box("Open it when the pointer rests on it", _settings.IslandHovers, on => _settings.IslandHovers = on, "It closes when the pointer leaves. A click keeps it open.");
        string[] when = ["always", "busy", "click"];
        var above = Choice("On top of other windows", 230, "Always", "While a tool works or needs me", "Only when I click it");
        Tips.SetToolTip(above, "Only when I click it: any window you click next can cover it. A click on the tray icon brings it back. Pinned to the taskbar it is always on top.");
        Follow(above, Array.IndexOf(when, _settings.IslandAbove), n => _settings.IslandAbove = when[n]);
        var shared = Box("Let me share it in meetings", _settings.IslandShared, on => _settings.IslandShared = on, "It then stands among the windows you can choose when you share one, in Teams, Discord, Zoom, OBS and others, as \"Live status island\". When you share the whole screen it is seen anyway.");
        void Allow() => (shared.Enabled, shows.Enabled, hovers.Enabled, opens.Enabled, docks.Enabled, hides.Enabled, yields.Enabled, above.Enabled) = (_settings.Island, _settings.Island, _settings.Island, _settings.Island, _settings.Island, _settings.Island && !_settings.IslandDocked, _settings.Island && !_settings.IslandDocked, _settings.Island && !_settings.IslandDocked);
        docks.CheckedChanged += (_, _) => Allow();
        Allow();
        Head(page, "Floating island", null);
        Row(page, Box("Show it on the desktop", _settings.Island, on => { _settings.Island = on; Allow(); }, "A small pill with the tool at work and its step. It is in the icon's menu too."), "A small pill with the tool at work. Click it for details, and drag it anywhere. Close to an edge of the screen it stays at that edge.");
        Row(page, docks, "Small, left of the arrow for hidden icons. It stays there, also while nothing works, and a click opens the list. You can drag that one anywhere.");
        Row(page, hides, null);
        Row(page, yields, null);
        Row(page, hovers, null);
        Row(page, shared, "Choose \"Live status island\" in the meeting's list of windows. While this is on, it stays there also while nothing works.");
        Named(page, shows, opens, above);
        Head(page, "Size and place of the list", "Drag the open list to move it, and its edges to resize it. Double-click an edge for its usual size.");
        Usual.Click += (_, _) => { Sizer.Forget(_settings, Edges.Left | Edges.Top); (_settings.ListX, _settings.ListY) = (null, null); Saving.Try(_settings.Save); _changed(); Stand(); };
        Tips.SetToolTip(Usual, "For the list, after you dragged it or its edges.");
        page.Controls.Add(Usual);
    }

    void AddGeneral(TableLayoutPanel page)
    {
        Head(page, "Notices", null);
        var seen = Box("Not while its window is in front", _settings.QuietWhenSeen, on => _settings.QuietWhenSeen = on, "You see it there anyway. A terminal with several tabs counts as one window. The desktop apps hold many chats, so for them you are always told.");
        Row(page, Box("Notify me when done or needed", _settings.Notify, on => { _settings.Notify = on; Allow(); }, "Shows a Windows notification. A click on it goes to the window it is about."), null);
        Row(page, Box("Play a tone when done or needed", _settings.Sound, on => { if (_settings.Sound = on) Tone.Play(false); Allow(); }, "One tone for done, another for needs you. You hear one when you switch it on."), null);
        // What they are for. It stays as it was chosen while both are off.
        Kinds = Grid(page, 2, Notice.Kinds.Select(k => Box(k.Name, !_settings.OffAlerts.Contains(k.Kind), on => _settings.OffAlerts = Settings.With(_settings.OffAlerts, k.Kind, on), k.Tip)));
        Kinds.Margin = new(17, 0, 0, 2);
        seen.Margin = new(17, 3, 12, 3);
        page.Controls.Add(seen);
        Tips.SetToolTip(Quiet, "No notices and no tones until then. What happens meanwhile still shows in the list.");
        Follow(Quiet, QuietNow(), n => _settings.QuietUntil = n switch { 0 => null, 1 => Now().AddHours(1), 2 => Morning(Now()), _ => DateTimeOffset.MaxValue });
        Named(page, Quiet);
        void Allow() => (Kinds.Enabled, seen.Enabled, Quiet.Enabled) = (_settings.Notify || _settings.Sound, _settings.Notify || _settings.Sound, _settings.Notify || _settings.Sound);
        Allow();

        Head(page, "Time left", null);
        Guesses = Line(page, "", 0);
        Tell(null);

        Head(page, "This app", $"Version {Updater.Current}");
        Row(page, Box("Start with Windows", Startup.IsOn, on => Startup.IsOn = on, "Starts this app when you sign in to Windows."), null);
        Row(page, Box("Update automatically", _settings.AutoUpdate, on => _settings.AutoUpdate = on, "Checks the new version, and restarts when you are not using it. \"Check for updates now\" in the icon's menu does it at once."), "Asks GitHub for a newer version every six hours.");
    }

    void AddLook(TableLayoutPanel page)
    {
        Head(page, "Colors and words", null);
        string[] themes = ["system", "light", "dark", "emberjar"];
        Tips.SetToolTip(Colors, "Light, dark, Emberjar warm, or same as Windows, for the list, the island and this window.");
        Follow(Colors, Math.Max(0, Array.IndexOf(themes, _settings.Theme)), n => _settings.Theme = themes[n]);
        var often = Choice("Animation updates per second", 140, "1", "2", "3", "4", "5");
        Tips.SetToolTip(often, "How often the icon, the island and the figures move. Less often spares the processor.");
        Follow(often, _settings.Refresh - 1, n => _settings.Refresh = n + 1);
        foreach (var (name, isFixed) in Style.Faces.Value) Fonts.Items.Add(isFixed ? $"{name} (monospaced)" : name);
        Tips.SetToolTip(Fonts, "For the list and the island. The monospaced ones come first. Type a letter to get to the fonts that begin with it.");
        Follow(Fonts, 1 + Style.Faces.Value.ToList().FindIndex(f => f.Name == _settings.Face), n => _settings.Face = n == 0 ? "" : Style.Faces.Value[n - 1].Name);
        Named(page, Colors, Fonts, often);
        AddGlass(page);
        Row(page, Box("Show the little figures", _settings.Figures, on => Figures.AreOn = _settings.Figures = on, "The little figure beside each tool that acts out what it is doing."), null);
        Tips.SetToolTip(Samples, "Two made-up tools go through every state. No AI is used.");
        Samples.Click += (_, _) => { Sample(); Stand(); };
        page.Controls.Add(Samples);
        Line(page, "Plays about a minute and a half of made-up work, to see how this app looks.", 0);
    }

    void AddGlass(TableLayoutPanel page)
    {
        string[] modes = ["off", "acrylic", "mica", "clear"];
        Tips.SetToolTip(GlassStyle, "Frosted glass for the list and floating island. Off keeps a solid background; Frosted blurs behind the list; Desktop tint samples your wallpaper; Clear is see-through glass.");

        var topRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new(0, 2, 0, 2) };
        topRow.Controls.Add(new Label { Text = "Glass effect", AutoSize = true, Margin = new(0, 5, 12, 2) });
        topRow.Controls.Add(GlassStyle);
        var reset = Link("ResetGlass", "Reset defaults");
        reset.Margin = new(14, 5, 0, 2);
        Tips.SetToolTip(reset, "Sets the font, text size, corners and glass back to how they were at first.");
        topRow.Controls.Add(reset);
        page.Controls.Add(topRow);

        var preview = new GlassPreview(_settings) { Size = new(Wide - 8, 54), Margin = new(0, 2, 0, 4), AccessibleName = "Glass preview" };
        Tips.SetToolTip(preview, "How the list and the island look with these settings.");

        var (opCell, opBar, opVal) = Slider("Opacity", "Glass opacity", Settings.LeastOpacity, 95, _settings.GlassOpacity, "How solid the glass is. Lower is more see-through. Text gets stronger with it, so that it can be read over any window.", false);
        var (shCell, shBar, shVal) = Slider("Sheen", "Glass sheen", 0, 100, _settings.GlassSheen, "Strength of the soft specular glass reflection across the top edge.", false);
        var (bdCell, bdBar, bdVal) = Slider("Edge rim", "Glass edge rim", 0, 100, _settings.GlassBorder, "Brightness of the frosted glass border around the list and island.", true);
        var (txCell, txBar, txVal) = Slider("Text size", "Text size", Settings.Smallest, Settings.Largest, _settings.TextSize, "For the list and the island. The rows and the little figures get smaller or larger with it.", false);
        var (coCell, coBar, coVal) = Slider("Corner radius", "Corner radius", 0, Settings.Roundest, _settings.Corners, "How round the list and the island are. 0 is square. From 18 on the small pill is round at its ends. Where the list opens by the icon, Windows only knows square, slightly round and round.", true);
        (TextSize, Corners, txBar.LargeChange, coBar.LargeChange) = (txBar, coBar, 10, 4);
        (GlassOpacity, GlassSheen, GlassBorder) = (opBar, shBar, bdBar);

        var sliders = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new(0, 2, 0, 2) };
        sliders.Controls.AddRange([opCell, shCell, bdCell]);
        var shape = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new(0, 2, 0, 2) };
        shape.Controls.AddRange([txCell, coCell]);
        page.Controls.Add(shape);
        page.Controls.SetChildIndex(shape, page.Controls.IndexOf(topRow));
        page.Controls.Add(sliders);
        page.Controls.Add(preview);

        var isSettingGlass = false;
        void SyncGlassControls()
        {
            var on = _settings.Glass != "off";
            (opBar.Enabled, shBar.Enabled, bdBar.Enabled) = (on, on, on);
            (opVal.Text, shVal.Text, bdVal.Text) = ($"{_settings.GlassOpacity} %", $"{_settings.GlassSheen} %", $"{_settings.GlassBorder} %");
            (txVal.Text, coVal.Text) = ($"{_settings.TextSize} %", $"{_settings.Corners}");
            preview.Invalidate();
        }
        void ApplySlider()
        {
            if (isSettingGlass) return;
            (_settings.GlassOpacity, _settings.GlassSheen, _settings.GlassBorder) = (opBar.Value, shBar.Value, bdBar.Value);
            (_settings.TextSize, _settings.Corners) = (txBar.Value, coBar.Value);
            Style.Use(_settings);
            SyncGlassControls();
            _changed();
            _glassDirty = true;
            _saveGlass.Stop();
            _saveGlass.Start();
        }
        opBar.ValueChanged += (_, _) => ApplySlider();
        shBar.ValueChanged += (_, _) => ApplySlider();
        bdBar.ValueChanged += (_, _) => ApplySlider();
        txBar.ValueChanged += (_, _) => ApplySlider();
        coBar.ValueChanged += (_, _) => ApplySlider();
        Fonts.SelectedIndexChanged += (_, _) => { Style.Use(_settings); preview.Invalidate(); };

        GlassStyle.SelectedIndex = Math.Max(0, Array.IndexOf(modes, _settings.Glass));
        GlassStyle.SelectedIndexChanged += (_, _) =>
        {
            if (isSettingGlass) return;
            _settings.Glass = modes[GlassStyle.SelectedIndex];
            SyncGlassControls();
            Saving.Try(_settings.Save);
            _changed();
        };
        reset.LinkClicked += (_, _) =>
        {
            isSettingGlass = true;
            try
            {
                (_settings.Glass, _settings.GlassOpacity, _settings.GlassSheen, _settings.GlassBorder) = ("acrylic", 78, 45, 50);
                (_settings.TextSize, _settings.Corners, _settings.Face) = (100, 18, "");
                Fonts.SelectedIndex = 0;
                GlassStyle.SelectedIndex = Array.IndexOf(modes, _settings.Glass);
                (opBar.Value, shBar.Value, bdBar.Value) = (_settings.GlassOpacity, _settings.GlassSheen, _settings.GlassBorder);
                (txBar.Value, coBar.Value) = (_settings.TextSize, _settings.Corners);
                Style.Use(_settings);
            }
            finally { isSettingGlass = false; }
            SyncGlassControls();
            Saving.Try(_settings.Save);
            _changed();
        };
        SyncGlassControls();
    }

    int QuietNow() => _settings.QuietUntil is not { } until || until <= Now() ? 0 : until == DateTimeOffset.MaxValue ? 3 : until - Now() <= TimeSpan.FromHours(1) ? 1 : 2;
    /// <summary>The next eight o'clock in the morning here.</summary>
    public static DateTimeOffset Morning(DateTimeOffset now) { var day = now.ToLocalTime().DateTime; return new(day.Date.AddHours(8).AddDays(day.Hour < 8 ? 0 : 1)); }

    void Stand()
    {
        // It ends by itself.
        if (Quiet.SelectedIndex > 0 && QuietNow() == 0) Quiet.SelectedIndex = 0;
        Rest();
    }
    void Rest() => (Usual.Enabled, Samples.Text) = (_settings.ListWide + _settings.ListHigh > 0 || _settings.ListX is not null, IsSampling() ? "Stop the sample agents" : "Test with sample agents");

    void AddServer(TableLayoutPanel page, Hub hub)
    {
        Head(page, "Your server", null);
        var before = Column();
        Line(before, "Emberjar runs on a server of your own, such as an LXC container on Proxmox. It shows the AI tools of all your computers on one page, and gives them shared docs and one conversation history.", 0);
        Line(before, "Once connected, it gets each tool's state and model, the names of sessions, projects and steps, and when a tool used the web and how much came. Your prompts go there to look up docs, which you can switch off.", 0);
        page.Controls.Add(before);

        var row = new TableLayoutPanel { ColumnCount = 4, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new(0, 6, 0, 0) };
        var url = new TextBox { Width = 250, PlaceholderText = "Address, such as emberjar.lan:8420", AccessibleName = "Server address", Margin = new(0, 5, 8, 3) };
        var code = new TextBox { Width = 120, PlaceholderText = "Pairing code", AccessibleName = "Pairing code", Margin = new(0, 5, 8, 3) };
        var act = Push("", "Connect", 88);
        act.Margin = new(0, 3, 0, 3);
        var badge = new Label { Name = "HubSecurity", AutoSize = true, Padding = new(6, 2, 6, 2), Margin = new(8, 6, 0, 3), Font = new Font("Segoe UI Semibold", 8.5f), Visible = false };
        Tips.SetToolTip(url, "The address you open your server's page with.");
        Tips.SetToolTip(code, "On your server's page: Connect, then Make the install line. It works once, for 15 minutes.");
        row.Controls.AddRange([url, code, act, badge]);
        page.Controls.Add(row);
        var word = new Label { Name = "HubWord", AutoSize = true, MinimumSize = new(Wide, 20), MaximumSize = new(Wide, 0), Margin = new(0, 2, 0, 0) };
        page.Controls.Add(word);
        // This one changes every second: always with room for two lines, so that nothing below it moves.
        var sent = new Label { Name = "HubReports", AutoSize = false, Size = new(Wide, 40), Margin = new(0, 0, 0, 0), ForeColor = SystemColors.GrayText };
        Tips.SetToolTip(sent, "This PC looks once a second how your AI tools are. It tells your server when something changed, or else every 15 seconds.");
        page.Controls.Add(sent);
        var (find, open, last) = (Link("HubFind", "Find it on my network"), Link("HubLink", ""), Link("HubLast", "Show the last report"));
        Tips.SetToolTip(find, "Looks for an Emberjar server in the network this PC is in.");
        Tips.SetToolTip(last, "Word for word what this PC sent to your server last.");
        open.LinkClicked += (_, _) => Saving.Browse(Hub.Page(_settings));
        last.LinkClicked += (_, _) => { using var window = new ReportWindow(hub.Reports); window.ShowDialog(this); };
        var links = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
        links.Controls.AddRange([find, open, last]);
        page.Controls.Add(links);

        // Each of these only where there is a server. Docs also without one while they are still on, to switch them off.
        var (tools, docs, rest) = (Column(), Column(), Column());
        page.Controls.AddRange([tools, docs, rest]);
        var connect = AddConnect(tools, hub);
        Row(tools, First, "Adds a few marked lines to the instructions of each connected tool.");
        Row(docs, Docs, "Each prompt goes to your server for this search only, and is not kept there.");
        var lets = Box("Let my server's page set this PC up", _settings.HubConnects, on => _settings.HubConnects = on, "Off, the page only shows this PC.");
        Row(rest, lets, "The page can then connect AI tools here, and switch docs and conversations.");
        var kept = AddHistory(rest, hub);
        AddTasks(rest);

        var look = new System.Windows.Forms.Timer { Interval = 1000 };
        // The address too: the server may have moved. And its page may have switched docs or the history meanwhile.
        void PaintBadge()
        {
            var isPaired = _settings.HubUrl != "";
            badge.Visible = isPaired;
            if (!isPaired) return;
            var isHttps = _settings.HubUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            var isDark = Look.Current() != Look.Light;
            badge.Text = isHttps ? "HTTPS · Encrypted" : "HTTP · Unencrypted";
            badge.BackColor = isHttps ? (isDark ? Color.FromArgb(30, 52, 42) : Color.FromArgb(228, 245, 236)) : (isDark ? Color.FromArgb(58, 44, 24) : Color.FromArgb(253, 241, 217));
            badge.ForeColor = Look.Ink(Look.Of(isHttps ? State.Idle : State.Waiting), badge.BackColor, isDark);
        }
        look.Tick += (_, _) =>
        {
            if (_settings.HubUrl == "" || !act.Enabled) return;
            (word.Text, url.Text, sent.Text) = (hub.Word, _settings.HubUrl, hub.Reports.Words(DateTimeOffset.UtcNow));
            PaintBadge();
            // What was chosen there is only shown here, not chosen once more.
            if (DocsHook.On(_hooks).Length > 0 is var isOn && isOn != Docs.Checked) Follow(Docs, isOn);
            if (_settings.First is { } isFirst && isFirst != First.Checked) Follow(First, isFirst);
            Tell(kept, hub.History?.Word ?? "");
            if (!Talk.DroppedDown && Array.IndexOf(Ways, History.Of(_settings)) is var now && now != Talk.SelectedIndex) Talk.SelectedIndex = now;
        };
        Disposed += (_, _) => look.Dispose();
        find.LinkClicked += async (_, _) =>
        {
            (act.Enabled, find.Enabled, word.Text) = (false, false, "Looking for your server on this network...");
            var found = await hub.Find(CancellationToken.None);
            if (IsDisposed) return;
            (act.Enabled, find.Enabled) = (true, true);
            word.Text = found.Length switch
            {
                0 => "No server was found on your network. Type the address you open its page with.",
                1 => "Found it. Now type the code its page shows under Connect.",
                _ => $"Found {found.Length} servers: {string.Join(", ", found.Select(f => f["http://".Length..]))}. This is the first.",
            };
            if (found.Length == 0) return;
            url.Text = found[0];
            code.Focus();
        };
        void Show()
        {
            var isPaired = _settings.HubUrl != "";
            (url.ReadOnly, code.Visible, code.Text, act.Text) = (isPaired, !isPaired, "", isPaired ? "Disconnect" : "Connect");
            if (isPaired) url.Text = _settings.HubUrl;
            word.Text = isPaired ? hub.Word : "";
            Tips.SetToolTip(act, isPaired ? "Ends the connection, docs for each prompt and the history, and AI tools are no longer told to look there first. They keep their own connection." : "Pairs this PC with your server.");
            Tips.SetToolTip(open, Hub.Page(_settings));
            open.Text = isPaired ? "Open Emberjar in your browser" : "What it is and how to set it up";
            (before.Visible, find.Visible, sent.Visible, last.Visible, tools.Visible, rest.Visible) = (!isPaired, !isPaired, isPaired, isPaired, isPaired, isPaired);
            PaintBadge();
            sent.Text = hub.Reports.Words(DateTimeOffset.UtcNow);
            docs.Visible = Docs.Enabled = isPaired || Docs.Checked;
            (Talk.Enabled, connect.Enabled, look.Enabled) = (isPaired, isPaired && hub.Setup is not null, isPaired);
        }
        act.Click += async (_, _) =>
        {
            if (_settings.HubUrl != "")
            {
                // Without a server there is nothing to look in. That is not the person's own "off": with the next one it is on again.
                if (Docs.Checked) { Docs.Checked = false; _settings.Docs = null; }
                // It was said for this server only.
                Talk.SelectedIndex = 0;
                Starts.Checked = false;
                Saving.Try(() => { (_settings.HubUrl, _settings.HubToken, _settings.HubPlain) = ("", "", ""); _settings.Save(); });
                // Nor is there one to look in first. With the next one it is on again, unless the person switched it off.
                if (hub.Setup is { } setup) { if (_settings.First == true) _settings.First = null; setup.Advise(); }
                Show();
                return;
            }
            (act.Enabled, word.Text) = (false, "Connecting...");
            var problem = await hub.Join(url.Text, code.Text);
            if (IsDisposed) return;
            act.Enabled = true;
            if (problem is null) { Saving.Try(_settings.Save); Show(); } else word.Text = problem;
        };
        foreach (var box in new[] { url, code }) box.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && act.Enabled && _settings.HubUrl == "") { e.SuppressKeyPress = true; act.PerformClick(); } };
        Show();
    }

    Button AddConnect(TableLayoutPanel page, Hub hub)
    {
        Head(page, "Your AI tools", null);
        var connect = Push("HubTools", "Connect my AI tools", 160);
        var word = Words("HubToolsWord");
        word.Margin = new(0, 4, 0, 6);
        word.Text = "Gives each AI tool found here your server's address and a key of its own.";
        Tips.SetToolTip(connect, "They can then search your docs and the conversation history. All else in their settings stays, and a copy of these is kept.");
        connect.Click += async (_, _) =>
        {
            (connect.Enabled, word.Text) = (false, "Connecting...");
            var done = await hub.Setup!.Connect();
            if (IsDisposed) return;
            word.Text = ToolSetup.Words(done) + (done.Any(d => d.IsGood) ? "\nStart a new chat in them to use it." : "");
            connect.Enabled = true;
        };
        page.Controls.Add(connect);
        page.Controls.Add(word);
        return connect;
    }

    Label AddHistory(TableLayoutPanel page, Hub hub)
    {
        Head(page, "Conversations and costs", null);
        Talk.SelectedIndex = Array.IndexOf(Ways, History.Of(_settings));
        Tips.SetToolTip(Talk, "All your AI tools can then search what you and they wrote to each other here. Not sent: commands, their results, files and thinking. Whoever has a key of your server can search it. What was sent stays there until you delete it on its History page.");
        Talk.SelectedIndexChanged += (_, _) => Saving.Try(() => { History.Set(_settings, Ways[Talk.SelectedIndex], DateTimeOffset.UtcNow); _settings.Save(); });
        Named(page, Talk);
        Line(page, "What looks like a password or key is taken out first, but not every one is recognized.", 0);
        var word = Words("HistoryWord");
        Tell(word, hub.History?.Word ?? "");
        page.Controls.Add(word);
        Row(page, Counts, "Sends only numbers, with the names of the model and the project.");
        return word;
    }

    void AddTasks(TableLayoutPanel page)
    {
        Head(page, "Tasks from my server", null);
        Row(page, Starts, "Press Run on a task on your server's page, and an AI tool here does it in a copy of the project. You are asked here each time.");
        var more = Column();
        List<Control> boxes = [];
        foreach (var a in Agent.All)
        {
            var isHere = a.Where() is not null;
            if (a.IsRare && !isHere && !_settings.RunTools.Contains(a.Id)) continue;
            var box = Box(a.Name + (isHere ? "" : a.Needs == "" ? " (not found here)" : $" ({a.Needs} not found here)"), _settings.RunTools.Contains(a.Id), on => _settings.RunTools = Settings.With(_settings.RunTools, a.Id, !on), "May be started on tasks. It has to be connected with your server, to tell how the task goes.");
            (box.Name, box.Enabled) = ("Run-" + a.Id, isHere || box.Checked);
            boxes.Add(box);
        }
        Grid(more, 2, boxes);
        var most = Choice("Tasks at once", 60, "1", "2", "3", "4");
        Tips.SetToolTip(most, "So many AI tools work on tasks here at the same time, at most.");
        Follow(most, _settings.RunMost - 1, n => _settings.RunMost = n + 1);
        Named(more, most);
        more.Controls.Add(new Label { Text = "In copies of these projects:", AutoSize = true, Margin = new(0, 6, 0, 0) });
        Projects.Items.AddRange(_settings.RunFolders);
        Tips.SetToolTip(Projects, "Only in copies of these folders. The name of the folder is the name of the project on your server.");
        var (add, remove) = (Push("AddProject", "Add a project...", 130), Push("RemoveProject", "Remove", 130));
        (add.Margin, remove.Margin, remove.Enabled) = (Padding.Empty, new(0, 6, 0, 0), false);
        Tips.SetToolTip(add, "Choose the folder of a project that uses git.");
        Tips.SetToolTip(remove, "Tasks are no longer done in the chosen project. The folder stays as it is.");
        Projects.SelectedIndexChanged += (_, _) => remove.Enabled = Projects.SelectedIndex >= 0;
        add.Click += async (_, _) =>
        {
            using var choose = new FolderBrowserDialog { Description = "The folder of a project that uses git", UseDescriptionForTitle = true };
            if (choose.ShowDialog(this) == DialogResult.OK) await AddProject(choose.SelectedPath);
        };
        remove.Click += (_, _) => { if (Projects.SelectedItem is string f) { Projects.Items.Remove(f); Keep(); } };
        var (side, row) = (Column(), new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty });
        side.Controls.AddRange([add, remove]);
        row.Controls.AddRange([Projects, side]);
        more.Controls.Add(row);
        more.Controls.Add(TaskWord);
        Tell(TaskWord, "");
        page.Controls.Add(more);
        more.Visible = Starts.Checked;
        Starts.CheckedChanged += (_, _) => more.Visible = Starts.Checked;
    }
    void Keep() => Saving.Try(() => { _settings.RunFolders = [.. Projects.Items.Cast<string>()]; _settings.Save(); });
    public async Task AddProject(string folder)
    {
        var problem = await Worker.CanAdd(_settings.RunFolders, folder);
        if (IsDisposed) return;
        Tell(TaskWord, problem ?? "");
        if (problem is not null) return;
        Projects.Items.Add(folder);
        Keep();
    }

    // --- the pieces a page is made of ---

    static TableLayoutPanel Column() => new() { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty };
    static Button Push(string name, string text, int wide) => new() { Name = name, Text = text, AutoSize = true, MinimumSize = new(wide, 29), Margin = new(0, 6, 0, 0) };
    static LinkLabel Link(string name, string text) => new() { Name = name, Text = text, AutoSize = true, Margin = new(0, 2, 18, 0), LinkColor = Accent };
    static Color Accent => Look.Accent(Look.Current() != Look.Light);
    /// <summary>A word on how something went. It takes no room while there is none.</summary>
    static Label Words(string name) => new() { Name = name, AutoSize = true, MaximumSize = new(Wide, 0), Margin = new(0, 4, 0, 0) };
    static void Tell(Label word, string text) => (word.Text, word.Visible) = (text, text != "");
    static ComboBox Choice(string name, int wide, params string[] all)
    {
        var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = wide, Margin = new(0, 2, 0, 2), AccessibleName = name };
        box.Items.AddRange(all);
        return box;
    }
    (Panel Cell, TrackBar Bar, Label Value) Slider(string label, string name, int min, int max, int value, string tip, bool isLast)
    {
        const int wide = 158;
        var cell = new Panel { Size = new(wide, 42), Margin = new(0, 0, isLast ? 0 : 12, 0) };
        var cap = new Label { Text = label, AutoSize = true, Location = new(0, 0) };
        var val = new Label { AutoSize = false, Size = new(44, 16), Location = new(wide - 44, 0), TextAlign = ContentAlignment.MiddleRight, ForeColor = SystemColors.GrayText };
        var bar = new TrackBar { Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max), TickStyle = TickStyle.None, AutoSize = false, Size = new(wide, 24), Location = new(0, 17), SmallChange = 1, LargeChange = 5, AccessibleName = name };
        Tips.SetToolTip(bar, tip);
        cell.Controls.AddRange([cap, val, bar]);
        return (cell, bar, val);
    }
    void Follow(ComboBox box, int now, Action<int> set)
    {
        box.SelectedIndex = now;
        box.SelectedIndexChanged += (_, _) => { Saving.Try(() => { set(box.SelectedIndex); _settings.Save(); }); _changed(); };
    }

    IReadOnlyList<DocsHook.Place> _hooks = [];
    bool _isFollowing;
    void Follow(CheckBox box, bool isOn) { _isFollowing = true; try { box.Checked = isOn; } finally { _isFollowing = false; } }
    CheckBox Box(string text, bool isOn, Action<bool> set, string tip)
    {
        var box = new CheckBox { Text = text, Checked = isOn, AutoSize = true, Margin = new(0, 3, 12, 3) };
        Tips.SetToolTip(box, tip);
        box.CheckedChanged += (_, _) => { if (_isFollowing) return; Saving.Try(() => { set(box.Checked); _settings.Save(); }); _changed(); };
        return box;
    }

    /// <summary>A switch, and right below it the line that explains it.</summary>
    static void Row(TableLayoutPanel page, CheckBox box, string? about)
    {
        page.Controls.Add(box);
        if (about is null) return;
        box.Margin = new(0, 3, 12, 0);
        // Read out with the switch, as it stands below it for the eyes.
        box.AccessibleDescription = about;
        Line(page, about, 17);
    }
    static Label Line(TableLayoutPanel page, string text, int from)
    {
        var line = new Label { Text = text, AutoSize = true, MaximumSize = new(Wide - from, 0), ForeColor = SystemColors.GrayText, Margin = new(from, 0, 0, 4) };
        page.Controls.Add(line);
        return line;
    }

    /// <summary>Choices with their names before them.</summary>
    static void Named(TableLayoutPanel page, params ComboBox[] all) =>
        Grid(page, 2, all.SelectMany(c => new Control[] { new Label { Text = c.AccessibleName, AutoSize = true, Margin = new(0, 6, 12, 3) }, c }));

    static TableLayoutPanel Grid(TableLayoutPanel page, int columns, IEnumerable<Control> all)
    {
        var grid = new TableLayoutPanel { ColumnCount = columns, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new(0, 2, 0, 0) };
        foreach (var c in all) grid.Controls.Add(c);
        page.Controls.Add(grid);
        return grid;
    }

    void Head(TableLayoutPanel page, string text, string? about)
    {
        var head = new Label { Text = text, AutoSize = true, Font = Large(), Margin = new(0, 10, 0, 2) };
        _heads.Add(head);
        page.Controls.Add(head);
        if (about is not null) Line(page, about, 0);
    }

    /// <summary>The name of a page, with a line under the open one. The arrow keys go from one to the next.</summary>
    sealed class Tab : RadioButton
    {
        public Tab()
        {
            // Flat, or Windows draws it itself where the colors are dark.
            (Appearance, FlatStyle, AutoSize, AccessibleRole) = (Appearance.Button, FlatStyle.Flat, false, AccessibleRole.PageTab);
            (Size, Margin) = (new(96, 34), Padding.Empty);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent!.BackColor);
            var isNear = ClientRectangle.Contains(PointToClient(MousePosition));
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Checked || isNear ? SystemColors.ControlText : SystemColors.GrayText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            var thick = Math.Max(2, Height / 12);
            using var line = new SolidBrush(Checked ? Accent : SystemColors.ControlLight);
            g.FillRectangle(line, 0, Height - (Checked ? thick : 1), Width, Checked ? thick : 1);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -5));
        }
    }

    /// <summary>Live miniature backdrop + glass card and pill preview that reacts immediately to slider tweaks.</summary>
    sealed class GlassPreview : Control
    {
        readonly Settings _settings;
        public GlassPreview(Settings settings)
        {
            _settings = settings;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var w = Width;
            var h = Height;
            if (w < 10 || h < 10) return;

            var theme = Glass.Readable(Look.Current(), Look.Current().Back, _settings);
            var isDark = theme.Text.R > 128;
            var dpi = DeviceDpi;
            int P(float x) => Painter.Px(x, dpi);

            using var outer = Painter.Rounded(new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), P(10));
            var saved = g.Save();
            g.SetClip(outer);

            // Stylized desktop backdrop behind the glass so translucency & blur differences are immediately visible.
            using (var bg = new System.Drawing.Drawing2D.LinearGradientBrush(ClientRectangle,
                isDark ? Color.FromArgb(24, 34, 58) : Color.FromArgb(196, 218, 244),
                isDark ? Color.FromArgb(52, 28, 48) : Color.FromArgb(244, 216, 206), 18f))
                g.FillRectangle(bg, ClientRectangle);

            var isBlurred = _settings.Glass is "acrylic" or "mica";
            var blobAlpha = _settings.Glass == "mica" ? (isDark ? 95 : 115) : isBlurred ? (isDark ? 130 : 145) : (isDark ? 180 : 195);
            void Blob(float cx, float cy, float rx, float ry, Color c)
            {
                using var path = new System.Drawing.Drawing2D.GraphicsPath();
                path.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
                using var brush = new System.Drawing.Drawing2D.PathGradientBrush(path) { CenterColor = Color.FromArgb(blobAlpha, c), SurroundColors = [Color.FromArgb(0, c)] };
                g.FillPath(brush, path);
            }
            Blob(w * 0.18f, h * 0.30f, w * 0.24f, h * 0.85f, Color.FromArgb(244, 114, 72));
            Blob(w * 0.52f, h * 0.72f, w * 0.28f, h * 0.90f, Color.FromArgb(56, 168, 210));
            Blob(w * 0.84f, h * 0.28f, w * 0.22f, h * 0.80f, Color.FromArgb(230, 174, 54));

            // Crisp background grid marks visible through Clear glass, softened when frosted.
            if (_settings.Glass == "clear")
            {
                using var stripe = new Pen(Color.FromArgb(isDark ? 42 : 55, 255, 255, 255), 1f);
                for (var x = P(16); x < w; x += P(22)) g.DrawLine(stripe, x, 0, x - P(14), h);
            }

            // Left: mini glass status card.
            var cardW = Math.Max(P(140), (int)(w * 0.50f));
            var cardH = h - P(12);
            var cardX = P(10);
            var cardY = (h - cardH) / 2;
            using (var cardBmp = Glass.Render(cardW, cardH, theme.Back, _settings, isDark, dpi, cg =>
            {
                cg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var title = Style.Strong(Style.Dpi(dpi) / 8f);
                using var sub = Style.Plain(Style.Dpi(dpi) * 10.5f / 96);
                Look.Sign(cg, State.Working, 2, new(P(10), (cardH - P(14)) / 2, P(14), P(14)));
                TextRenderer.DrawText(cg, "Claude", title, new Rectangle(P(30), P(5), cardW - P(96), P(15)), theme.Text, Painter.Left);
                TextRenderer.DrawText(cg, "Write the fix", sub, new Rectangle(P(30), P(21), cardW - P(42), P(14)), theme.Soft, Painter.Left);
                var pillR = new Rectangle(cardW - P(64), P(6), P(54), P(15));
                using var pp = Painter.Rounded(pillR, P(7.5f));
                using var pb = new SolidBrush(Color.FromArgb(isDark ? 42 : 28, Look.Of(State.Working)));
                cg.FillPath(pb, pp);
                TextRenderer.DrawText(cg, "working", sub, pillR, theme.Ink(Look.Of(State.Working), .17), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }, radius: P(Style.Corners), rimState: State.None, clipRounded: true))
                g.DrawImageUnscaled(cardBmp, cardX, cardY);

            // Right: mini floating island pill.
            var pillW = Math.Max(P(120), w - cardX - cardW - P(22));
            var pillH = P(32);
            var pillX = cardX + cardW + P(12);
            var pillY = (h - pillH) / 2;
            var pillBack = Look.Choice == "emberjar" ? Look.WarmPill.Back : isDark ? Color.FromArgb(20, 20, 20) : Look.Light.Back;
            using (var pillBmp = Glass.Render(pillW, pillH, pillBack, _settings, isDark, dpi, pg =>
            {
                pg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var title = Style.Strong(Style.Dpi(dpi) / 8f);
                using var sub = Style.Plain(Style.Dpi(dpi) * 11f / 96);
                Look.Sign(pg, State.Working, 2, new(P(10), (pillH - P(13)) / 2, P(13), P(13)));
                TextRenderer.DrawText(pg, "Claude", title, new Rectangle(P(28), 0, P(46), pillH), theme.Text, Painter.Left);
                TextRenderer.DrawText(pg, "≈ 2 min", sub, new Rectangle(P(76), 0, pillW - P(86), pillH), theme.Soft, Painter.Left);
            }, radius: Math.Min(pillH / 2f, Style.Corners >= Settings.Usual ? pillH : P(Style.Corners)), rimState: State.Working, clipRounded: true))
                g.DrawImageUnscaled(pillBmp, pillX, pillY);

            g.Restore(saved);
            using var frame = new Pen(Color.FromArgb(isDark ? 60 : 45, theme.Line), 1f);
            g.DrawPath(frame, outer);
        }
    }
}

static class Saving
{
    /// <summary>Opens a web page in the person's own browser.</summary>
    public static Action<string> Browse { get; set; } = page =>
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(page) { UseShellExecute = true })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception) { MessageBox.Show($"No browser could be opened. The address is {page}", "Live status"); }
    };
    public static void Try(Action act)
    {
        try { act(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        { MessageBox.Show($"That could not be saved: {e.Message}", "Live status"); }
    }
}
