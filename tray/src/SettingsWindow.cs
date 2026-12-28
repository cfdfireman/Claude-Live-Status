namespace LiveStatus;

/// <summary>Which tools and programs to watch, the island and the rest. Every change counts at once.</summary>
public sealed class SettingsWindow : Form
{
    readonly Settings _settings;
    readonly Action _changed;

    public SettingsWindow(Settings settings, IReadOnlyList<Provider> providers, Action changed)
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
            on => settings.OffTools = Settings.With(settings.OffTools, p.Id, on))));

        Head(all, "Apps they run in", "Sessions in an app that is off are not shown. Android Studio: its agents such\nas Claude and Codex count, its built-in Gemini cannot be seen.");
        Grid(all, Apps.All.Select(a => Box(a.Name, !settings.OffApps.Contains(a.Id), on => settings.OffApps = Settings.With(settings.OffApps, a.Id, on))));

        Head(all, "Floating island", "Drag it anywhere. Click it for details.");
        var hides = Box("Hide it while nothing is working", settings.IslandHides, on => settings.IslandHides = on);
        hides.Enabled = settings.Island;
        Grid(all, [Box("Show it on the desktop", settings.Island, on => { settings.Island = on; hides.Enabled = on; }), hides]);

        Head(all, "Cursor", "Adds two hooks to Cursor's own hooks.json, for the model and the exact start and end.\nSwitch it off before you remove this app.");
        var cursor = Box("Exact status by hooks", CursorHooks.AreOn(CursorSource.DefaultHome()), on => CursorHooks.Set(CursorSource.DefaultHome(), on, Environment.ProcessPath!));
        cursor.Enabled = Directory.Exists(CursorSource.DefaultHome());
        Grid(all, [cursor]);

        Head(all, "General", $"Version {Updater.Current}. To update, it asks GitHub for a newer one every six hours.");
        Grid(all, [Box("Notify me when done or needed", settings.Notify, on => settings.Notify = on),
            Box("Start with Windows", Settings.StartsWithWindows, on => Settings.StartsWithWindows = on),
            Box("Update automatically", settings.AutoUpdate, on => settings.AutoUpdate = on),
            Box("Show the little figures", settings.Figures, on => Figures.AreOn = settings.Figures = on)]);

        var often = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 60, Margin = new(0, 2, 0, 0), AccessibleName = "Animation updates per second" };
        often.Items.AddRange([.. Enumerable.Range(1, 5).Cast<object>()]);
        often.SelectedItem = settings.Refresh;
        often.SelectedIndexChanged += (_, _) => { Saving.Try(() => { settings.Refresh = (int)often.SelectedItem!; settings.Save(); }); _changed(); };
        Grid(all, [new Label { Text = "Animation updates per second", AutoSize = true, Margin = new(0, 6, 12, 3) }, often]);

        var close = new Button { Text = "Close", AutoSize = true, Anchor = AnchorStyles.Right, Margin = new(0, 16, 0, 0), MinimumSize = new(88, 30) };
        close.Click += (_, _) => Close();
        all.Controls.Add(close);
    }

    CheckBox Box(string text, bool isOn, Action<bool> set)
    {
        var box = new CheckBox { Text = text, Checked = isOn, AutoSize = true, MinimumSize = new(232, 0), Margin = new(0, 3, 12, 3) };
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
    public static void Try(Action act)
    {
        try { act(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        { MessageBox.Show($"That could not be saved: {e.Message}", "Live status"); }
    }
}
