namespace LiveStatus;

/// <summary>Chooses the CPUs for all AI tools together or for one of them: by a click on each, or typed such as 4-12. Every change counts at once.</summary>
public sealed class CoresWindow : Form
{
    readonly Settings _settings;
    readonly IReadOnlyList<Cpu> _cpus;
    readonly IReadOnlyList<(string Id, string Name)> _tools;
    readonly Func<IReadOnlyDictionary<string, (int Held, int Refused)>> _told;
    readonly Action _changed;
    readonly ToolTip _tips = new() { AutoPopDelay = 20_000, InitialDelay = 400 };
    // While somebody types, "4" comes before "4-12".
    readonly System.Windows.Forms.Timer _typed = new() { Interval = 900 }, _look = new() { Interval = 1000, Enabled = true };
    bool _isFilling, _isWrong;

    public ListBox Whose { get; } = new() { Width = 250, IntegralHeight = false, AccessibleName = "AI tools", Margin = new(0, 0, 16, 0) };
    public CheckBox Same { get; } = new() { Text = "Same as all AI tools", AutoSize = true, Margin = new(0, 0, 0, 6) };
    public TextBox Typed { get; } = new() { Width = 200, AccessibleName = "CPUs, such as 4-12", Margin = new(0, 2, 8, 2) };
    public Label Word { get; } = new() { Name = "CoresWord", AutoSize = true, MaximumSize = new(430, 0), Margin = new(0, 6, 0, 0) };
    public IReadOnlyList<CheckBox> Tiles { get; }
    public IReadOnlyList<Button> Picks { get; }

    string Tool => Whose.SelectedIndex <= 0 ? Cores.All : _tools[Whose.SelectedIndex - 1].Id;

    public CoresWindow(Settings settings, IReadOnlyList<(string Id, string Name)> tools, IReadOnlyList<Cpu> cpus, Func<IReadOnlyDictionary<string, (int Held, int Refused)>> told, Action changed)
    {
        (_settings, _tools, _cpus, _told, _changed) = (settings, tools, cpus, told, changed);
        Text = "CPUs for AI tools";
        (FormBorderStyle, MaximizeBox, MinimizeBox, ShowIcon, ShowInTaskbar, StartPosition) = (FormBorderStyle.FixedDialog, false, false, false, false, FormStartPosition.CenterParent);
        AutoScaleDimensions = new(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.75f);
        (AutoSize, AutoSizeMode, Padding, KeyPreview) = (true, AutoSizeMode.GrowAndShrink, new(18, 14, 18, 14), true);

        var cores = cpus.GroupBy(c => c.Core).ToList();
        var kinds = cpus.Select(c => c.Class).Distinct().Order().ToList();
        string KindOf(int kind) => kinds.Count < 2 ? "" : kind == kinds[^1] ? "performance core" : kind == kinds[0] ? "efficiency core" : "middle core";
        var page = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Location = new(18, 14) };
        page.Controls.Add(new Label { AutoSize = true, MaximumSize = new(700, 0), Margin = new(0, 0, 0, 10), Text = $"An AI tool, and all it starts, runs only on the CPUs you choose here. The others stay free for your other programs, such as a game. Found on this PC: {cores.Count} cores with {cpus.Count} CPUs, numbered as in the Task Manager." });

