namespace LiveStatus;

/// <summary>Asks whether a command may run with a credential. It comes to the top but takes no key press meant for something else.</summary>
public sealed class AskWindow : Form
{
    public static TimeSpan Patience { get; set; } = TimeSpan.FromMinutes(5);
    readonly Vault _vault;
    readonly TaskCompletionSource<Verdict> _said = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly System.Windows.Forms.Timer _clock = new() { Interval = 500 };
    readonly DateTime _since = DateTime.UtcNow;
    readonly ToolTip _tips = new() { AutoPopDelay = 20_000 };
    public TextBox Command { get; }
    public TextBox Pass { get; }
    public Label Word { get; }
    public Button Once { get; }
    public Button Hour { get; }
    public Button No { get; }
    public Task<Verdict> Said => _said.Task;
    protected override bool ShowWithoutActivation => true;
    // Not by TopMost: with that a control in here would take the keyboard from another window of this app.
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= Layer.TopMost; return p; } }

    /// <summary>From any thread. Whoever asked being gone closes it.</summary>
    public static Task<Verdict> Ask(Control ui, Wish wish, Vault vault, CancellationToken stop)
    {
        var made = new TaskCompletionSource<Task<Verdict>>(TaskCreationOptions.RunContinuationsAsynchronously);
        ui.BeginInvoke(() =>
        {
            var window = new AskWindow(wish, vault);
            var gone = stop.Register(() => { try { window.BeginInvoke(window.Close); } catch (InvalidOperationException) { } });
            window.FormClosed += (_, _) => { gone.Dispose(); window.Dispose(); };
            window.Show();
            if (stop.IsCancellationRequested) window.Close();
            made.SetResult(window.Said);
        });
        return made.Task.Unwrap();
    }

    public AskWindow(Wish wish, Vault vault)
    {
        _vault = vault;
        var names = string.Join(" and ", wish.With.Select(c => c.Name));
        Text = "Emberjar: may this use a credential?";
        AutoScaleDimensions = new(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        (FormBorderStyle, ShowIcon, MinimizeBox, MaximizeBox) = (FormBorderStyle.FixedDialog, false, false, false);
        Font = new Font("Segoe UI", 9.75f);
        (AutoSize, AutoSizeMode, StartPosition) = (true, AutoSizeMode.GrowAndShrink, FormStartPosition.CenterScreen);
        var all = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Padding = new(20, 16, 20, 16) };
        Label Say(string text, float size = 0, FontStyle style = FontStyle.Regular) { var l = new Label { Text = Wish.Plain(text), AutoSize = true, MaximumSize = new(560, 0), Margin = new(0, 0, 0, 8), UseMnemonic = false }; if (size > 0 || style != 0) l.Font = new Font("Segoe UI", size > 0 ? size : 9.75f, style); all.Controls.Add(l); return l; }
        Say($"{wish.By} wants to use {names}", 13, FontStyle.Bold);
        // A long one would push the buttons off the screen.
        if (wish.Why.Length <= 400) Say(wish.Why == "" ? "It gave no reason." : $"Its reason: {wish.Why}");
        else
        {
            Say("Its reason:");
            all.Controls.Add(new TextBox { Text = Wish.Plain(wish.Why), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Size = new(560, 78), Margin = new(0, 0, 0, 10), AccessibleName = "Its reason", TabStop = false });
        }
        Say("This command would run, with the credential:");
        Command = new() { Text = Wish.Plain(wish.Command), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Size = new(560, 78), Font = new Font("Consolas", 10), Margin = new(0, 0, 0, 10), AccessibleName = "The command", TabStop = false };
        all.Controls.Add(Command);
        Say($"Program: {wish.Program}").Margin = new(0);
        Say($"In: {wish.Folder}").Margin = new(0);
        Say($"Called by: {(wish.Above.Length > 1 ? string.Join(", from ", wish.Above.Skip(1)) : "a program that has ended")}");
        if (wish.Input == Input.Some) Say("It is also given something to read, which is not shown here and can change what it does. Say no if you don't know what that is.", 0, FontStyle.Bold);
        else if (wish.Input == Input.Open) Say("It can also be given something to read while it runs.");
        if (wish.IsOpenEnded) Say("This program runs whatever the command or a file says, so it could also pass the credential on. Read the command, and say no if you don't understand it.", 0, FontStyle.Bold);
        Say("Passphrase of this PC");
        Pass = new() { UseSystemPasswordChar = true, Width = 300, Margin = new(0, 0, 0, 4), AccessibleName = "Passphrase of this PC", MaxLength = 500 };
        all.Controls.Add(Pass);
        Word = Say("");
        Once = new() { Text = "Once" }; Hour = new() { Text = "For an hour" }; No = new() { Text = "No" };
        var row = new FlowLayoutPanel { AutoSize = true, Margin = new(0, 4, 0, 0) };
        foreach (var b in new[] { Once, Hour, No }) { (b.AutoSize, b.MinimumSize, b.Margin) = (true, new(100, 32), new(0, 0, 8, 0)); row.Controls.Add(b); }
        // For an hour only what the person has seen all of.
        Hour.Visible = wish.Input != Input.Some;
        all.Controls.Add(row);
        _tips.SetToolTip(Once, "Runs this command once, with the credential.");
        _tips.SetToolTip(Hour, "Runs it, and again without asking for an hour: only this very command in this folder. Locking Windows ends it.");
        _tips.SetToolTip(No, "The command does not run.");
        _tips.SetToolTip(Pass, "The one you chose for the vault on this PC.");
        Once.Click += (_, _) => Yes(false);
        Hour.Click += (_, _) => Yes(true);
        No.Click += (_, _) => Close();
        (AcceptButton, CancelButton) = (Once, No);
        Controls.Add(all);
        _clock.Tick += (_, _) => { if (DateTime.UtcNow - _since >= Patience) { _said.TrySetResult(new(null, false, true)); Close(); } };
        _clock.Start();
        FormClosed += (_, _) => { _clock.Dispose(); _tips.Dispose(); _said.TrySetResult(new(null)); };
    }

    async void Yes(bool isHour)
    {
        if (Pass.Text == "") { Word.Text = "Type the passphrase of this PC."; Pass.Focus(); return; }
        Once.Enabled = Hour.Enabled = false;
        var pass = Pass.Text;
        try
        {
            var key = await Task.Run(() => _vault.Unlock(pass));
            _said.TrySetResult(new(key, isHour));
            Close();
        }
        catch (VaultProblem e) { if (IsDisposed) return; Word.Text = e.Message; Once.Enabled = Hour.Enabled = true; Pass.Clear(); Pass.Focus(); }
    }
}
