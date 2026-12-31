namespace LiveStatus;

/// <summary>Which tools and programs to watch, the island and the rest. Every change counts at once.</summary>
public sealed class SettingsWindow : Form
{
    readonly Settings _settings;
    readonly Action _changed;
    /// <summary>What each thing here does, where the pointer rests on it.</summary>
    public ToolTip Tips { get; } = new() { AutoPopDelay = 20_000, InitialDelay = 400 };
    /// <summary>Light, dark or as Windows is.</summary>
    public ComboBox Colors { get; }

    /// <summary>Docs for each prompt, by the hub.</summary>
    public CheckBox Docs { get; }

    /// <summary>The AI tools are told to look in the hub first.</summary>
    public CheckBox First { get; private set; } = null!;

    public SettingsWindow(Settings settings, IReadOnlyList<Provider> providers, Action changed, Hub hub, IReadOnlyList<DocsHook.Place>? places = null)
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
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new(20, 12, 20, 16);
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };

        var all = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
        Controls.Add(all);

        Head(all, "AI tools", "Files of a tool that is off are not read.");
        Grid(all, providers.Select(p => Box(p.IsThere() ? p.Name : $"{p.Name} (not found here)", !settings.OffTools.Contains(p.Id),
            on => settings.OffTools = Settings.With(settings.OffTools, p.Id, on), $"Shows what {p.Name} is doing. Off, its files are not read.")));

        Head(all, "Apps they run in", "Sessions in an app that is off are not shown. Android Studio: its agents such\nas Claude and Codex count, its built-in Gemini cannot be seen.");
        Grid(all, Apps.All.Select(a => Box(a.Name, !settings.OffApps.Contains(a.Id), on => settings.OffApps = Settings.With(settings.OffApps, a.Id, on), $"Shows AI tools that run in: {a.Name}.")));

        Head(all, "Floating island", "Drag it anywhere, or onto the taskbar to pin it there. Click it for details. Drag the edges of the\nopen list to make it larger, and double-click an edge for the usual size.");
        var hides = Box("Hide it while nothing is working", settings.IslandHides, on => settings.IslandHides = on, "It comes back by itself as soon as a tool starts working.");
        var docks = Box("Pin it to the taskbar", settings.IslandDocked, on => { if (on != settings.IslandDocked) (settings.IslandDocked, settings.IslandDockX) = (on, null); }, "It then sits on the taskbar. Drag it along the taskbar to move it.");
        var opens = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140, Margin = new(0, 2, 0, 0), AccessibleName = "When a tool starts working" };
        Tips.SetToolTip(opens, "Compact stays small. Expanded opens to the full list, and closes 8 seconds after all rest.");
        opens.Items.AddRange(["Compact", "Expanded"]);
        opens.SelectedIndex = settings.IslandOpens ? 1 : 0;
        opens.SelectedIndexChanged += (_, _) => { Saving.Try(() => { settings.IslandOpens = opens.SelectedIndex == 1; settings.Save(); }); _changed(); };
        string[] when = ["always", "busy", "click"];
        var above = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260, Margin = new(0, 2, 0, 0), AccessibleName = "On top of other windows" };
        Tips.SetToolTip(above, "Only when I click it: any window you click next can cover it. A click on the tray icon brings it back. Pinned to the taskbar it is always on top.");
        above.Items.AddRange(["Always", "While a tool works or needs me", "Only when I click it"]);
        above.SelectedIndex = Array.IndexOf(when, settings.IslandAbove);
        above.SelectedIndexChanged += (_, _) => { Saving.Try(() => { settings.IslandAbove = when[above.SelectedIndex]; settings.Save(); }); _changed(); };
        var yields = Box("Hide it during games and full screens", settings.IslandYields, on => settings.IslandYields = on, "It stays away while a game, film or other program fills its screen, and comes back after. The app keeps running.");
        Usual.Click += (_, _) => { Sizer.Forget(settings, Edges.Left | Edges.Top); Saving.Try(settings.Save); _changed(); Stand(); };
        void Allow() => (opens.Enabled, docks.Enabled, hides.Enabled, yields.Enabled, above.Enabled) = (settings.Island, settings.Island, settings.Island, settings.Island && !settings.IslandDocked, settings.Island && !settings.IslandDocked);
        docks.CheckedChanged += (_, _) => Allow();
        Allow();
        Grid(all, [Box("Show it on the desktop", settings.Island, on => { settings.Island = on; Allow(); }, "A small pill with the tool at work and its step."), hides, docks, yields]);
        Grid(all, [new Label { Text = "When a tool starts working", AutoSize = true, Margin = new(0, 6, 12, 3) }, opens, new Label { Text = "On top of other windows", AutoSize = true, Margin = new(0, 6, 12, 3) }, above]);
        Tips.SetToolTip(Usual, "For the list and the open island, after you dragged their edges.");
        all.Controls.Add(Usual);

        Head(all, "Cursor", "Adds two hooks to Cursor's own hooks.json, for the model and the exact start and end.\nSwitch it off before you remove this app.");
        var cursor = Box("Exact status by hooks", CursorHooks.AreOn(CursorSource.DefaultHome()), on => CursorHooks.Set(CursorSource.DefaultHome(), on, Environment.ProcessPath!), "Cursor then tells this app when a prompt is sent and when a turn ends.");
        cursor.Enabled = Directory.Exists(CursorSource.DefaultHome());
        Grid(all, [cursor]);

        Head(all, "Emberjar hub", "The companion on a server of your own, such as a Proxmox LXC container: all your computers'\nAI tools on one page, and shared docs for them. It gets each tool's state and model, the\nnames of sessions, projects and steps, and when a tool used the web and how much came.");
        // A trial with other settings leaves the real files of the AI tools alone.
        places ??= Settings.IsOwn ? DocsHook.Places() : [];
        Docs = Box("Look up docs for each prompt", DocsHook.On(places).Length > 0, on => { DocsHook.Set(places, on, Environment.ProcessPath!); settings.Docs = on; }, "Name a library in a prompt, and docs of it from your hub go along. So do passages of earlier conversations that fit, where you keep these on your hub.");
        AddHub(all, hub);
        Grid(all, [Docs]);
        AddTools(all, hub);
        all.Controls.Add(new Label { Text = "On by itself once the hub is connected. Name a library your project uses, and docs that fit go\nalong with the prompt, in Claude Code, Codex (type /hooks there once to allow it) and Gemini CLI.\nWhere you keep conversations, earlier ones that fit go along too.\nEach prompt goes to your hub for this search only and is not kept. Disconnect the hub, or switch\nthis off, before you remove this app.", AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new(0, 1, 0, 0) });

        AddHistory(all, hub);
        AddTasks(all);

        Head(all, "General", $"Version {Updater.Current}. To update, it asks GitHub for a newer one every six hours.");
        Grid(all, [Box("Notify me when done or needed", settings.Notify, on => settings.Notify = on, "Shows a Windows notification."),
            Box("Play a tone when done or needed", settings.Sound, on => { if (settings.Sound = on) Tone.Play(false); }, "One tone for done, another for needs you. You hear one when you switch it on."),
            Box("Start with Windows", Startup.IsOn, on => Startup.IsOn = on, "Starts this app when you sign in to Windows."),
            Box("Update automatically", settings.AutoUpdate, on => settings.AutoUpdate = on, "Looks every six hours, checks the new version and restarts when you are not using it."),
            Box("Show the little figures", settings.Figures, on => Figures.AreOn = settings.Figures = on, "The little figure beside each tool that acts out what it is doing.")]);

        var often = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 60, Margin = new(0, 2, 0, 0), AccessibleName = "Animation updates per second" };
        Tips.SetToolTip(often, "How often the icon, the island and the figures move. Less often spares the processor.");
        often.Items.AddRange([.. Enumerable.Range(1, 5).Cast<object>()]);
        often.SelectedItem = settings.Refresh;
        often.SelectedIndexChanged += (_, _) => { Saving.Try(() => { settings.Refresh = (int)often.SelectedItem!; settings.Save(); }); _changed(); };
        Colors = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140, Margin = new(0, 2, 0, 0), AccessibleName = "Colors" };
        Tips.SetToolTip(Colors, "Light or dark, for the list, the island and this window.");
        string[] themes = ["system", "light", "dark"];
        Colors.Items.AddRange(["Same as Windows", "Light", "Dark"]);
        Colors.SelectedIndex = Array.IndexOf(themes, settings.Theme);
        Colors.SelectedIndexChanged += (_, _) => { Saving.Try(() => { settings.Theme = themes[Colors.SelectedIndex]; settings.Save(); }); _changed(); };
        Grid(all, [new Label { Text = "Colors", AutoSize = true, Margin = new(0, 6, 12, 3) }, Colors,
            new Label { Text = "Animation updates per second", AutoSize = true, Margin = new(0, 6, 12, 3) }, often]);

        Tips.SetToolTip(Samples, "Plays about a minute and a half of made-up work, to see how this app looks. No AI is used.");
        Samples.Click += (_, _) => { Sample(); Stand(); };
        all.Controls.Add(Samples);
        // The list may get another size meanwhile, and the sample agents end by themselves.
        var look = new System.Windows.Forms.Timer { Interval = 1000, Enabled = true };
        look.Tick += (_, _) => Stand();
        Disposed += (_, _) => look.Dispose();
        Stand();

        var close = new Button { Text = "Close", AutoSize = true, Anchor = AnchorStyles.Right, Margin = new(0, 16, 0, 0), MinimumSize = new(88, 30) };
        Tips.SetToolTip(close, "Every change counts already.");
        close.Click += (_, _) => Close();
        all.Controls.Add(close);
    }

    /// <summary>Starts the sample agents, or ends them.</summary>
    public Action Sample = () => { };
    public Func<bool> IsSampling = () => false;
    /// <summary>Plays the sample agents.</summary>
    public Button Samples { get; } = new() { Name = "Samples", AutoSize = true, MinimumSize = new(180, 28), Margin = new(0, 8, 0, 0) };
    /// <summary>Gives the list its usual size back.</summary>
    public Button Usual { get; } = new() { Name = "Usual", Text = "Usual list size", AutoSize = true, MinimumSize = new(120, 28), Margin = new(0, 8, 0, 0) };
    void Stand() => (Usual.Enabled, Samples.Text) = (_settings.ListWide + _settings.ListHigh > 0, IsSampling() ? "Stop the sample agents" : "Test with sample agents");

    // Not paired: an address and a code. Paired: with which hub, how it stands, and a way out.
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Fit(Screen.FromControl(this).WorkingArea);
    }

    /// <summary>On a small or a much enlarged screen it is as high as fits, and scrolls.</summary>
    public void Fit(Rectangle screen)
    {
        if (Height > screen.Height)
        {
            var (all, wide) = (Controls[0], Width + SystemInformation.VerticalScrollBarWidth);
            var (at, size) = (all.Location, all.Size);
            (AutoSize, all.Dock) = (false, DockStyle.None);
            (all.Location, all.Size, AutoScroll) = (at, size, true);
            Size = new(wide, screen.Height);
        }
        if (Bottom > screen.Bottom && Top <= screen.Bottom || Top < screen.Top && Bottom > screen.Top) Top = Math.Max(screen.Top, screen.Bottom - Height);
    }

    void AddTools(TableLayoutPanel all, Hub hub)
    {
        var connect = new Button { Name = "HubTools", Text = "Connect my AI tools", AutoSize = true, MinimumSize = new(88, 28), Margin = new(0, 8, 0, 0), Enabled = hub.Setup is not null && _settings.HubUrl != "" };
        var word = new Label { Name = "HubToolsWord", AutoSize = true, MaximumSize = new(500, 0), Margin = new(0, 4, 0, 0), Text = "Gives each AI tool found here the hub's address and a key of its own, so that it can search your docs and the conversation history. All else in its settings stays, and a copy of them is kept." };
        Tips.SetToolTip(connect, "Finds the AI tools on this PC and connects each with your hub.");
        connect.Click += async (_, _) =>
        {
            (connect.Enabled, word.Text) = (false, "Connecting...");
            var done = await hub.Setup!.Connect();
            if (IsDisposed) return;
            word.Text = ToolSetup.Words(done) + (done.Any(d => d.IsGood) ? "\nStart a new chat in them to use it." : "");
            connect.Enabled = true;
        };
        _paired += isPaired => connect.Enabled = isPaired && hub.Setup is not null;
        all.Controls.Add(connect);
        all.Controls.Add(word);
        First = Box("Tell my AI tools to look in Emberjar first", _settings.First != false, on => { if (hub.Setup is { } setup) setup.LookFirst(on); else _settings.First = on; }, "Adds a few marked lines to the instructions of each connected tool: search the conversation history and the docs first. Off, they are taken out again.");
        Grid(all, [First, Box("Let the hub's page set this PC up", _settings.HubConnects, on => _settings.HubConnects = on, "The page can then connect AI tools here and switch docs and conversation history. Off, it only shows this PC.")]);
    }

    /// <summary>What is said with the AI tools, by the hub.</summary>
    public ComboBox Talk { get; } = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, Margin = new(0, 2, 0, 0), AccessibleName = "Conversation history" };
    public CheckBox? Counts { get; private set; }
    static readonly string[] Ways = [History.Off, History.New, History.All];

    void AddHistory(TableLayoutPanel all, Hub hub)
    {
        Head(all, "Conversation history", "Sends what you and your AI tools write to each other here to your hub, so that all your tools can\nsearch it. Not sent: commands, their results, files and thinking. What looks like a password or key\nis taken out first, but not every one can be recognized. Whoever has a key of your hub can search it.");
        Talk.Items.AddRange(["Off", "From now on", "Earlier ones too"]);
        Talk.SelectedIndex = Array.IndexOf(Ways, History.Of(_settings));
        Tips.SetToolTip(Talk, "Off by itself. What was sent stays on the hub until you delete it on its History page.");
        Talk.SelectedIndexChanged += (_, _) => Saving.Try(() => { History.Set(_settings, Ways[Talk.SelectedIndex], DateTimeOffset.UtcNow); _settings.Save(); });
        var word = new Label { Name = "HistoryWord", AutoSize = false, Size = new(500, 20), Margin = new(0, 4, 0, 0) };
        Grid(all, [new Label { Text = "Keep conversations on my hub", AutoSize = true, Margin = new(0, 6, 12, 3) }, Talk]);
        all.Controls.Add(word);
        var look = new System.Windows.Forms.Timer { Interval = 1000, Enabled = true };
        // The hub's page may have switched it meanwhile.
        look.Tick += (_, _) => { word.Text = hub.History?.Word ?? ""; if (!Talk.DroppedDown && Array.IndexOf(Ways, History.Of(_settings)) is var now && now != Talk.SelectedIndex) Talk.SelectedIndex = now; };
        Disposed += (_, _) => look.Dispose();
        _paired += isPaired => Talk.Enabled = isPaired;
        Counts = Box("Count tokens and costs", _settings.Costs, on => _settings.Costs = on, "Tells your hub how many tokens each AI tool used, with the names of the model and the project. Nothing of what was said.");
        Grid(all, [Counts]);
        Talk.Enabled = _settings.HubUrl != "";
    }

    /// <summary>The projects that tasks may be done in.</summary>
    public ListBox Projects { get; } = new() { Width = 500, Height = 64, Margin = new(0, 4, 0, 0), AccessibleName = "Projects for tasks", HorizontalScrollbar = true };
    public CheckBox? Starts { get; private set; }
    public Label TaskWord { get; } = new() { Name = "TaskWord", AutoSize = false, Size = new(500, 36), Margin = new(0, 4, 0, 0) };
    void AddTasks(TableLayoutPanel all)
    {
        Head(all, "Tasks from my hub", "Press Run on a task on your hub's page, and an AI tool here does it. You are asked here each time.\nIt works in a copy of the project, on a branch of its own, and never merges anything. The hub\ncan't switch this on or change what stands here. It needs https on your hub.");
        Starts = Box("Start AI tools on tasks", _settings.Runs, on => _settings.Runs = on, "Off by itself. Switching it off ends the tools that are at work on tasks.");
        Grid(all, [Starts]);
        List<Control> boxes = [];
        foreach (var a in Agent.All)
        {
            var isHere = a.Where() is not null;
            var box = Box(a.Name + (isHere ? "" : " (not found here)"), _settings.RunTools.Contains(a.Id), on => _settings.RunTools = Settings.With(_settings.RunTools, a.Id, !on), "May be started on tasks. It has to be connected with your hub, to tell how the task goes.");
            box.Enabled = isHere || box.Checked;
            boxes.Add(box);
        }
        var most = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 60, Margin = new(0, 2, 0, 0), AccessibleName = "Tasks at once" };
        Tips.SetToolTip(most, "So many AI tools work on tasks here at the same time, at most.");
        most.Items.AddRange([1, 2, 3, 4]);
        most.SelectedItem = _settings.RunMost;
        most.SelectedIndexChanged += (_, _) => Saving.Try(() => { _settings.RunMost = (int)most.SelectedItem!; _settings.Save(); });
        Grid(all, boxes);
        Grid(all, [new Label { Text = "Tasks at once", AutoSize = true, Margin = new(0, 6, 12, 3) }, most]);
        all.Controls.Add(new Label { Text = "In these projects:", AutoSize = true, Margin = new(0, 6, 0, 0) });
        Projects.Items.AddRange(_settings.RunFolders);
        Tips.SetToolTip(Projects, "Only in copies of these folders. The name of the folder is the name of the project on your hub.");
        all.Controls.Add(Projects);
        var add = new Button { Name = "AddProject", Text = "Add a project...", AutoSize = true, MinimumSize = new(120, 28) };
        var remove = new Button { Name = "RemoveProject", Text = "Remove", AutoSize = true, MinimumSize = new(88, 28), Enabled = false };
        Tips.SetToolTip(add, "Choose the folder of a project that uses git.");
        Tips.SetToolTip(remove, "Tasks are no longer done in the chosen project. The folder stays as it is.");
        Projects.SelectedIndexChanged += (_, _) => remove.Enabled = Projects.SelectedIndex >= 0;
        add.Click += async (_, _) =>
        {
            using var choose = new FolderBrowserDialog { Description = "The folder of a project that uses git", UseDescriptionForTitle = true };
            if (choose.ShowDialog(this) == DialogResult.OK) await AddProject(choose.SelectedPath);
        };
        remove.Click += (_, _) => { if (Projects.SelectedItem is string f) { Projects.Items.Remove(f); Keep(); } };
        var row = new FlowLayoutPanel { AutoSize = true, Margin = new(0, 4, 0, 0) };
        row.Controls.AddRange([add, remove]);
        all.Controls.Add(row);
        all.Controls.Add(TaskWord);
    }
    void Keep() => Saving.Try(() => { _settings.RunFolders = [.. Projects.Items.Cast<string>()]; _settings.Save(); });
    public async Task AddProject(string folder)
    {
        var problem = await Worker.CanAdd(_settings.RunFolders, folder);
        if (IsDisposed) return;
        TaskWord.Text = problem ?? "";
        if (problem is not null) return;
        Projects.Items.Add(folder);
        Keep();
    }

    Action<bool> _paired = _ => { };

    void AddHub(TableLayoutPanel all, Hub hub)
    {
        var row = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new(0, 4, 0, 0) };
        var url = new TextBox { Width = 250, PlaceholderText = "Address, such as emberjar.lan:8420", AccessibleName = "Hub address", Margin = new(0, 5, 8, 3) };
        var code = new TextBox { Width = 120, PlaceholderText = "Pairing code", AccessibleName = "Pairing code", Margin = new(0, 5, 8, 3) };
        var act = new Button { AutoSize = true, MinimumSize = new(88, 28) };
        // On a line of its own, always as wide and with room for two: in the row it was cut off after the first column.
        var word = new Label { Name = "HubWord", AutoSize = false, Size = new(500, 36), Margin = new(0, 4, 0, 0) };
        Tips.SetToolTip(url, "The address you open the hub's page with.");
        Tips.SetToolTip(code, "On the hub's page: Connect, then Make the install line. It works once, for 15 minutes.");
        row.Controls.AddRange([url, code, act]);
        all.Controls.Add(row);
        all.Controls.Add(word);
        var look = new System.Windows.Forms.Timer { Interval = 1000 };
        var open = new LinkLabel { Name = "HubLink", AutoSize = true, Margin = new(0, 2, 0, 0), LinkColor = Look.Current() == Look.Dark ? Color.FromArgb(130, 185, 255) : Color.FromArgb(0, 90, 180) };
        open.LinkClicked += (_, _) => Saving.Browse(Hub.Page(_settings));
        var find = new LinkLabel { Name = "HubFind", Text = "Find it on my network", AutoSize = true, Margin = new(0, 2, 18, 0), LinkColor = open.LinkColor };
        var links = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
        Tips.SetToolTip(find, "Looks for a hub in the network this PC is in.");
        var sent = new Label { Name = "HubReports", AutoSize = false, Size = new(500, 36), Margin = new(0, 4, 0, 0), ForeColor = SystemColors.GrayText, Visible = false };
        var last = new LinkLabel { Name = "HubLast", Text = "Show the last report", AutoSize = true, Margin = new(18, 2, 0, 0), LinkColor = open.LinkColor, Visible = false };
        Tips.SetToolTip(sent, "This PC looks once a second how your AI tools are. It tells the hub when something changed, or else every 15 seconds.");
        Tips.SetToolTip(last, "Word for word what this PC sent to your hub last.");
        last.LinkClicked += (_, _) => { using var window = new ReportWindow(hub.Reports); window.ShowDialog(this); };
        links.Controls.AddRange([find, open, last]);
        all.Controls.Add(sent);
        all.Controls.Add(links);
        // The address too: the hub may have moved.
        look.Tick += (_, _) => { if (_settings.HubUrl != "" && act.Enabled) { (word.Text, url.Text) = (hub.Word, _settings.HubUrl); if (_settings.Docs == true && !Docs.Checked) Docs.Checked = true; sent.Text = hub.Reports.Words(DateTimeOffset.UtcNow); } };
        find.LinkClicked += async (_, _) =>
        {
            (act.Enabled, find.Enabled, word.Text) = (false, false, "Looking for a hub on your network...");
            var found = await hub.Find(CancellationToken.None);
            if (IsDisposed) return;
            (act.Enabled, find.Enabled) = (true, true);
            word.Text = found.Length switch
            {
                0 => "No hub was found on your network. Type the address you open its page with.",
                1 => "Found it. Now type the code its page shows under Connect.",
                _ => $"Found {found.Length} hubs: {string.Join(", ", found.Select(f => f["http://".Length..]))}. This is the first.",
            };
            if (found.Length == 0) return;
            url.Text = found[0];
            code.Focus();
        };
        Disposed += (_, _) => { look.Dispose(); Tips.Dispose(); };
        void Show()
        {
            var isPaired = _settings.HubUrl != "";
            _paired(isPaired);
            (url.ReadOnly, code.Visible, code.Text, act.Text) = (isPaired, !isPaired, "", isPaired ? "Disconnect" : "Connect");
            if (isPaired) url.Text = _settings.HubUrl;
            word.Text = isPaired ? hub.Word : "";
            Tips.SetToolTip(act, isPaired ? "Ends the connection, docs for each prompt and the history, and AI tools are no longer told to look there first. They keep their own connection." : "Pairs this PC with the hub.");
            Tips.SetToolTip(open, Hub.Page(_settings));
            open.Text = isPaired ? "Open the hub in your browser" : "What it is and how to set it up";
            find.Visible = !isPaired;
            sent.Visible = last.Visible = isPaired;
            sent.Text = hub.Reports.Words(DateTimeOffset.UtcNow);
            // Without a hub there is nothing to look in, but it can always be switched off.
            Docs.Enabled = isPaired || Docs.Checked;
            look.Enabled = isPaired;
        }
        act.Click += async (_, _) =>
        {
            if (_settings.HubUrl != "")
            {
                // Without a hub there is nothing to look in. That is not the person's own "off": with the next hub it is on again.
                if (Docs.Checked) { Docs.Checked = false; _settings.Docs = null; }
                // It was said for this hub only.
                Talk.SelectedIndex = 0;
                Starts!.Checked = false;
                Saving.Try(() => { (_settings.HubUrl, _settings.HubToken, _settings.HubPlain) = ("", "", ""); _settings.Save(); });
                // Nor is there one to look in first. With the next hub it is on again, unless the person switched it off.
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

    CheckBox Box(string text, bool isOn, Action<bool> set, string tip)
    {
        var box = new CheckBox { Text = text, Checked = isOn, AutoSize = true, MinimumSize = new(232, 0), Margin = new(0, 3, 12, 3) };
        Tips.SetToolTip(box, tip);
        box.CheckedChanged += (_, _) => { Saving.Try(() => { set(box.Checked); _settings.Save(); }); _changed(); };
        return box;
    }

    static void Grid(TableLayoutPanel all, IEnumerable<Control> boxes)
    {
        var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new(0, 4, 0, 0) };
        foreach (var b in boxes) grid.Controls.Add(b);
        all.Controls.Add(grid);
    }

    void Head(TableLayoutPanel all, string text, string? about)
    {
        all.Controls.Add(new Label { Text = text, AutoSize = true, Font = new Font("Segoe UI Semibold", 11f), Margin = new(0, 12, 0, 0) });
        if (about is not null) all.Controls.Add(new Label { Text = about, AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new(0, 1, 0, 0) });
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
