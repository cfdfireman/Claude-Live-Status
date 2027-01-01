namespace LiveStatus;

/// <summary>The vault on this PC: start it, get in, and look after the credentials. What is opened here closes with the window.</summary>
public sealed class VaultWindow : Form
{
    readonly Vault _vault;
    readonly Action _changed;
    readonly TableLayoutPanel _page = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Padding = new(20, 16, 20, 16) };
    readonly System.Windows.Forms.Timer _clock = new() { Interval = 3000 };
    readonly ToolTip _tips = new() { AutoPopDelay = 20_000 };
    Label _word = new();
    byte[]? _key;
    string _joining = "", _code = "";
    VaultState? _now;
    /// <summary>For questions that need a yes.</summary>
    public Func<string, bool> Sure;
    public string Word => _word.Text;
    public bool IsBusy { get; private set; }
    /// <summary>The recovery code is there to be written down, and is not shown again.</summary>
    public bool IsShowingCode { get; private set; }

    public VaultWindow(Vault vault, Action? changed = null)
    {
        (_vault, _changed) = (vault, changed ?? (() => { }));
        Sure = text => MessageBox.Show(this, text, "Vault", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        Text = "Vault";
        AutoScaleDimensions = new(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        (ShowIcon, MaximizeBox, MinimizeBox, FormBorderStyle, StartPosition) = (false, false, false, FormBorderStyle.FixedDialog, FormStartPosition.CenterScreen);
        Font = new Font("Segoe UI", 9.75f);
        (AutoSize, AutoSizeMode, KeyPreview) = (true, AutoSizeMode.GrowAndShrink, true);
        Controls.Add(_page);
        _clock.Tick += async (_, _) => { if (!IsBusy && _vault.IsAsking) try { if (await _vault.IsLetIn() && !IsDisposed) LetIn(); } catch (VaultProblem) { } };
        FormClosed += (_, _) => { _clock.Dispose(); _tips.Dispose(); Lock(); };
        Load += (_, _) => Look();
    }
    /// <summary>Forgets the key. Also when Windows is locked.</summary>
    public void Lock() { if (_key is not null) Array.Clear(_key); _key = null; _joining = _code = ""; }

    // --- parts of a page ---
    // A page is made once the window has its scaling, so what has a size of its own is made for that.
    int P(int n) => Painter.Px(n, DeviceDpi);
    /// <summary>A code is there to be written down: all of it has to be seen, whatever the scaling.</summary>
    TextBox Code(string code, string about, int size)
    {
        var box = new TextBox { Name = "code", Text = code, ReadOnly = true, Font = new Font("Consolas", size, FontStyle.Bold), AccessibleName = about, Margin = new(0, P(4), 0, P(8)), TextAlign = HorizontalAlignment.Center };
        _page.Controls.Add(box);
        box.Width = TextRenderer.MeasureText(code, box.Font).Width + P(28);
        return box;
    }
    void Page(string title, string about)
    {
        _clock.Stop();
        // Enter would else press a button of the page before.
        (AcceptButton, IsShowingCode) = (null, false);
        _page.SuspendLayout();
        foreach (var old in _page.Controls.Cast<Control>().ToArray()) old.Dispose();
        Say(title).Font = new Font("Segoe UI", 13, FontStyle.Bold);
        if (about != "") Say(about);
    }
    void Done() { _word = Say(""); _word.Name = "word"; _word.AccessibleRole = AccessibleRole.Alert; _page.ResumeLayout(); }
    Label Say(string text) { var l = new Label { Text = text, AutoSize = true, MaximumSize = new(P(540), 0), Margin = new(0, 0, 0, P(8)), UseMnemonic = false }; _page.Controls.Add(l); return l; }
    TextBox Field(string name, string label, string tip, bool isSecret = false, string value = "", int high = 0)
    {
        Say(label).Margin = new(0, 4, 0, 2);
        var box = new TextBox { Name = name, Text = value, Width = P(high > 0 ? 540 : 340), UseSystemPasswordChar = isSecret && high == 0, AccessibleName = label, Margin = new(0, 0, 0, 6), MaxLength = 60_000 };
        if (high > 0) (box.Multiline, box.Height, box.ScrollBars, box.AcceptsReturn) = (true, P(high), ScrollBars.Vertical, true);
        _tips.SetToolTip(box, tip);
        _page.Controls.Add(box);
        return box;
    }
    Button Press(FlowLayoutPanel row, string name, string text, string tip, Func<Task> act)
    {
        var b = new Button { Name = name, Text = text, AutoSize = true, MinimumSize = new(P(96), P(32)), Margin = new(0, 0, P(8), P(6)) };
        _tips.SetToolTip(b, tip);
        b.Click += (_, _) => Do(act);
        row.Controls.Add(b);
        return b;
    }
    FlowLayoutPanel Row() { var row = new FlowLayoutPanel { AutoSize = true, MaximumSize = new(P(560), 0), Margin = new(0, P(6), 0, 0) }; _page.Controls.Add(row); return row; }

    async void Do(Func<Task> act)
    {
        if (IsBusy) return;
        (IsBusy, UseWaitCursor, _word.Text) = (true, true, "One moment...");
        try { await act(); if (!IsDisposed && _word.Text == "One moment...") _word.Text = ""; }
        catch (VaultProblem e) { if (!IsDisposed) _word.Text = e.Message; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (!IsDisposed) _word.Text = $"That could not be written: {e.Message}"; }
        finally { (IsBusy, UseWaitCursor) = (false, false); }
    }
    static void Twice(TextBox a, TextBox b) { if (a.Text != b.Text) throw new VaultProblem("The two are not the same. Type it again."); }

    // --- pages ---
    void Look() { Page("Vault", "Asking your server..."); Done(); Do(Again); }
    async Task Again()
    {
        try { _now = await _vault.Look(); }
        catch (VaultProblem e)
        {
            if (IsDisposed) return;
            Page("Vault", e.Message);
            Press(Row(), "again", "Try again", "Asks your server once more.", Again);
            Done();
            return;
        }
        if (IsDisposed) return;
        if (_now is null) Start();
        else if (_vault.IsAsking) Waiting();
        else if (!_vault.IsIn) GetIn();
        else if (_now.Items.Length > 0 && _now.Items[0].Box == "") GetIn("This PC was taken out of the vault.");
        else if (_key is null) Locked();
        else Open();
    }

    void Start()
    {
        Page("Start a vault", "Keep tokens and keys here that your AI tools and scripts may use, each time with your permission, without ever seeing them.\n\nThey are locked on this PC before they go to your server. It can't open them. For tokens you can replace, not for your bank, email or main passwords.");
        var a = Field("pass", "Passphrase for this PC", "You type it each time something wants to use a credential. At least 10 characters: a few words are easy to remember.", true);
        var b = Field("pass2", "The same again", "So that a typing mistake does not lock you out.", true);
        var c = Field("master", "Master password (optional)", "A second way back in, beside the recovery code you get next. At least 16 characters, and not the passphrase above.", true);
        var d = Field("master2", "The same again", "So that a typing mistake does not lock you out.", true);
        Press(Row(), "create", "Start the vault", "Makes the key on this PC and shows you the recovery code.", async () =>
        {
            Twice(a, b); Twice(c, d);
            if (c.Text != "" && c.Text.Trim().Length < Locks.ShortestMaster) throw new VaultProblem($"The master password needs at least {Locks.ShortestMaster} characters.");
            if (c.Text != "" && c.Text == a.Text) throw new VaultProblem("Choose another master password than the passphrase of this PC.");
            var (pass, master) = (a.Text, c.Text);
            var code = await Task.Run(() => _vault.Create(pass));
            _changed();
            _key = await Task.Run(() => _vault.Unlock(pass));
            var not = "";
            if (master != "") try { await _vault.SetMaster(_key, master); } catch (VaultProblem e) { not = $"The master password was not set: {e.Message}"; }
            Code(code, not);
        });
        Done();
    }

    void Code(string code, string not = "")
    {
        Page("Your recovery code", "With this code you get back to your credentials after a new Windows, on a new PC, or with your passphrase forgotten. It is shown only now. Write it down or keep it in a password manager, not only on this PC.");
        Code(code, "Recovery code", 13);
        IsShowingCode = true;
        var had = new CheckBox { Name = "had", Text = "I have written it down", AutoSize = true };
        _tips.SetToolTip(had, "Without this code and without a master password, nobody can open the vault again once all its PCs are gone.");
        _page.Controls.Add(had);
        var row = Row();
        Press(row, "print", "Save as a file...", "For a USB stick or a printer. Whoever has the file and can reach your server can open the vault.", () =>
        {
            using var ask = new SaveFileDialog { FileName = "Emberjar recovery code.txt", Filter = "Text|*.txt" };
            if (ask.ShowDialog(this) == DialogResult.OK) File.WriteAllText(ask.FileName, $"Emberjar recovery code\r\n\r\n{code}\r\n\r\nIn the tray app: Vault, then \"Get back in\". Keep it away from other people.\r\n");
            return Task.CompletedTask;
        });
        var next = Press(row, "next", "Go on", "To your credentials.", Again);
        next.Enabled = false;
        had.CheckedChanged += (_, _) => next.Enabled = had.Checked;
        Done();
        _word.Text = not;
    }

    void GetIn(string first = "")
    {
        Page("Get into the vault", $"{(first == "" ? "" : first + "\n\n")}There is a vault on your server, and this PC is not in it.");
        var a = Field("pass", "Choose a passphrase for this PC", "You type it each time something wants to use a credential. At least 10 characters.", true);
        var b = Field("pass2", "The same again", "So that a typing mistake does not lock you out.", true);
        Say("With another PC that is in the vault: this PC shows a code, which you type there.").Margin = new(0, 12, 0, 4);
        Press(Row(), "join", "Show a code", "Your other PC then lets this one in. The code never goes over your server.", async () => { Twice(a, b); var pass = a.Text; _code = await Task.Run(() => _vault.Join(pass)); _joining = pass; Waiting(); });
        var way = Field("way", "Or with your recovery code or master password", "After a new Windows, or when no other PC is in the vault.", true);
        way.Parent!.Controls[way.Parent.Controls.IndexOf(way) - 1].Margin = new(0, 16, 0, 2);
        Press(Row(), "restore", "Get back in", "Opens the vault here with it.", async () =>
        {
            Twice(a, b);
            var (typed, pass) = (way.Text, a.Text);
            await Task.Run(() => _vault.Restore(typed, pass));
            _changed();
            _key = await Task.Run(() => _vault.Unlock(pass));
            await Again();
        });
        Done();
    }

    void Waiting()
    {
        Page("Let this PC in", _code == "" ? "This PC has asked to be let in, but its code is no longer shown. If you did not type it on the other PC yet, start again."
            : "On a PC that is in the vault, right-click the tray icon, choose Vault, unlock, press \"Let another PC in\" and type this code. It counts for an hour.");
        if (_code != "") Code(_code, "Code for the other PC", 15);
        Press(Row(), "anew", "Start again", "Takes the question back.", async () => { await _vault.Leave(); Lock(); await Again(); });
        Done();
        _word.Text = "Waiting for the other PC...";
        _clock.Start();
    }
    void LetIn()
    {
        if (_joining != "") { var pass = _joining; Do(async () => { await Task.Run(() => _vault.Finish(pass)); await In(pass); }); return; }
        Page("This PC was let in", "Type the passphrase you chose for it.");
        var a = Field("pass", "Passphrase of this PC", "The one you chose when you asked to be let in.", true);
        Press(Row(), "finish", "Go on", "Opens the vault here.", async () => { var pass = a.Text; await Task.Run(() => _vault.Finish(pass)); await In(pass); });
        Done();
    }
    async Task In(string pass) { _changed(); (_joining, _code) = ("", ""); _key = await Task.Run(() => _vault.Unlock(pass)); await Again(); }

    void Locked()
    {
        var n = _now!.Items.Length;
        Page("Unlock your credentials", n == 0 ? "" : $"{n} credential{(n == 1 ? "" : "s")}: {string.Join(", ", _now.Items.Select(c => c.Name))}");
        var a = Field("pass", "Passphrase of this PC", "The one you chose for the vault on this PC.", true);
        var row = Row();
        AcceptButton = Press(row, "unlock", "Unlock", "Until you close this window.", async () => { var pass = a.Text; _key = await Task.Run(() => _vault.Unlock(pass)); await Again(); });
        Press(row, "forgot", "Forgot it", "With your recovery code or master password you choose another one.", () => { GetIn("Get back in with your recovery code or master password, and choose another passphrase."); return Task.CompletedTask; });
        Done();
    }

    void Open()
    {
        var now = _now!;
        Page("Your credentials", "Your AI tools see the names and what each is for, never the credential. To use one, they run: emberjar run --with <name> -- <command>. You are asked each time.");
        var list = new ListView { Name = "list", View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, Size = new(P(540), P(170)), Margin = new(0, 0, 0, 4), AccessibleName = "Credentials in the vault" };
        list.Columns.Add("Name", P(150)); list.Columns.Add("What for", P(210)); list.Columns.Add("Only for", P(155));
        foreach (var c in now.Items) list.Items.Add(new ListViewItem([c.Name, c.About, c.Only.Length == 0 ? "any command" : string.Join(", ", c.Only)]) { Tag = c });
        _page.Controls.Add(list);
        Credential Chosen() => list.SelectedItems.Count == 1 ? (Credential)list.SelectedItems[0].Tag! : throw new VaultProblem("Choose one in the list first.");
        var row = Row();
        Press(row, "add", "Add...", "A token, key or password.", () => { Edit(null); return Task.CompletedTask; });
        Press(row, "edit", "Change...", "Its name, rules or value.", () => { Edit(Chosen()); return Task.CompletedTask; });
        Press(row, "remove", "Remove", "Deletes it for all your PCs.", async () => { var c = Chosen(); if (!Sure($"Delete {c.Name} for all your PCs? This can't be undone. It still works wherever you got it: take it back there too.")) return; await _vault.Drop(c.Id); await Again(); });
        list.DoubleClick += (_, _) => { if (list.SelectedItems.Count == 1) Edit(Chosen()); };
        Say($"PCs in the vault: {string.Join(", ", now.Devices.Where(d => d.IsIn).Select(d => d.Name + (d.Id == _vault.Device ? " (this one)" : "")))}. Master password: {(now.HasMaster ? "set" : "none")}.").Margin = new(0, 12, 0, 0);
        var more = Row();
        Press(more, "let", "Let another PC in...", "Type the code that the other PC shows.", () => { Let(); return Task.CompletedTask; });
        Press(more, "ways", "Ways back in...", "A new recovery code, and the master password.", () => { Ways(); return Task.CompletedTask; });
        Press(more, "change", "Change passphrase...", "Only the one of this PC.", () => { Change(); return Task.CompletedTask; });
        Press(more, "leave", "Take this PC out", "Forgets the vault here. The credentials stay for your other PCs.", async () =>
        {
            var isLast = now.Devices.Count(d => d.IsIn) == 1;
            if (!Sure(isLast ? "This is the only PC in the vault. Without your recovery code or master password, nobody can open it again. Take this PC out?" : "Take this PC out of the vault? The credentials stay for your other PCs.")) return;
            await _vault.Leave(); Lock(); _changed(); await Again();
        });
        Done();
    }

    void Edit(Credential? c)
    {
        Page(c is null ? "Add a credential" : $"Change {c.Name}", "");
        var name = Field("name", "Name", "What your AI tools call it by. Small letters, digits, dots and dashes.", false, c?.Name ?? "");
        var about = Field("about", "What it is for", "Your AI tools read this, so that they know when to ask for it. Don't put the credential here.", false, c?.About ?? "");
        var env = Field("env", "Environment variable", "Where the program looks for it, for example GITHUB_TOKEN for gh. Its documentation tells.", false, c?.Env ?? "");
        name.TextChanged += (_, _) => { if (!env.Modified && c is null) env.Text = name.Text.ToUpperInvariant().Replace('-', '_').Replace('.', '_'); };
        var value = Field("value", c is null ? "The credential itself" : "The credential itself (leave empty to keep it)", "It is locked on this PC. At least 8 characters.", true);
        var only = Field("only", "Only for commands that begin with (one on each line, empty for any)", "For example: gh release. Anything else is refused without asking you. A narrow rule is the best protection.", false, string.Join("\r\n", c?.Only ?? []), 64);
        var row = Row();
        AcceptButton = Press(row, "save", "Save", "Locks it and sends it to your server.", async () =>
        {
            var next = new Credential(c?.Id ?? "", name.Text.Trim(), about.Text.Trim(), env.Text.Trim(), [.. only.Lines.Select(l => l.Trim()).Where(l => l != "").Distinct()], 0);
            if (Problem(next, c is null || value.Text != "" ? value.Text : null) is { } not) throw new VaultProblem(not);
            await _vault.Put(_key!, next, value.Text != "" ? value.Text : _vault.Open(_key!, c!));
            await Again();
        });
        Press(row, "back", "Cancel", "Back to the list.", Again);
        Done();
    }
    /// <summary>What does not fit, before the hub is asked. These variables would change what a program does rather than hand it something.</summary>
    public static string? Problem(Credential c, string? value) =>
        !System.Text.RegularExpressions.Regex.IsMatch(c.Name, "^[a-z0-9][a-z0-9._-]{0,59}$") ? "A name has small letters, digits, dots and dashes."
        : !System.Text.RegularExpressions.Regex.IsMatch(c.Env, "^[A-Za-z_][A-Za-z0-9_]{0,59}$") ? "An environment variable has letters, digits and underscores, and begins with no digit."
        : c.Env.ToUpperInvariant() is "PATH" or "PATHEXT" or "COMSPEC" or "SYSTEMROOT" or "WINDIR" or "TEMP" or "TMP" or "USERPROFILE" or "APPDATA" or "LOCALAPPDATA" or "NODE_OPTIONS" or "PYTHONPATH" ? $"Windows or programs need {c.Env} for something else. Choose another variable."
        : c.About.Length > 200 || c.Only.Length > 20 || c.Only.Any(o => o.Length > 200) ? "That is too long."
        : value is null ? null
        : value.Length < Redactor.Shortest ? $"A credential needs at least {Redactor.Shortest} characters. A shorter one could not be hidden in what a program prints."
        : value.Contains('\0') || System.Text.Encoding.UTF8.GetByteCount(value) > 30_000 ? "That is too long."
        : c.About.Contains(value) || c.Name.Contains(value) || c.Only.Any(o => o.Contains(value)) ? "The credential itself stands in a field that your AI tools can read. Take it out there." : null;

    void Let()
    {
        Page("Let another PC in", "On the other PC: right-click the tray icon, choose Vault and press \"Show a code\". Type that code here. Only let in a PC that is in front of you or that you trust as this one.");
        var code = Field("code", "The code on the other PC", "Four groups of four.");
        var row = Row();
        AcceptButton = Press(row, "ok", "Let it in", "That PC can then use all credentials, with its own passphrase.", async () => { var typed = code.Text; var pc = await Task.Run(() => _vault.Let(_key!, typed)); await Again(); _word.Text = $"{pc} is in the vault now."; });
        Press(row, "back", "Cancel", "Back to the list.", Again);
        Done();
    }

    void Ways()
    {
        Page("Ways back in", "For a new Windows, a new PC or a forgotten passphrase. Each of these opens the vault, so keep them safe. Your server allows only 5 wrong tries in 10 minutes.");
        Say("Recovery code: it is not shown again, but you can make another one. The old one then stops working.");
        Press(Row(), "newcode", "New recovery code", "Shows a new code. The old one stops working.", async () => { if (Sure("Make a new recovery code? The old one stops working.")) Code(await _vault.NewCode(_key!)); });
        var a = Field("master", _now!.HasMaster ? "Another master password" : "Set a master password", "At least 16 characters. Five or six random words are good. Someone who steals your server could try to guess it, so don't use one from elsewhere.", true);
        var b = Field("master2", "The same again", "So that a typing mistake does not lock you out.", true);
        var row = Row();
        Press(row, "setmaster", "Set it", "Takes some seconds: each guess at it is made slow on purpose.", async () => { Twice(a, b); if (a.Text == "") throw new VaultProblem("Type a master password."); await _vault.SetMaster(_key!, a.Text); await Again(); _word.Text = "The master password is set."; });
        if (_now.HasMaster) Press(row, "nomaster", "Take it away", "Only the recovery code and your PCs open the vault then.", async () => { if (!Sure("Take the master password away?")) return; await _vault.SetMaster(_key!, ""); await Again(); });
        Press(row, "back", "Back", "Back to the list.", Again);
        Done();
    }

    void Change()
    {
        Page("Change the passphrase of this PC", "Your other PCs keep theirs.");
        var old = Field("old", "The one now", "The passphrase you use here at the moment.", true);
        var (a, b) = (Field("pass", "The new one", "At least 10 characters.", true), Field("pass2", "The same again", "So that a typing mistake does not lock you out.", true));
        var row = Row();
        Press(row, "ok", "Change it", "Counts from now on.", async () => { Twice(a, b); var (was, next) = (old.Text, a.Text); await Task.Run(() => _vault.Change(was, next)); await Again(); _word.Text = "The passphrase is changed."; });
        Press(row, "back", "Cancel", "Back to the list.", Again);
        Done();
    }
}
