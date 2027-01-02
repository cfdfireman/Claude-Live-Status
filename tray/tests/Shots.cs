using System.Drawing.Imaging;
using LiveStatus;

// Pictures of what came with 0.21, of made-up work: for a look, and for the texts.
static partial class Picture
{
    public static void New(string into)
    {
        Directory.CreateDirectory(into);
        var now = DateTimeOffset.UtcNow;
        OnScreen(() =>
        {
            void Shot(Form w, string name) { Wait(200); using var image = new Bitmap(w.Width, w.Height); w.DrawToBitmap(image, new(Point.Empty, w.Size)); image.Save(Path.Combine(into, name + ".png"), ImageFormat.Png); }
            Card[] cards =
            [
                Cards.Of("Claude", true, [
                    new("Terminal", "claude-opus-5-6", Turn.Running, now) { Folder = "shop", Id = "1", App = Apps.Terminal, Seat = new(Apps.Terminal, 1), Left = "≈ 4 min left", IsRough = true, Range = "1–12 min", Began = now.AddMinutes(-3), Subs = [new(Mark.Now, "Run the tests")] },
                    new("VS Code", "claude-opus-5-6", Turn.Asking, now.AddMinutes(-2)) { Folder = "website with a rather long name", Id = "2", App = Apps.Code, Seat = new(Apps.Code, 2) },
                    new("Desktop app", "claude-opus-5-6", Turn.Running, now) { Folder = "notes", Id = "3", App = Apps.Desktop, Done = 2, Total = 5, Pending = 2, Left = "≈ 9 min left", Began = now.AddMinutes(-6), Subs = [new(Mark.Done, "Read the files"), new(Mark.Now, "Write the summary")] },
                ], now) with { Tool = "claude" },
                Cards.Of("Codex", true, [new("Terminal", "gpt-5", Turn.Failed, now.AddMinutes(-1)) { Folder = "api", Id = "4", App = Apps.Terminal, Seat = new(Apps.Terminal, 3) }], now) with { Tool = "codex" },
            ];
            foreach (var dark in new[] { false, true })
            {
                var end = dark ? "-dark" : "-light"; Look.Use(dark ? "dark" : "light");
                using (var popup = new Popup(new()) { Opacity = 0 }) { popup.Tell(cards); popup.ShowAt(new(700, 700)); Shot(popup, "list" + end); }
                foreach (var shows in new[] { "left", "spent", "steps" })
                {
                    using var island = new Island(new() { Theme = dark ? "dark" : "light", IslandShows = shows }, null);
                    island.Tell([cards[0] with { State = State.Working, Going = "3m 12s", Steps = "2 of 5", Left = "≈ 4 min left" }]); using var image = island.Picture(96); image.Save(Path.Combine(into, $"pill-{shows}{end}.png"), ImageFormat.Png);
                }
                var joined = new Settings { HubUrl = "https://emberjar.example", HubToken = "t", Runs = true, RunTools = ["claude", "antigravity"], RunFolders = ["C:\\work\\shop"] };
                // A processor with fast and slow cores.
                Cpu[] mixed = [.. Enumerable.Range(0, 16).Select(n => new Cpu(n, n / 2, 1)), .. Enumerable.Range(16, 8).Select(n => new Cpu(n, n - 8, 0))];
                using (var window = new CoresWindow(new() { Cores = new() { ["all"] = "4-12", ["ollama"] = "0-15" } }, [("claude", "Claude"), ("codex", "Codex"), ("ollama", "Ollama")], mixed, () => new Dictionary<string, (int, int)> { ["claude"] = (5, 0) }, () => { }) { Opacity = 0 }) { window.Show(); Shot(window, "cores" + end); }
                using (var window = new SettingsWindow(joined, Tools.All(), () => { }, new Hub(joined, "t"), [], SettingsWindow.Server, []) { Opacity = 0, ShowInTaskbar = false }) { window.Show(); Shot(window, "settings-tasks" + end); }
                foreach (var page in new[] { SettingsWindow.AiTools, SettingsWindow.Floating, SettingsWindow.Looks, SettingsWindow.General })
                {
                    DocsHook.Place[] places = [Permit.Places()[0] with { Path = Path.Combine(into, "none.json"), IsThere = () => true }];
                    using var window = new SettingsWindow(new() { Island = true, Notify = true }, Tools.All(), () => { }, new Hub(new(), "t"), [], page, places) { Opacity = 0, ShowInTaskbar = false };
                    window.Tell((180, 0.37, 0.52)); window.Show(); Shot(window, "settings-" + page.Replace(" ", "") + end);
                }
                foreach (var (name, text, isWhole) in new[] { ("short", "npm run build && npm test\n\ndescription: Build the page and run its tests", true), ("long", "file_path: C:\\work\\shop\\cart.ts\n\nnew_string:\n" + string.Join("\n", Enumerable.Range(1, 40).Select(i => $"  const line{i} = {i}")), true), ("named", "title: The cart total", true) })
                {
                    var at = now;
                    using var ask = new PermitWindow(new("Claude Code", name switch { "short" => "Bash", "named" => "mcp__plugin_company-tools_project-management__create_or_update_issue_with_comment", _ => "Write" }, @"C:\work\shop", text, isWhole, new(Apps.Terminal, 1), TimeSpan.FromSeconds(110)), () => at) { Opacity = 0, ShowInTaskbar = false };
                    ask.Show(); at = now.AddSeconds(12); Wait(200); Shot(ask, $"ask-{name}{end}");
                    // As on a screen where not all of it has room.
                    if (name == "named") { All(ask).OfType<Sheet>().Single().Fit(new(0, 0, 800, 330)); Shot(ask, $"ask-small{end}"); }
                }
            }
        });
    }
}
