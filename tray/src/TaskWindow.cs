namespace LiveStatus;

/// <summary>What was allowed for an hour: one tool in one project. Locking Windows ends it.</summary>
public sealed class Hours(Func<DateTimeOffset>? clock = null)
{
    readonly Dictionary<(string, string), DateTimeOffset> _until = [];
    DateTimeOffset Now => clock?.Invoke() ?? DateTimeOffset.UtcNow;
    public void Allow(Order o) { lock (_until) _until[(o.Is.Tool, o.Folder)] = Now + TimeSpan.FromHours(1); }
    public bool Has(Order o) { lock (_until) return _until.TryGetValue((o.Is.Tool, o.Folder), out var end) && end > Now; }
    public void Forget() { lock (_until) _until.Clear(); }
}

/// <summary>Asks whether an AI tool may be started on a task, with all that it would be told. It comes to the top but takes no key press meant for something else.</summary>
public sealed class TaskWindow : Form
{
    readonly TaskCompletionSource<Leave> _said = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly ToolTip _tips = new() { AutoPopDelay = 20_000 };
    public TextBox What { get; }
    public Button Once { get; } = new() { Text = "Once" };
    public Button Hour { get; } = new() { Text = "For an hour" };
    public Button No { get; } = new() { Text = "No" };
    public Task<Leave> Said => _said.Task;
    protected override bool ShowWithoutActivation => true;
    // Not by TopMost: with that a control in here would take the keyboard from another window of this app.
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= Layer.TopMost; return p; } }

    /// <summary>From any thread. When the hub no longer wants it, the window closes.</summary>
    public static Task<Leave> Ask(Control ui, Order order, Hours hours, CancellationToken stop)
    {
        if (hours.Has(order)) return Task.FromResult(new Leave("within an hour that was allowed"));
        var made = new TaskCompletionSource<Task<Leave>>(TaskCreationOptions.RunContinuationsAsynchronously);
        ui.BeginInvoke(() =>
        {
            var window = new TaskWindow(order, hours);
            var gone = stop.Register(() => { try { window.BeginInvoke(window.Close); } catch (InvalidOperationException) { } });
            window.FormClosed += (_, _) => { gone.Dispose(); window.Dispose(); };
            window.Show();
            if (stop.IsCancellationRequested) window.Close();
            made.SetResult(window.Said);
        });
        return made.Task.Unwrap();
    }

    public TaskWindow(Order order, Hours hours)
    {
        Text = "Emberjar: may this be started?";
        AutoScaleDimensions = new(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        (FormBorderStyle, ShowIcon, MinimizeBox, MaximizeBox) = (FormBorderStyle.FixedDialog, false, false, false);
        Font = new Font("Segoe UI", 9.75f);
        (AutoSize, AutoSizeMode, StartPosition) = (true, AutoSizeMode.GrowAndShrink, FormStartPosition.CenterScreen);
        var isDark = Look.Current() != Look.Light;
        var all = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Padding = new(20, 16, 20, 16) };
        void Say(string text, float size = 0) { var l = new Label { Text = Wish.Plain(text), AutoSize = true, MaximumSize = new(600, 0), Margin = new(0, 0, 0, 8), UseMnemonic = false }; if (size > 0) l.Font = new Font("Segoe UI", size, FontStyle.Bold); all.Controls.Add(l); }
        var banner = new Panel { Size = new(600, 44), Margin = new(0, 0, 0, 10), BackColor = isDark ? Color.FromArgb(46, 30, 38) : Color.FromArgb(250, 236, 232), Padding = new(12, 8, 12, 8) };
        banner.Controls.Add(new Panel { Dock = DockStyle.Left, Width = 4, BackColor = Look.Accent(isDark) });
        banner.Controls.Add(new Label { Text = Wish.Plain($"EMBERJAR TASK  ·  Start {order.Name}?"), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new(10, 0, 0, 0), Font = new Font("Segoe UI Semibold", 11.5f), UseMnemonic = false });
        all.Controls.Add(banner);
        Say(order.Is.Title, 11);
        Say($"In a copy of {order.Folder}, on a branch of its own. It may change files in that copy without asking. Your folder stays as it is, and nothing is merged.");
        if (order.Unsaved > 0)
        {
            var warn = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MaximumSize = new(600, 0), Margin = new(0, 0, 0, 8), BackColor = isDark ? Color.FromArgb(56, 42, 24) : Color.FromArgb(253, 242, 220), Padding = new(10, 6, 10, 6) };
            warn.Controls.Add(new Label { Text = Wish.Plain($"{order.Unsaved} changed {(order.Unsaved == 1 ? "file" : "files")} in your folder {(order.Unsaved == 1 ? "is" : "are")} not committed. The tool will not see {(order.Unsaved == 1 ? "it" : "them")}."), AutoSize = true, MaximumSize = new(576, 0), UseMnemonic = false });
            all.Controls.Add(warn);
        }
        Say("This is all that it will be told. Read it: an AI tool wrote it, and it will be followed.");
        // Each line by itself, so that nothing hides in signs that can't be seen.
        What = new() { Text = string.Join("\r\n", order.Is.Text.ReplaceLineEndings("\n").Split('\n').Select(Wish.Plain)), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Size = new(600, 260), Margin = new(0, 0, 0, 10), AccessibleName = "What the tool is told", TabStop = false };
        all.Controls.Add(What);
        var row = new FlowLayoutPanel { AutoSize = true, Margin = new(0, 4, 0, 0) };
        foreach (var b in new[] { Once, Hour, No }) { (b.AutoSize, b.MinimumSize, b.Margin) = (true, new(100, 32), new(0, 0, 8, 0)); row.Controls.Add(b); }
        Once.FlatStyle = FlatStyle.Flat;
        Once.FlatAppearance.BorderColor = Look.Accent(isDark);
        Once.FlatAppearance.BorderSize = 1;
        all.Controls.Add(row);
        _tips.SetToolTip(Once, "Starts it on this task.");
        _tips.SetToolTip(Hour, "Starts it, and for an hour this tool also on other tasks of this project, without asking. Locking Windows ends that.");
        _tips.SetToolTip(No, "Nothing is started. The task stays free.");
        Once.Click += (_, _) => { _said.TrySetResult(new("once, at this computer")); Close(); };
        Hour.Click += (_, _) => { hours.Allow(order); _said.TrySetResult(new("for an hour, at this computer")); Close(); };
        No.Click += (_, _) => Close();
        CancelButton = No;
        Controls.Add(all);
        // A key pressed for something else starts nothing.
        ActiveControl = No;
        FormClosed += (_, _) => { _tips.Dispose(); _said.TrySetResult(new(null)); };
    }
}