        var right = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty };
        right.Controls.Add(Same);
        var line = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new(0, 0, 0, 4) };
        line.Controls.AddRange([new Label { Text = "CPUs", AutoSize = true, Margin = new(0, 6, 8, 0) }, Typed]);
        _tips.SetToolTip(Typed, "Ranges and single numbers, such as 4-12 or 0, 2, 4-7. Press Enter, or wait a second.");
        right.Controls.Add(line);

        // One box for each core, with its CPUs in it: two where it does two things at a time.
        var grid = new TableLayoutPanel { ColumnCount = cores.Count > 32 ? 8 : 4, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new(0, 2, 0, 4) };
        List<CheckBox> tiles = [];
        foreach (var (core, i) in cores.Select((c, i) => (c, i)))
        {
            var box = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new(0, 0, 10, 6) };
            foreach (var c in core)
            {
                var kind = KindOf(c.Class);
                var tile = new CheckBox { Name = $"Cpu{c.Number}", Text = $"{c.Number}", Tag = c, Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleCenter, Size = new(38, 30), Margin = new(0, 0, 2, 0), AccessibleName = $"CPU {c.Number}, core {i}{(kind == "" ? "" : $", {kind}")}" };
                _tips.SetToolTip(tile, $"CPU {c.Number}, on core {i}{(kind == "" ? "" : $", a {kind}")}. Colored CPUs are used.{(core.Count() > 1 ? " The CPUs side by side share one core." : "")}");
                tile.CheckedChanged += (_, _) => Tint(tile);
                tile.Click += (_, _) => Clicked(tile);
                box.Controls.Add(tile);
                tiles.Add(tile);
            }
            grid.Controls.Add(box);
        }
        Tiles = [.. tiles.OrderBy(t => ((Cpu)t.Tag!).Number)];
        right.Controls.Add(grid);

        var picks = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
        void Pick(string text, string tip, Func<Cpu, bool> which)
        {
            var b = new Button { Text = text, AutoSize = true, MinimumSize = new(0, 29), Margin = new(0, 0, 8, 0) };
            _tips.SetToolTip(b, tip);
            b.Click += (_, _) => Choose(Cpus.MaskOf(cpus.Where(which)));
            picks.Controls.Add(b);
        }
        Pick("All", "No limit: it may use every CPU.", _ => true);
        if (kinds.Count > 1)
        {
            Pick("Performance cores", "The fast ones.", c => c.Class == kinds[^1]);
            Pick("Efficiency cores", "The slower ones that use less power.", c => c.Class == kinds[0]);
        }
        else if (cores.Count > 1)
        {
            Pick("First half", "Leaves the other half free.", c => c.Core < (cores.Count + 1) / 2);
            Pick("Second half", "Leaves the first half free. Many older games and programs use that one most.", c => c.Core >= (cores.Count + 1) / 2);
        }
        Picks = [.. picks.Controls.OfType<Button>()];
        right.Controls.Add(picks);
        right.Controls.Add(Word);

        var two = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty };
        Whose.Height = Math.Max(230, 18 * (tools.Count + 1) + 10);
        two.Controls.AddRange([Whose, right]);
        page.Controls.Add(two);
        page.Controls.Add(new Label { AutoSize = true, MaximumSize = new(700, 0), Margin = new(0, 10, 0, 0), ForeColor = SystemColors.GrayText, Text = "Fewer CPUs make builds, tests and models on this PC slower. Answers from the internet are as fast as before. Restart Ollama, LM Studio or Jan after a change, as they count the CPUs at their start. What runs inside an editor itself, such as Copilot in VS Code, cannot be held." });
        var close = new Button { Text = "Close", AutoSize = true, MinimumSize = new(88, 29), Anchor = AnchorStyles.Right, Margin = new(0, 10, 0, 0) };
        close.Click += (_, _) => Close();
        page.Controls.Add(close);
        Controls.Add(page);

        Whose.Items.Add("");
        foreach (var _ in tools) Whose.Items.Add("");
        _tips.SetToolTip(Same, "Without an own choice this tool uses what is chosen for all AI tools.");
        Name_();
        Whose.SelectedIndexChanged += (_, _) => { if (!_isFilling) { Commit(); Fill(); } };
        Same.CheckedChanged += (_, _) =>
        {
            if (_isFilling) return;
            _typed.Stop();
            if (Same.Checked) Keep(c => c.Remove(Tool)); else Keep(c => c[Tool] = Cpus.Write(Now()));
            Fill();
        };
        Typed.TextChanged += (_, _) => { if (_isFilling) return; _typed.Stop(); _typed.Start(); };
        Typed.Leave += (_, _) => Commit();
        _typed.Tick += (_, _) => Commit();
        _look.Tick += (_, _) => Tell();
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && Typed.Focused) { Commit(); e.SuppressKeyPress = true; } else if (e.KeyCode == Keys.Escape) Close(); };
        FormClosing += (_, _) => Commit();
        Disposed += (_, _) => { _typed.Dispose(); _look.Dispose(); _tips.Dispose(); };
        Whose.SelectedIndex = 0;
    }

    /// <summary>The CPUs the chosen tool may use right now.</summary>
    ulong Now() => Cores.For(_settings, Tool, _cpus) ?? Cpus.MaskOf(_cpus);

    void Keep(Action<Dictionary<string, string>> change)
    {
        // The other thread may be reading it, so it gets a new one.
        var next = new Dictionary<string, string>(_settings.Cores);
        change(next);
        _settings.Cores = next;
        Saving.Try(_settings.Save);
        _changed();
    }

    void Choose(ulong mask)
    {
        _typed.Stop();
        var isAll = mask == Cpus.MaskOf(_cpus);
        // For all tools every CPU is no limit. For one tool it is a choice of its own, as the others may have a limit.
        Keep(c => { if (isAll && Tool == Cores.All) c.Remove(Tool); else c[Tool] = Cpus.Write(mask); });
        Fill();
    }

    void Clicked(CheckBox tile)
    {
        var mask = Cpus.MaskOf(Tiles.Where(t => t.Checked).Select(t => (Cpu)t.Tag!));
        if (mask == 0) { tile.Checked = true; Word.Text = "At least one CPU is needed."; return; }
        Choose(mask);
    }

    /// <summary>Takes what was typed, if it is right, or says what is wrong.</summary>
    public void Commit()
    {
        if (!_typed.Enabled) return;
        _typed.Stop();
        var (mask, problem) = Typed.Text.Trim() == "" ? (Cpus.MaskOf(_cpus), "") : Cpus.Read(Typed.Text, _cpus);
        if (_isWrong = problem != "") { Word.Text = problem; return; }
        Choose(mask);
    }

    /// <summary>What is chosen for a tool, in a word.</summary>
    public static string InWords(Settings settings, string tool, IReadOnlyList<Cpu> cpus) =>
        tool != Cores.All && !settings.Cores.ContainsKey(tool) ? "same as all" : Cores.For(settings, tool, cpus) is { } mask ? $"CPU {Cpus.Write(mask)}" : "any CPU";

    void Name_()
    {
        _isFilling = true;
        try
        {
            void Put(int i, string text) { if (!text.Equals(Whose.Items[i])) Whose.Items[i] = text; }
            Put(0, $"All AI tools: {InWords(_settings, Cores.All, _cpus)}");
            for (var i = 0; i < _tools.Count; i++) Put(i + 1, $"{_tools[i].Name}: {InWords(_settings, _tools[i].Id, _cpus)}");
        }
        finally { _isFilling = false; }
    }

    void Fill()
    {
        _isWrong = false;
        Name_();
        _isFilling = true;
        try
        {
            var (mask, isOwn) = (Now(), Tool == Cores.All || _settings.Cores.ContainsKey(Tool));
            (Same.Visible, Same.Checked) = (Tool != Cores.All, !isOwn);
            // Not under the fingers of somebody who types: "4," goes on.
            if (!(Typed.Focused && Cpus.Read(Typed.Text, _cpus) is { Problem: "" } read && read.Mask == mask)) Typed.Text = Cpus.Write(mask);
            foreach (var t in Tiles) { t.Checked = (mask >> ((Cpu)t.Tag!).Number & 1) != 0; t.Enabled = isOwn; Tint(t); }
            foreach (var b in Picks) b.Enabled = isOwn;
            Typed.Enabled = isOwn;
        }
        finally { _isFilling = false; }
        Tell();
    }

    static void Tint(CheckBox tile)
    {
        var accent = Look.Accent(Look.Current() != Look.Light);
        tile.FlatAppearance.CheckedBackColor = tile.BackColor = tile.Checked ? accent : SystemColors.Control;
        tile.ForeColor = tile.Checked ? accent.GetBrightness() > 0.55 ? Color.Black : Color.White : SystemColors.ControlText;
    }

    /// <summary>How many programs are held right now. Not over a word on what is wrong with the typed one.</summary>
    void Tell()
    {
        if (_typed.Enabled || _isWrong) return;
        var all = _told();
        var (held, refused) = Tool == Cores.All ? (all.Values.Sum(t => t.Held), all.Values.Sum(t => t.Refused)) : all.GetValueOrDefault(Tool);
        var text = Cores.For(_settings, Tool, _cpus) is null && held == 0 ? "No limit."
            : held == 0 ? "None of its programs runs right now. It counts as soon as one starts." : $"{held} {(held == 1 ? "program is" : "programs are")} held to {(Tool == Cores.All ? "the CPUs of their tool" : "these CPUs")} right now.";
        if (refused > 0) text += $" {refused} could not be changed, because {(refused == 1 ? "it runs" : "they run")} as administrator.";
        if (Word.Text != text) Word.Text = text;
    }
}
