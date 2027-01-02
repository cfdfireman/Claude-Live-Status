using System.Text.Json.Nodes;
// dotnet run --project tray/tests               runs the tests, on made-up files in a temporary folder
// dotnet run --project tray/tests -- live       says what is found on this computer, once
// dotnet run --project tray/tests -- picture x  draws the popup and the icons, with example data, into folder x
// dotnet run --project tray/tests -- watch codex 60  tells each change of one tool for 60 seconds
// dotnet run --project tray/tests -- desktop x  shows the real island for some seconds, clicks it and measures it
// dotnet run --project tray/tests -- pinned x   shows the island on the real taskbar and opened by it, pictures into folder x
// dotnet run --project tray/tests -- vault x <hub> <key> <pipe> 60  a vault on a real hub, with the real windows; says yes to what emberjar asks for 60 seconds
// dotnet run --project tray/tests -- settings x <hub> <code>  pairs with a real hub in the real settings window, pictures into folder x
using System.Drawing.Imaging;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LiveStatus;

// Whatever is tried here, one's own settings stay as they are.
Environment.SetEnvironmentVariable("LIVE_STATUS_SETTINGS", Path.Combine(Path.GetTempPath(), $"live-status-tests-{Environment.ProcessId}", "own", "settings.json"));
if (args is ["live", ..])
{
    Console.OutputEncoding = Encoding.UTF8;
    var now = DateTimeOffset.UtcNow;
    foreach (var c in new Watcher(Tools.All(), new()).Look(now))
    {
        Console.WriteLine($"{c.Name,-7} {c.State,-8} {c.Main} | {c.Source} | {c.Word} | {Cards.Ago(c.LastAt, now)}");
        foreach (var s in c.Subs) Console.WriteLine($"{new string(' ', 10 + 2 * s.Depth)}{s.Sign} {s.Text}  [{s.Time}] [{s.Due}] {s.Crew?.Left}");
    }
    return 0;
}
if (args is ["watch", var id, var secs])
{
    Console.OutputEncoding = Encoding.UTF8;
    var tool = Tools.All().First(p => p.Id == id);
    var (clock, before) = (System.Diagnostics.Stopwatch.StartNew(), "");
    while (clock.Elapsed.TotalSeconds < double.Parse(secs))
    {
        var now = DateTimeOffset.UtcNow;
        var c = tool.Find(now).Card(tool.Name, now);
        var line = $"{c.State} | {c.Main} | {c.Source} | {c.Word} | {string.Join(", ", c.Subs.Select(s => s.Text))}";
        if (line != before) Console.WriteLine($"{DateTime.Now:HH:mm:ss} {before = line}");
        Thread.Sleep(500);
    }
    return 0;
}
// For the test below: reads a Hermes folder in a process of its own.
if (args is ["hermes", var hermes, var when]) { var c = new HermesSource([hermes]).Look(DateTimeOffset.Parse(when)); Console.Write($"{c.State} {c.Main == "hermes-\u00fc"}"); return 0; }
if (args is ["vault", var pics, var hubUrl, var hubKey, var pipe, var secs2]) { VaultTests.Real(pics, hubUrl, hubKey, pipe, double.Parse(secs2)); return 0; }
if (args is ["child", .. var deed]) return VaultTests.Child(deed);
if (args is ["agent", var work, ..]) return WorkerTests.Child(work);
// dotnet run --project tray/tests -- task antigravity  has the real tool, signed in as it is here, do a small task in a made-up project
if (args is ["task", var which]) return WorkerTests.Real(which);
// Counts made-up logs and sends them to a real hub: Tests.exe usage <folder with claude/projects> <address> <key of a computer>
if (args is ["usage", var logs, var countsTo, var pcKey])
{
    var sender = new UsageSender(new() { HubUrl = countsTo, HubToken = pcKey }, new(TalkPlaces(logs), _ => false, () => []), () => true);
    Console.WriteLine($"{await sender.Look(DateTimeOffset.UtcNow, default)} sent. {sender.Spent?.Words}"); return 0;
}
// A trial with a real tool: whatever it asks is shown here and denied. There is no way to say yes.
if (args is ["deny", var forSecs])
{
    using var pleas = new Pleas(_ => true, (p, _) => { Console.WriteLine($"{p.By} | {p.Tool} | {p.Seat.App} {p.Seat.Pid > 0} | whole {p.IsWhole}\n{p.Text}"); return Task.FromResult(Reply.Deny); });
    pleas.Start(); Thread.Sleep(int.Parse(forSecs) * 1000); return 0;
}
if (args is ["new", var toDir]) { Picture.New(toDir); return 0; }
// Whether reading the real taskbar, and drawing the pill, keeps memory: many times what a day does in an hour.
if (args is ["memory"])
{
    var me = System.Diagnostics.Process.GetCurrentProcess();
    for (var round = 0; round <= 5; round++)
    {
        if (round > 0) { Task.Run(() => { for (var i = 0; i < 120; i++) Parts.Read(); }).Wait(); Picture.Redraw(400); }
        var before = GC.GetTotalMemory(false); me.Refresh(); var held = me.PrivateMemorySize64; GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); me.Refresh();
        Console.WriteLine($"round {round}: {held / 1048576} MB, after cleaning {me.PrivateMemorySize64 / 1048576} MB, of them {GC.GetTotalMemory(true) / 1024} KB in use, {me.HandleCount} handles");
    }
    return 0;
}
// "share on 10" shows a made-up island for ten seconds, to choose or film it with a meeting program
if (args is ["share", var isShared, var shareFor]) { Picture.Share(isShared == "on", double.Parse(shareFor)); return 0; }
if (args is ["icons", var iconsTo]) { Picture.Jars(iconsTo); return 0; }
if (args is ["pills", var pillsTo]) { Picture.Pills(pillsTo); return 0; }
if (args is ["cost"]) { Picture.Cost(); return 0; }
if (args is ["picture", var into]) { Picture.Draw(into); return 0; }
if (args is ["long", var mb])
{
    // How long a very long session takes, the first time and after.
    var at = Directory.CreateTempSubdirectory("live-status-long-").FullName;
    Directory.CreateDirectory(Path.Combine(at, "projects", "a"));
    var row = JsonSerializer.Serialize(new { type = "user", timestamp = DateTimeOffset.UtcNow, message = new { role = "user", content = new[] { new { type = "tool_result", tool_use_id = "x", content = new string('a', 6000) } } } }) + "\n";
    using (var w = new StreamWriter(Path.Combine(at, "projects", "a", "s.jsonl"))) for (long n = 0; n < long.Parse(mb) * 1024 * 1024; n += row.Length) w.Write(row);
    var source = new ClaudeSource(at);
    for (var i = 0; i < 2; i++) { var clock = System.Diagnostics.Stopwatch.StartNew(); source.Look(DateTimeOffset.UtcNow); Console.WriteLine($"{clock.ElapsedMilliseconds} ms, {GC.GetTotalMemory(true) / 1024 / 1024} MB kept"); }
    Directory.Delete(at, true);
    return 0;
}
if (args is ["sample"])
{
    Console.OutputEncoding = Encoding.UTF8;
    var from = DateTimeOffset.UtcNow;
    var w = new Watcher([], new()) { Demo = new(from) };
    for (var s = 0; s < 95; s += 6)
    {
        Console.WriteLine($"--- {s} s");
        foreach (var c in w.Look(from.AddSeconds(s))) Console.WriteLine($"{c.Name,-17} {c.Word,-24} {c.Source,-12} {string.Join(" / ", c.Subs.Select(x => x.Text))}");
    }
    w.Demo = null;
    w.Look(from);
    return 0;
}
if (args is ["grab", var grabs]) { Picture.Grab(grabs); return 0; }
if (args is ["pinned", var pins]) { Picture.Pinned(pins); return 0; }
if (args is ["pinned", var pinsTo, var pinsFor]) { Picture.Pinned(pinsTo, int.Parse(pinsFor)); return 0; }
if (args is ["desktop", var to]) { Picture.Desktop(to); return 0; }
if (args is ["flow", var flowHub, var flowCode])
{
    // This computer as a real hub sees it: paired, a report, and what the hub then tells.
    var own = new Settings();
    if (await Hub.Pair(own, flowHub, flowCode) is { } wrong) { Console.WriteLine(wrong); return 1; }
    var real = new Hub(own, "tray test") { IsWatched = () => true };
    var web = new Card("Claude", State.Working, "working", "Opus 5.6", "Terminal", DateTimeOffset.UtcNow) { Tool = "claude", Web = new(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(-1), 1000, WebUse.Page) };
    real.Tell([web]); await real.Send(DateTimeOffset.UtcNow, default);
    real.Tell([web with { Web = new(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, 9000, WebUse.Page) }]); await real.Send(DateTimeOffset.UtcNow, default);
    Console.WriteLine($"{await real.Look(DateTimeOffset.UtcNow, default)} {string.Join(" | ", real.Lanes)}");
    return 0;
}
if (args is ["find"]) { Console.WriteLine(string.Join(" ", new Finder().All(default).Result)); return 0; }
if (args is ["follow", var gone, var key]) { Console.WriteLine(new Finder().Again(gone, key, default).Result ?? "not found"); return 0; }
// Pairs with a hub for some seconds and lets its page connect the AI tools of a scratch folder: setup <address> <code> <folder> <seconds>
if (args is ["setup", var setupHub, var setupCode, var setupHome, var setupFor])
{
    var own = new Settings();
    if (Hub.Pair(own, setupHub, setupCode).Result is { } no) { Console.WriteLine(no); return 1; }
    DocsHook.Place[] hooks = [new("Claude Code", Path.Combine(setupHome, ".claude", "settings.json"), "UserPromptSubmit", 10, () => true)];
    var paired = new Hub(own, "tray test") { Setup = new(own, ToolSetup.Places(setupHome, Path.Combine(setupHome, "Roaming"), _ => null), hooks, "C:/none.exe") { Did = d => Console.WriteLine(ToolSetup.Words(d)) } };
    paired.Tell([]);
    using var end = new CancellationTokenSource(TimeSpan.FromSeconds(int.Parse(setupFor)));
    paired.Run(end.Token).Wait();
    return 0;
}
// How often a report would go out in this many seconds, how large it is, and which of its fields changed. Only names of fields and numbers are shown, and nothing is sent.
if (args is ["reports", var reportSeconds])
{
    var watch = new Watcher(Tools.All(), Settings.Load()); JsonNode? had = null; var (looks, sends, plainBytes, packedBytes) = (0, 0, 0L, 0L); Dictionary<string, int> why = [], sole = [];
    for (var end = DateTime.UtcNow.AddSeconds(int.Parse(reportSeconds)); DateTime.UtcNow < end; await Task.Delay(1000), looks++)
    {
        var body = Hub.Body(watch.Look(DateTimeOffset.UtcNow), "test"); var now = JsonNode.Parse(body)!; HashSet<string> all = [];
        if (had is not null) Differ(had, now, "", all);
        if (had is not null && all.Count == 0) continue;
        sends++; var bytes = Encoding.UTF8.GetBytes(body); plainBytes += bytes.Length; using var zipped = new MemoryStream(); using (var zip = new System.IO.Compression.GZipStream(zipped, System.IO.Compression.CompressionLevel.Fastest, true)) zip.Write(bytes); packedBytes += zipped.Length;
        foreach (var x in all) why[x] = why.GetValueOrDefault(x) + 1; var fields = string.Join("+", all.Order()); if (all.Count > 0) sole[fields] = sole.GetValueOrDefault(fields) + 1; had = now;
    }
    Console.WriteLine($"{looks} looks, {sends} reports, {plainBytes / Math.Max(1, sends)} bytes each, packed {packedBytes / Math.Max(1, sends)}");
    foreach (var (k, n) in sole.OrderByDescending(x => x.Value)) Console.WriteLine($"  {n} x {k}");
    return 0;
    static void Differ(JsonNode? a, JsonNode? b, string name, HashSet<string> all)
    {
        if (JsonNode.DeepEquals(a, b)) return;
        if (a is JsonObject x && b is JsonObject y) { foreach (var k in x.Select(p => p.Key).Union(y.Select(p => p.Key))) Differ(x[k], y[k], name == "" || k is not ("asked" or "got" or "bytes" or "what") ? k : $"{name}.{k}", all); return; }
        if (a is JsonArray m && b is JsonArray n && m.Count == n.Count) { for (var i = 0; i < m.Count; i++) Differ(m[i], n[i], name, all); return; }
        all.Add(name);
    }
}
// How many conversations are here and how long reading them takes. Only numbers are shown, and nothing is sent.
if (args is ["talks"])
{
    var clock = System.Diagnostics.Stopwatch.StartNew(); var here = Talks.All(Talks.Places.Default(), []).ToList(); Console.WriteLine($"found in {clock.ElapsedMilliseconds} ms");
    foreach (var tool in here.GroupBy(t => t.Name))
    {
        clock.Restart(); var (count, chars, masked, read) = (0, 0L, 0, 0);
        foreach (var t in tool.OrderByDescending(t => t.Changed))
            for (var (at, more) = (0L, clock.Elapsed.TotalSeconds < 40); more; read++) { var p = t.Read(at); foreach (var m in p?.All ?? []) { count++; chars += m.Text.Length; if (History.Mask(m.Text) != m.Text) masked++; } (at, more) = (p?.At ?? 0, p is { IsMore: true } && clock.Elapsed.TotalSeconds < 40); }
        Console.WriteLine($"{tool.Key}: {tool.Count()} conversations, {count} messages, {chars} characters, {masked} with something masked, {read} parts in {clock.Elapsed.TotalSeconds:0.0} s");
    }
    return 0;
}
// Sends the conversations in a scratch folder to a hub: talks <address> <code> <folder>. No file of a real AI tool is looked at.
if (args is ["talks", var talkHub, var talkCode, var talkHome])
{
    var own = new Settings(); History.Set(own, History.All, default);
    if (await Hub.Pair(own, talkHub, talkCode) is { } no) { Console.WriteLine(no); return 1; }
    var sends = new History(own, () => Talks.All(TalkPlaces(talkHome), []), Path.Combine(talkHome, "sent.json"), () => true);
    Console.WriteLine($"{await sends.Look(default)} sent, then {await sends.Look(default)}. {sends.Word}");
    return 0;
}
if (args is ["settings", var shots, var hubAt, var hubCode]) { Picture.HubSettings(shots, hubAt, hubCode); return 0; }

var NOW = DateTimeOffset.Parse("2026-12-28T12:00:00Z");
var temp = Directory.CreateTempSubdirectory("live-status-tray-").FullName;
int passed = 0, failed = 0;

string Ago(double minutes) => NOW.AddMinutes(-minutes).ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
string J(object o) => JsonSerializer.Serialize(o);
void Same<T>(T want, T got, string what = "") { if (!Equals(want, got)) throw new Exception($"{what} wanted <{want}>, got <{got}>"); }
var only = Environment.GetEnvironmentVariable("TEST_ONLY");
// 1/2 and 2/2 run side by side, each in a process and with settings of its own.
var part = Environment.GetEnvironmentVariable("TEST_PART")?.Split('/').Select(int.Parse).ToArray();
var nth = 0;
bool Mine(string name) => !(only is not null && !name.Contains(only) || part is [var own, var all] && nth++ % all != own - 1);
void Test(string name, Action act) { if (Mine(name)) Tell(name, act); }
void Tell(string name, Action act)
{
    try { act(); passed++; Console.WriteLine($"ok    {name}"); }
    catch (Exception e) { failed++; Console.WriteLine($"FAIL  {name}\n      {e.Message}"); }
}
T Read<T>(T reader, params object[] lines) where T : ISessionReader
{
    foreach (var l in lines) { using var d = JsonDocument.Parse(J(l)); reader.Add(d.RootElement); }
    return reader;
}
string Write(string path, params object[] lines)
{
    path = Path.Combine(temp, path);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, string.Concat(lines.Select(l => J(l) + "\n")));
    File.SetLastWriteTimeUtc(path, NOW.UtcDateTime);
    return path;
}

// --- Claude -----------------------------------------------------------------

object Row(string type, double ago, object content, string? stop = null, bool side = false, bool meta = false, bool error = false, string model = "claude-opus-5-6") =>
    new { type, isSidechain = side, isMeta = meta, isApiErrorMessage = error, timestamp = Ago(ago), message = new { role = type, model = type == "assistant" ? model : null, stop_reason = stop, content } };
object Call(string name, string id) => new[] { new { type = "tool_use", id, name } };
object Result(string id) => new[] { new { type = "tool_result", tool_use_id = id } };
object Say(string text) => new[] { new { type = "text", text } };

Test("Claude: a turn runs from the prompt to the last word", () =>
{
    var prompt = Row("user", 5, "do it");
    Same(Turn.Done, Read(new ClaudeReader(false)).Turn);
    Same(Turn.Running, Read(new ClaudeReader(false), prompt).Turn);
    Same(Turn.Running, Read(new ClaudeReader(false), prompt, Row("assistant", 4, Call("Bash", "t1"), "tool_use")).Turn);
    Same(Turn.Running, Read(new ClaudeReader(false), prompt, Row("assistant", 4, Call("Bash", "t1"), "tool_use"), Row("user", 3, Result("t1"))).Turn);
    var done = Read(new ClaudeReader(false), prompt, Row("assistant", 2, Say("done"), "end_turn"));
    Same(Turn.Done, done.Turn);
    Same("claude-opus-5-6", done.Model);
    Same(NOW.AddMinutes(-2), done.LastAt);
});
Test("Claude: a question waits for the person until it is answered", () =>
{
    object[] asked = [Row("user", 5, "x"), Row("assistant", 4, Call("AskUserQuestion", "q"), "tool_use"), Row("assistant", 4, Call("Read", "r"), "tool_use"), Row("user", 4, Result("r"))];
    Same(Turn.Asking, Read(new ClaudeReader(false), asked).Turn);
    Same(Turn.Running, Read(new ClaudeReader(false), [.. asked, Row("user", 1, Result("q"))]).Turn);
    Same(Turn.Running, Read(new ClaudeReader(false), [.. asked, Row("user", 1, "never mind")]).Turn);
});
Test("Claude: interrupted is over, an API error is an error, local commands are no turn", () =>
{
    Same(Turn.Done, Read(new ClaudeReader(false), Row("user", 5, "x"), Row("user", 4, Say("[Request interrupted by user for tool use]"))).Turn);
    Same(Turn.Failed, Read(new ClaudeReader(false), Row("user", 5, "x"), Row("assistant", 4, Say("API Error"), "stop_sequence", error: true, model: "<synthetic>")).Turn);
    var local = Read(new ClaudeReader(false), Row("assistant", 9, Say("hi"), "end_turn"), Row("user", 1, "<command-name>/clear</command-name>"), Row("user", 1, "<local-command-stdout></local-command-stdout>"), Row("user", 1, "note", meta: true));
    Same(Turn.Done, local.Turn);
    Same(NOW.AddMinutes(-9), local.LastAt);
    Same(Turn.Done, Read(new ClaudeReader(false), Row("user", 1, "agent's own", side: true)).Turn);
});
Test("Claude: an agent that handed its report in is done, until it is woken", () =>
{
    object[] over = [Row("user", 5, "x", side: true), Row("assistant", 4, Call("SubagentHandback", "h"), "tool_use", side: true), Row("user", 4, Result("h"), side: true)];
    Same(Turn.Done, Read(new ClaudeReader(true), over).Turn);
    Same(Turn.Running, Read(new ClaudeReader(true), [.. over, Row("user", 1, "one more thing", side: true)]).Turn);
});
Test("Claude: several sessions and background agents make one card", () =>
{
    var home = Path.Combine(temp, "claude");
    Same("Not found on this computer", new ClaudeSource(home).Look(NOW).Main);
    Write("claude/projects/a/s1.jsonl", Row("user", 5, "x"), Row("assistant", 1, Say("ok"), "end_turn"));
    Same(State.Idle, new ClaudeSource(home).Look(NOW).State);
    Write("claude/projects/a/s1/subagents/agent-1.jsonl", Row("user", 3, "x", side: true), Row("assistant", 2, Call("Read", "t"), "tool_use", side: true, model: "claude-haiku-5-5"));
    var card = new ClaudeSource(home).Look(NOW);
    Same(State.Working, card.State);
    Same("Opus 5.6", card.Main);
    Same("↳ Agent", Lines(card));
    Write("claude/projects/b/s2.jsonl", Row("user", 5, "x"), Row("assistant", 4, Call("ExitPlanMode", "p"), "tool_use"));
    card = new ClaudeSource(home).Look(NOW);
    Same(State.Waiting, card.State);
    Same("2 sessions", card.Source);
});

string Lines(Card c) => string.Join("|", c.Subs.Select(s => $"{new string('.', s.Depth)}{(s.Text.StartsWith('↳') ? "" : s.Sign)}{s.Text}"));
object Use(string id, string name, object input) => Row("assistant", 3, new[] { new { type = "tool_use", id, name, input } }, "tool_use");
object UseAt(double ago, string id, string name, object input, bool side = false) => Row("assistant", ago, new[] { new { type = "tool_use", id, name, input } }, "tool_use", side: side);
object Made(string call, string id, bool side = false) => new { type = "user", isSidechain = side, timestamp = Ago(3), toolUseResult = new { task = new { id, subject = "x" } }, message = new { role = "user", content = Result(call) } };
string Steps(params object[] rows) => string.Join("|", Read(new ClaudeReader(false), rows).List.Steps.Select(s => $"{s.Mark} {s.Text}"));

Test("steps: the task tools, the todo tool and the desktop app's list", () =>
{
    object[] made = [Row("user", 5, "x"), Use("c1", "TaskCreate", new { subject = "Read\n it" }), Use("c2", "TaskCreate", new { subject = "Fix" }), Made("c1", "1"), Made("c2", "2")];
    Same("Open Read it|Open Fix", Steps(made));
    Same("Done Read it|Now Fix it", Steps([.. made, Use("u1", "TaskUpdate", new { taskId = "1", status = "completed" }), Use("u2", "TaskUpdate", new { taskId = 2, status = "in_progress", subject = "Fix it" })]));
    Same("Open Fix", Steps([.. made, Use("u1", "TaskUpdate", new { taskId = "1", status = "deleted" }), Use("u2", "TaskUpdate", new { taskId = "9", status = "completed" })]));
    // One that was refused has no number.
    Same("", Steps(Use("c1", "TaskCreate", new { subject = "Read" }), Row("user", 3, Result("c1"))));
    Same("Now a|Open b", Steps(Use("t", "TodoWrite", new { todos = new[] { new { content = "a", status = "in_progress" }, new { content = "b", status = "pending" } } })));
    object plan = Use("p", "mcp__ccd_turn__update_plan", new { items = new[] { new { content = "a", status = "in_progress" }, new { content = "b", status = "pending" }, new { content = "c", status = "pending" } } });
    Same("Done a|Now b|Open c", Steps(plan, Use("q", "mcp__ccd_turn__update_plan", new { advance = true })));
    Same("Done a|Open b|Now c", Steps(plan, Use("q", "mcp__ccd_turn__update_plan", new { done = new[] { 1 }, start = 3 })));
    Same("Done a|Done b|Done c", Steps(plan, Use("q", "mcp__ccd_turn__wrap_up", new { recap = "x" })));
    // The next message clears what is done; one sent into the turn, or an agent's report, does not.
    object[] half = [plan, Use("q", "mcp__ccd_turn__update_plan", new { advance = true })];
    Same("Done a|Now b|Open c", Steps([.. half, Row("user", 1, "and this")]));
    Same("Now b|Open c", Steps([.. half, Row("assistant", 2, Say("ok"), "end_turn"), Row("user", 1, "go on")]));
    Same("Done a|Now b|Open c", Steps([.. half, Row("assistant", 2, Say("ok"), "end_turn"), Row("user", 1, "<task-notification>x")]));
});
Test("steps and agents stand beneath the one they belong to", () =>
{
    void Agent(string id, string call, string about, params object[] rows)
    {
        Write($"tree/projects/a/s/subagents/agent-{id}.jsonl", rows);
        File.WriteAllText(Path.Combine(temp, $"tree/projects/a/s/subagents/agent-{id}.meta.json"), J(new { toolUseId = call, description = about }));
    }
    object start = Row("user", 25, "x");
    object[] main = [start, UseAt(24, "c1", "TaskCreate", new { subject = "Fix" }), Made("c1", "1"), UseAt(24, "c2", "TaskCreate", new { subject = "Test" }), Made("c2", "2"), UseAt(23, "u1", "TaskUpdate", new { taskId = "1", status = "in_progress" }), UseAt(20, "g1", "Agent", new { description = "x" })];
    Write("tree/projects/a/s.jsonl", main);
    Agent("b", "g1", "Build it", Row("user", 19, "x", side: true), UseAt(18, "t", "TodoWrite", new { todos = new[] { new { content = "Compile", status = "in_progress" } } }, side: true), UseAt(2, "g2", "Agent", new { description = "y" }, side: true));
    Agent("c", "g2", "Look around", Row("user", 1, "x", side: true));
    Agent("d", "g9", "Finished one", Row("assistant", 1, Say("ok"), "end_turn", side: true));
    var card = new ClaudeSource(Path.Combine(temp, "tree")).Look(NOW);
    // Silent for 20 minutes itself, but its agents are not.
    Same((State.Working, "working · 0 of 2"), (card.State, card.Word));
    Same("●Fix|.↳ Build it|..●Compile|..↳ Look around|○Test|✓1 finished agent", Lines(card));
    // An agent ticks off a task of the session's.
    Agent("c", "g2", "Look around", Row("user", 1, "x", side: true), UseAt(1, "u", "TaskUpdate", new { taskId = "1", status = "completed" }, side: true));
    card = new ClaudeSource(Path.Combine(temp, "tree")).Look(NOW);
    Same("working · 1 of 2", card.Word);
    Same("✓1 step done|↳ Build it|.●Compile|.↳ Look around|○Test|✓1 finished agent", Lines(card));
});
Test("Claude: without a list of steps it says what it is doing, and what its agents did", () =>
{
    void Agent(string id, params object[] rows)
    {
        Write($"doing/projects/a/s/subagents/agent-{id}.jsonl", rows);
        File.WriteAllText(Path.Combine(temp, $"doing/projects/a/s/subagents/agent-{id}.meta.json"), J(new { toolUseId = id, description = "Task " + id }));
    }
    Card Look() => new ClaudeSource(Path.Combine(temp, "doing")).Look(NOW);
    object[] main = [Row("user", 9, "x"), UseAt(8, "r", "Read", new { file_path = @"C:\work\shop\Cart.cs" }), UseAt(7, "g1", "Agent", new { }), UseAt(7, "g2", "Agent", new { })];
    Write("doing/projects/a/s.jsonl", main);
    Agent("g1", Row("user", 7, "x", side: true), UseAt(6, "b", "Bash", new { command = "secret", description = "Run the tests" }, side: true));
    Agent("g2", Row("user", 7, "x", side: true), Row("assistant", 5, Say("ok"), "end_turn", side: true));
    Same("●Read Cart.cs|↳ Task g1|✓1 finished agent", Lines(Look()));
    Same("Run the tests", Look().Subs[1].Crew!.Doing);
    Agent("g1", Row("user", 7, "x", side: true), UseAt(6, "b", "Bash", new { command = "secret" }, side: true));
    Same("Run a command", Look().Subs[1].Crew!.Doing);
    // Over, but still to be read for a while.
    Agent("g1", Row("user", 7, "x", side: true), Row("assistant", 4, Say("ok"), "end_turn", side: true));
    Write("doing/projects/a/s.jsonl", [.. main, Row("assistant", 3, Say("ok"), "end_turn")]);
    Same((State.Idle, "✓2 finished agents"), (Look().State, Lines(Look())));
    // The next turn still lists them, as Claude does.
    Write("doing/projects/a/s.jsonl", [.. main, Row("assistant", 3, Say("ok"), "end_turn"), Row("user", 1, "y")]);
    Same("✓2 finished agents", Lines(Look()));
    Same("3m 0s", Look().All[1].Time);
});
Test("Claude: an agent shows its trade, what it does, how long it may need and how far it is", () =>
{
    void Agent(string id, string type, string about, params object[] rows)
    {
        Write($"crew/projects/a/s/subagents/agent-{id}.jsonl", rows);
        File.WriteAllText(Path.Combine(temp, $"crew/projects/a/s/subagents/agent-{id}.meta.json"), J(new { toolUseId = id, description = about, agentType = type }));
    }
    object Status(double ago, string said) => Row("assistant", ago, Say(said), "tool_use", side: true, model: "claude-haiku-5-5");
    Write("crew/projects/a/s.jsonl", Row("user", 20, "x"), UseAt(12, "g1", "Agent", new { }), UseAt(12, "g2", "Agent", new { }), UseAt(12, "g3", "Agent", new { }));
    Agent("g1", "web-fetch", "Read hook docs", Row("user", 10, "x", side: true), Status(9, "On it.\nSTATUS: 5 % | fetching"), Status(6, "**STATUS: 40 % | reading `Codex`**"), Status(5, "STATUS: 40 % | reading Gemini"));
    Agent("g2", "Explore", "Look around", Row("user", 9, "x", side: true));
    Agent("g3", "general-purpose", "Do it", Row("user", 8, "Fix the bug in this function\n(Added by the user's own live-status panel: test test test)", side: true),
        UseAt(4, "t", "TodoWrite", new { todos = new[] { new { content = "Write", status = "completed" }, new { content = "Try", status = "in_progress" }, new { content = "Tidy", status = "pending" } } }, side: true));
    var source = new ClaudeSource(Path.Combine(temp, "crew"));
    var card = source.Look(NOW);
    var crew = card.Subs.Where(s => s.Crew is not null).Select(s => s.Crew!).ToList();
    // 40 % after 4 minutes make 10 in all, which are over.
    Same(new Crew("suche", "Researcher", "reading Gemini") { Model = "Haiku 5.5", Task = "Read hook docs", Left = "takes longer than estimated", Share = 0.95 }, crew[0]);
    Same(("Researcher 2", "Just getting started", "time left unknown", (double?)null, ""), (crew[1].Name, crew[1].Doing, crew[1].Left, crew[1].Share, crew[1].Model));
    Same(("Programmer", "Try", "time left unknown · 1 pending", true), (crew[2].Name, crew[2].Doing, crew[2].Left, crew[2].Share is > 0.3 and < 0.4));
    Same("10m 0s|9m 0s|8m 0s", string.Join("|", card.Subs.Where(s => s.Crew is not null).Select(s => s.Time)));
    // Once one of a type is done, the next is guessed by it. One that is woken again begins anew.
    Agent("g1", "web-fetch", "Read hook docs", Row("user", 14, "x", side: true), Row("assistant", 10, Say("ok"), "end_turn", side: true));
    Agent("g2", "web-fetch", "Read more", Row("user", 19, "x", side: true), Status(18, "STATUS: 90 % | nearly"), Row("assistant", 18, Say("ok"), "end_turn", side: true), Row("user", 1, "and now?", side: true));
    source = new(Path.Combine(temp, "crew"));
    card = source.Look(NOW);
    Same(("1m 0s", "Researcher", "≈ 3 min left", 0.25, "Just getting started"), (card.Subs[0].Time, card.Subs[0].Crew!.Name.Replace(" 2", ""), card.Subs[0].Crew!.Left, card.Subs[0].Crew!.Share, card.Subs[0].Crew!.Doing));
    // The hub gets what it does as a line of its own, and it is read out.
    using (var doc = JsonDocument.Parse(Hub.Body([card], "t")))
        Same("Just getting started|≈ 3 min left", string.Join("|", doc.RootElement.Items("tools").Single().Items("lines").Where(l => l.Text("text") == "Just getting started").Select(l => $"{l.Text("text")}|{l.Text("time")}").Take(1)));
    // With all that its bar and its trade need, and none of it in the comparison by which a report is new.
    using (var doc = JsonDocument.Parse(Hub.Body([card], "t")))
    {
        var line = doc.RootElement.Items("tools").Single().Items("lines").First(l => l.Get("crew") is { ValueKind: JsonValueKind.Object });
        Same("Just getting started|suche|Researcher|25", $"{line.Text("text")}|{line.Get("crew")!.Value.Text("trade")}|{line.Get("crew")!.Value.Text("name").Replace(" 2", "")}|{line.GetProperty("share").GetInt32()}");
    }
    Same(false, Hub.Body([card], "t", hasTimes: false).Contains("\"share\":25"));
    Same(true, Painter.InWords([card]).Contains("Just getting started, ≈ 3 min left"));
    // Its row is higher than a line.
    Card Bare(Sub s) => new("Claude", State.Working, "", "", "", NOW) { Subs = [s] };
    Same(46, Painter.Tall([Bare(card.Subs[0])], 96) - Painter.Tall([Bare(card.Subs[0] with { Crew = null })], 96));
    foreach (var theme in new[] { Look.Dark, Look.Light })
    {
        using var image = new Bitmap(400, 200);
        using (var g = Graphics.FromImage(image)) { g.Clear(theme.Back); Painter.Draw(g, [Bare(card.Subs[0])], theme, 400, 0, 96); }
        var color = Look.OfTrade("suche", theme == Look.Dark).ToArgb();
        // The bar is filled for a quarter.
        var filled = Enumerable.Range(0, 200).Max(y => Enumerable.Range(0, 400).Count(x => image.GetPixel(x, y).ToArgb() == color));
        Same(true, filled is > 75 and < 90, $"{filled} wide");
    }
});
// --- what the panel shows besides the steps ------------------------------------

Test("the notes are about this version, in the words the release on GitHub looks for", () =>
{
    var at = new DirectoryInfo(AppContext.BaseDirectory);
    while (at is not null && !File.Exists(Path.Combine(at.FullName, "LiveStatusTray.csproj"))) at = at.Parent;
    if (at is null) throw new Exception("the project is not above " + AppContext.BaseDirectory);
    var version = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(at.FullName, "LiveStatusTray.csproj")), "<Version>(.+?)</Version>").Groups[1].Value;
    Same(true, File.ReadAllText(Path.Combine(at.FullName, "notes.md")).Contains($"New in {version}:"), version);
});
Test("a task at a glance: a piece for each step and agent, and the percentage, as in the panel", () =>
{
    string Head(Card c) => c.All.First(s => s.Mark == Mark.Head) is var h ? $"{h.Bar} {h.Time}" : "";
    Told At(Turn turn, string bar = "") => new("Terminal", "m", turn, NOW) { Folder = "a", Id = "bar", Done = 3, Total = 5, Pending = 1, Bar = bar,
        Subs = [.. StepList.Few([(Mark.Done, "1"), (Mark.Done, "2"), (Mark.Done, "3"), (Mark.Now, "4"), (Mark.Open, "5")], 0, [new(Mark.Now, "↳ x")])] };
    Card Of(Told told) => Cards.Of("Claude", true, [told], NOW);
    Same("dddno working · 3 of 5 · 60 %", Head(Of(At(Turn.Running))));
    Same("dddoo idle · 60 %", Head(Of(At(Turn.Done))), "at rest");
    Same("dxn working · 3 of 5 · 33 %", Head(Of(At(Turn.Running, "dxn"))));
    Same("4 0.6", string.Join("|", Of(At(Turn.Running)).All.Where(s => s.Share is not null).Select(s => FormattableString.Invariant($"{s.Text} {s.Share}"))));
    Same(0, Of(At(Turn.Done)).All.Count(s => s.Share is not null));
    Same(" working", Head(Of(At(Turn.Running) with { Done = 0, Total = 0, Pending = 0 })), "no steps");
    // It is drawn: three of five pieces green, one in the color of work.
    foreach (var theme in new[] { Look.Dark, Look.Light })
    {
        using var image = new Bitmap(400, 260);
        using (var g = Graphics.FromImage(image)) { g.Clear(theme.Back); Painter.Draw(g, Painter.Shown([Of(At(Turn.Running))]), theme, 400, 0, 96); }
        int Most(State state) => Enumerable.Range(60, 60).Max(y => Enumerable.Range(20, 376).Count(x => image.GetPixel(x, y).ToArgb() == Look.Of(state).ToArgb()));
        var (green, work) = (Most(State.Idle), Most(State.Working));
        Same(true, green is > 195 and < 225 && work is > 60 and < 76, $"{green} {work}");
    }
    // Claude: agents count since the person's last wish, one that failed too.
    void Agent(string id, params object[] rows)
    {
        Write($"bar/projects/a/s/subagents/agent-{id}.jsonl", rows);
        File.WriteAllText(Path.Combine(temp, $"bar/projects/a/s/subagents/agent-{id}.meta.json"), J(new { toolUseId = id, description = id }));
    }
    var todos = new { todos = new[] { new { content = "A", status = "completed" }, new { content = "B", status = "in_progress" }, new { content = "C", status = "pending" } } };
    Write("bar/projects/a/s.jsonl", new { type = "user", cwd = @"C:\work\shop", timestamp = Ago(9), message = new { role = "user", content = "x" } }, UseAt(8, "t", "TodoWrite", todos));
    Agent("old", Row("user", 30, "x", side: true), Row("assistant", 29, Say("ok"), "end_turn", side: true));
    Agent("done", Row("user", 7, "x", side: true), Row("assistant", 6, Say("ok"), "end_turn", side: true));
    Agent("bad", Row("user", 7, "x", side: true), Row("assistant", 5, Say("API Error"), "stop_sequence", side: true, error: true));
    Agent("on", Row("user", 2, "x", side: true));
    Same("ddxnno working · 1 of 3 · 33 %", Head(new ClaudeSource(Path.Combine(temp, "bar")).Look(NOW)));
});
Test("limits: a row for each, whether they last, and how old they are", () =>
{
    string Rows(DateTimeOffset? at, params Limit[] all) => string.Join("|", Limits.Rows(all, at, NOW).Select(s => $"{s.Text},{s.Gauge},{s.Time},{s.About}"));
    Limit Five(double used, double left) => new("5 hours", used, NOW.AddHours(left), TimeSpan.FromHours(5));
    Limit Week(double used, double left) => new("Week", used, NOW.AddHours(left), TimeSpan.FromDays(7));
    Same("", Rows(NOW));
    var two = Rows(NOW, Five(71, 43 / 60.0), Week(99.7, 50));
    Same(true, two.StartsWith("5 hours,71,71 %,resets in 43 min|Week,99,99 %,resets in 2 d 2 h|Week: full in ≈ "), two);
    // 80 % in two and a half hours: the last fifth lasts 37 minutes more.
    Same("5 hours: full in ≈ 38 min at this pace", Limits.Forecast([Five(80, 2.5)], NOW));
    Same("Lasts until the reset at this pace", Limits.Forecast([Five(38, 2.5), Week(0, 80)], NOW));
    Same("5 hours: lasts until the reset at this pace", Limits.Forecast([Five(38, 2.5), new("Other", 9, null)], NOW));
    // Only just begun, used up, or over: nothing to say.
    foreach (var l in new[] { Five(3, 4.9), Five(100, 2), Five(50, -1), new Limit("x", 5, null) }) Same("", Limits.Forecast([l], NOW));
    Same("5 hours,0,0 %,reset", Rows(NOW, Five(88, -1)));
    Same("x,100,100 %,", Rows(NOW, new Limit("x", 100, null)));
    Same("5 hours,38,38 %,resets in 2 h 30 min|Limits as of 2 h ago,,,", Rows(NOW.AddHours(-2), Five(38, 2.5)));
});
Test("limits: Claude's are read from the store of the plugin, Codex's from its log", () =>
{
    var home = Path.Combine(temp, "store");
    Same(0, Limits.OfClaude(home).Limits.Count);
    Write("store/plugins/store/live-status_other.json", new { durations = new { } });
    Write("store/plugins/store/live-status_x.json", new { limits = new { at = NOW.ToUnixTimeMilliseconds(), list = new object[] {
        new { kind = "five_hour", percentUsed = 71.4, resetsAt = NOW.AddHours(1).ToString("O") }, new { kind = "seven_day_opus", percentUsed = 3 }, new { kind = "seven_day", percentUsed = 9 }, new { kind = "extra_use", percentUsed = 1 }, new { kind = "torn" } } } });
    File.WriteAllText(Path.Combine(home, "plugins/store/live-status_torn.json"), "{");
    var (all, at) = Limits.OfClaude(home);
    Same("5 hours 71.4|Week, Opus 3|Week 9|extra use 1", string.Join("|", all.Select(l => FormattableString.Invariant($"{l.Name} {l.Used}"))));
    Same((NOW, NOW.AddHours(1), TimeSpan.FromHours(5), TimeSpan.FromDays(7), (TimeSpan?)null), (at, all[0].Resets, all[0].Window, all[1].Window, all[3].Window));
    // They stand above the sessions, also where there is none.
    Directory.CreateDirectory(Path.Combine(home, "projects"));
    Same("5 hours", new ClaudeSource(home).Look(NOW).All[0].Text);

    // A plugin too old to keep them is named, with what updates it.
    var old = Path.Combine(temp, "oldplugin");
    string Hints() => string.Join("|", Limits.Hint(old, () => "claude").Select(s => $"{s.Text}>{s.Copy}"));
    void Installed(object plugins) => Write("oldplugin/plugins/installed_plugins.json", new { version = 2, plugins });
    Directory.CreateDirectory(Path.Combine(old, "projects"));
    Same("", Hints(), "no plugin");
    var update = "claude plugin marketplace update my.shop-1; claude plugin update live-status@my.shop-1";
    Installed(new Dictionary<string, object> { ["other@x"] = new[] { new { version = "1.0.0" } }, ["live-status@my.shop-1"] = new[] { new { version = "1.12.1" }, new { version = "?" } } });
    Same($"Usage limits need the plugin 1.15.0, here is 1.12.1>{update}|Click to copy the update, then run it in PowerShell>{update}", Hints());
    Same(2, new ClaudeSource(old).Look(NOW).All.Count, "they stand in the list");
    Same("", string.Join("|", new ClaudeSource(home).Look(NOW).All.Where(s => s.Copy != "").Select(s => s.Text)), "limits are known");
    foreach (var (key, version) in new[] { ("live-status@a", "1.15.0"), ("live-status@a", "2.0"), ("live-status@a", "new"), ("live-status@a; calc", "1.0.0"), ("live-status@a\n", "1.0.0"), ("live-status@-x", "1.0.0"), ("live-statusx@a", "1.0.0") })
    {
        Installed(new Dictionary<string, object> { [key] = new[] { new { version } } });
        Same("", Hints(), key + version);
    }
    // Where a terminal does not know the word, the copy that came with the desktop app or VS Code is named; the newest one counts.
    var pc = Path.Combine(temp, "o'pc"); string At(params string[] p) => Path.Combine([pc, .. p]);
    string Program(string path = "") => Limits.ProgramIn(path, At("home"), At("roaming"), At("local"));
    string Put(int age, params string[] p) { var f = At(p); Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, ""); File.SetLastWriteTimeUtc(f, NOW.UtcDateTime.AddDays(-age)); return $"& '{f.Replace("'", "''")}'"; }
    Same("claude", Program(), "found nowhere");
    Same(Put(9, "home", ".vscode", "extensions", "anthropic.claude-code-2.1.3-win32-x64", "resources", "native-binary", "claude.exe"), Program());
    Same(Put(7, "roaming", "Claude", "claude-code", "2.1.4", "claude.exe"), Program());
    Same(Put(5, "roaming", "Claude", "claude-code", "2.1.5", "ab12", "claude.exe"), Program());
    Same(Put(3, "local", "Packages", "Claude_x", "LocalCache", "Roaming", "Claude", "claude-code", "2.1.6", "ab12", "claude.exe"), Program());
    Put(1, "home", ".vscode", "extensions", "other.tool-1", "resources", "native-binary", "claude.exe"); Same(true, Program().Contains("2.1.6"));
    Put(0, "bin", "claude.cmd"); Same("claude", Program($"{At("none")};; {At("bin")}"));

    Installed(7); Same("", Hints());
    File.WriteAllText(Path.Combine(old, "plugins/installed_plugins.json"), "{"); Same("", Hints(), "torn");

    object Count(object? limits) => Ev(2, "event_msg", new { type = "token_count", info = new { total_token_usage = new { input_tokens = 15000, cached_input_tokens = 12000, output_tokens = 400 } }, rate_limits = limits });
    var r = Read(new CodexReader(), Count(new { primary = new { used_percent = 12.5, window_minutes = 300, resets_at = NOW.AddHours(2).ToUnixTimeSeconds() }, secondary = new { used_percent = 40, window_minutes = 10080, resets_in_seconds = 3600 } }), Count(null));
    Same(new Tokens(3000, 400, 12000), r.Used);
    Same($"5 hours {NOW.AddHours(2):t}|Week {NOW.AddMinutes(58):t}", string.Join("|", r.Limits.Select(l => $"{l.Name} {l.Resets:t}")));
    Same("Limit|30 days", string.Join("|", Read(new CodexReader(), Count(new { primary = new { used_percent = 1 }, secondary = new { used_percent = 1, window_minutes = 43200 } })).Limits.Select(l => l.Name)));
    Same("Second limit", Read(new CodexReader(), Count(new { primary = (object?)null, secondary = new { used_percent = 1 } })).Limits.Single().Name);
    Same(0, Read(new CodexReader(), Count(new { primary = 7, secondary = new { } })).Limits.Count);
    Write("codexl/sessions/2026/12/28/rollout-a.jsonl", CodexMeta("A", "codex-tui", "cli"), Count(new { primary = new { used_percent = 90, window_minutes = 300 } }), Ev(1, "event_msg", new { type = "task_complete" }));
    var card = new CodexSource(Path.Combine(temp, "codexl")).Look(NOW);
    Same(("5 hours", 90, "Terminal · 3k in, 400 out"), (card.All[0].Text, card.All[0].Gauge, card.Source));
    // The hub gets the row as words, and it is read out.
    using var doc = JsonDocument.Parse(Hub.Body([card], "t"));
    Same("5 hours: 90 %", doc.RootElement.Items("tools").Single().Items("lines").First().Text("text"));
    Same(true, Painter.InWords([card]).Contains("5 hours 90 %"));
});
Test("tokens: each answer counts once, and a log cut short has no sum", () =>
{
    Same("999 in, 1k out", new Tokens(999, 1000).Text);
    Same("1M in, 12.3M out", new Tokens(999_600, 12_345_678).Text);
    object Said(string id, int output, bool side = false) => new { type = "assistant", isSidechain = side, timestamp = Ago(2), message = new { id, role = "assistant", model = "claude-opus-5-6", content = Say("x"), usage = new { input_tokens = 100, cache_creation_input_tokens = 900, cache_read_input_tokens = 5000, output_tokens = output } } };
    Write("used/projects/a/s.jsonl", Row("user", 3, "x"), Said("m1", 1), Said("m1", 200), Said("m2", 300));
    Write("used/projects/a/s/subagents/agent-g.jsonl", Row("user", 3, "x", side: true), Said("m3", 500, true));
    File.WriteAllText(Path.Combine(temp, "used/projects/a/s/subagents/agent-g.meta.json"), J(new { toolUseId = "g", description = "Look" }));
    Same("3k in, 1k out", new ClaudeSource(Path.Combine(temp, "used")).Look(NOW).Source.Split(" · ").Last());

    object Plan(int into) => new { type = "PLANNER_RESPONSE", status = "DONE", created_at = Ago(1), input_tokens = into, output_tokens = 10, cache_read_tokens = 7 };
    Same(new Tokens(30, 20, 14), Read(new AntigravityReader(), Plan(10), Plan(20)).Used);
    Same(null, Read(new AntigravityReader(), new { type = "USER_INPUT" }).Used);
    object Cli(string id, int output) => new { id, type = "gemini", timestamp = Ago(1), tokens = new { input = 100, cached = 60, tool = 5, output, thoughts = 3 } };
    var cli = Read(new GeminiCliReader(), Cli("a", 1), Cli("a", 10), Cli("b", 20));
    Same(new Tokens(90, 36, 120), cli.Used);
    cli.Cut();
    Same(null, cli.Used);
    // The end of a log that is too long to read: only its end is known.
    var path = Write("cut.jsonl", [.. Enumerable.Range(0, 60_000).Select(i => Plan(1))]);
    var tail = new LogTail(path, () => new AntigravityReader(), 1024 * 1024);
    tail.Look();
    Same(((Tokens?)null, true), (((AntigravityReader)tail.Reader).Used, tail.Reader.LastAt is not null));

    string[] Asked(string into, string outOf) => ["m", $"{NOW.ToUnixTimeSeconds()}", "", "", "user", into, outOf, "5"];
    Same(new Tokens(7, 9, 5), HermesSource.ToldIn(Asked("7", "9"), true, "s")!.Tokens);
    Same(null, HermesSource.ToldIn(Asked("", ""), true, "s")!.Tokens);
    Same(true, HermesSource.QuestionOf(["input_tokens"]).Contains("s.input_tokens, NULL, NULL"));
});
Test("suggestions: what agents propose is listed, whole, and a click copies it", () =>
{
    Same("Add a test|Tidy up", string.Join("|", Trades.Tips("SUGGESTION: Add a test\n**Verbesserungsvorschlag 1:** Tidy  up\nNo SUGGESTION: here\nSUGGESTION:  ")));
    Same(400, Trades.Tips("- SUGGESTION: " + new string('a', 900)).Single().Length);
    void Agent(string id, params object[] rows)
    {
        Write($"tips/projects/a/s/subagents/agent-{id}.jsonl", rows);
        File.WriteAllText(Path.Combine(temp, $"tips/projects/a/s/subagents/agent-{id}.meta.json"), J(new { toolUseId = id, description = "Look " + id, agentType = "Explore" }));
    }
    var whole = "Write a test for the cart that covers an empty list, and one for a list with a single thing in it.";
    Write("tips/projects/a/s.jsonl", Row("user", 9, "SUGGESTION: not from an agent"), Row("assistant", 3, Say("SUGGESTION: nor this"), "end_turn"));
    Agent("g1", Row("user", 8, "x", side: true), Row("assistant", 5, Say("Done.\nSUGGESTION: " + whole), "end_turn", side: true));
    Agent("g2", Row("user", 7, "x", side: true), Row("assistant", 4, new[] { new { type = "tool_use", id = "h", name = "SubagentHandback", input = new { message = $"SUGGESTION: {whole}\nSUGGESTION: Second" } } }, side: true));
    var card = new ClaudeSource(Path.Combine(temp, "tips")).Look(NOW);
    var rows = card.All.SkipWhile(s => !s.Text.StartsWith("Suggestions")).ToList();
    Same(("Suggestions · 2", "Researcher · Look g1", whole), (rows[0].Text, rows[1].Text, string.Join(" ", rows.Where(s => s.Copy == whole && s.Mark == Mark.Note).Select(s => s.Text))));
    Same(true, rows[1..].All(s => s.In == rows[0].Key && s.Copy != "" && s.Text.Length <= 60));
    // They stay on this computer.
    Same(false, Hub.Body([card], "t").Contains("Write a test") || Hub.Body([card], "t").Contains("Suggestions"));
    var (copied, before) = ("", Painter.Copy);
    try
    {
        Painter.Copy = s => { copied = s; return true; };
        Painter.Toggle(rows[0].Key);
        var shown = Painter.Shown([card]);
        var hit = Enumerable.Range(0, 900).Select(y => Painter.At(shown, y, 96).Key).First(k => k.StartsWith("copy:"));
        Painter.Toggle(hit);
        Same(whole, copied);
        using var image = new Bitmap(400, 600);
        using (var g = Graphics.FromImage(image)) Painter.Draw(g, shown, Look.Dark, 400, 0, 96);
        Painter.Toggle(rows[0].Key);
        Same(false, Painter.Shown([card]).Any(c => c.Subs.Any(s => s.Copy != "")), "closed");
    }
    finally { Painter.Copy = before; }
    // Still there while nothing goes on, but not for days.
    Same(true, new ClaudeSource(Path.Combine(temp, "tips")).Look(NOW.AddHours(2)).All.Any(s => s.Text.StartsWith("Suggestions")));
});
Test("the road map of a project: how far, how long, and what waits for approval", () =>
{
    var text = J(new { phases = new object[] {
        new { name = "Plan", state = "done", hours = new[] { 1, 2 } },
        new { name = "Build", state = "running", hours = new[] { 4, 8 }, steps = new object[] { new { name = "Server", done = true }, new { name = "Page", done = false } } },
        new { name = "Look", state = "review", hours = new[] { 1, 1 } },
        new { name = "Ship", state = "open", hours = new[] { 1, 2 } } } });
    var rows = Way.Rows(text);
    // 1, a half and nothing twice, of four.
    Same("NowLook waits for your approval|NoteRoad map · 38 %|DonePlan|NowBuild|DoneServer|OpenPage|NowLook · to approve|OpenShip", string.Join("|", rows.Select(s => $"{s.Mark}{s.Text}")));
    Same(("Look is approved. Go on with: Ship.", "≈ 3–6 h left", "4–8 h", "", ""), (rows[0].Copy, rows[1].Time, rows[3].Time, rows[2].Time, rows[6].Time));
    Same("Road map · 100 %|A", string.Join("|", Way.Rows("""{"phasen":[{"name":"A","stand":"fertig","schritte":[{"name":"x","fertig":true}]}]}""").Select(s => s.Text)));
    Same("A is approved.", Way.Rows("""{"phasen":[{"name":"A","stand":"abnahme"}]}""")[0].Copy);
    Same("1.5–2 h", Way.Rows("""{"phases":[{"name":"A","hours":[1.4,2.1]}]}""")[1].Time);
    Same(80, Way.Rows(J(new { phases = new[] { new { name = new string('a', 200) } } }))[1].Text.Length);
    foreach (var none in new[] { "", "{", "[]", "{}", """{"phases":[]}""", """{"phases":7}""" }) Same(0, Way.Rows(none).Count, none);

    var folder = Path.Combine(temp, "proj");
    foreach (var no in new[] { "", "docs", @"\\server\share", folder }) Same(0, Way.Of(no).Count, no);
    Directory.CreateDirectory(Path.Combine(folder, "docs"));
    var file = Path.Combine(folder, "docs", "roadmap.json");
    File.WriteAllText(file, text);
    Same(8, Way.Of(folder).Count);
    Same(true, ReferenceEquals(Way.Of(folder), Way.Of(folder)), "read once");
    // Shown with the session, and while it rests; what waits is seen without opening anything.
    Write("way/projects/a/s.jsonl", new { type = "user", cwd = folder, timestamp = Ago(9), message = new { role = "user", content = "x" } }, Row("assistant", 5, Say("ok"), "end_turn"));
    var card = new ClaudeSource(Path.Combine(temp, "way")).Look(NOW);
    Same("Look waits for your approval|Road map · 38 %", string.Join("|", Painter.Shown([card])[0].Subs.Where(s => s.Mark != Mark.Head).Select(s => s.Text)));
    File.WriteAllText(file, new string(' ', 300_000));
    Same(0, Way.Of(folder).Count, "too large");
});
Test("a tone when done or needed, and never a crash", () =>
{
    var (played, before) = (new List<long>(), Tone.Player);
    try
    {
        Tone.Player = s => played.Add(s.Length);
        Tone.Play(false);
        Tone.Play(true);
        Same(true, played.Count == 2 && played[0] > 1000 && played[1] > 1000 && played[0] != played[1]);
        Tone.Player = _ => throw new InvalidOperationException();
        Tone.Play(true);
    }
    finally { Tone.Player = before; }
    Same(false, new Settings().Sound);
});

Test("docs for each prompt: its entry comes and goes, and all else in a tool's file stays", () =>
{
    var home = Path.Combine(temp, "docshook"); Directory.CreateDirectory(home);
    DocsHook.Place In(string name, string on, bool isThere = true) => new(name, Path.Combine(home, name + ".json"), on, 10, () => isThere);
    DocsHook.Place[] places = [In("a", "UserPromptSubmit"), In("b", "BeforeAgent"), In("c", "UserPromptSubmit", false)];
    const string program = @"C:\Apps\LiveStatusTray.exe";
    File.WriteAllText(places[0].Path, """{"env":{"K":"é"},"hooks":{"UserPromptSubmit":[{"hooks":[{"type":"command","command":"mine"}]}],"Stop":[]}}""");
    Same(0, DocsHook.On(places).Length);
    DocsHook.Set(places, true, program);
    Same("a b", string.Join(" ", DocsHook.On(places)));
    Same(false, File.Exists(places[2].Path));
    string Text(int i) => string.Concat(File.ReadAllText(places[i].Path).Where(c => !char.IsWhiteSpace(c)));
    Same("""{"env":{"K":"é"},"hooks":{"UserPromptSubmit":[{"hooks":[{"type":"command","command":"mine"}]},{"hooks":[{"type":"command","command":"C:/Apps/LiveStatusTray.exe--emberjar-docs","timeout":10}]}],"Stop":[]}}""", Text(0));
    var before = File.GetLastWriteTimeUtc(places[0].Path);
    DocsHook.Set(places, true, program);
    Same(before, File.GetLastWriteTimeUtc(places[0].Path), "nothing to change");
    // Another program takes over, and a path with a space stands in quotes. One in a group with others leaves these alone.
    DocsHook.Follow(places, @"C:\My Apps\emberjar-node.exe");
    Same(true, Text(1).Contains("\\\"C:/MyApps/emberjar-node.exe\\\"--emberjar-docs") && !Text(1).Contains("LiveStatusTray"), Text(1));
    foreach (var (form, want) in new[] { (DocsHook.Form.PowerShell, "\"command\":\"&\\\"C:/MyApps/x.exe\\\"--emberjar-docs\""), (DocsHook.Form.Direct, "\"command\":\"C:/MyApps/x.exe\",\"args\":[\"--emberjar-docs\"]") })
    {
        DocsHook.Set([places[1] with { Form = form }], true, @"C:\My Apps\x.exe");
        Same((true, 1), (Text(1).Contains(want), DocsHook.On([places[1]]).Length), Text(1));
    }
    File.WriteAllText(places[1].Path, """{"hooks":{"BeforeAgent":[{"hooks":[{"command":"x emberjar-node --emberjar-docs"},{"command":"mine"}]},7]}}""");
    DocsHook.Set(places, false, program);
    Same("""{"hooks":{"BeforeAgent":[{"hooks":[{"command":"mine"}]},7]}}""", Text(1));
    Same("""{"env":{"K":"é"},"hooks":{"UserPromptSubmit":[{"hooks":[{"type":"command","command":"mine"}]}],"Stop":[]}}""", Text(0));
    Same(true, File.ReadAllText(places[0].Path + ".before-live-status").StartsWith("{\"env\""));
    // Alone in the file it leaves nothing behind.
    File.Delete(places[1].Path); DocsHook.Set([places[1]], true, program); DocsHook.Set([places[1]], false, program);
    Same("{}", Text(1));
    // What it does not understand is not touched, and the others are changed all the same.
    foreach (var bad in new[] { "// no", "[]", """{"hooks":7}""", """{"hooks":{"UserPromptSubmit":7}}""", """{"hooks":{},"hooks":{}}""" })
    {
        File.WriteAllText(places[0].Path, bad);
        var said = "";
        try { DocsHook.Set(places, true, program); } catch (IOException e) { said = e.Message; }
        Same((true, bad, "b"), (said.StartsWith("a: ") && said.Contains("nothing was changed"), File.ReadAllText(places[0].Path), string.Join(" ", DocsHook.On(places))), bad);
        DocsHook.Follow(places, program);
        DocsHook.Set([places[1]], false, program);
    }
    Same("Claude Code,Codex,Gemini CLI", string.Join(",", DocsHook.Places().Select(p => p.Name)));
    _ = DocsHook.Places().Select(p => p.IsThere()).ToList();
});
Test("docs for each prompt: on by itself once the hub has answered, and never against the person", () =>
{
    var file = Path.Combine(temp, "default-hooks.json");
    File.WriteAllText(file, """{"model":"x"}""");
    DocsHook.Place[] places = [new("A", file, "UserPromptSubmit", 10, () => true), new("B", Path.Combine(temp, "no-such-tool.json"), "UserPromptSubmit", 10, () => false)];
    string Try(Settings s, bool isConnected = true) => string.Join(",", DocsHook.ByDefault(s, isConnected, places, "C:/app.exe"));
    Settings Paired(bool? docs = null) => new() { HubUrl = "http://hub:1", HubToken = "t", Docs = docs };
    Same(("", "", "", 0), (Try(Paired(), false), Try(new()), Try(Paired(false)), DocsHook.On(places).Length), "not connected, no hub, switched off");
    var s = Paired();
    Same(("A", "", (bool?)true), (Try(s), Try(s), s.Docs), "once");
    Same(true, Settings.Load().Docs, "kept");
    Same(true, File.ReadAllText(file).Contains("\"model\""));
    // On already, by an older version: there is nothing to tell. A file that can't be read stays as it is.
    Same("", Try(Paired()));
    File.WriteAllText(file, "{ torn");
    s = Paired();
    Same(("", true, "{ torn"), (Try(s), s.Docs, File.ReadAllText(file)));
    Same((null, false), (Settings.Read("{}").Docs, Settings.Read("""{"Docs":false}""").Docs));
    Same(false, Settings.IsOwn, "these tests never see one's own files");
});
Test("docs for each prompt: what a project uses is read from its own files", () =>
{
    var root = Path.Combine(temp, "deps"); var inner = Path.Combine(root, "web", "src");
    Directory.CreateDirectory(inner); Directory.CreateDirectory(Path.Combine(root, ".git"));
    File.WriteAllText(Path.Combine(root, "web", "package.json"), """{"dependencies":{"react":"^19.1.0","own":"workspace:*","fork":"me/fork","@a/b":"latest"},"devDependencies":{"zod":"~4"},"peerDependencies":[],}""");
    File.WriteAllText(Path.Combine(root, "package.json"), """{"dependencies":{"react":"18.0.0"}}""");
    File.WriteAllText(Path.Combine(root, "requirements-dev.txt"), "# all\n-r x.txt\nhttpx[http2]>=0.27.1 # web\nmine @ file:///x\nhttps://x/y.whl\nPyYAML ; python_version < \"3.9\"\n");
    File.WriteAllText(Path.Combine(root, "pyproject.toml"), "[project]\nname = \"x\"\ndependencies = [\n  \"fastapi>=0.115\",\n  \"rich\"\n]\n[project.optional-dependencies]\ndev = [\"pytest==8.1\"]\n[tool.poetry.dependencies]\npython = \"^3\"\nDjango = \"^5.1\"\nlocal = { path = \"../x\" }\n[tool.other]\ny = \"z\"\n");
    Same("react 19.1.0 npm|@a/b  npm|zod 4 npm|httpx 0.27.1 pypi|PyYAML  pypi|fastapi 0.115 pypi|rich  pypi|pytest 8.1 pypi|Django 5.1 pypi", string.Join("|", DocsHook.DepsOf(inner).Select(d => $"{d.Name} {d.Version} {d.Kind}")));
    foreach (var no in new[] { "", "web", @"\\server\share", Path.Combine(temp, "gone", "far") }) Same(0, DocsHook.DepsOf(no).Count(d => d.Name == "react"));
    File.WriteAllText(Path.Combine(root, "web", "package.json"), "{ not json");
    Same("18.0.0", DocsHook.DepsOf(inner).First(d => d.Name == "react").Version);
});
Test("docs for each prompt: a project goes by the name of its folder and of its repository", () =>
{
    var root = Path.Combine(temp, "projects", "shop"); var inner = Path.Combine(root, "web", "src"); Directory.CreateDirectory(inner); Directory.CreateDirectory(Path.Combine(root, ".git"));
    Same(("src shop", "shop"), (string.Join(" ", DocsHook.ProjectOf(inner)), string.Join(" ", DocsHook.ProjectOf(root))));
    foreach (var no in new[] { "", "web", @"\\server\share" }) Same(0, DocsHook.ProjectOf(no).Length);
});
Test("docs for each prompt: the hub is asked, and whatever goes wrong the prompt goes on", () =>
{
    var root = Path.Combine(temp, "asks"); Directory.CreateDirectory(Path.Combine(root, ".git"));
    File.WriteAllText(Path.Combine(root, "package.json"), """{"dependencies":{"next":"15.1.0","secret-thing":"1","chart.js":"4"}}""");
    var paired = new Settings { HubUrl = "http://hub:1", HubToken = "ej_k" };
    string Run(object input, Func<HttpRequestMessage, HttpResponseMessage>? answer = null, Settings? settings = null, string? raw = null)
    {
        using var to = new MemoryStream();
        DocsHook.Run(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(raw ?? JsonSerializer.Serialize(input))), to, settings ?? paired, new Stub(answer ?? (_ => throw new InvalidOperationException("not to be asked")))).GetAwaiter().GetResult();
        return System.Text.Encoding.UTF8.GetString(to.ToArray());
    }
    object Prompt(string prompt, string on = "UserPromptSubmit") => new { hook_event_name = on, prompt, cwd = root, session_id = "s1" };
    HttpResponseMessage Json(string text) => new(System.Net.HttpStatusCode.OK) { Content = new StringContent(text) };
    var (asked, key) = ("", "");
    HttpResponseMessage Hub1(HttpRequestMessage q) { (asked, key) = (q.RequestUri + " " + q.Content!.ReadAsStringAsync().Result, q.Headers.Authorization!.ToString()); return Json("""{"text":"use “x”"}"""); }
    var said = Run(Prompt("draw with chartjs in Next.js"), Hub1);
    using (var doc = JsonDocument.Parse(said)) Same(("UserPromptSubmit", "use “x”"), (doc.RootElement.Get("hookSpecificOutput")!.Value.Text("hookEventName"), doc.RootElement.Get("hookSpecificOutput")!.Value.Text("additionalContext")));
    Same(("""http://hub:1/api/lookup {"prompt":"draw with chartjs in Next.js","session":"s1","project":["asks"],"past":false,"deps":[{"name":"next","kind":"npm","version":"15.1.0"},{"name":"chart.js","kind":"npm","version":"4"}]}""", "Bearer ej_k"), (asked, key));
    Run(Prompt("next"), Hub1, new() { HubUrl = "http://hub:1", HubToken = "ej_k", History = true }); Same(true, asked.Contains("\"past\":true"), "earlier conversations only where they are kept");
    Same(true, Run(Prompt("next", "BeforeAgent"), Hub1).Contains("BeforeAgent"));
    Run(Prompt(new string('x', 9000)), Hub1); Same(true, asked.Length < 8200);
    // Not asked at all.
    foreach (var no in new[] { "", "  ", "/clear", "<task-notification>x" }) Same("{}", Run(Prompt(no)));
    Same("{}", Run(Prompt("next", "Stop")));
    Same("{}", Run(Prompt("next"), settings: new()));
    Same("{}", Run("", raw: "no json")); Same("{}", Run("", raw: "[]"));
    // Asked in vain.
    Same("{}", Run(Prompt("next"), _ => Json("""{"text":""}""")));
    Same("{}", Run(Prompt("next"), _ => Json("<html>")));
    Same("{}", Run(Prompt("next"), _ => new(System.Net.HttpStatusCode.Unauthorized)));
    Same("{}", Run(Prompt("next"), _ => throw new HttpRequestException("gone")));
    Same("{}", Run(Prompt("next"), _ => throw new TaskCanceledException()));
});
Test("the trades, progress lines and guesses of agents are those of the panel", () =>
{
    Same("suche plan technik test grafik code allround", string.Join(" ", new[] { ("Explore", "x"), ("Plan", "x"), ("statusline-setup", "x"), ("a", "Review the change"), ("a", "Draw a logo"), ("a", "Fix it"), ("a", "Hm") }.Select(x => Trades.Of(x.Item1, x.Item2, []))));
    Same("text", Trades.Of("a", "Hm", Trades.Count("Translate the readme")));
    Same(13 - 1, Trades.Names.Select(Trades.NameOf).Distinct().Count());
    Same(Trades.Names.Count(), Trades.Names.Select(t => Look.OfTrade(t, true)).Distinct().Count());
    Same(null, Trades.Progress("The STATUS is fine"));
    Same((99, "done"), Trades.Progress("- STATUS: 100 % – done"));
    TimeSpan S(double s) => TimeSpan.FromSeconds(s);
    Same((S(60), 0.5), Trades.Rest(S(60), 50, S(60), null));
    Same((S(90), 0.5), Trades.Rest(S(60), 50, S(60), S(180)));
    Same((null, (double?)0.1), Trades.Rest(S(60), 10, S(6), null));
    Same((S(5), 0.5), Trades.Rest(S(60), null, null, null, S(5), 0.5));
    Same("time left unknown,takes longer than estimated,almost done,≈ 40 s left,≈ 2 min left,≈ 3 h left", string.Join(",", new TimeSpan?[] { null, S(-1), S(9), S(42), S(125), S(10000) }.Select(Trades.LeftText)));
    Same((null, S(2)), (Trades.Median([]), Trades.Median([S(9), S(1), S(2)])));
});
Test("Claude: commands in the background show until they end, while the session is open", () =>
{
    object Ran(double ago, string call, string task) => new { type = "user", timestamp = Ago(ago), toolUseResult = new { backgroundTaskId = task }, message = new { role = "user", content = Result(call) } };
    string Note(string task, string status) => $"<task-notification>\n<task-id>{task}</task-id>\n<summary>x</summary>\n{status}\n</task-notification>";
    object[] on = [new { type = "ai-title", aiTitle = "Made up" }, new { type = "custom-title", customTitle = "Drawing styles" }, new { type = "ai-title", aiTitle = "Made up" },
        Row("user", 1500, "x"), UseAt(1240, "c1", "Bash", new { command = "secret", description = "Run the app" }), Ran(1240, "c1", "b1"), UseAt(20, "c2", "PowerShell", new { description = "Run all checks" }), Ran(17, "c2", "b2"),
        UseAt(16, "c3", "Bash", new { description = "Not behind" }), Made("c3", "x")];
    object[] rest = [.. on, Row("assistant", 15, Say("ok"), "end_turn")];
    var since = NOW.AddDays(-2);
    Card Of(params object[] rows) { Write("behind/projects/a/s.jsonl", rows); return new ClaudeSource(Path.Combine(temp, "behind")) { Since = pid => Host.Since(pid) is null ? null : since }.Look(NOW); }
    Same("", Lines(Of(rest)), "its process is gone");
    Write($"behind/sessions/{Environment.ProcessId}.json", new { sessionId = "s" });
    var card = Of(rest);
    Same((State.Idle, "idle · 2 in background", "Drawing styles|Background tasks · 2|.●Run the app|.●Run all checks"), (card.State, card.Word, Lines(card)));
    Same("20h 40m 17m 0s", string.Join(" ", card.Subs.Skip(2).Select(s => s.Time)));
    // News on the way is no end. The end comes by itself, in the queue or as a message, or it is stopped.
    Same(4, Of([.. rest, new { type = "queue-operation", content = Note("b1", "<event>x</event>") }]).Subs.Count);
    foreach (var end in new object[] { new { type = "queue-operation", content = Note("b1", "<status>completed</status>") }, new { type = "attachment", attachment = new { prompt = Note("b1", "<status>failed</status>") } } })
        Same("Drawing styles|Background tasks · 1|.●Run all checks", Lines(Of([.. rest, end])));
    Same(false, Lines(Of([.. rest, Row("user", 1, Note("b1", "<status>completed</status>"))])).Contains("Run the app"));
    Same(false, Lines(Of([.. rest, UseAt(1, "st", "TaskStop", new { task_id = "b2" })])).Contains("Run all checks"));
    // Begun by a program that has ended since: they ended with it, though nobody wrote it down.
    since = NOW.AddMinutes(-60);
    Same("Drawing styles|Background tasks · 1|.●Run all checks", Lines(Of(rest)));
    since = NOW.AddDays(-2);
    // Two at once: the name of the session, not of its folder.
    Write("behind/projects/a/t.jsonl", Row("user", 1, "x"), UseAt(1, "r", "Read", new { file_path = "a.cs" }));
    Same("Session|●Read a.cs|Drawing styles|Background tasks · 2|.●Run the app|.●Run all checks", Lines(Of(rest)));
});
Test("each session has its head and keeps its place, and a line that opens shows the others", () =>
{
    Told Of(string folder, double ago) => new("Terminal", "m", Turn.Running, NOW.AddMinutes(-ago))
        { Folder = folder, Project = "house", Id = folder, Total = 9, Done = 1, Subs = [.. StepList.Few([(Mark.Done, "old"), (Mark.Now, "now " + folder), .. Enumerable.Range(0, 7).Select(i => (Mark.Open, $"n{i}"))], 0, [])] };
    var card = Cards.Of("Claude", true, [Of("b", 1), Of("a", 2)], NOW);
    Same("a|✓1 step done|●now a|○n0|○n1|○5 more open|b|✓1 step done|●now b|○n0|○n1|○5 more open", Lines(card));
    Same(("house · Terminal", "working · 1 of 9 · 11 %", State.Working), (card.Subs[0].About, card.Subs[0].Time, card.Subs[0].State));
    Same(Lines(card), Lines(Cards.Of("Claude", true, [Of("a", 1), Of("b", 2)], NOW)));
    Same("Terminal", Cards.Of("Claude", true, [Of("house", 1)], NOW).Subs[0].About, "the project is not said twice");
    // Opened by a click on its line, and only there.
    Card[] shown = Painter.Shown([card]);
    var tall = Painter.Tall(shown, 96);
    var hits = Enumerable.Range(0, tall).Select(y => Painter.At(shown, y, 96)).ToList();
    Same("Claude|a|/done Claude|a|/open Claude|b|/done Claude|b|/open", string.Join(" ", hits.Select(h => h.Key).Where(k => k != "").Distinct()));
    Same((true, false, 80), (hits[10].IsTop, hits[80].IsTop, hits.Count(h => h.Key != "")));
    Painter.Toggle("Claude|b|/open");
    shown = Painter.Shown([card]);
    Same("a|✓1 step done|●now a|○n0|○n1|○5 more open|b|✓1 step done|●now b|○n0|○n1|○5 more open|○n2|○n3|○n4|○n5|○n6", Lines(shown[0]));
    Same(tall + 100, Painter.Tall(shown, 96));
    Painter.Toggle("Claude|b|/open");
    Same(tall, Painter.Tall(Painter.Shown([card]), 96));
});
Test("the opened island: a line opens, a word does nothing, the lid and a tool's row close it", () => Picture.OnScreen(() =>
{
    var card = Cards.Of("Claude", true, [new("Terminal", "m", Turn.Running, NOW) { Folder = "a", Id = "isl", Subs = [.. StepList.Few([.. Enumerable.Range(0, 7).Select(i => (Mark.Open, $"n{i}"))], 0, [])] }], NOW);
    using var island = new Island(new() { Island = false }, null);
    island.Tell([card]);
    int Tall() { using var p = island.Picture(96); return p.Height; }
    var small = Tall();
    island.Click(5);
    var open = Tall();
    Same((true, true), (island.IsOpen, open > small));
    var shown = Painter.Shown([card]);
    var line = Enumerable.Range(0, open).First(y => Painter.At(shown, y, 96).Key != "") + 18 + 5;
    // On a screen of another scale the lid is taller; the rest of the test is for 100 %.
    if (island.DeviceDpi == 96)
    {
        island.Click(line - 25);
        Same((true, open), (island.IsOpen, Tall()), "a step");
        island.Click(line);
        Same((true, open + 100), (island.IsOpen, Tall()), "opened");
        island.Click(line);
        Same((true, open), (island.IsOpen, Tall()), "closed again");
        island.Click(40);
        Same(false, island.IsOpen, "the tool's row");
        island.Click(5);
    }
    island.Click(3);
    Same((false, small), (island.IsOpen, Tall()));
}));
Test("every tool has its own figure, and all moods can be drawn at any size", () =>
{
    Same("", string.Join(" ", Tools.All().Select(p => p.Id).Except(Figures.Tools)));
    using var image = new Bitmap(200, 150);
    using var g = Graphics.FromImage(image);
    foreach (var tool in Figures.Tools)
        foreach (var mood in Enum.GetValues<Figures.Mood>())
            for (var step = 0; step < 40; step++) { Figures.Tile(g, tool, mood, step, new(0, 0, 60 + step * 3, 45 + step * 2)); Figures.Small(g, tool, mood, step, new(0, 0, 28, 24)); }
    Figures.Mood Of(State s, double sec) => Figures.MoodOf(new("", s, "", "", "", NOW.AddSeconds(-sec)), NOW);
    Same("Works Asks Asks Failed Done Sleeps Sleeps", string.Join(" ", Of(State.Working, 0), Of(State.Waiting, 0), Of(State.Maybe, 0), Of(State.Error, 0), Of(State.Idle, 5), Of(State.Idle, 60), Of(State.Quiet, 5)));
    Same((true, false), (Figures.Has("claude"), Figures.Has("other")));
    Figures.AreOn = false;
    Same(false, Figures.Has("claude"));
    Figures.AreOn = true;
});
Test("updates: only a newer, finished release of this app, from this repository", () =>
{
    const string ours = "https://github.com/cfdfireman/Claude-Live-Status/releases/download/";
    object Rel(string tag, string url = ours + "x", bool draft = false, bool prerelease = false, string? digest = null) =>
        new { tag_name = tag, draft, prerelease, assets = new[] { new { name = "LiveStatusTray.exe", browser_download_url = url, digest = digest ?? "sha256:" + new string('a', 64) } } };
    string Of(string skip, params object[] all) { using var d = JsonDocument.Parse(J(all)); return Updater.Pick(d.RootElement, new(0, 4, 0), skip)?.Version.ToString() ?? "-"; }
    Same("0.10.0", Of("", Rel("tray-v0.5.0"), Rel("tray-v0.10.0"), Rel("tray-v0.9.0")));
    Same("-", Of("", Rel("tray-v0.4.0"), Rel("tray-v0.3.0"), Rel("v9.0.0"), Rel("tray-vnext")));
    Same("-", Of("0.5.0", Rel("tray-v0.5.0")), "did not start here");
    Same("-", Of("", Rel("tray-v0.5.0", draft: true), Rel("tray-v0.5.0", prerelease: true), Rel("tray-v0.5.0", digest: "")));
    Same("-", Of("", Rel("tray-v0.5.0", "https://example.com/x"), Rel("tray-v0.5.0", "https://github.com/other/repo/releases/download/x")));
    Same((true, true, ""), (Settings.Read("{}").AutoUpdate, new Settings().AutoUpdate, Settings.Read("{\"SkipVersion\":null}").SkipVersion));
});
Test("updates: whether there is none, or nobody could say", () =>
{
    // GitHub itself: nothing is newer than 99.
    var exe = Path.Combine(temp, "ask", "app.exe");
    Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
    using var stop = new CancellationTokenSource();
    // The net may fail for a moment: three times is a failure.
    var none = new Updater.Answer(null, false);
    for (var i = 0; i < 3 && !none.IsSure; i++)
    {
        if (i > 0) Thread.Sleep(2000);
        none = new Updater(exe, new(99, 0, 0)).Fetch("", stop.Token).Result;
    }
    // It answers 60 questions an hour for each connection to the net. Once they are used up, this says nothing about the app.
    if (!none.IsSure)
    {
        using var web = new HttpClient(); web.DefaultRequestHeaders.UserAgent.ParseAdd("LiveStatusTray");
        using var limit = JsonDocument.Parse(web.GetStringAsync("https://api.github.com/rate_limit").Result);
        if (limit.RootElement.GetProperty("resources").GetProperty("core").GetProperty("remaining").GetInt32() == 0) { Console.WriteLine("      not asked: GitHub's limit for this connection is used up"); return; }
    }
    Same(new Updater.Answer(null, true), none, "needs the net:");
    Same(0, Directory.GetFiles(Path.GetDirectoryName(exe)!).Length);
    // A folder that is not there: found, but it cannot be laid down.
    var told = "";
    Same(new Updater.Answer(null, false), new Updater(Path.Combine(temp, "none", "app.exe"), new(0, 0, 1)).Fetch("", stop.Token, v => told = v.ToString()).Result);
    Same(true, told != "");
});
Test("updates: the new one takes the place, and one that does not start gives it back", () =>
{
    var exe = Path.Combine(temp, "up", "app.exe");
    Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
    void Lay() { File.WriteAllText(exe, "old"); File.WriteAllText(exe + ".new", "new"); }
    var started = new List<string>();
    Lay();
    Same(true, Updater.Apply(exe, (f, a) => { started.Add(File.ReadAllText(f) + a); return true; }));
    Same("new--updated", string.Join(" ", started));
    new Updater(exe, new(1, 0, 0)).Tidy();
    Same("app.exe", string.Join(" ", Directory.GetFiles(Path.GetDirectoryName(exe)!).Select(Path.GetFileName)));
    started.Clear();
    Lay();
    Same(false, Updater.Apply(exe, (f, a) => { started.Add(File.ReadAllText(f) + a); return a == ""; }));
    Same("new--updated old", string.Join(" ", started));
    // Nothing there to put in its place.
    File.Delete(exe + ".new");
    Same((false, "old"), (Updater.Apply(exe, (_, _) => true), File.ReadAllText(exe)));
    Same(false, Updater.Start(exe, ""), "no program at all");
});
Test("long lists are short, two sessions are told apart, and one long at rest shows no steps", () =>
{
    var many = Enumerable.Range(1, 9).Select(i => (i < 4 ? Mark.Done : i == 4 ? Mark.Now : Mark.Open, $"s{i}")).ToList();
    Same("3 steps done|s4|s5|s6|3 more open", string.Join("|", Cards.Fold(StepList.Few(many, 0, []).ToList(), new HashSet<string>()).Select(s => s.Text)));
    Told One(string folder, Turn turn) => new("", "m", turn, NOW) { Subs = [new(Mark.Now, "a")], Total = 1, Folder = folder };
    Same("p|●a|q|●a", Lines(Cards.Of("Claude", true, [One("p", Turn.Running), One("q", Turn.Running)], NOW)));
    Same("p|○a", Lines(Cards.Of("Claude", true, [One("p", Turn.Done)], NOW)));
    Same("", Lines(Cards.Of("Claude", true, [One("p", Turn.Done)], NOW.AddMinutes(11))));
});

// --- Gemini, by the cases of hooks/others/others.test.tsx ---------------------

Test("Antigravity: the same turns as in the panel", () =>
{
    object asked = new { type = "USER_INPUT", status = "DONE", created_at = Ago(9) };
    object Calls(string status) => new { type = "PLANNER_RESPONSE", status, created_at = Ago(8), model = "gemini-4-neon-high", tool_calls = new[] { new { name = "x" } } };
    object Ran(string status) => new { type = "GENERIC", status, created_at = Ago(7) };
    object says = new { type = "PLANNER_RESPONSE", status = "DONE", created_at = Ago(6), model = "gemini-4-neon-low" };
    Same(false, Read(new AntigravityReader()).IsMain);
    Same(Turn.Running, Read(new AntigravityReader(), asked).Turn);
    Same(Turn.Running, Read(new AntigravityReader(), asked, Calls("DONE")).Turn);
    Same(Turn.Running, Read(new AntigravityReader(), asked, Calls("DONE"), Ran("DONE")).Turn);
    var all = Read(new AntigravityReader(), asked, Calls("DONE"), Ran("DONE"), says, new { type = "SYSTEM_MESSAGE" });
    Same((Turn.Done, "gemini-4-neon-low", true), (all.Turn, all.Model, all.IsMain));
    Same(NOW.AddMinutes(-6), all.LastAt);
    Same(Turn.Done, Read(new AntigravityReader(), asked, Calls("CANCELED")).Turn);
    Same(Turn.Failed, Read(new AntigravityReader(), asked, Calls("ERROR")).Turn);
    Same(Turn.Done, Read(new AntigravityReader(), asked, Calls("DONE"), Ran("CANCELED")).Turn);
    Same("", Read(new AntigravityReader(), 7, new { created_at = "soon", model = 3 }).Model);
});
Test("Gemini CLI: the same turns as in the panel", () =>
{
    object user = new { id = "u", type = "user", timestamp = Ago(5) };
    object First(string status) => new { id = "a", type = "gemini", timestamp = Ago(4), model = "gemini-3-pro", toolCalls = new[] { new { status } } };
    object second = new { id = "b", type = "gemini", timestamp = Ago(3) };
    Same(Turn.Running, Read(new GeminiCliReader(), user).Turn);
    Same(Turn.Running, Read(new GeminiCliReader(), user, First("success")).Turn);
    var all = Read(new GeminiCliReader(), user, First("success"), second);
    Same((Turn.Done, "gemini-3-pro"), (all.Turn, all.Model));
    Same(Turn.Done, Read(new GeminiCliReader(), user, First("cancelled")).Turn);
    Same(Turn.Failed, Read(new GeminiCliReader(), user, new { type = "error" }, new { type = "info" }).Turn);
    Same(false, Read(new GeminiCliReader(), new { kind = "subagent" }).IsMain);
    Same(Turn.Running, Read(new GeminiCliReader(), new { messages = new[] { user, First("success") } }).Turn);
    var line = new Dictionary<string, object> { ["$set"] = new { lastUpdated = Ago(1), messages = new[] { second } } };
    Same(NOW.AddMinutes(-1), Read(new GeminiCliReader(), line).LastAt);
});
Test("Gemini: all three places are found, and an agent's own log comes last", () =>
{
    var folder = Path.Combine(temp, "gemini");
    Same("Not found on this computer", new GeminiSource(folder).Look(NOW).Main);
    Directory.CreateDirectory(Path.Combine(folder, "tmp"));
    Same("No session yet", new GeminiSource(folder).Look(NOW).Main);
    Write("gemini/tmp/p/chats/session-1.jsonl", new { sessionId = "s", kind = "main" }, new { type = "gemini", timestamp = Ago(30), model = "gemini-3-pro" });
    Write("gemini/tmp/p/chats/session-2.jsonl", new { sessionId = "t", kind = "subagent" }, new { type = "user", timestamp = Ago(1) });
    var card = new GeminiSource(folder).Look(NOW);
    Same((State.Idle, "Gemini 3 Pro", "Gemini CLI"), (card.State, card.Main, card.Source));
    Write("gemini/antigravity/conversations/abc-1.db");
    Write("gemini/antigravity/brain/abc-1/.system_generated/logs/transcript.jsonl", new { type = "USER_INPUT", created_at = Ago(2) });
    card = new GeminiSource(folder).Look(NOW);
    Same((State.Working, "Antigravity"), (card.State, card.Source));
});

// --- Hermes, on real databases -------------------------------------------------

const string TABLES = "CREATE TABLE sessions (id TEXT PRIMARY KEY, model TEXT, title TEXT, started_at REAL NOT NULL, ended_at REAL, last_activity_at REAL, turn_started_at REAL); CREATE TABLE messages (id INTEGER PRIMARY KEY, session_id TEXT, role TEXT, content TEXT, timestamp REAL);";
double S(double minutes) => NOW.AddMinutes(-minutes).ToUnixTimeSeconds();
Test("Hermes: a database in use is read, and nothing beside it changes", () =>
{
    var home = Directory.CreateDirectory(Path.Combine(temp, "my hermes ä #1")).FullName;
    using var db = new Db(Path.Combine(home, "state.db"));
    db.Do($"PRAGMA journal_mode=WAL; {TABLES} INSERT INTO sessions VALUES ('old','x','secret',1,2,3,NULL),('new','nous/hermes-ü','secret',{S(9)},NULL,{S(1)},{S(2)});");
    string Files() => string.Join("|", Directory.GetFiles(home).Order().Select(f => { using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); try { return f + Convert.ToHexString(MD5.HashData(s)); } catch (IOException) { return f + s.Length; } }));
    var before = Files();
    // As in real use: within one process SQLite would share the index between the one who writes and the one who reads.
    using (var other = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, ["hermes", home, NOW.ToString("O")]) { RedirectStandardOutput = true })!)
    {
        Same("Working True", other.StandardOutput.ReadToEnd());
        other.WaitForExit();
    }
    Same(before, Files(), "files");
    var source = new HermesSource([home]);
    Same(State.Working, source.Look(NOW).State);
    db.Do("UPDATE sessions SET turn_started_at = NULL WHERE id = 'new'");
    Same(State.Working, source.Look(NOW.AddSeconds(2)).State, "within the pause");
    Same(State.Idle, source.Look(NOW.AddSeconds(8)).State, "after the pause");
});
Test("Hermes: a closed, older database with fewer columns goes by who spoke last", () =>
{
    var home = Directory.CreateDirectory(Path.Combine(temp, "old")).FullName;
    using (var db = new Db(Path.Combine(home, "state.db")))
        db.Do($"CREATE TABLE sessions (id TEXT PRIMARY KEY, model TEXT, started_at REAL NOT NULL); CREATE TABLE messages (id INTEGER PRIMARY KEY, session_id TEXT, role TEXT, timestamp REAL); INSERT INTO sessions VALUES ('a','m1',{S(50)}),('b','m2',{S(90)}); INSERT INTO messages VALUES (1,'b','user',{S(3)});");
    var card = new HermesSource([home]).Look(NOW);
    Same((State.Working, "m2"), (card.State, card.Main));
    Same(1, Directory.GetFiles(home).Length, "files");
});
Test("Hermes: profiles count, and what is no database says so", () =>
{
    var home = Path.Combine(temp, "h3");
    Same("Not found on this computer", new HermesSource([home]).Look(NOW).Main);
    Write("h3/config.yaml", "x");
    Same("No session yet", new HermesSource([home]).Look(NOW).Main);
    Write("h3/state.db", new string('x', 5000));
    Same("Its sessions can't be read", new HermesSource([home]).Look(NOW).Main);
    Directory.CreateDirectory(Path.Combine(home, "profiles", "work"));
    using (var db = new Db(Path.Combine(home, "profiles", "work", "state.db"))) db.Do($"{TABLES} INSERT INTO sessions VALUES ('n','m','t',{S(9)},NULL,{S(1)},NULL);");
    Same("work", new HermesSource([home]).Look(NOW).Source);
});
Test("Hermes: never asks for words or titles", () =>
{
    foreach (var never in new[] { "content", "title", "system_prompt", "user_id", ";" })
        Same(false, HermesSource.QuestionOf(["model", "last_activity_at", "ended_at", "turn_started_at"]).Contains(never), never);
    Same("file:///C:/my%20%23%20home%3F/state.db?mode=ro&immutable=1", HermesSource.UriOf(@"C:\my # home?\state.db", false));
});

// --- tools added later: by samples made after their source code ---------------

object Ev(double ago, string type, object payload) => new { timestamp = Ago(ago), type, payload };
object CodexMeta(string id, string originator, object source) => Ev(9, "session_meta", new { id, cwd = @"C:\work\shop", originator, source });
Test("Codex: turns, plan, question, error, and the program it runs in", () =>
{
    object start = Ev(5, "event_msg", new { type = "task_started" });
    object[] on = [CodexMeta("A", "codex_vscode", "vscode"), start, Ev(5, "turn_context", new { model = "gpt-x", cwd = @"C:\work\shop" })];
    var r = Read(new CodexReader(), on);
    Same((Turn.Running, "gpt-x", "shop", Apps.Code), (r.Turn, r.Model, r.Folder, r.App));
    object Fc(string name, string id, object arguments) => Ev(4, "response_item", new { type = "function_call", name, call_id = id, arguments = J(arguments) });
    object Out(string id) => Ev(3, "response_item", new { type = "function_call_output", call_id = id });
    r = Read(new CodexReader(), [.. on, Fc("update_plan", "p", new { plan = new[] { new { step = "Fix", status = "in_progress" } } }), Fc("shell", "s", new { })]);
    Same((Turn.Running, "Now Fix"), (r.Turn, string.Join("|", r.List.Steps.Select(s => $"{s.Mark} {s.Text}"))));
    Same(Turn.Asking, Read(new CodexReader(), [.. on, Fc("request_user_input", "q", new { })]).Turn);
    Same(Turn.Running, Read(new CodexReader(), [.. on, Fc("request_user_input", "q", new { }), Out("q")]).Turn);
    Same(Turn.Done, Read(new CodexReader(), [.. on, Ev(1, "event_msg", new { type = "task_complete" })]).Turn);
    Same(Turn.Failed, Read(new CodexReader(), [.. on, Ev(1, "event_msg", new { type = "task_complete", error = new { message = "x" } })]).Turn);
    Same(Turn.Done, Read(new CodexReader(), [.. on, Ev(1, "event_msg", new { type = "turn_aborted" })]).Turn);
    Same((Apps.Terminal, "Terminal"), CodexReader.Where("codex-tui"));
    Same((Apps.Desktop, "Desktop app"), CodexReader.Where("Codex Desktop"));
    Same(("", "other"), CodexReader.Where("other"));
});
Test("Codex: an old session taken up again is found, its agents stand beneath it", () =>
{
    var home = Path.Combine(temp, "codex");
    Same("Not found on this computer", new CodexSource(home).Look(NOW).Main);
    Write("codex/sessions/2026/01/02/rollout-a.jsonl", CodexMeta("A", "codex-tui", "cli"), Ev(5, "event_msg", new { type = "task_started" }));
    Write("codex/sessions/2026/12/28/rollout-b.jsonl", CodexMeta("B", "codex-tui", new { subagent = new { thread_spawn = new { parent_thread_id = "A", agent_nickname = "Ada" } } }), Ev(2, "event_msg", new { type = "task_started" }));
    var card = new CodexSource(home).Look(NOW);
    Same((State.Working, "Terminal", "shop|↳ Ada"), (card.State, card.Source, Lines(card)));
});
Test("Copilot: permissions and questions wait, rounds go on, agents and errors count", () =>
{
    object D(string type, object data, double ago = 2) => new { type, timestamp = Ago(ago), data };
    object[] on = [D("session.start", new { selectedModel = "m1", context = new { cwd = @"C:\demo" } }), D("user.message", new { content = "x" }), D("assistant.turn_start", new { turnId = "0", model = "m2" })];
    Turn Of(params object[] more) => Read(new CopilotReader(), [.. on, .. more]).Turn;
    Same(Turn.Running, Of());
    object asks = D("permission.requested", new { requestId = "p" });
    Same(Turn.Asking, Of(asks));
    Same(Turn.Running, Of(asks, D("permission.completed", new { requestId = "p" })));
    Same(Turn.Asking, Of(D("tool.execution_start", new { toolCallId = "t", toolName = "ask_user" })));
    Same(Turn.Running, Of(D("tool.execution_start", new { toolCallId = "t", toolName = "ask_user" }), D("tool.execution_complete", new { toolCallId = "t" })));
    Same(Turn.Done, Of(D("assistant.turn_end", new { turnId = "0" })));
    Same(Turn.Running, Of(D("subagent.started", new { toolCallId = "s", agentDisplayName = "Ada" }), D("assistant.turn_end", new { turnId = "0" })));
    Same(Turn.Failed, Of(asks, D("session.error", new { errorType = "x" })));
    Same(Turn.Done, Of(asks, D("abort", new { })));
    Write("copilot/session-state/s1/events.jsonl", [.. on, D("assistant.turn_end", new { turnId = "0" }, 0.02)]);
    File.WriteAllText(Path.Combine(temp, "copilot/session-state/s1/workspace.yaml"), "id: s1\nclient_name: github/cli\nlast_client_name: github/autopilot\n");
    var source = new CopilotSource(Path.Combine(temp, "copilot"), []);
    var card = source.Look(NOW);
    Same((State.Working, "Desktop app", "m2"), (card.State, card.Source, card.Main));
    Same(State.Idle, source.Look(NOW.AddSeconds(6)).State);
    Write("copilot/session-state/s1/events.jsonl", on);
    File.WriteAllText(Path.Combine(temp, "copilot/session-state/s1/inuse.999999999.lock"), "");
    Same(State.Idle, source.Look(NOW).State, "its process is gone");
});
Test("VS Code chat: changes are followed by their path, and an old open state is no news", () =>
{
    long at = NOW.AddMinutes(-1).ToUnixTimeMilliseconds();
    object K(int kind, object[] k, object v) => new { kind, k, v };
    object first = new { kind = 0, v = new { requests = new[] { new { modelId = "old", timestamp = at, modelState = new { value = 1 } } } } };
    object next = K(2, ["requests"], new[] { new { modelId = "copilot/demo", timestamp = at, modelState = new { value = 0 } } });
    object todo = K(2, ["requests", 1, "response"], new[] { new { kind = "toolInvocationSerialized", toolSpecificData = new { kind = "todoList", todoList = new[] { new { title = "Fix", status = "in-progress" } } } } });
    Turn Of(params object[] l) => Read(new CodeChatReader(), l).Turn;
    Same(Turn.Done, Of(first));
    Same(Turn.Running, Of(first, next));
    Same(Turn.Asking, Of(first, next, K(1, ["requests", 1, "modelState"], new { value = 4 })));
    Same(Turn.Done, Of(first, next, K(1, ["requests", 1, "modelState"], new { value = 1, completedAt = at })));
    Same(Turn.Failed, Of(first, next, K(1, ["requests", 1, "modelState"], new { value = 1 }), K(1, ["requests", 1, "result"], new { errorDetails = new { message = "x" } })));
    Same(Turn.Done, Of(first, next, new { kind = 2, k = new[] { "requests" }, i = 1 }));
    Same(Turn.Running, Of(first, next, K(1, ["requests", 9, "modelState"], new { value = 4 })));
    Write("user/workspaceStorage/h/chatSessions/c.jsonl", first, next, todo);
    File.WriteAllText(Path.Combine(temp, "user/workspaceStorage/h/workspace.json"), "{\"folder\":\"file:///c%3A/my%20shop\"}");
    var source = new CopilotSource(Path.Combine(temp, "none"), [Path.Combine(temp, "user")]);
    var card = source.Look(NOW);
    Same((State.Working, "demo", "my shop|●Fix"), (card.State, card.Main, Lines(card)));
    Same("my shop", source.Find(NOW).Sessions[0].Folder);
    Same(State.Idle, source.Look(NOW.AddMinutes(4)).State);
});
Test("Cursor: the end of the transcript tells, also when it is taken back", () =>
{
    object Say2(string role, object part) => new { role, message = new { content = new[] { part } } };
    object user = Say2("user", new { type = "text", text = "x" });
    object todo = Say2("assistant", new { type = "tool_use", name = "TodoWrite", input = new { todos = new[] { new { content = "Fix", status = "in_progress" } } } });
    object End(string status) => new { type = "turn_ended", status };
    var source = new CursorSource(Path.Combine(temp, "cursor"));
    State Of(params object[] l) { Write("cursor/projects/p/agent-transcripts/a/a.jsonl", l); return source.Look(NOW).State; }
    Same(State.Working, Of(user, todo));
    Same("●Fix", Lines(source.Look(NOW)));
    Same(State.Idle, Of(user, todo, End("success")));
    Same(State.Working, Of(user, todo, user));
    Same(State.Error, Of(user, End("error")));
    Same(State.Waiting, Of(user, Say2("assistant", new { type = "tool_use", name = "AskQuestion" })));
});
double Ms(double ago) => NOW.AddMinutes(-ago).ToUnixTimeMilliseconds();
Test("OpenCode: the newer database tells when it is busy, its steps, questions and agents", () =>
{
    var path = Path.Combine(Directory.CreateDirectory(Path.Combine(temp, "oc")).FullName, "opencode.db");
    using (var db = new Db(path))
        db.Do($$$$"""
            CREATE TABLE session_v2 (id TEXT, parent_id TEXT, directory TEXT, title TEXT, agent TEXT, model TEXT, time_updated INT, time_busy INT, time_idle INT, idle_outcome TEXT, time_archived INT);
            CREATE TABLE session_part (session_id TEXT, type TEXT, time_updated INT, data TEXT);
            INSERT INTO session_v2 VALUES ('a',NULL,'C:/work/shop','secret','build','{"id":"m1"}',{{{{Ms(60)}}}},{{{{Ms(30)}}}},{{{{Ms(50)}}}},NULL,NULL),('b','a','C:/x','t','explore','{"id":"m2"}',{{{{Ms(60)}}}},{{{{Ms(3)}}}},NULL,NULL,NULL);
            INSERT INTO session_part VALUES ('a','tool',{{{{Ms(1)}}}},'{"name":"todowrite","state":{"status":"completed","input":{"todos":[{"content":"Fix","status":"in_progress"}]}}}');
            """);
    Card Of() => new OpenCodeSource(path, "OpenCode").Look(NOW);
    var card = Of();
    Same((State.Working, "m1", "shop|●Fix|.↳ explore"), (card.State, card.Main, Lines(card)));
    using (var db = new Db(path)) db.Do($$$$"""INSERT INTO session_part VALUES ('a','tool',{{{{Ms(1)}}}},'{"name":"question","state":{"status":"running"}}');""");
    Same(State.Waiting, Of().State);
    using (var db = new Db(path)) db.Do($"UPDATE session_v2 SET time_idle = {Ms(0)}, idle_outcome = 'failed'");
    Same(State.Error, Of().State);
});
Test("OpenCode and Kilo: the older database goes by the last message", () =>
{
    var path = Path.Combine(Directory.CreateDirectory(Path.Combine(temp, "kilo")).FullName, "kilo.db");
    using (var db = new Db(path))
        db.Do($$$$"""
            CREATE TABLE session (id TEXT, parent_id TEXT, directory TEXT, time_updated INT);
            CREATE TABLE message (id TEXT, session_id TEXT, time_created INT, time_updated INT, data TEXT);
            CREATE TABLE todo (session_id TEXT, content TEXT, status TEXT, position INT);
            INSERT INTO session VALUES ('a',NULL,'C:/work/shop',{{{{Ms(2)}}}});
            INSERT INTO message VALUES ('1','a',1,{{{{Ms(2)}}}},'{"role":"user"}'),('2','a',2,{{{{Ms(2)}}}},'{"role":"assistant","modelID":"m1","time":{"created":1}}');
            INSERT INTO todo VALUES ('a','Two','pending',1),('a','One','completed',0);
            """);
    Card Of() => new OpenCodeSource(path, "Kilo Code").Look(NOW);
    Same((State.Working, "shop|✓1 step done|○Two"), (Of().State, Lines(Of())));
    using (var db = new Db(path)) db.Do("""UPDATE message SET data = '{"role":"assistant","modelID":"m1","time":{"created":1,"completed":2}}' WHERE id = '2'""");
    Same(State.Idle, Of().State);
    using (var db = new Db(path)) db.Do("""UPDATE message SET data = '{"role":"assistant","modelID":"m1","time":{"created":1},"error":{"name":"x"}}' WHERE id = '2'""");
    Same(State.Error, Of().State);
});
Test("Cline and Roo: the status file, a process that is gone, and the kind of the last message", () =>
{
    var source = new ClineSource(Path.Combine(temp, "cline"), [(Path.Combine(temp, "roo"), "Roo in VS Code")]);
    Same(false, source.IsThere());
    State Of(string status, int pid) { Write("cline/s/s.json", new { status, pid, model = "m", cwd = @"C:\demo" }); return source.Look(NOW).State; }
    Same(State.Working, Of("running", Environment.ProcessId));
    Same(State.Error, Of("running", 999999999));
    Same(State.Idle, Of("completed", 1));
    Directory.Delete(Path.Combine(temp, "cline"), true);
    State Roo(double ago, params object[] m)
    {
        var path = Write("roo/t/ui_messages.json");
        File.WriteAllText(path, J(m));
        File.SetLastWriteTimeUtc(path, NOW.UtcDateTime.AddSeconds(-ago));
        return source.Look(NOW).State;
    }
    object say = new { ts = 1, type = "say", say = "text", text = "[{\"ts\":5,\"type\":\"ask\"}]" };
    Same(State.Working, Roo(9, say));
    Same(State.Waiting, Roo(9, say, new { ts = 2, type = "ask", ask = "tool", text = "{\"ts\":7}" }));
    Same(State.Working, Roo(1, say, new { ts = 2, type = "ask", ask = "tool" }), "just asked");
    Same(State.Idle, Roo(9, say, new { ts = 2, type = "ask", ask = "completion_result" }));
});
Test("what is switched off is not shown, or not even read", () =>
{
    var reads = 0;
    Provider[] tools = [new("a", "A", () => true, _ => { reads++; return new(true, [new("VS Code", "m", Turn.Running, NOW) { App = Apps.Code }, new("Terminal", "m", Turn.Done, NOW) { App = Apps.Terminal }]); }), new("b", "B", () => true, _ => throw new Exception())];
    Same("Working None", string.Join(" ", new Watcher(tools, new()).Look(NOW).Select(c => c.State)));
    Same("Idle", string.Join(" ", new Watcher(tools, new() { OffTools = ["b"], OffApps = [Apps.Code] }).Look(NOW).Select(c => c.State)));
    Same("Only in apps that are switched off", new Watcher(tools, new() { OffTools = ["b"], OffApps = [Apps.Code, Apps.Terminal] }).Look(NOW)[0].Main);
    reads = 0;
    Same(0, new Watcher(tools, new() { OffTools = ["a", "b"] }).Look(NOW).Length);
    Same(0, reads);
    Same("2 1 5 4", string.Join(" ", new[] { "{}", "{\"Refresh\":0}", "{\"Refresh\":99}", "{\"Refresh\":4}" }.Select(s => Settings.Read(s).Refresh)));
    // Settings of the version before, and broken ones.
    Same((true, 0), (Settings.Read("{\"Notify\":true}").Notify, Settings.Read("{\"OffTools\":null}").OffTools.Length));
    Same(false, Settings.Read("nonsense").Island);
});
Test("the test with sample agents goes through every state, and leaves nothing behind", () =>
{
    var start = DateTimeOffset.UtcNow;
    // A temporary folder of its own: other tests, and the app itself, make such samples at the same time.
    var (temp, was) = (Directory.CreateTempSubdirectory("live-status-alone-"), Environment.GetEnvironmentVariable("TMP"));
    using var back = new Undo(() => { Environment.SetEnvironmentVariable("TMP", was); temp.Delete(true); });
    Environment.SetEnvironmentVariable("TMP", temp.FullName); Same(temp.FullName, Path.GetTempPath().TrimEnd('\\'));
    int Left() => Directory.GetDirectories(Path.GetTempPath(), "live-status-sample-*").Length;
    var before = Left();
    var watcher = new Watcher([], new() { OffTools = ["codex"], OffApps = [Apps.Terminal] }) { Demo = new(start) };
    var seen = new Dictionary<int, Card[]>();
    for (var s = 0; s < 95; s++) seen[s] = watcher.Look(start.AddSeconds(s));
    string At(int s) => string.Join(" ", seen[s].Select(c => c.State));
    Same("Working Working Working Working", At(18));
    Same("Working Working Waiting Working", At(24));
    Same("Working Maybe Working Working", At(33));
    Same("Waiting Working Working Idle", At(60));
    Same("Idle Idle Error Idle", At(90));
    Same("2 sessions", seen[25][0].Source);
    Same("shop|✓1 step done|●Build the parts|.↳ Build the cart|..●Write the cart|..↳ Look up the prices|...✓1 step done|...●Read the prices|..○Test the cart|.↳ Build the search|..✓1 step done|..●Test the search|.↳ Check the design|..●Compare the pages|..○List what differs|○Ask about the colors|○Update the docs|Background tasks · 2|.●Run the shop for a look at it|.●Run all the tests|website|●Find the broken link|○Fix it", Lines(seen[25][0]));
    Same("app|✓1 step done|●Fix what fails|.↳ Ada", Lines(seen[50][1]));
    Same("api|↳ Reviewer", Lines(seen[40][2]));
    Same(before + 1, Left());
    Same(0, watcher.Look(start.AddSeconds(95)).Length, "over");
    Same((true, before), (watcher.Demo is null, Left()));
    // Stopped before its end.
    watcher.Demo = new(start);
    watcher.Look(start);
    watcher.Demo = null;
    watcher.Look(start);
    Same(before, Left());
});
Test("steps: how long they took tells when the others may be done", () =>
{
    var plan = (string[] marks) => new { items = marks.Select((m, i) => new { content = "s" + i, status = m }).ToArray() };
    object Plan(double ago, params string[] marks) => UseAt(ago, "p" + ago, "mcp__ccd_turn__update_plan", plan(marks));
    object Next(double ago) => UseAt(ago, "n" + ago, "mcp__ccd_turn__update_plan", new { advance = true });
    Pace Of(params object[] rows) => Read(new ClaudeReader(false), rows).List.PaceAt(NOW);
    object[] on = [Row("user", 61, "x"), Plan(60, "in_progress", "pending", "pending", "pending"), Next(50), Next(20)];
    Same((TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(20)), (Of(on).Each!.Value, Of(on).Spent!.Value));
    // One step already tells; those ticked off together tell nothing.
    Same(TimeSpan.FromMinutes(10), Of(on[..3]).Each!.Value); Same(null, Of(on[..2]).Each); Same(TimeSpan.FromMinutes(10), Of(on[0], on[1], Next(50), Next(49.99), Next(49.98)).Each!.Value);
    // The same list given whole again goes on where it was.
    Same(Of(on), Of([.. on[..2], Plan(50, "completed", "in_progress", "pending", "pending"), Plan(20, "completed", "completed", "in_progress", "pending")]));
    // The person was away for 25 minutes, or a question stood open: no step's time runs.
    Same(new TimeSpan(0, 8, 20), Of(on[0], on[1], Next(50), Row("assistant", 45, Say("ok"), "end_turn"), Row("user", 20, "go on"), Next(20), Next(10)).Each!.Value, "10, 5 and 10 minutes");
    Same(TimeSpan.FromMinutes(5), Of(on[0], on[1], Next(50), Next(45), UseAt(40, "q", "AskUserQuestion", new { }), Row("user", 0, Result("q"))).Spent!.Value);
    // The guess: what is left of this one, and the usual time for each after it. One that is late gets a quarter more.
    var pace = new Pace(TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(4), NOW);
    Same((6.0, 26.0), ((pace.Due(0)! - NOW).Value.TotalMinutes, (pace.Due(2)! - NOW).Value.TotalMinutes));
    Same(5.0, ((pace with { Spent = TimeSpan.FromMinutes(20) }).Due(0)! - NOW).Value.TotalMinutes);
    Same(10.0, ((pace with { Spent = null }).Due(1)! - NOW).Value.TotalMinutes);
    Same((null, ""), ((pace with { Each = null }).Due(3), pace.Text(null)));
    // Told as finely as it is worth: to the minute, then five, then a quarter of an hour.
    string At(double minutes) => NOW.AddMinutes(minutes).ToLocalTime().ToString("t");
    Same(("~" + At(4), "~" + At(25), "~" + At(120)), (pace.Text(NOW.AddMinutes(3.2)), pace.Text(NOW.AddMinutes(21)), pace.Text(NOW.AddMinutes(106))));
    Same($"~{NOW.AddDays(1).ToLocalTime():ddd} {At(0)}", pace.Text(NOW.AddDays(1)));
});
Test("without steps the time left is a rough guess from earlier turns, and each tool at work has one", () =>
{
    TimeSpan S(double s) => TimeSpan.FromSeconds(s);
    // Of ten turns, those that went on longer than this one: half of them were over by then.
    List<Lap> Laps(params double[] s) => [.. s.Select(x => new Lap(S(x)))];
    var past = Laps([.. Enumerable.Range(1, 10).Select(i => i * 60.0)]);
    Same((S(360), S(180), S(100)), (Turns.Left(past, S(0)).Left, Turns.Left(past, S(300)).Left, Turns.Left(past, S(500)).Left));
    // Hardly any was as long, or this is the first one of all.
    Same((S(300), S(20), S(240)), (Turns.Left(past, S(600)).Left, Turns.Left(Laps(1, 1, 1, 1, 1, 1, 1, 1), S(10)).Left, Turns.Left([], S(0)).Left));
    var turns = new Turns();
    Told Of(Turn turn, string left = "", DateTimeOffset? began = null) => new("Terminal", "m", turn, NOW) { Folder = "shop", Left = left, Began = began };
    Told At(Told t, double after, params Lap[] known) => turns.Guess([t], known, NOW.AddSeconds(after)).Single();
    Same(("≈ 4 min left", true), (At(Of(Turn.Running), 0).Left, At(Of(Turn.Running), 1).IsRough));
    // What steps tell counts for more, and nobody guesses while it waits for the person.
    Same(("≈ 9 min left", false, ""), (At(Of(Turn.Running, "≈ 9 min left"), 2).Left, At(Of(Turn.Running, "x"), 2).IsRough, At(Of(Turn.Asking), 3).Left));
    // Each turn seen to its end teaches something; a failed or a very short one does not.
    At(Of(Turn.Done), 60);
    for (var i = 1; i < 8; i++) { At(Of(Turn.Running), i * 100); At(Of(i == 7 ? Turn.Failed : Turn.Done), i * 100 + 60); }
    Same("≈ 60 s left", At(Of(Turn.Running), 1000).Left, "seven of its own and the usual ones"); At(Of(Turn.Done), 1060); At(Of(Turn.Running), 1100); At(Of(Turn.Done), 1101);
    Same("≈ 60 s left", At(Of(Turn.Running), 1200).Left);
    Same("≈ 30 s left", At(Of(Turn.Running, began: NOW.AddSeconds(1170)), 1200).Left, "its log knows when it began");
    for (var i = 0; i < 210; i++) { At(Of(Turn.Running), 2000 + i * 100); At(Of(Turn.Done), 2030 + i * 100); }
    Same("≈ 30 s left", At(Of(Turn.Running), 90000).Left, "only the last ones count");
    // Claude's own log tells it, for the list, the island and the hub.
    Write("rough/projects/shop/s.jsonl", [.. Enumerable.Range(0, 9).SelectMany(i => new[] { Row("user", 200 - i * 10, "x"), Row("assistant", 195 - i * 10, Say("ok"), "end_turn") }),
        new { type = "user", cwd = @"C:\work\shop", timestamp = Ago(1), message = new { role = "user", content = "y" } }, UseAt(0.5, "r", "Read", new { file_path = "a" })]);
    var source = new ClaudeSource(Path.Combine(temp, "rough"));
    var card = new Watcher([new("claude", "Claude", () => true, source.Find)], new()).Look(NOW).Single();
    Same(("≈ 4 min left, rough guess", "≈ 4 min left"), (card.Subs[0].Due, card.Left));
    Same("Read a · ≈ 4 min left", Island.Says([card]).Single().About);
    Same("working · ≈ 4 min left", Cards.Of("X", true, [new("", "", Turn.Running, NOW) { Left = "≈ 4 min left" }], NOW).Word, "where a session has no head of its own");
});
Test("the time left: prompts of about the same length count more, a range says where half ended, and it checks itself", () =>
{
    TimeSpan S(double s) => TimeSpan.FromSeconds(s);
    // Ten turns of a short prompt took a minute and some, ten of a long one about half an hour.
    List<Lap> past = [.. Enumerable.Range(0, 20).Select(i => new Lap(S(i % 2 == 0 ? 60 + i : 1800 + i), i % 2 == 0 ? 30 : 3000, NOW.AddMinutes(i)))];
    var (brief, large, unknown) = (Turns.Left(past, S(0), 30).Left, Turns.Left(past, S(0), 3000).Left, Turns.Left(past, S(0)).Left);
    Same((true, true, S(1801)), (brief < S(80), large > S(1800), unknown));
    // The range: a quarter ended before it, a quarter after it. None where there is too little to go by.
    List<Lap> even = [.. Enumerable.Range(1, 12).Select(i => new Lap(S(i * 60)))];
    Same((S(240), S(600)), Turns.Left(even, S(0)).Range!.Value); Same((S(120), S(300)), Turns.Left(even, S(360)).Range!.Value); Same((null, null), (Turns.Left(even, S(500)).Range, Turns.Left(even.Take(7).ToList(), S(0)).Range));
    Same("2–12 min|10–50 s|40 s–3 min|80 min–3 h|2–5 h||10 s–2 min", string.Join("|", new[] { (100.0, 720.0), (3, 52), (40, 200), (4800, 10800), (7200, 18000), (290, 310), (1, 120) }.Select(r => Turns.InWords(S(r.Item1), S(r.Item2)))));
    Told Run(IReadOnlyList<Lap> known, string left = "") => new Turns().Guess([new("", "", Turn.Running, NOW) { Left = left, Asked = 5 }], known, NOW).Single();
    string Due(Told t) => Cards.Of("X", true, [t with { Folder = "a", Id = "1" }, new("", "", Turn.Running, NOW) { Folder = "b", Id = "2" }], NOW).Subs.First(s => s.Mark == Mark.Head).Due;
    Same(("≈ 7 min left, often 4–10 min", "≈ 7 min left"), (Due(Run(even)), Run(even).Left)); Same("≈ 4 min left, rough guess", Due(Run([]))); Same("≈ 9 min left", Due(Run(even, "≈ 9 min left")));
    // Only the last ones are kept, in the order they ended, and none too short to tell anything.
    List<Lap> kept = []; for (var i = 0; i < 205; i++) Lap.Add(kept, S(10 + i), 1, NOW); Lap.Add(kept, S(4), 1, NOW); Lap.Add(kept, null, 1, NOW);
    Same((200, S(15)), (kept.Count, kept[0].Took)); Same("2,3", string.Join(",", Lap.Last([new(S(9), 3, NOW.AddDays(2)), new(S(9), 2, NOW)]).Select(l => l.Asked)));
    // Always the same: always right. Wild: seldom. Too few: nothing is said.
    List<Lap> Many(int n, Func<int, double> took) => [.. Enumerable.Range(0, n).Select(i => new Lap(S(took(i)), 0, NOW.AddMinutes(i)))];
    Same((32, 1.0, 1.0), Turns.Check(Many(40, _ => 50))!.Value); Same(null, Turns.Check(Many(27, _ => 50))); Same(null, Turns.Check([]));
    Same(true, Turns.Check(Many(60, i => i % 2 == 0 ? 10 : 2000)) is { Turns: 52, Close: < 0.7 });
    // What a log tells: how long, and with how many letters; never the letters.
    Write("laps/projects/shop/s.jsonl", [.. Enumerable.Range(0, 30).SelectMany(i => new[] { Row("user", 200 - i * 5, new string('x', 7)), Row("assistant", 198 - i * 5, Say("ok"), "end_turn") }), Row("user", 1, "fix this")]);
    var source = new ClaudeSource(Path.Combine(temp, "laps")); var found = source.Find(NOW);
    Same((30, 7, S(120), 8), (found.Past.Count, found.Past[^1].Asked, found.Past[^1].Took, found.Sessions.Single().Asked));
    var watcher = new Watcher([new("claude", "Claude", () => true, source.Find), new("x", "X", () => true, _ => new(true, []))], new());
    Same(null, watcher.Accuracy()); watcher.Look(NOW); Same((22, 1.0, 1.0), watcher.Accuracy()!.Value);
    Write("lapx/sessions/2026/12/28/rollout-a.jsonl", CodexMeta("A", "codex-tui", "cli"), Ev(30, "event_msg", new { type = "task_started" }), Ev(30, "event_msg", new { type = "user_message", message = "hello" }), Ev(29, "event_msg", new { type = "user_message", message = "more words" }),
        Ev(20, "event_msg", new { type = "task_complete" }), Ev(19, "event_msg", new { type = "task_started" }), Ev(18, "event_msg", new { type = "task_complete", error = "no" }), Ev(17, "event_msg", new { type = "task_started" }), Ev(16, "event_msg", new { type = "turn_aborted" }), Ev(3, "event_msg", new { type = "task_started" }), Ev(3, "event_msg", new { type = "user_message", message = "abc" }));
    var codex = new CodexSource(Path.Combine(temp, "lapx")).Find(NOW);
    Same("00:10:00 5", string.Join("|", codex.Past.Select(l => $"{l.Took} {l.Asked}"))); Same((NOW.AddMinutes(-3), 3), (codex.Sessions.Single().Began!.Value, codex.Sessions.Single().Asked));
    using var window = new SettingsWindow(new(), Tools.All(), () => { }, new Hub(new(), "t"));
    Same(true, window.Guesses.Text.Contains("once there are enough")); window.Tell((52, 0.34, 0.5)); Same(true, window.Guesses.Text.Contains("last 52 turns: 34") && window.Guesses.Text.Contains("50"));
});
Test("what goes to a tool's AI model and what comes from it, each by its own time", () =>
{
    string Of(WebUse? w) => w is null ? "none" : $"{w.What} {(NOW - w.AskedAt)?.TotalMinutes} {(NOW - w.GotAt)?.TotalMinutes} {w.Bytes}";
    Same("AI model 5  0", Of(Read(new ClaudeReader(false), Row("user", 5, "x")).Ai));
    Same("AI model 5 4 0", Of(Read(new ClaudeReader(false), Row("user", 5, "x"), UseAt(4, "r", "Read", new { file_path = "a" })).Ai));
    Same("AI model 3 4 0", Of(Read(new ClaudeReader(false), Row("user", 5, "x"), UseAt(4, "r", "Read", new { file_path = "a" }), Row("user", 3, Result("r"))).Ai), "what a tool brought goes there too");
    var claude = new Card("Claude", State.Working, "working", "m", "", NOW) { Tool = "claude", Ai = new(NOW.AddSeconds(-1), NOW, 0, WebUse.Model) };
    var row = Flow.Row(false, [], [claude], NOW)!;
    Same(("Internet → this PC: Claude, AI model, now", 2), (row.Word, row.Flow!.Lanes.Count));
    using var doc = JsonDocument.Parse(Hub.Body([claude, claude with { Ai = null }], "t"));
    var tools = doc.RootElement.Items("tools").ToList();
    Same((NOW.ToUnixTimeMilliseconds(), JsonValueKind.Null), (tools[0].Get("ai")!.Value.GetProperty("got").GetInt64(), tools[1].GetProperty("ai").ValueKind));
});
Test("the list tells what is pending and when it may be done, and so does the hub", () =>
{
    var steps = new[] { "completed", "completed", "in_progress", "pending", "pending", "pending", "pending" }.Select((m, i) => new { content = "s" + i, status = m }).ToArray();
    object Plan(double ago, int at) => UseAt(ago, "p" + ago, "TodoWrite", new { todos = steps.Select((s, i) => new { s.content, status = i < at ? "completed" : i == at ? "in_progress" : "pending" }) });
    Write("due/projects/shop/s.jsonl", new { type = "user", cwd = @"C:\work\shop", timestamp = Ago(30), message = new { role = "user", content = "x" } }, Plan(30, 0), Plan(20, 1), Plan(10, 2), UseAt(4, "r", "Read", new { file_path = "a" }));
    Card Look() => new ClaudeSource(Path.Combine(temp, "due")).Look(NOW);
    string At(double minutes) => "~" + NOW.AddMinutes(minutes).ToLocalTime().ToString("t");
    var card = Look();
    // Each took ten minutes and this one has had ten: a quarter more for it, then ten for each of the four.
    Same($"4 pending · done {At(45)}", card.Subs[0].Due);
    Same($"10m 0s · ≈ 3 min left|{At(15)}|{At(25)}||", string.Join("|", card.Subs.Skip(2).Select(s => s.Time)) + "|");
    Same($"{At(35)} {At(45)}", string.Join(" ", card.All.Where(s => s.In != "" && s.Mark == Mark.Open).Select(s => s.Time)));
    using (var doc = JsonDocument.Parse(Hub.Body([card], "t"))) Same($"Claude Code · {card.Subs[0].Due}", doc.RootElement.Items("tools").Single().Items("lines").First().Text("about"));
    Same(true, Painter.InWords([card]).Contains(card.Subs[0].Due));
    // Over: nothing is guessed any more, and what was not done is not promised.
    File.AppendAllText(Path.Combine(temp, "due/projects/shop/s.jsonl"), J(Row("assistant", 1, Say("ok"), "end_turn")) + "\n");
    Same(("", false), (Look().Subs[0].Due, Look().All.Any(s => s.Time.StartsWith('~'))));
});
Test("the list is made larger by its edges, and never too small or off the screen", () =>
{
    const Edges All = Edges.Left | Edges.Right | Edges.Top | Edges.Bottom;
    var size = new Size(400, 300);
    Same((Edges.Left, Edges.Right, Edges.Top, Edges.Bottom, Edges.None), (Sizer.At(new(2, 150), size, All, 96), Sizer.At(new(399, 150), size, All, 96), Sizer.At(new(200, 0), size, All, 96), Sizer.At(new(200, 295), size, All, 96), Sizer.At(new(10, 150), size, All, 96)));
    Same((Edges.Right | Edges.Bottom, Edges.Right, Edges.None), (Sizer.At(new(385, 290), size, All, 96), Sizer.At(new(398, 290), size, Edges.Right, 96), Sizer.At(new(200, 0), size, Edges.Left, 96)));
    Same(5, new[] { Edges.None, Edges.Left, Edges.Top, Edges.Right | Edges.Bottom, Edges.Left | Edges.Bottom }.Select(Sizer.CursorFor).Distinct().Count());
    Rectangle screen = new(0, 0, 1920, 1040), from = new(500, 200, 400, 300);
    Same(new Rectangle(400, 200, 500, 300), Sizer.Drag(from, Edges.Left, -100, 50, screen, 96));
    Same(new Rectangle(500, 200, 460, 340), Sizer.Drag(from, Edges.Right | Edges.Bottom, 60, 40, screen, 96));
    Same(new Rectangle(500, 0, 400, 500), Sizer.Drag(from, Edges.Top, 0, -900, screen, 96));
    Same(new Rectangle(600, 360, 300, 140), Sizer.Drag(from, Edges.Left | Edges.Top, 900, 900, screen, 96));
    var s = new Settings();
    Same((400, 250, 200), (Sizer.Wide(s, screen, 96), Sizer.High(s, 250, 900, 96), Sizer.High(s, 250, 200, 96)));
    Sizer.Keep(s, Edges.Left, new(750, 999), 144);
    Same((500, 0, 750), (s.ListWide, s.ListHigh, Sizer.Wide(s, screen, 144)), "only what was dragged is kept, for any scale");
    Sizer.Keep(s, Edges.Bottom, new(1, 600), 96);
    Same((600, 500), (Sizer.High(s, 250, 900, 96), Sizer.High(s, 250, 500, 96)));
    Sizer.Forget(s, Edges.Right); Sizer.Forget(s, Edges.Top);
    Same((0, 0), (s.ListWide, s.ListHigh));
    Same((300, 140, 0), (new Settings { ListWide = 5 }.ListWide, new Settings { ListHigh = 5 }.ListHigh, new Settings { ListWide = -5 }.ListWide));
});
Parts.Part Bit(string kind, int from, int to, string id = "", int y = 1032) => new(kind, id, new(from, y, to - from, 48));
const string TrayBit = "SystemTray.NormalButton", AppBit = "Taskbar.TaskListButtonAutomationPeer";
Test("taskbar: the arrow is found by what it is, and so is where the programs end", () =>
{
    Rectangle bar = new(0, 1032, 1920, 48);
    Parts.Part[] whole = [new("Taskbar.TaskbarFrameAutomationPeer", "TaskbarFrame", bar), new("Windows.UI.Input.InputSite.WindowClass", "", bar)], apps = [Bit("ToggleButton", 600, 648, "StartButton"), Bit(AppBit, 648, 692), Bit(AppBit, 692, 736)],
        tray = [Bit(TrayBit, 1560, 1592, "NotifyItemIcon"), Bit("SystemTray.OmniButton", 1700, 1800, "SystemTrayIcon"), Bit("SystemTray.ShowDesktopButton", 1908, 1920, "SystemTrayIcon")];
    Same(new Parts.Gap(1528, 736), Parts.Find([.. whole, .. apps, .. tray, Bit(TrayBit, 1528, 1560, "SystemTrayIcon")], bar));
    Same(new Parts.Gap(1560, 736), Parts.Find([.. whole, .. apps, .. tray], bar), "hidden icons are switched off");
    Same(new Parts.Gap(1700, 0), Parts.Find([.. whole, .. tray[1..]], bar), "no icons and no programs");
    // Start11 lies over the buttons of Windows, which are still there, but squeezed, and says nothing of its own. Then no place is taken for free, and none for full.
    Same(new Parts.Gap(1560, null), Parts.Find([.. whole, .. apps, .. tray, new("#32770", "", new(48, bar.Top + 4, 1480, 40))], bar)); Same(new Parts.Gap(1560, null), Parts.Find([.. whole, Bit(AppBit, 600, 620), Bit(AppBit, 620, 640), .. tray], bar));
    Same(new Parts.Gap(1560, 736), Parts.Find([.. whole, .. apps, .. tray, new("#32770", "", new(0, bar.Bottom - 1, bar.Width, 1))], bar), "a line at the edge hides nothing");
    Same(null, Parts.Find([.. whole, .. apps], bar), "a Windows that names them differently"); Same(null, Parts.Find([], bar));
    // What lies outside of it, has no width or belongs to another screen does not count.
    Same(new Parts.Gap(1560, 736), Parts.Find([.. apps, .. tray, Bit(TrayBit, 100, 100), Bit(TrayBit, -60, -20), Bit(TrayBit, 2000, 2040), Bit(TrayBit, 50, 90, "", 0), Bit(AppBit, 1800, 1850)], bar));
    Rectangle top = new(1920, 0, 2880, 72); Same(new Parts.Gap(4200, 3000), Parts.Find([new(AppBit, "", new(2940, 0, 60, 72)), new(TrayBit, "SystemTrayIcon", new(4200, 0, 48, 72)), new(TrayBit, "NotifyItemIcon", new(4248, 0, 48, 72))], top), "at the head, at 150 %, on a second place");
});
Test("taskbar: it is read beside, now and then, and what is known moves along meanwhile", () =>
{
    Rectangle screen = new(0, 0, 1920, 1080); Taskbar.Bar bar = new(new(0, 1032, 1920, 48), 1570, screen, screen);
    IReadOnlyList<Parts.Part> is_ = [Bit(AppBit, 600, 700), Bit(TrayBit, 1560, 1592)]; var (reads, fails) = (0, false); var on = Environment.CurrentManagedThreadId; using var gate = new ManualResetEventSlim(true);
    var parts = new Parts(() => { gate.Wait(5000); Interlocked.Increment(ref reads); if (Environment.CurrentManagedThreadId == on) throw new Exception("on the window's thread"); return fails ? throw new COMException() : is_; });
    (int, int?) At(double sec, Taskbar.Bar? b = null, bool waits = true) { var r = parts.On(b ?? bar, NOW.AddSeconds(sec)); if (waits) SpinWait.SpinUntil(() => !parts.IsReading, 5000); return (r.Clock, r.Apps); }
    gate.Reset(); Same((1570, null), At(0, waits: false), "nothing is known yet"); Same((1570, null), At(1, waits: false)); gate.Set(); SpinWait.SpinUntil(() => !parts.IsReading, 5000);
    Same((1560, 700), At(1)); Same((1560, 700), At(9)); Same(1, reads, "not each time");
    // One more icon by the clock: it moves at once, and is then looked at anew.
    is_ = [Bit(AppBit, 600, 900), Bit(TrayBit, 1528, 1560)]; gate.Reset(); Same((1528, 700), At(2, bar with { Clock = 1538 }, false)); gate.Set(); SpinWait.SpinUntil(() => !parts.IsReading, 5000); Same((1528, 900), At(3, bar with { Clock = 1538 })); Same(2, reads);
    fails = true; Same((1528, 900), At(20, bar with { Clock = 1538 })); Same((1528, 900), At(21, bar with { Clock = 1538 }), "the last answer stays"); Same(3, reads);
    // Another place: what was known of the old one is worth nothing.
    var moved = bar with { At = new(0, 0, 1920, 48) }; Same((1570, null), At(22, moved)); Same((1570, null), At(23, moved));
    Same((60, null), At(40, new(new(0, 0, 60, 1080), 60, screen, screen)), "upright"); Same(4, reads);
});
Test("the jar by the clock: every state has a picture of its own at each size, also without color, and it moves only for work", () =>
{
    State[] states = [State.None, State.Idle, State.Working, State.Maybe, State.Waiting, State.Error];
    // How light each pixel is over the taskbar: what is left where somebody sees no colors.
    static int[] Grays(Bitmap b, int back) => [.. from y in Enumerable.Range(0, b.Height) from x in Enumerable.Range(0, b.Width) let c = b.GetPixel(x, y) select (int)((c.R * .3 + c.G * .59 + c.B * .11) * c.A / 255 + back * (255 - c.A) / 255.0)];
    static double Apart(int[] a, int[] b) => a.Zip(b, (x, y) => Math.Abs(x - y)).Average();
    foreach (var isLight in new[] { false, true })
        foreach (var size in new[] { 16, 20, 24, 28, 32, 40, 48, 64 })
        {
            var (at, back) = ($"{size} pixels, {(isLight ? "light" : "dark")}", isLight ? 230 : 45);
            var all = states.Select(s => { using var b = Jar.Draw(s, 0, size, isLight); Same((size, size), (b.Width, b.Height));
                var seen = (from y in Enumerable.Range(0, size) from x in Enumerable.Range(0, size) where b.GetPixel(x, y).A > 60 select (x, y)).ToList();
                Same(true, seen.Min(p => p.y) <= size / 12 && seen.Max(p => p.y) >= size - 1 - size / 12 && seen.Min(p => p.x) <= size / 6 && seen.Max(p => p.x) >= size - 1 - size / 6, $"{s} fills its place, {at}");
                Same(true, b.GetPixel(0, 0).A < 20 && b.GetPixel(size - 1, 0).A < 20 && b.GetPixel(0, size - 1).A < 120, $"{s} has free corners, {at}");
                return Grays(b, back); }).ToList();
            for (var i = 0; i < all.Count; i++) for (var j = 0; j < i; j++) Same(true, Apart(all[i], all[j]) > 2.5, $"{states[i]} and {states[j]} without color, {at}: {Apart(all[i], all[j]):0.0}");
            Same(states.Length + 1, Enum.GetValues<State>().Length, "no state is forgotten here");
            Same(true, Moved(State.Quiet, 0).SequenceEqual(all[0]), "nothing recent is an empty jar too, " + at);
            int[] Moved(State s, int step) { using var b = Jar.Draw(s, step, size, isLight); return Grays(b, back); }
            Same(3, Enumerable.Range(0, Jar.Steps).Select(n => string.Join(",", Moved(State.Working, n))).Distinct().Count(), "up in two steps and down again, " + at);
            Same(true, Moved(State.Working, 1).SequenceEqual(Moved(State.Working, 1 + Jar.Steps)), "round and round");
            foreach (var s in states.Where(s => s != State.Working)) Same(true, Moved(s, 0).SequenceEqual(Moved(s, 1)), $"{s} stands still");
        }
});
Test("the signs in the list: one of its own for each state, where it was asked for", () =>
{
    var seen = Enum.GetValues<State>().Select(s => { using var b = new Bitmap(48, 48); using (var g = Graphics.FromImage(b)) Look.Sign(g, s, 0, new(16, 16, 16, 16));
        var on = (from y in Enumerable.Range(0, 48) from x in Enumerable.Range(0, 48) where b.GetPixel(x, y).A > 0 select (x, y, b.GetPixel(x, y).ToArgb())).ToList();
        Same(true, on.Count > 40 && on.All(p => p.x is >= 16 and < 32 && p.y is >= 16 and < 32), $"{s} stays in its place"); return string.Join(",", on); }).ToList();
    // Nothing found and nothing recent look the same.
    Same((seen.Count - 1, seen[(int)State.None]), (seen.Distinct().Count(), seen[(int)State.Quiet]));
});
Test("the jar as an icon: as large as asked for, and nothing of it stays behind", () =>
{
    foreach (var size in new[] { 16, 24, 32 }) 
    {
        using var icon = Look.Tray(State.Waiting, 0, size, false); Same(new Size(size, size), icon.Size);
        // What is kept is that of this state, step and taskbar, and no other.
        foreach (var (state, step, isLight) in new[] { (State.Working, 0, false), (State.Working, 2, false), (State.Idle, 2, false), (State.Idle, 2, true), (State.Working, 4, false) })
            using (var kept = Look.Tray(state, step, size, isLight)) using (var shown = new Bitmap(size, size)) using (var drawn = new Bitmap(size, size)) using (var jar = Jar.Draw(state, step, size, isLight))
            {
                // On a taskbar, by Windows itself: soft edges must not get darker on the way.
                using (var g = Graphics.FromImage(shown)) { g.Clear(Color.FromArgb(44, 44, 48)); g.DrawIcon(kept, 0, 0); }
                using (var g = Graphics.FromImage(drawn)) { g.Clear(Color.FromArgb(44, 44, 48)); g.DrawImageUnscaled(jar, 0, 0); }
                Same(0, Enumerable.Range(0, size * size).Count(n => { var (a, b) = (shown.GetPixel(n % size, n / size), drawn.GetPixel(n % size, n / size)); return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) > 9; }), $"{state} {step} {isLight} {size}");
            }
    }
    var me = System.Diagnostics.Process.GetCurrentProcess();
    (int, int) Held() { GC.Collect(); GC.WaitForPendingFinalizers(); return (Picture.GetGuiResources(me.Handle, 0), Picture.GetGuiResources(me.Handle, 1)); }
    Look.Tray(State.Working, 0, 16, false).Dispose(); var (pictures, icons) = Held();
    for (var i = 0; i < 300; i++) Look.Tray(State.Working, i, 16, false).Dispose();
    var (picturesNow, iconsNow) = Held();
    Same(true, picturesNow - pictures < 20 && iconsNow - icons < 20, $"{pictures} and {icons} before, {picturesNow} and {iconsNow} after");
});
Test("the real taskbar of this computer tells where its things are", () =>
{
    if (Taskbar.Find() is not { } bar || bar.At.Width <= bar.At.Height) return;
    IReadOnlyList<Parts.Part> all = []; Task.Run(() => all = Parts.Read()).Wait(20_000);
    Same(true, all.Count > 0); if (Parts.Find(all, bar.At) is { } gap) Same(true, gap.Arrow > bar.At.Left + bar.At.Width / 2 && (gap.Apps is not { } end || end < gap.Arrow) && Math.Abs(gap.Arrow - bar.Clock) < 200);
});
Test("the pill on the taskbar: one tool, one short thing, and how many others", () =>
{
    Card C(string name, State state, string left = "", string steps = "") => new(name, state, state == State.Waiting ? "needs you" : "working", "", "", NOW) { Left = left, Steps = steps, Going = "3m 12s" };
    string B(string shows, params Card[] all) { var (state, name, about, more) = Island.Brief(all, shows); return $"{state} {name} {about} {more}"; }
    Same("Working Claude ≈4 min 0", B("left", C("Claude", State.Working, "≈ 4 min left · 3 pending"))); Same("Working Claude almost done 0", B("left", C("Claude", State.Working, "almost done")));
    Same("Working Claude 40% 0", B("left", C("Claude", State.Working, "takes longer than estimated", "2 of 5"))); Same("Working Claude  0", B("left", C("Claude", State.Working)));
    Same("Working Claude 2/5 0", B("steps", C("Claude", State.Working, "x", "2 of 5"))); Same("Working Claude 3m 12s 0", B("spent", C("Claude", State.Working))); Same("Working Claude  0", B("none", C("Claude", State.Working, "≈ 4 min left")));
    Same("Waiting Codex needs you 2", B("left", C("Claude", State.Working), C("Codex", State.Waiting), C("Gemini", State.Maybe))); Same("Maybe Gemini may need you 0", B("left", C("Gemini", State.Maybe))); Same("Error Gemini stopped 0", B("left", C("Gemini", State.Error)));
    Same("Idle Idle  0", B("left", C("Claude", State.Idle), C("Codex", State.None)));
    int[] wide = [150, 80, 60, 40]; Same("0,0,1,2,3,3", string.Join(",", new[] { 500, 150, 149, 79, 59, 5 }.Select(room => Island.Fitting(wide, room))));
    Rectangle screen = new(0, 0, 1920, 1080); Taskbar.Bar bar = new(new(0, 1032, 1920, 48), 1700, screen, screen); Same((int.MaxValue, 84, 0), (bar.Room(8), (bar with { Apps = 1600 }).Room(8), (bar with { Apps = 1695 }).Room(8)));
});
Test("the pill on the taskbar stands by the arrow, gives way to programs, does not twitch and stays small", () =>
{
    Rectangle screen = new(0, 0, 1920, 1080); var clock = 1570; int apps = 700, arrow = 1560; var now = NOW; var at = new Point(-500, -500);
    Taskbar.Bar bar() => new(new(0, 1032, 1920, 48), clock, screen, new(0, 0, 1920, 1032));
    var settings = new Settings { Island = true, IslandDocked = true, IslandOpens = true };
    using var island = new Island(settings, null) { Where = bar, Now = () => now, Pointer = () => at, InUse = () => IntPtr.Zero, Filling = (_, _, _) => IntPtr.Zero, Parts = new(() => [new(AppBit, "", new(600, 1032, apps - 600, 48)), new(TrayBit, "", new(arrow, 1032, 32, 48))]) };
    Card Work(string left) => new("Claude", State.Working, "working", "", "", NOW) { Tool = "claude", Left = left, Subs = [new(Mark.Now, "Fix the cart")] };
    void Tell(params Card[] all) { now += Parts.Every; island.Tell(all); SpinWait.SpinUntil(() => !island.Parts.IsReading, 5000); island.Tell(all); }
    var P = (float x) => Painter.Px(x, island.DeviceDpi);
    Tell(Work("≈ 14 min left")); Same((false, true), (island.IsOpen, island.Visible), "also where a start should open it"); Same((arrow - P(8), 1032 + (48 - island.Height) / 2), (island.Right, island.Top)); var full = island.Width; Same(true, full <= P(165), $"{full}");
    Same("Claude: Fix the cart · ≈ 14 min left\nClick for the full list.", island.InFull);
    // Shorter words: it waits before it shrinks. Longer ones: at once.
    Tell(Work("≈ 4 min left")); Same(full, island.Width); now += Island.Shrinks; island.Tell([Work("≈ 4 min left")]); var less = island.Width; Same(true, less < full); Same(arrow - P(8), island.Right, "its right edge stays"); island.Tell([Work("≈ 14 min left")]); Same(full, island.Width);
    // Programs come close.
    apps = arrow - full - P(8) - P(8) + 1; Tell(Work("≈ 14 min left")); Same(true, island.Width < full && island.Right == arrow - P(8)); apps = arrow - P(8); Tell(Work("≈ 14 min left")); Same(true, island.Width <= P(44) && island.InFull.Contains("covers a part of it")); apps = 700; Tell(Work("≈ 14 min left")); Same(full, island.Width);
    Tell(Work("≈ 14 min left") with { State = State.Waiting }, Work("") with { Name = "Codex", Tool = "codex" }); Same(true, island.InFull.StartsWith("Claude: working\nCodex: working"));
    // Dragged along, it stays there; let go close to the arrow, it holds on to it again.
    island.Drop(new(900, 1036, 100, 36)); Same(950, settings.IslandDockX); Tell(Work("≈ 4 min left")); Same(true, Math.Abs(island.Left + island.Width / 2 - 950) <= 1);
    island.Drop(new(arrow - 110, 1036, 100, 36)); Same((true, null), (settings.IslandDocked, settings.IslandDockX)); arrow = 1528; clock = 1538; Tell(Work("≈ 4 min left")); Same(arrow - P(8), island.Right, "it moves along with the arrow");
    island.Click(5); island.Tell([Work("x")]); Same((true, true), (island.IsOpen, island.Bottom <= 1032)); island.Click(5); island.Tell([Work("x")]); Same(false, island.IsOpen);
});
Test("pinned to the taskbar: on it, by it where it is too small, and off it with a real pull", () =>
{
    Rectangle screen = new(0, 0, 1920, 1080);
    Taskbar.Bar bar = new(new(0, 1032, 1920, 48), 1700, screen, new(0, 0, 1920, 1032)), top = new(new(0, 0, 1920, 48), 1700, screen, new(0, 48, 1920, 1032)),
        side = new(new(0, 0, 60, 1080), 60, screen, new(60, 0, 1860, 1080)), hidden = new(new(0, 1078, 1920, 48), 1700, screen, screen);
    Size pill = new(200, 36), list = new(400, 500);
    Same((new Point(1492, 1038), new Point(500, 1038), new Point(8, 1038), new Point(1492, 1038)), (Taskbar.Place(bar, pill, null, false, 8), Taskbar.Place(bar, pill, 600, false, 8), Taskbar.Place(bar, pill, 20, false, 8), Taskbar.Place(bar, pill, 1850, false, 8)));
    Same((new Point(400, 524), new Point(400, 56)), (Taskbar.Place(bar, list, 600, true, 8), Taskbar.Place(top, list, 600, true, 8)), "the open list stands by it");
    Same((new Point(68, 1036), new Point(1492, 1036)), (Taskbar.Place(side, pill, null, false, 8), Taskbar.Place(hidden, pill, null, false, 8)), "upright or hidden");
    Same((true, false, true, false), (Taskbar.Holds(bar, new(500, 1010, 200, 36), false, 40), Taskbar.Holds(bar, new(500, 980, 200, 36), false, 40), Taskbar.Holds(bar, new(500, 980, 200, 36), true, 40), Taskbar.Holds(bar, new(500, 900, 200, 36), true, 40)));
    Same(false, Taskbar.Holds(side, new(0, 500, 200, 36), false, 40));
    Same((true, false, false), (Taskbar.Fills(screen, screen, "Player"), Taskbar.Fills(new(0, 0, 1920, 1032), screen, "Notepad"), Taskbar.Fills(screen, screen, "WorkerW")));
});
Test("the open island and the popup: dragged by an edge, let go, double-clicked", () => Picture.OnScreen(() =>
{
    var at = new Point(0, 0);
    var card = Cards.Of("Claude", true, [new("Terminal", "m", Turn.Running, NOW) { Folder = "a", Id = "sz", Subs = [new(Mark.Now, "x")] }], NOW);
    void Drag(Control on, Point from, int dx, int dy)
    {
        at = on.PointToScreen(from); Picture.Mouse(on, "Move", from); Picture.Mouse(on, "Down", from);
        at.Offset(dx, dy); Picture.Mouse(on, "Move", from); Picture.Mouse(on, "Up", from);
    }
    var area = Screen.PrimaryScreen!.WorkingArea;
    var settings = new Settings { Island = true, IslandX = area.Left + area.Width / 2, IslandY = area.Top + 60, IslandYields = false };
    using var island = new Island(settings, null) { Pointer = () => at };
    island.Opened(); island.Tell([card]);
    var (dpi, was) = (island.DeviceDpi, island.Bounds);
    Drag(island, new(was.Width - 2, was.Height / 2), 100, 0);
    Same(new Rectangle(was.X, was.Y, was.Width + 100, was.Height), island.Bounds, "wider, the other edge stays");
    Same((true, 0), (settings.ListWide > 400, settings.ListHigh)); Same(true, island.IsOpen, "that was no click");
    Picture.Mouse(island, "DoubleClick", new(1, was.Height / 2), 2);
    Same((0, was.Width), (settings.ListWide, island.Width));
    Drag(island, new(was.Width / 2, was.Height - 2), 0, 120);
    Same(true, settings.ListHigh > 0 && Math.Abs(island.Height - was.Height - 120) <= 1);
    Drag(island, new(was.Width / 2, was.Height / 2), 0, 30);
    Same(false, settings.IslandDocked, "moved, not pinned");
    Sizer.Forget(settings, Edges.Left | Edges.Top);
    // On the real taskbar of this computer, where it has one.
    if (Taskbar.Find() is { } bar && bar.At.Width > bar.At.Height && bar.Screen.Contains(bar.At))
    {
        island.Drop(new(bar.At.Left + 300, bar.At.Top + 4, 200, 30));
        Same((true, bar.At.Left + 400), (settings.IslandDocked, settings.IslandDockX!.Value));
        island.Click(5); island.Tell([card]);
        Same((false, true), (island.IsOpen, bar.At.Contains(island.Bounds)), "closed, it lies on the taskbar");
        Picture.Wait(1000); Same(true, island.Visible || (Layer.Filling(bar.Screen, Layer.InUse(), IntPtr.Zero) != IntPtr.Zero));
        island.Click(5); island.Tell([card]);
        Same((true, false), (island.IsOpen, bar.At.IntersectsWith(island.Bounds)), "open, it stands by it");
        var open = island.Bounds;
        if (bar.At.Top > bar.Screen.Top) { Drag(island, new(open.Width / 2, 1), 0, -50); Same((true, open.Bottom), (settings.IslandDocked, island.Bottom), "its foot stays"); }
        // The list goes where it is put, and the pill stays; only the pill itself can be pulled off.
        island.Drop(new(bar.At.Left + 300, bar.Free.Top + 300, 200, 30));
        Same((true, true), (settings.IslandDocked, settings.ListY == bar.Free.Top + 300)); (settings.ListX, settings.ListY) = (null, null);
        island.Click(5); island.Drop(new(bar.At.Left + 300, bar.Free.Top + 300, 200, 30));
        Same(false, settings.IslandDocked, "pulled off");
    }
    settings.Island = false; island.Tell([card]);
    Same(false, island.Visible);

    var own = new Settings();
    using var popup = new Popup(own) { Pointer = () => at };
    popup.Tell([card]);
    popup.ShowAt(new(area.Left + area.Width / 2, area.Bottom - 5));
    var before = popup.Bounds;
    Drag(popup, new(1, before.Height / 2), -80, 0);
    Same((before.Right, before.Width + 80), (popup.Right, popup.Width));
    Drag(popup, new(popup.Width / 2, 1), 0, -100);
    Same((before.Bottom, true), (popup.Bottom, Math.Abs(popup.Height - before.Height - 100) <= 1), "its foot stays by the taskbar");
    Same(true, own.ListWide > 400 && own.ListHigh > 0);
    Drag(popup, new(popup.Width / 2, 1), 1, 0);
    Picture.Mouse(popup, "DoubleClick", new(1, 1), 2);
    Same((before.Size, 0, 0), (popup.Size, own.ListWide, own.ListHigh));
    Picture.Mouse(popup, "DoubleClick", new(100, 100), 2);
}));
Test("pinned: the pill is always on the taskbar, and the open list can be dragged anywhere and stays there", () => Picture.OnScreen(() =>
{
    var screen = Screen.PrimaryScreen!.Bounds;
    foreach (var isTop in new[] { true, false })
    {
        var (at, now, clicks) = (new Point(-5000, -5000), NOW, 0);
        Rectangle strip = new(screen.Left, isTop ? screen.Top : screen.Bottom - 48, screen.Width, 48), free = new(screen.Left, isTop ? screen.Top + 48 : screen.Top, screen.Width, screen.Height - 48);
        var settings = new Settings { Island = true, IslandDocked = true, IslandHides = true, IslandYields = false };
        using var island = new Island(settings, null) { Where = () => new(strip, screen.Right - 200, screen, free), Parts = new(() => []), Now = () => now, Pointer = () => at, InUse = () => IntPtr.Zero, Filling = (_, _, _) => IntPtr.Zero, ListOpened = () => clicks++ };
        Pin? Small() => Application.OpenForms.OfType<Pin>().FirstOrDefault(p => p.Visible);
        Card[] In(State state) => [new("Claude", state, "", "", "", NOW) { Tool = "claude", Subs = [new(Mark.Now, "x")] }];
        void Drag(Control on, Point from, int dx, int dy)
        {
            at = on.PointToScreen(from); Picture.Mouse(on, "Move", from); Picture.Mouse(on, "Down", from);
            at.Offset(dx, dy); Picture.Mouse(on, "Move", from); Picture.Mouse(on, "Up", from);
        }
        island.Tell(In(State.Idle));
        Same((true, true, false), (island.Visible, strip.Contains(island.Bounds), Small() is not null), $"nothing works, and it is there all the same, top {isTop}");
        var pill = island.Bounds;
        Same(true, island.Present()); var usual = island.Bounds;
        Same((true, false, pill), (island.IsOpen, strip.IntersectsWith(usual), Small()!.Bounds), "the list beside it, the pill where it was");
        // By the middle of the strip with the buttons, to the middle of the screen.
        var (dx, dy) = (screen.Left + screen.Width / 2 - usual.Width / 2 - usual.X, isTop ? 90 : -90);
        Drag(island, new(usual.Width / 2, 6), dx, dy); usual.Offset(dx, dy); if (usual.Top < free.Top) usual.Y = free.Top;
        Same((usual.Location, true, true), (island.Location, island.IsOpen, settings.IslandDocked), "moved, still open, still pinned");
        Same(pill, Small()!.Bounds, "the pill did not move"); Same(true, settings.ListX is not null && Settings.Load().ListX == settings.ListX, "kept");
        island.Tell(In(State.Idle)); Same(usual.Location, island.Location, "news leave it there");
        // A click on the pill shuts the list, the icon opens it where it was put.
        Picture.Mouse(Small()!, "Move", new(5, 5)); Picture.Mouse(Small()!, "Up", new(5, 5)); Same((false, pill, true), (island.IsOpen, island.Bounds, Small() is null));
        Same(true, island.Present()); Same(usual.Location, island.Location); Same(pill, Small()!.Bounds);
        Small()!.Close(); Same(true, Small() is not null, "Alt+F4 does not end it");
        // Its edges: the one that is dragged moves, and the list stays put.
        Drag(island, new(usual.Width - 2, usual.Height / 2), 60, 0); Same((usual.Location, usual.Width + 60), (island.Location, island.Width)); Sizer.Forget(settings, Edges.Left);
        // Put back beside the taskbar it holds on to it again.
        island.Drop(new(Taskbar.Place(new(strip, screen.Right - 200, screen, free), island.Size, null, true, Painter.Px(8, island.DeviceDpi)) + new Size(5, 3), island.Size)); Same((null, null), (settings.ListX, settings.ListY));
        // Unpinned, there is no second pill.
        settings.IslandDocked = false; island.Tell(In(State.Working)); Same(null, Small()); settings.IslandDocked = true; island.Tell(In(State.Working)); Same(true, Small() is not null);
        settings.Island = false; island.Tell(In(State.Working)); Same((false, null), (island.Visible, Small()), "switched off, both are gone");
    }
}));
Test("hidden while nothing works: the icon still opens the list on the island, and shut it is gone again", () => Picture.OnScreen(() =>
{
    var settings = new Settings { Island = true, IslandHides = true, IslandX = 300, IslandY = 200, IslandYields = false }; var at = new Point(0, 0);
    using var island = new Island(settings, null) { Pointer = () => at }; Card[] idle = [new("Claude", State.Idle, "", "", "", NOW)];
    island.Tell(idle); Same(false, island.Visible); Same((true, true, true), (island.Present(), island.Visible, island.IsOpen)); island.Tell(idle); Same(true, island.Visible, "it is being read");
    at = island.PointToScreen(new(island.Width / 2, 5)); var head = new Point(island.Width / 2, 5); Picture.Mouse(island, "Down", head); Picture.Mouse(island, "Up", head); Same((false, false), (island.IsOpen, island.Visible));
    settings.Island = false; Same(false, island.Present(), "without an island the icon opens its own");
}));
Test("the list by the icon: dragged it goes along, stays there, and presses nothing on the way", () => Picture.OnScreen(() =>
{
    var area = Screen.PrimaryScreen!.WorkingArea; var at = new Point(0, 0); var pressed = 0; var before = Painter.Quick; Painter.Quick = _ => pressed++;
    try
    {
        var own = new Settings(); var icon = new Point(area.Right - 60, area.Bottom - 5); Card[] one = [new("Claude", State.Idle, "", "", "", NOW)];
        using var popup = new Popup(own) { Pointer = () => at, IsClicked = () => false, InUse = () => IntPtr.Zero }; popup.Tell(one); popup.ShowAt(icon); var usual = popup.Bounds;
        void Drag(Point from, int dx, int dy)
        {
            at = popup.PointToScreen(from); Picture.Mouse(popup, "Move", from); Picture.Mouse(popup, "Down", from); at.Offset(dx, dy); Picture.Mouse(popup, "Move", from);
            popup.Tell(one); Picture.Mouse(popup, "Click", from); Picture.Mouse(popup, "Up", from);
        }
        // By a button at its foot: that is held, not pressed.
        var quick = Enumerable.Range(0, popup.Width).Select(x => new Point(x, popup.BarRect.Top + popup.BarRect.Height / 2)).First(p => Painter.QuickAt(popup.BarRect, p, popup.DeviceDpi) != "");
        Drag(quick, -200, -60); usual.Offset(-200, -60); Same((usual.Location, 0), (popup.Location, pressed)); Same(own.ListX, Settings.Load().ListX, "kept");
        Drag(quick, 1, 1); Same((usual.Location, 1), (popup.Location, pressed), "a hand that shakes still presses");
        popup.Hide(); popup.ShowAt(icon); Same(usual.Location, popup.Location, "opened again it is there");
        Drag(new(popup.Width / 2, popup.Height - 1), 0, 50); Same((usual.Top, true), (popup.Top, popup.Height > usual.Height), "there it grows down"); Sizer.Forget(own, Edges.Top); popup.Resized();
        // Taken away in the middle of it, the next move moves nothing.
        at = popup.PointToScreen(new(50, 50)); Picture.Mouse(popup, "Down", new(50, 50)); popup.Hide(); popup.ShowAt(icon); at.Offset(90, 0); Picture.Mouse(popup, "Move", new(50, 50)); Same(usual.Location, popup.Location);
        Drag(new(popup.Width / 2, 20), 195, 63); Same((null, null), (own.ListX, own.ListY), "back by the icon"); Same(usual.Location + new Size(200, 60), popup.Location);
        // A screen that is gone: it comes onto one that is there.
        (own.ListX, own.ListY) = (90000, 90000); popup.Hide(); popup.ShowAt(icon); Same(true, Screen.PrimaryScreen!.WorkingArea.Contains(popup.Bounds) || Screen.AllScreens.Any(s => s.WorkingArea.Contains(popup.Bounds)));
    }
    finally { Painter.Quick = before; }
}));
Test("the list: opened without the focus it still closes, by a click beside it or once another window is in use", () => Picture.OnScreen(() =>
{
    var (now, front, isClicked, at, area) = (NOW, (IntPtr)11, false, new Point(-5000, -5000), Screen.PrimaryScreen!.WorkingArea);
    using var popup = new Popup(new()) { Opacity = 0, Now = () => now, InUse = () => front, Pointer = () => at, IsClicked = () => { var was = isClicked; isClicked = false; return was; } };
    popup.Tell([new("Claude", State.Idle, "", "", "", NOW)]);
    bool Opens() { (front, now) = ((IntPtr)11, now.AddMinutes(1)); isClicked = true; popup.ShowAt(new(area.Left + area.Width / 2, area.Top + area.Height / 2)); popup.Leave(); return popup.Visible; }
    bool Later(double seconds) { now = now.AddSeconds(seconds); popup.Leave(); return popup.Visible; }
    Same(true, Opens(), "the click that opened it does not close it"); Same(true, Later(600), "nobody did anything");
    at = new(popup.Left + 20, popup.Top + 20); isClicked = true; Same(true, Later(1), "clicked itself");
    at = new(popup.Left - 20, popup.Top); Same(true, Later(1), "the pointer went away"); isClicked = true; Same(false, Later(1), "clicked beside it");
    Same(true, Opens()); front = 12; Same(true, Later(0.5), "the notification is gone, and the window from before is back"); Same(true, Later(5));
    front = 0; Same(true, Later(1), "between two windows none is in use"); front = 13; Same(false, Later(1), "another window");
    Same(true, Opens()); front = popup.Handle; Same(true, Later(5)); front = 11; Same(false, Later(1), "it had the focus and lost it");
    // Closed while an edge was held: the next time nothing is held.
    Same(true, Opens()); at = new(popup.Left + 1, popup.Top + popup.Height / 2); Picture.Mouse(popup, "Down", new(1, popup.Height / 2)); isClicked = true; at.X -= 60; Same(true, Later(2), "dragged by its edge"); popup.Hide();
    Same(true, Opens()); var size = popup.Size; at.X -= 200; Picture.Mouse(popup, "Move", new(30, 30)); Same(size, popup.Size, "it does not follow the pointer");
    popup.Hide(); _ = Layer.IsClicked();
}));
Test("the island: always on top, only for work, or until another window is clicked", () => Picture.OnScreen(() =>
{
    // Two windows of its own, one of them "in use"; whether another window lies before the island is asked of Windows.
    Form Plain(int x) { var f = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new(x, 200, 60, 60) }; f.Show(); return f; }
    using var work = Plain(200); using var dialog = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new(210, 210, 30, 30) }; dialog.Show(work);
    var settings = new Settings { Island = true, IslandX = 230, IslandY = 200, IslandYields = false };
    using var island = new Island(settings, null) { Pointer = () => new(-5000, -5000), InUse = () => dialog.Handle };
    Card[] In(State state) => [new("Claude", state, "", "", "", NOW)];
    (bool, bool) Now() => (Layer.IsAbove(island.Handle), Picture.IsBefore(island.Handle, work.Handle));
    island.Tell(In(State.Idle)); Same((true, true), Now(), "always, as before");
    settings.IslandAbove = "busy"; island.Tell(In(State.Idle)); Same((false, false), Now(), "behind the window in use, and its dialog"); Same(true, Picture.IsBefore(dialog.Handle, island.Handle));
    island.Tell(In(State.Working)); Same((true, true), Now()); island.Tell(In(State.Waiting)); Same((true, true), Now());
    island.Tell(In(State.Idle)); Same((false, false), Now());
    island.Click(5); island.Tell(In(State.Idle)); Same((true, true), Now(), "its open list is read"); island.Click(5); island.Tell(In(State.Idle)); Same((false, false), Now());
    settings.IslandAbove = "click"; island.Tell(In(State.Working)); Same((false, false), Now());
    Same(true, island.Present()); Same((false, true, true), (Now().Item1, Now().Item2, island.IsOpen), "the icon opens it in front, not above"); Layer.Front(work.Handle); Same((false, false), Now()); Same(true, island.Present()); Same((false, true, true), (Now().Item1, Now().Item2, island.IsOpen), "and gets an open one out again, without shutting it"); island.Click(5); island.Tell(In(State.Working)); Same((false, true), Now(), "it stays there until another is clicked");
    Layer.Front(work.Handle); island.Tell(In(State.Working)); Same((false, false), Now(), "covered");
    Picture.Mouse(island, "Down", new(20, 10)); Same((false, true), Now()); Picture.Mouse(island, "Up", new(20, 10)); Same((false, true, true), (Now().Item1, Now().Item2, island.IsOpen));
    // What comes back is seen once.
    Layer.Front(work.Handle); settings.Island = false; island.Tell(In(State.Working)); settings.Island = true; island.Tell(In(State.Working)); Same((false, true), Now());
    if (Taskbar.Find() is { } bar && !(Layer.Filling(bar.Screen, Layer.InUse(), IntPtr.Zero) != IntPtr.Zero)) { settings.IslandDocked = true; island.Tell(In(State.Idle)); Same(true, Layer.IsAbove(island.Handle), "on the taskbar it has to be"); settings.IslandDocked = false; }
    settings.IslandAbove = "always"; island.Tell(In(State.Idle)); Same((true, true), Now());
    // The desktop, or a window that is above all, is nothing to go behind.
    foreach (var odd in new[] { IntPtr.Zero, Picture.Desktop(), island.Handle }) { Layer.Above(island.Handle); Layer.Behind(island.Handle, odd); Same((false, true), Now()); }
    Same(("always", "busy", "always"), (new Settings { IslandAbove = "x" }.IslandAbove, new Settings { IslandAbove = "busy" }.IslandAbove, new Settings().IslandAbove));
}));
Test("the island stays away while a game fills its screen", () => Picture.OnScreen(() =>
{
    // A small window and a "screen" of just its size: the real one is left alone.
    using var game = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new(200, 200, 300, 200) }; game.Show();
    using var chat = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new(600, 200, 200, 200) }; chat.Show();
    var (screen, none) = (game.Bounds, IntPtr.Zero);
    Same((game.Handle, none, none), (Layer.Filling(screen, game.Handle, none), Layer.Filling(screen, chat.Handle, none), Layer.Filling(screen, none, none)));
    Same(game.Handle, Layer.Filling(screen, chat.Handle, game.Handle), "at work on another screen, the game is still there");
    chat.Left = 400; Same(none, Layer.Filling(screen, chat.Handle, game.Handle), "another window over it: the person has left the game");
    chat.Left = 600; game.Hide(); Same(none, Layer.Filling(screen, chat.Handle, game.Handle)); Same(none, Layer.Filling(screen, Picture.Desktop(), none));
    // A window made large where the taskbar hides itself is no game.
    using (var large = new Form { ShowInTaskbar = false, Opacity = 0, WindowState = FormWindowState.Maximized }) { large.Show(); Same(none, Layer.Filling(large.Bounds, large.Handle, none)); }

    var (filling, seen) = (none, new List<Rectangle>()); var settings = new Settings { Island = true, IslandHides = true, IslandOpens = true };
    using var island = new Island(settings, null) { Pointer = () => new(-5000, -5000), InUse = () => chat.Handle, Filling = (at, _, _) => { seen.Add(at); return filling; } };
    Card[] In(State state) => [new("Claude", state, "", "", "", NOW)];
    island.Tell(In(State.Working)); Same(true, island.Visible); Same(Screen.PrimaryScreen!.Bounds, seen[0]);
    filling = (IntPtr)1; Picture.Wait(1500, () => !island.Visible); Same(false, island.Visible, "the game begins");
    island.Tell(In(State.Idle)); island.Tell(In(State.Working)); Same(false, island.Visible, "work that begins meanwhile does not show it");
    filling = none; Picture.Wait(1500, () => island.Visible); Same(true, island.Visible, "the game is over");
    filling = (IntPtr)1; Picture.Wait(1500, () => !island.Visible); settings.IslandYields = false; island.Tell(In(State.Working)); Same(true, island.Visible, "switched off: as it was");
    settings.IslandYields = true; settings.Island = false; island.Tell(In(State.Working)); Same(false, island.Visible); settings.Island = true; island.Tell(In(State.Working)); Same(false, island.Visible, "not for a moment, either");
    // A window as large as the real screen, which cannot be seen and lets every click through.
    using (var real = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, Opacity = 0, StartPosition = FormStartPosition.Manual, Bounds = Screen.PrimaryScreen!.Bounds })
    {
        using var own = new Island(settings, null) { Pointer = () => new(-5000, -5000), InUse = () => real.IsDisposed || !real.Visible ? chat.Handle : real.Handle };
        own.Tell(In(State.Working)); Same(true, own.Visible);
        real.Show(); real.Bounds = Screen.PrimaryScreen!.Bounds; Picture.Wait(1500, () => !own.Visible); Same(false, own.Visible, "a real full screen");
        real.Hide(); Picture.Wait(1500, () => own.Visible); Same(true, own.Visible, "and after it");
    }
}));
Test("the menu: seven entries at most, each once, and none that does nothing", () => Picture.OnScreen(() =>
{
    // Opened out of sight, as a click on the icon opens it.
    string Shown(Tray tray) { tray.Shortcuts.Show(new Point(-20000, -20000)); var all = tray.Shortcuts.Items.OfType<ToolStripMenuItem>().Where(i => i.Available).ToArray(); Same("", string.Join(", ", all.Where(i => string.IsNullOrEmpty(i.ToolTipText)).Select(i => i.Text)), "each says what it does"); tray.Shortcuts.Close(); return string.Join("|", all.Select(i => i.Text)); }
    void Press(Tray tray, string name) { tray.Shortcuts.Show(new Point(-20000, -20000)); tray.Shortcuts.Items[name]!.PerformClick(); tray.Shortcuts.Close(); }
    new Settings().Save();
    using (var tray = new Tray())
    {
        // Only the installed app updates itself, so here that entry is missing.
        Same("Show status|Connect to Emberjar...|Floating island|Settings...|Quit", Shown(tray), "no server");
        Press(tray, "Island"); Same(true, Settings.Load().Island); tray.Shortcuts.Show(new Point(-20000, -20000)); Same(true, ((ToolStripMenuItem)tray.Shortcuts.Items["Island"]!).Checked); tray.Shortcuts.Close(); Press(tray, "Island"); Same(false, Settings.Load().Island);
        Press(tray, "Settings"); Same(true, tray.Window is not null); tray.Window!.Close();
    }
    new Settings { HubUrl = "http://127.0.0.1:9", HubToken = "k" }.Save();
    using (var tray = new Tray()) Same("Show status|Open Emberjar|Vault...|Floating island|Settings...|Quit", Shown(tray), "with a server");
}));
Test("the list is there once: the icon opens it on the island, and only without one in a window of its own", () => Picture.OnScreen(() =>
{
    // Every list that can be seen: that by the icon, and an island that is open.
    string Lists() => string.Join(", ", Application.OpenForms.OfType<Form>().Where(f => f.Visible && (f is Popup || f is Island { IsOpen: true })).Select(f => f.GetType().Name));
    Island? Pill() => Application.OpenForms.OfType<Island>().FirstOrDefault(i => i.Visible);
    void Icon(Tray tray) { tray.Shortcuts.Show(new Point(-20000, -20000)); tray.Shortcuts.Items["Show"]!.PerformClick(); tray.Shortcuts.Close(); }
    foreach (var isPinned in new[] { false, true })
    {
        new Settings { Island = true, IslandDocked = isPinned, IslandYields = false }.Save();
        using var tray = new Tray(); Picture.Wait(8000, () => Pill() is not null); Same((true, ""), (Pill() is not null, Lists()), $"the small island, pinned {isPinned}");
        for (var i = 0; i < 3; i++) { Icon(tray); Same("Island", Lists(), $"click {i + 1}, pinned {isPinned}"); }
        Pill()!.Click(5); Same("", Lists(), "its head shuts it as always"); Icon(tray); Same("Island", Lists());
        tray.ExitThread(); Same(null, Pill(), "it ended");
    }
    new Settings { Island = false }.Save();
    using (var tray = new Tray()) { Icon(tray); Same("Popup", Lists(), "no island"); Icon(tray); Same("", Lists(), "a second click shuts that one"); tray.ExitThread(); }
}));
Test("the list is there once: while it is open by the icon, the island does not open by itself", () => Picture.OnScreen(() =>
{
    var (at, now, isRead, told) = (new Point(-5000, -5000), NOW, true, 0);
    using var island = new Island(new Settings { Island = true, IslandOpens = true, IslandHovers = true, IslandX = 300, IslandY = 200, IslandYields = false }, null) { Pointer = () => at, Now = () => now, IsReadElsewhere = () => isRead, ListOpened = () => told++ };
    Card[] In(State state) => [new("Claude", state, "", "", "", NOW)];
    Same(false, island.Present(), "nothing to be seen yet");
    island.Tell(In(State.Idle)); island.Tell(In(State.Working)); Same(false, island.IsOpen, "work begins");
    at = new(island.Left + island.Width / 2, island.Top + island.Height / 2); island.Hover(); now += Island.Rests * 2; island.Hover(); Same(false, island.IsOpen, "the pointer rests on it");
    island.Click(5); Same((true, 1), (island.IsOpen, told), "a click is meant, and shuts the other"); island.Click(5); Same((false, 1), (island.IsOpen, told));
    isRead = false; at = new(-5000, -5000); island.Hover(); island.Tell(In(State.Idle)); island.Tell(In(State.Working)); Same(true, island.IsOpen, "nobody reads elsewhere");
    // Opened by itself it shuts by itself, but not once it was asked for.
    Same(true, island.Present()); island.Tell(In(State.Idle)); now += Island.Lingers * 2; island.Tell(In(State.Idle)); Same(true, island.IsOpen, "asked for, it stays");
}));
Test("what left the menu is in the settings: the usual size, the sample agents, and the pin", () => Picture.OnScreen(() =>
{
    new Settings { Island = true, ListWide = 600 }.Save();
    using var tray = new Tray(); tray.Open(new Point(-20000, -20000)); var w = tray.Window!;
    CheckBox Tick(string text) => Picture.All(w).OfType<CheckBox>().Single(c => c.Text == text);
    w.Go(SettingsWindow.Floating); Same(true, w.Usual.Enabled); w.Usual.PerformClick(); Same((0, false), (Settings.Load().ListWide, w.Usual.Enabled));
    new Settings { Island = true, ListX = 500, ListY = 300 }.Save(); using (var other = new Tray()) { other.Open(new Point(-20000, -20000)); other.Window!.Go(SettingsWindow.Floating); Same(true, other.Window.Usual.Enabled, "moved"); other.Window.Usual.PerformClick(); Same((null, null, false), (Settings.Load().ListX, Settings.Load().ListY, other.Window.Usual.Enabled)); other.Window.Close(); }
    new Settings { Island = true }.Save();
    Tick("Pin it to the taskbar").Checked = true; Same(true, Settings.Load().IslandDocked); Tick("Pin it to the taskbar").Checked = false; Same(false, Settings.Load().IslandDocked, "it floats again");
    Tick("Notify me when done or needed").Checked = true; Same(true, Settings.Load().Notify);
    w.Go(SettingsWindow.Looks); Same("Test with sample agents", w.Samples.Text); w.Samples.PerformClick(); Same("Stop the sample agents", w.Samples.Text); w.Samples.PerformClick(); Same("Test with sample agents", w.Samples.Text);
    Same(1, Picture.All(w).OfType<CheckBox>().Count(c => c.Text == "Start with Windows"));
    w.Close();
}));
Test("the island says the most urgent first and stays on the screen", () =>
{
    Card C(string name, State state, string word = "") => new(name, state, word, "", "", NOW);
    string Says(params Card[] cards) => string.Join("|", Island.Says(cards).Select(s => $"{s.Name},{s.About}"));
    Same("All idle,", Says(C("A", State.Idle)));
    Same("Nothing active,", Says(C("A", State.None)));
    Same("A,needs you", Says(C("A", State.Waiting, "needs you") with { Subs = [new(Mark.Now, "Fix")] }));
    Same("A,Fix", Says(C("A", State.Working, "working") with { Subs = [new(Mark.Now, "Fix")] }));
    Same("B,|A,", Says(C("A", State.Working), C("B", State.Waiting), C("C", State.Idle)));
    Same(new Point(1720, 700), Island.Within(new(5000, 5000), new(200, 300), new(0, 0, 1920, 1000)));
    Same(new Point(0, 0), Island.Within(new(-50, -50), new(200, 300), new(0, 0, 1920, 1000)));
});

Test("a call without an answer for a while may need the person, and that is no certain news", () =>
{
    object Call2(double ago, string name) => Ev(ago, "response_item", new { type = "function_call", name, call_id = "c", arguments = "{}" });
    Card Codex(string policy, params object[] more)
    {
        Write("maybe/sessions/2026/12/28/rollout-a.jsonl", [CodexMeta("A", "codex-tui", "cli"), Ev(5, "event_msg", new { type = "task_started" }), Ev(5, "turn_context", new { model = "m", approval_policy = policy }), .. more]);
        return new CodexSource(Path.Combine(temp, "maybe")).Look(NOW);
    }
    Same((State.Maybe, "may need you"), (Codex("on-request", Call2(1, "shell")).State, Codex("on-request", Call2(1, "shell")).Word));
    Same(State.Working, Codex("on-request", Call2(0.1, "shell")).State, "only just");
    Same(State.Working, Codex("never", Call2(1, "shell")).State, "never asks");
    Same(State.Working, Codex("on-request", Call2(1, "wait_agent")).State, "its own agents");
    Same(State.Working, Codex("on-request", Call2(1, "shell"), Ev(0.5, "response_item", new { type = "function_call_output", call_id = "c" })).State, "answered");
    var news = new News();
    Card C(State s) => new("A", s, "", "", "", NOW);
    news.In([C(State.Working)], NOW);
    Same(0, news.In([C(State.Maybe)], NOW.AddSeconds(30)).Count);
    Same("A is done", string.Join("|", news.In([C(State.Idle)], NOW.AddSeconds(40))));
});
Test("Cursor's hooks: only its own entries come and go, and notes hold no words", () =>
{
    var home = Directory.CreateDirectory(Path.Combine(temp, "hooked")).FullName;
    var file = Path.Combine(home, "hooks.json");
    CursorHooks.Set(home, false, "x");
    Same(false, File.Exists(file));
    File.WriteAllText(file, "{\"version\":1,\"mine\":7,\"hooks\":{\"stop\":[{\"command\":\"./a.sh\"}],\"afterFileEdit\":[{\"command\":\"b\"}]}}");
    CursorHooks.Set(home, true, @"C:\My Apps\LiveStatusTray.exe");
    CursorHooks.Set(home, true, @"C:\Apps\LiveStatusTray.exe");
    Same(true, CursorHooks.AreOn(home));
    using (var d = JsonDocument.Parse(File.ReadAllText(file)))
    {
        var hooks = d.RootElement.GetProperty("hooks");
        Same("./a.sh|C:/Apps/LiveStatusTray.exe --cursor-hook", string.Join("|", hooks.GetProperty("stop").EnumerateArray().Select(x => x.GetProperty("command").GetString())));
        Same(1, hooks.GetProperty("beforeSubmitPrompt").GetArrayLength());
    }
    CursorHooks.Set(home, false, "x");
    Same("{\"version\":1,\"mine\":7,\"hooks\":{\"stop\":[{\"command\":\"./a.sh\"}],\"afterFileEdit\":[{\"command\":\"b\"}]}}", System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!.ToJsonString());
    File.WriteAllText(file, "{ // mine\n}");
    try { CursorHooks.Set(home, true, "x"); Same("refused", "changed"); } catch (IOException) { }
    Same("{ // mine\n}", File.ReadAllText(file));

    File.Delete(file);
    CursorHooks.Set(home, true, @"C:\Apps\LiveStatusTray.exe");
    var notes = Path.Combine(temp, "notes");
    string Hook(object o, DateTimeOffset at) { using var to = new MemoryStream(); CursorHooks.Run(new MemoryStream(Encoding.UTF8.GetBytes(o is string s ? s : J(o))), to, notes, at); return Encoding.UTF8.GetString(to.ToArray()); }
    object user = new { role = "user", message = new { content = new[] { new { type = "text", text = "x" } } } };
    Write("hooked/projects/p/agent-transcripts/a/a.jsonl", user);
    var source = new CursorSource(home, notes);
    Same("{\"continue\":true}", Hook(new { hook_event_name = "beforeSubmitPrompt", conversation_id = "a", model = "gpt-x", prompt = "secret", user_email = "secret", workspace_roots = new[] { "/c:/work/shop" } }, NOW));
    Same((State.Working, "gpt-x"), (source.Look(NOW).State, source.Look(NOW).Main));
    Same(false, Directory.GetFiles(notes).Any(f => File.ReadAllText(f).Contains("secret")));
    Same("{}", Hook(new { hook_event_name = "stop", conversation_id = "a", model = "gpt-x", status = "completed" }, NOW.AddSeconds(5)));
    Same(State.Idle, source.Look(NOW.AddSeconds(5)).State);
    Hook(new { hook_event_name = "stop", conversation_id = "b", status = "error" }, NOW);
    Same(State.Error, source.Look(NOW.AddSeconds(5)).State, "without a transcript");
    Hook(new { hook_event_name = "stop", conversation_id = "../../evil" }, NOW);
    Same("a.json b.json", string.Join(" ", Directory.GetFiles(notes).Select(Path.GetFileName).Order()));
    Same("{}", Hook("nonsense", NOW));
    foreach (var f in Directory.GetFiles(notes)) File.Delete(f);
    File.Delete(Path.Combine(home, "projects/p/agent-transcripts/a/a.jsonl"));
    Same("{\"continue\":true}", Hook(new { hookEventName = "UserPromptSubmit", sessionId = "t", cwd = @"C:\work\shop", prompt = "secret" }, NOW));
    Same((State.Working, "Terminal"), (source.Look(NOW).State, source.Look(NOW).Source), "the agent for the terminal");
    Hook(new { hookEventName = "Stop", sessionId = "t", cwd = @"C:\work\shop" }, NOW.AddSeconds(5));
    Same(State.Idle, source.Look(NOW.AddSeconds(5)).State);
    Hook(new { hook_event_name = "stop", conversation_id = "a", model = "gpt-x", status = "completed" }, NOW);
    CursorHooks.Set(home, false, "x");
    Same("No session yet", source.Look(NOW).Main, "off: notes no longer count");
});

// --- the rest -----------------------------------------------------------------

Test("a log is read on, a half-written line waits, a new file starts over", () =>
{
    var path = Write("tail.jsonl", new { type = "user", timestamp = Ago(5) });
    var log = new LogTail(path, () => new GeminiCliReader(), 1 << 20);
    log.Look();
    Same(Turn.Running, log.Reader.Turn);
    var line = Encoding.UTF8.GetBytes(J(new { type = "gemini", timestamp = Ago(4), model = "zwö€" }) + "\n");
    void Append(byte[] b) { using var f = new FileStream(path, FileMode.Append); f.Write(b); }
    Append(line[..^12]);
    log.Look();
    Same(Turn.Running, log.Reader.Turn, "half");
    Append(line[^12..]);
    log.Look();
    Same(Turn.Done, log.Reader.Turn, "whole");
    File.WriteAllText(path, J(new { type = "error" }) + "\n");
    log.Look();
    Same(Turn.Failed, log.Reader.Turn, "anew");
});
Test("of a very long log the end is enough", () =>
{
    var path = Path.Combine(temp, "long.jsonl");
    using (var w = new StreamWriter(path))
    {
        for (var i = 0; i < 60; i++) w.Write(J(new { type = "info", pad = new string('x', 100_000) }) + "\n");
        w.Write(J(new { type = "user", timestamp = Ago(1) }) + "\n");
    }
    var log = new LogTail(path, () => new GeminiCliReader(), 4 << 20);
    log.Look();
    Same(Turn.Running, log.Reader.Turn);
    File.AppendAllText(path, J(new { type = "gemini", timestamp = Ago(0) }) + "\n");
    log.Look();
    Same(Turn.Done, log.Reader.Turn);
});
Test("a turn gone quiet is not called working, and an old error is no news", () =>
{
    State Of(Turn turn, double ago) => Cards.StateOf(new("", "", turn, NOW.AddMinutes(-ago)), NOW);
    Same((State.Working, State.Quiet), (Of(Turn.Running, 9), Of(Turn.Running, 11)));
    Same((State.Error, State.Idle), (Of(Turn.Failed, 9), Of(Turn.Failed, 11)));
    Same((State.Waiting, State.Quiet), (Of(Turn.Asking, 60), Of(Turn.Asking, 121)));
});
Test("news comes once, and not for a short turn", () =>
{
    var news = new News();
    string At(State s, double sec) => string.Join(",", news.In([new("Claude", s, "", "", "", null)], NOW.AddSeconds(sec)));
    Same("", At(State.Idle, 0));
    Same("", At(State.Working, 1));
    Same("", At(State.Idle, 5), "short");
    Same("", At(State.Working, 10));
    Same("Claude needs you", At(State.Waiting, 12));
    Same("", At(State.Waiting, 14));
    Same("", At(State.Working, 20));
    Same("Claude is done", At(State.Idle, 30));
    Same("", At(State.Idle, 32));
});

// --- to the window of a session --------------------------------------------------

const string ID = "0a1b2c3d-1111-2222-3333-444455556666";
// Windows, programs and processes made up; gives back what was brought to the front and what was opened.
List<string> Desk(Action<List<string>> act, Pane[] panes, Dictionary<int, int[]>? line = null, Dictionary<string, int[]>? running = null, bool opens = true, bool comes = true, int inUse = 0)
{
    var (a, b, c, d, e, f, did) = (Jump.Panes, Jump.Line, Jump.Running, Jump.Front, Jump.InUse, Jump.Open, new List<string>());
    (Jump.Panes, Jump.Line, Jump.Running) = (() => panes, pid => [.. (line?.GetValueOrDefault(pid) ?? [pid]).Select(p => (p, "x"))], name => running?.GetValueOrDefault(name) ?? []);
    (Jump.Front, Jump.InUse, Jump.Open) = (w => { did.Add($"front {w}"); return comes; }, () => inUse, link => { did.Add(link); return opens; });
    try { act(did); return did; }
    finally { (Jump.Panes, Jump.Line, Jump.Running, Jump.Front, Jump.InUse, Jump.Open) = (a, b, c, d, e, f); }
}
Test("to a session's window: only what is plainly the number of a chat gets into an address", () =>
{
    Same(("claude://claude.ai/epitaxy/local_0a-1b", $"vscode://anthropic.claude-code/open?session={ID}", $"codex://threads/{ID}"), (Seat.ClaudeApp("local_0a-1b"), Seat.ClaudeInCode(ID), Seat.CodexApp(ID)));
    foreach (var bad in new[] { "", "local_", "local_a/../b", "local_a?x=1", "local_a b", ID + "&prompt=rm", ID + "\n", "x" + ID, "file:///c:/x.exe", "local_" + new string('a', 65) }) Same("||", $"{Seat.ClaudeApp(bad)}|{Seat.ClaudeInCode(bad)}|{Seat.CodexApp(bad)}", bad);
});
Test("to a session's window: the one it runs in, by its process or by its program, and none rather than a wrong one", () =>
{
    Pane P(int h, int pid, string title) => new(h, pid, title);
    string To(Seat seat, Pane[] panes, Dictionary<int, int[]>? line = null, Dictionary<string, int[]>? running = null, bool opens = true, bool comes = true) { var ok = false; return string.Join(",", Desk(_ => ok = Jump.To(seat), panes, line, running, opens, comes)) + (ok ? "" : " no"); }
    // claude in a shell in a terminal: the nearest program with a window.
    var line = new Dictionary<int, int[]> { [5] = [5, 6, 7] };
    Same("front 70", To(new(Apps.Terminal, 5, "shop"), [P(1, 9, "other"), P(70, 7, "a tab")], line));
    Same("front 71", To(new(Apps.Terminal, 5, "shop"), [P(70, 7, "house"), P(71, 7, "shop - pwsh")], line), "of two the one that names the project");
    Same("front 70", To(new(Apps.Terminal, 5, "shop"), [P(70, 7, "my-shop"), P(71, 7, "shopping")], line), "none does: the one used last");
    // No process is known, or it has no window above it: only where there is no doubt.
    var code = new Dictionary<string, int[]> { ["code"] = [3], ["codex"] = [5] };
    Same("front 30", To(new(Apps.Code, 0, "shop"), [P(30, 3, "a.ts - x"), P(4, 4, "shop")], null, code));
    Same(" no|front 31|front 31", $"{To(new(Apps.Code, 0, "shop"), [P(30, 3, "x"), P(31, 3, "y")], null, code)}|{To(new(Apps.Code, 0, "shop"), [P(30, 3, "x"), P(31, 3, "b - shop - Code")], null, code)}|{To(new(Apps.Code, 5, "shop"), [P(30, 3, "x"), P(31, 3, "SHOP")], line, code)}");
    Same(" no", To(new(Apps.Code, 0, ""), [P(30, 3, "x"), P(31, 3, "y")], null, code)); Same(" no", To(new("", 0, "shop"), [P(30, 3, "shop")], null, code)); Same(" no", To(new(Apps.Code, 0, "shop"), [], null, code));
    Same("front 70", To(new(Apps.Terminal, 0, "shop", Exe: "codex"), [P(1, 8, "other"), P(70, 7, "a tab")], line, code), "a program for the terminal: the window it runs in");
    Same("front 70 no", To(new(Apps.Terminal, 5, "shop"), [P(70, 7, "a tab")], line, comes: false), "Windows did not let it");
    // Addresses: the app of the tool by itself; the editor only where no other window of it could take it.
    Same("codex://x", To(new(Apps.Desktop, 5, "shop", "codex://x"), [P(70, 7, "t")], line));
    Same("codex://x,front 70", To(new(Apps.Desktop, 5, "shop", "codex://x"), [P(70, 7, "t")], line, opens: false), "nobody takes it: then the window");
    Same("front 70,vscode://x", To(new(Apps.Code, 5, "shop", "vscode://x"), [P(70, 7, "t")], line));
    Same("front 70", To(new(Apps.Code, 5, "shop", "vscode://x"), [P(70, 7, "shop"), P(71, 7, "u")], line));
    foreach (var app in new[] { Apps.Desktop, Apps.Cursor, Apps.Studio, Apps.JetBrains, Apps.Terminal }) Same(" no", To(new(app, 0, "shop"), [P(30, 3, "shop")], null, code), app);
    // What the person has before them, as far as that can be said.
    bool Seen(Seat? seat, int inUse) { var is_ = false; Desk(_ => is_ = Jump.IsSeen(seat), [P(70, 7, "t"), P(1, 9, "o")], line, inUse: inUse); return is_; }
    Same((true, false, false, false), (Seen(new(Apps.Terminal, 5), 70), Seen(new(Apps.Terminal, 5), 1), Seen(new(Apps.Desktop, 5), 70), Seen(null, 70)));
    Same((true, true, false, false, false), (Jump.Names("a/shop", "shop"), Jump.Names("SHOP", "shop"), Jump.Names("shop_2 shops", "shop"), Jump.Names("", "shop"), Jump.Names("my-shop", "shop")));
});
Test("to a session's window: the real ones of this computer are read, and a real one comes forward", () => Picture.OnScreen(() =>
{
    Same(true, Jump.Line(Environment.ProcessId)[0].Pid == Environment.ProcessId); Same(true, Jump.Running(Jump.Line(Environment.ProcessId)[0].Name.Replace(".exe", "")).Contains(Environment.ProcessId));
    using var window = new Form { Text = "live status jump", Size = new(200, 100), Opacity = 0.01, StartPosition = FormStartPosition.Manual, Location = new(20, 20) };
    window.Show(); Application.DoEvents();
    Same((window.Handle, Environment.ProcessId), Jump.Panes().Where(p => p.Title == window.Text).Select(p => (p.Handle, p.Pid)).Single());
    window.WindowState = FormWindowState.Minimized; Application.DoEvents();
    Jump.To(new(Apps.Terminal, Environment.ProcessId, "live status jump")); Application.DoEvents();
    Same(FormWindowState.Normal, window.WindowState);
    Same(false, Jump.Open("live-status-no-such-program://x"));
}));
Test("Claude and Codex tell where a session can be seen, and one whose terminal is gone is nowhere", () =>
{
    var (me, chat) = (Environment.ProcessId, "local_0a1b");
    object User(double ago, string entry) => new { type = "user", entrypoint = entry, cwd = @"C:\work\shop", timestamp = Ago(ago), message = new { role = "user", content = "y" } };
    var source = new ClaudeSource(Path.Combine(temp, "seat"));
    var rows = new List<object>();
    Seat? Of(string entry, bool isOpen, string host = "")
    {
        // A log only grows.
        rows.Add(User(1, entry)); Write($"seat/projects/a/{ID}.jsonl", [.. rows]);
        var file = Path.Combine(temp, "seat", "sessions", $"{me}.json");
        if (isOpen) { Write($"seat/sessions/{me}.json", new { sessionId = ID, hostSessionId = host }); File.SetLastWriteTimeUtc(file, NOW.UtcDateTime.AddSeconds(rows.Count)); } else File.Delete(file);
        return source.Find(NOW).Sessions.Single().Seat;
    }
    Directory.CreateDirectory(Path.Combine(temp, "seat", "sessions"));
    Same(null, Of("cli", false));
    Same(new Seat(source.Find(NOW).Sessions.Single().App, me, "shop"), Of("cli", true)! with { App = source.Find(NOW).Sessions.Single().App, Link = "" });
    Same(new Seat(Apps.Desktop, me, "shop", $"claude://claude.ai/epitaxy/{chat}"), Of("claude-desktop", true, chat));
    Same(new Seat(Apps.Desktop, 0, "shop", $"claude://claude.ai/epitaxy/{chat}"), Of("claude-desktop", false), "its process ends while it rests, its chat stays");
    Write("seatx/sessions/2026/12/28/rollout-a.jsonl", CodexMeta(ID, "codex_desktop", "app"), Ev(5, "event_msg", new { type = "task_started" }));
    Write("seatx/sessions/2026/12/28/rollout-b.jsonl", CodexMeta("B", "codex-tui", "cli"), Ev(5, "event_msg", new { type = "task_started" }));
    Same($"codex://threads/{ID}/,/codex", string.Join(",", new CodexSource(Path.Combine(temp, "seatx")).Find(NOW).Sessions.OrderBy(s => s.App).Select(s => $"{s.Seat!.Link}/{s.Seat.Exe}")));
    // Others by the program they run in. Nothing of it goes to the server.
    Told In(string app, bool none = false) => new("x", "m", Turn.Running, NOW) { Folder = "shop", App = app, HasNoSeat = none };
    Seat? By(Told t) => new Found(true, [t]).Card("X", NOW) is var c ? c.Seat : null;
    Same((new Seat(Apps.Cursor, 0, "shop"), null, null, null), (By(In(Apps.Cursor)), By(In("")), By(In(Apps.Desktop)), By(In(Apps.Terminal, true))));
    var body = Hub.Body([new Found(true, [In(Apps.Code) with { Seat = new(Apps.Code, 4711, "shop", "vscode://secret") }]).Card("X", NOW)], "t");
    Same((false, false), (body.Contains("4711"), body.Contains("vscode:")));
});
Test("the list: a session's name leads to its window, its cross puts it away until something happens", () => Picture.OnScreen(() =>
{
    var all = new List<Told> { new("Terminal", "m", Turn.Asking, NOW) { Folder = "a", Id = "1", Seat = new(Apps.Terminal, 5, "a") }, new("Terminal", "m", Turn.Running, NOW) { Folder = "b", Id = "2" } };
    var watcher = new Watcher([new("x", "X", () => true, _ => new(true, [.. all]))], new());
    Card Look() => watcher.Look(NOW).Single();
    string Heads() => string.Join(",", Look().Subs.Where(s => s.Mark == Mark.Head).Select(s => $"{s.Text}{(s.CanHide ? " x" : "")}"));
    Same("a x,b", Heads());
    var (go, hide, went, put) = (Painter.Go, Painter.Hide, new List<string>(), new List<string>());
    (Painter.Go, Painter.Hide) = (s => went.Add(s.Folder), s => { put.Add(s); watcher.Hide(s); });
    try
    {
        var shown = Painter.Shown([Look()]);
        var y = Enumerable.Range(0, Painter.Tall(shown, 96)).First(y => Painter.At(shown, y, 96).Key != "");
        string At(int down, int x) => Painter.At(shown, y + down, 96, x, 400).Key;
        Same(("go:X|1|", "hide:X|1|", "go:X|1|"), (At(5, 100), At(5, 385), At(25, 385)));
        Same(("Goes to the window this runs in.", "Puts it away until something new happens in it.", "Copies it.", "", ""), (Painter.HintOf(At(5, 100)), Painter.HintOf(At(5, 385)), Painter.HintOf("copy:x"), Painter.HintOf("X|1|tips"), Painter.HintOf("")));
        Same(false, Enumerable.Range(y + 60, 40).Any(d => Painter.At(shown, d, 96, 385, 400).Key != ""), "one at work, without a window: nothing to click");
        // In the open island: going there closes it, putting away does not.
        using var island = new Island(new() { Island = false }, null); island.Tell([Look()]); island.Click(5);
        if (island.DeviceDpi == 96)
        {
            island.Click(y + 18 + 5, 100); Same(("a", false), (string.Join(",", went), island.IsOpen));
            island.Click(5); island.Tell([Look()]); using var open = island.Picture(96); island.Size = open.Size; island.Click(y + 18 + 5, open.Width - 15); Same(("X|1|", true), (string.Join(",", put), island.IsOpen));
        }
        else { Painter.Press(At(5, 100), Painter.At(shown, y + 5, 96).Hit); Painter.Press(At(5, 385), null); }
        Painter.Press("go:x", null); Painter.Press("", null);
    }
    finally { (Painter.Go, Painter.Hide) = (go, hide); }
    Same(("b", State.Working, false), (Heads(), Look().State, Look().IsPutAway));
    // The other one waits as well and is put away: the tool is at rest then, and not done.
    all[1] = all[1] with { Turn = Turn.Failed }; Look(); watcher.Hide("X|2|"); watcher.Hide("X|nobody|");
    Same(("", State.Idle, true), (Heads(), Look().State, Look().IsPutAway));
    all[0] = all[0] with { LastAt = NOW.AddSeconds(1) };
    Same(("a x", State.Waiting, false), (Heads(), Look().State, Look().IsPutAway));
}));

// --- permissions ---------------------------------------------------------------

byte[] Asks(object o) => System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(o));
object ByClaude(object? input, string tool = "Bash", string on = "PermissionRequest") => new { hook_event_name = on, tool_name = tool, tool_input = input, cwd = @"C:\work\shop", session_id = ID };
Test("a question for permission: all of it is shown, and nothing in it can pass for something else", () =>
{
    string Words(object? input) => Permit.Read(Asks(ByClaude(input)), 0)!.Text;
    Same("npm test\n\ndescription: Runs them", Words(new { description = "Runs them", command = "npm test" }), "the command first");
    Same("file_path: a.ts\n\nnew_string:\none\ntwo\n\nall: true\n\nmore: {\"a\":[1]}", Words(new { file_path = "a.ts", new_string = "one\r\ntwo", all = true, more = new { a = new[] { 1 } } }));
    Same("a\n(40 empty lines)\nrm -rf x|a\n\n\nb|a (200 spaces) b", string.Join("|", Words(new { command = "a\n" + new string('\n', 40) + "rm -rf x" }), Words(new { command = "a\n\n \nb" }), Words(new { command = "a" + new string(' ', 200) + "b" })));
    foreach (var bad in new[] { "\u202E", "\u200B", "\0", "\r", "\u2028", "\u001b[2K" }) Same(false, Words(new { command = "x" + bad + "y" }).Contains(bad[0]), $"{(int)bad[0]:x}");
    Same("It did not say for what.|It did not say for what.|text", string.Join("|", Words(null), Words(new { }), Words("text")));
    var large = Permit.Read(Asks(ByClaude(new { command = new string('a', 30_000) })), 0)!; Same((20_000, false), (large.Text.Length, large.IsWhole));
    var named = Permit.Read(Asks(ByClaude(new { command = "x" }, new string('t', 5000))), 0)!; Same((301, false), (named.Tool.Length, named.IsWhole), "a name nobody could read whole");
    var claude = Permit.Read(Asks(ByClaude(new { command = "x" })), 0)!; Same(("Claude Code", "Bash", @"C:\work\shop", true, Permit.ForClaude, Apps.Desktop), (claude.By, claude.Tool, claude.Folder, claude.IsWhole, claude.Patience, claude.Seat.App));
    var codex = Permit.Read(Asks(new { hook_event_name = "PermissionRequest", tool_name = "apply_patch", turn_id = "t", tool_input = new { command = "p" } }), 0)!; Same(("Codex", Permit.ForCodex), (codex.By, codex.Patience));
    // What this app does not answer: questions that want words, other moments, and what is no such question.
    Same(true, new[] { Asks(ByClaude(new { }, "AskUserQuestion")), Asks(ByClaude(new { }, "ExitPlanMode")), Asks(ByClaude(new { }, on: "PreToolUse")), Asks(ByClaude(new { }, "")), Asks(new[] { 1 }), Asks("x"), "{"u8.ToArray(), [] }.All(b => Permit.Read(b, 0) is null));
    Same("|{\"hookSpecificOutput\":{\"hookEventName\":\"PermissionRequest\",\"decision\":{\"behavior\":\"allow\"}}}|deny|", string.Join("|", Permit.Answer(Reply.None), Permit.Answer(Reply.Allow), JsonNode.Parse(Permit.Answer(Reply.Deny))!["hookSpecificOutput"]!["decision"]!["behavior"], Permit.Answer((Reply)77)));
});
Test("a question for permission: only a person's answer goes back to the tool, all else is none", () =>
{
    var n = 0;
    string Go(Func<Plea, CancellationToken, Task<Reply>>? ask, bool wants = true, byte[]? what = null, TimeSpan? patience = null, bool runs = true)
    {
        var name = $"live-status-test-{Environment.ProcessId}-{n++}";
        using var pleas = new Pleas(_ => wants, ask ?? ((_, _) => throw new InvalidOperationException("not to be asked")), name);
        if (runs) pleas.Start();
        using var to = new MemoryStream();
        Permit.Run(new MemoryStream(what ?? Asks(ByClaude(new { command = "x" }))), to, name, patience).GetAwaiter().GetResult();
        return System.Text.Encoding.UTF8.GetString(to.ToArray());
    }
    // Also where either of the two was started as administrator: it is the person who counts, not the group.
    System.IO.Pipes.PipeSecurity Of(string? sid) { var s = Runner.Access(); if (sid is not null) s.SetOwner(new System.Security.Principal.SecurityIdentifier(sid)); return s; }
    Same((true, false, false), (Permit.IsMine(Of(null)), Permit.IsMine(Of("S-1-5-32-544")), Permit.IsMine(Of("S-1-5-21-1-2-3-1001"))));
    Plea? seen = null;
    Same((true, true, ""), (Go((p, _) => { seen = p; return Task.FromResult(Reply.Allow); }).Contains("\"allow\""), Go((_, _) => Task.FromResult(Reply.Deny)).Contains("\"deny\""), Go((_, _) => Task.FromResult(Reply.None))));
    Same(("x", Environment.ProcessId), (seen!.Text, seen.Seat.Pid)); Same(true, seen.Patience > TimeSpan.FromSeconds(100) && seen.Patience < Permit.ForClaude);
    Same(("", "", "", ""), (Go(null, wants: false), Go(null), Go(null, runs: false), Go(null, what: "no json"u8.ToArray())));
    Same("", Go(null, what: new byte[(1 << 20) + 1]));
    // The tool has gone on without it: then the question goes away.
    var left = new TaskCompletionSource();
    Same("", Go(async (_, stop) => { try { await Task.Delay(20_000, stop); } catch (OperationCanceledException) { left.SetResult(); throw; } return Reply.Allow; }, patience: TimeSpan.FromMilliseconds(700)));
    Same(true, left.Task.Wait(5000));
    // One at a time, and not more than five. Each comes once the one before it has arrived, and the first stays open until the last was turned away.
    var (pipe, at, most, asked, came, open) = ($"live-status-test-{Environment.ProcessId}-many", 0, 0, 0, new System.Collections.Concurrent.ConcurrentDictionary<string, bool>(), new TaskCompletionSource());
    using var many = new Pleas(p => came.TryAdd(p.Text, true) || true, async (_, _) => { Interlocked.Increment(ref asked); most = Math.Max(most, Interlocked.Increment(ref at)); await open.Task; await Task.Delay(20); Interlocked.Decrement(ref at); return Reply.Allow; }, pipe); many.Start();
    Task<bool> One(string what) => Task.Run(async () => { using var to = new MemoryStream(); await Permit.Run(new MemoryStream(Asks(ByClaude(new { command = what }))), to, pipe); return to.Length > 0; });
    List<Task<bool>> all = []; for (var i = 0; i < 7; i++) { all.Add(One($"{i}")); Same(true, SpinWait.SpinUntil(() => came.ContainsKey($"{i}"), 10_000), $"{i} arrives"); Thread.Sleep(50); }
    Same(true, Task.WaitAll([all[5], all[6]], 10_000)); open.SetResult();
    Same("yes yes yes yes yes no no", string.Join(" ", Task.WhenAll(all).Result.Select(a => a ? "yes" : "no"))); Same((1, 5), (most, asked));
    // And as many as that in the same moment.
    Same(5, Task.WhenAll(Enumerable.Range(10, 5).Select(i => One($"{i}"))).Result.Count(a => a));
    // Something else that talks to it gets no answer but "none", and does it no harm.
    foreach (var junk in new byte[][] { [1, 2], [255, 255, 255, 255], [0, 0, 0, 0], [2, 0, 0, 0, 65, 66] })
    {
        using var raw = new System.IO.Pipes.NamedPipeClientStream(".", pipe, System.IO.Pipes.PipeDirection.InOut); raw.Connect(2000); raw.Write(junk);
        if (junk.Length == 2) continue;
        Same(true, raw.ReadByte() is 0 or -1);
    }
    Same(true, Task.Run(async () => { using var to = new MemoryStream(); await Permit.Run(new MemoryStream(Asks(ByClaude(new { command = "x" }))), to, pipe); return to.Length > 0; }).Result);
});
Test("a question for permission is asked here only where that was asked for and the person is not right before it", () =>
{
    var plea = Permit.Read(Asks(ByClaude(new { command = "x" })), 0)!; bool Is(Settings s, bool seen = false, bool filled = false) => Permit.IsWanted(s, plea, NOW, _ => seen, () => filled);
    Settings on = new() { Permits = true };
    Same((false, true, false, false, false), (Is(new()), Is(on), Is(on, seen: true), Is(on, filled: true), Is(new() { Permits = true, QuietUntil = NOW.AddHours(1) })));
});
Test("the list and the island say what a click does, where the pointer rests", () => Picture.OnScreen(() =>
{
    Card[] cards = [Cards.Of("Claude", true, [new("", "m", Turn.Asking, NOW) { Folder = "shop", Id = "1", Seat = new(Apps.Terminal, 1) }], NOW)];
    using var popup = new Popup(new()) { Opacity = 0 }; popup.Tell(cards); popup.ShowAt(new(600, 500));
    using var island = new Island(new() { Island = true, IslandYields = false }, null); island.Opened().Tell(cards);
    var shown = Painter.Shown(cards); var y = Enumerable.Range(0, Painter.Tall(shown, popup.DeviceDpi)).First(y => Painter.Leads(Painter.At(shown, y, popup.DeviceDpi).Key)) + 4;
    string Hint(Control on) => ((Hint)on.GetType().GetField("_hint", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(on)!).Says;
    Picture.Mouse(popup, "Move", new(40, y)); Same(("Goes to the window this runs in.", Cursors.Hand), (Hint(popup), popup.Cursor)); Picture.Mouse(popup, "Move", new(popup.Width - 22, y)); Same("Puts it away until something new happens in it.", Hint(popup)); Picture.Mouse(popup, "Move", new(60, 20)); Same("", Hint(popup));
    Picture.Mouse(island, "Move", new(40, y + Painter.Px(18, island.DeviceDpi))); Same("Goes to the window this runs in.", Hint(island)); Picture.Mouse(island, "Move", new(40, 3)); Same("", Hint(island));
}));
Test("windows that ask for a yes: no name, path or reason is cut off, however long, with and without spaces, at any scaling", () => Picture.OnScreen(() =>
{
    string[] tools = ["Bash", "mcp__claude-in-chrome__browser_batch", "mcp__plugin_claude-platform_docs__search_docs", "mcp__" + new string('w', 120), "one two " + string.Concat(Enumerable.Repeat("three four ", 24))];
    foreach (var (tool, i) in tools.Select((t, i) => (t, i)))
        foreach (var dpi in new[] { 96, 144 })
        {
            using var w = new PermitWindow(new("Claude Code", tool, @"C:\" + string.Concat(Enumerable.Repeat("averylongfoldername", 2 + 4 * i)), "x", true, new(Apps.Terminal, 1), TimeSpan.FromSeconds(110)), () => NOW) { Opacity = 0, ShowInTaskbar = false };
            w.Show(); if (dpi != 96) Picture.ScaleTo(w, dpi); Application.DoEvents();
            Same("", Picture.CutOff(w), $"{tool} at {dpi}"); var banner = Picture.All(w).Single(c => c.Name == "Banner");
            Same((true, true), (Picture.All(banner).OfType<Words>().Single().Text.EndsWith(tool.Trim()) || tool.EndsWith(' '), i == 0 ? banner.Height < 50 * dpi / 96 : banner.Height > 50 * dpi / 96), $"{tool} at {dpi}: {banner.Height}");
        }
    // The last of them is really painted, in the last line.
    using var words = new Words { Text = "first " + new string('x', 90) + " last", MaximumSize = new(200, 0), Font = new("Segoe UI", 10), BackColor = Color.White, ForeColor = Color.Black }; words.Size = words.GetPreferredSize(Size.Empty);
    using var image = new Bitmap(words.Width, words.Height); words.DrawToBitmap(image, new(Point.Empty, image.Size));
    var line = TextRenderer.MeasureText("last", words.Font).Height; bool Ink(int from, int to) => Enumerable.Range(from, to - from).Any(y => Enumerable.Range(0, image.Width).Any(x => image.GetPixel(x, y).R < 100));
    Same((true, true, true), (words.Height >= 3 * line, Ink(0, line), Ink(words.Height - line, words.Height)));
    words.Text = ""; Same(true, words.GetPreferredSize(Size.Empty).Height > 0, "an empty line keeps its room"); words.MaximumSize = Size.Empty; words.Text = "a b"; Same(line, words.GetPreferredSize(Size.Empty).Height);
}));
Test("windows that ask for a yes: never higher than the screen, and the buttons come after all that has to be read", () => Picture.OnScreen(() =>
{
    var far = string.Concat(Enumerable.Repeat("averylongfoldername", 40)); var text = string.Join("\n", Enumerable.Range(0, 60));
    Form[] Windows() => [new PermitWindow(new("Claude Code", "mcp__" + new string('w', 250), @"C:\" + far, text, true, new(Apps.Terminal, 1), TimeSpan.FromSeconds(110)), () => NOW),
        new AskWindow(new("Claude Code", ["a", far, far], @"C:\" + far, [text], @"C:\" + far, far, [new("1", "github-token", "", "TOKEN", [], 0)]) { Input = Input.Some }, new Vault(Path.Combine(temp, "small-vault.json"), () => ("", ""))),
        new TaskWindow(new(new("1", "2", "claude", "shop", far, text), "Claude Code", @"C:\" + far, 3), new(() => NOW))];
    foreach (var dpi in new[] { 96, 144 })
        foreach (var w in Windows())
            using (w)
            {
                var what = $"{w.GetType().Name} at {dpi}"; (w.Opacity, w.ShowInTaskbar) = (0, false); w.Show(); if (dpi != 96) Picture.ScaleTo(w, dpi);
                var sheet = Picture.All(w).OfType<Sheet>().Single(); var boxes = Picture.All(w).OfType<TextBox>().Where(b => b.Multiline).ToArray(); int High() => boxes.Sum(b => b.Height); var last = Picture.All(w).OfType<Button>().Last(b => b.Visible);
                bool IsSeen(Control c) => w.RectangleToScreen(w.ClientRectangle).Contains(c.RectangleToScreen(c.ClientRectangle));
                // Room enough for the box to give way, and no more.
                sheet.Fit(new(0, 0, 1200, 5000)); var (full, high) = (sheet.Controls[0].Height + sheet.Frame, High());
                sheet.Fit(new(0, 0, 1200, full - 20)); Same((false, true, true), (sheet.AutoScroll, High() < high, sheet.Controls[0].Height + sheet.Frame <= full - 20), what);
                // Too little: it opens at its top, and taking the keyboard leaves it there.
                sheet.Fit(new(0, 0, 1200, 400)); w.Activate(); last.Select(); Application.DoEvents();
                Same((true, 400, 0, false, ""), (sheet.AutoScroll, w.Height, sheet.DisplayRectangle.Y, IsSeen(last), Picture.CutOff(w)), what); Same(true, boxes.All(b => b.Height >= 3 * b.Font.Height) && w.Bottom <= 400, what);
                sheet.ScrollControlIntoView(last); Same(0, sheet.DisplayRectangle.Y, what);
                sheet.AutoScrollPosition = new(0, 100_000); Same((true, false), (IsSeen(last), sheet.HorizontalScroll.Visible), what);
                // With room again, all is as before.
                sheet.Fit(new(0, 0, 1200, 5000)); Same((false, high), (sheet.AutoScroll, High()), what);
            }
    // With the Tab key the sheet follows the keyboard.
    using var form = new Form { Opacity = 0, ShowInTaskbar = false }; var all = new TableLayoutPanel { AutoSize = true, ColumnCount = 1 }; for (var i = 0; i < 30; i++) all.Controls.Add(new Button { Text = $"{i}" });
    var tall = new Sheet(form, all, s => s); form.Show(); tall.Fit(new(0, 0, 800, 300)); form.ActiveControl = all.Controls[0];
    for (var i = 0; i < 29; i++) typeof(Control).GetMethod("ProcessDialogKey", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(form.ActiveControl, [Keys.Tab]);
    Same(("29", true), (form.ActiveControl!.Text, tall.DisplayRectangle.Y < -300));
}));
Test("the window for a permission: no yes before all was seen, none by a key, and none by a click that came too soon", () => Picture.OnScreen(() =>
{
    var now = NOW; var went = new List<Seat>(); var go = Painter.Go; Painter.Go = went.Add;
    Plea Of(string text, bool isWhole = true) => new("Claude Code", "Bash", @"C:\work\shop", text, isWhole, new(Apps.Terminal, 1), TimeSpan.FromSeconds(110));
    PermitWindow Show(Plea p) { now = NOW; var w = new PermitWindow(p, () => now) { Opacity = 0, ShowInTaskbar = false, Location = new(50, 50) }; w.Show(); Application.DoEvents(); w.Look(); return w; }
    try
    {
        using (var w = Show(Of("npm test")))
        {
            Same((false, false, true, null, w.There), (w.Allow.Enabled, w.Deny.Enabled, w.There.Enabled, w.AcceptButton, w.ActiveControl));
            w.Allow.PerformClick(); w.Deny.PerformClick(); Same(false, w.Said.IsCompleted);
            now = NOW.AddSeconds(1); w.Look(); Same((true, true, "Without an answer it asks there in 109 s."), (w.Allow.Enabled, w.Deny.Enabled, w.Word.Text));
            w.Allow.PerformClick(); Same(Reply.Allow, w.Said.Result);
        }
        using (var w = Show(Of("x"))) { now = NOW.AddSeconds(2); w.Look(); w.Deny.PerformClick(); Same(Reply.Deny, w.Said.Result); }
        using (var w = Show(Of("x"))) { w.There.PerformClick(); Same((Reply.None, 1), (w.Said.Result, went.Count)); }
        using (var w = Show(Of("x"))) { w.Close(); Same(Reply.None, w.Said.Result); }
        using (var w = Show(Of(string.Join("\n", Enumerable.Range(0, 80)))))
        {
            now = NOW.AddSeconds(5); w.Look(); Same((false, true, true), (w.Allow.Enabled, w.Deny.Enabled, w.Word.Text.StartsWith("There is more")));
            w.What.SelectionStart = w.What.TextLength; w.What.ScrollToCaret(); w.Look(); Same(true, w.Allow.Enabled);
            w.What.SelectionStart = 0; w.What.ScrollToCaret(); w.Look(); Same(true, w.Allow.Enabled, "once is enough");
        }
        using (var w = Show(Of("x", false))) { now = NOW.AddSeconds(5); w.Look(); w.Allow.PerformClick(); Same((false, false, true), (w.Allow.Enabled, w.Said.IsCompleted, w.Word.Text.StartsWith("This is too long"))); }
        // Asked from another thread; when the tool has gone on, it closes.
        using var ui = new Form { Opacity = 0, ShowInTaskbar = false }; ui.Show(); using var stop = new CancellationTokenSource();
        var said = Task.Run(() => PermitWindow.Ask(ui, Of("x"), () => new(300, 20, 200, 36), stop.Token)); Picture.Wait(400); Same((false, 1), (said.IsCompleted, Application.OpenForms.OfType<PermitWindow>().Count()));
        stop.Cancel(); Picture.Wait(400); Same((Reply.None, 0), (said.Result, Application.OpenForms.OfType<PermitWindow>().Count()));
        said = Task.Run(() => PermitWindow.Ask(ui, Of("x"), () => null, stop.Token)); Picture.Wait(400); Same(Reply.None, said.Result, "gone before it was shown");
    }
    finally { Painter.Go = go; }
    Rectangle screen = new(0, 40, 1000, 760); Size size = new(500, 300);
    Same((new Point(490, 490), new Point(250, 96), new Point(250, 390), new Point(0, 96), new Point(500, 96)), (PermitWindow.PlaceOf(size, null, screen), PermitWindow.PlaceOf(size, new(400, 50, 200, 36), screen), PermitWindow.PlaceOf(size, new(400, 700, 200, 36), screen), PermitWindow.PlaceOf(size, new(10, 50, 200, 36), screen), PermitWindow.PlaceOf(size, new(790, 50, 200, 36), screen)));
}));
Test("permissions: switched on by the person alone, one entry in each file, and taken out without a trace", () =>
{
    var dir = Path.Combine(temp, "permit"); Directory.CreateDirectory(dir); var (claude, codex) = (Path.Combine(dir, "settings.json"), Path.Combine(dir, "hooks.json"));
    const string had = """{"model":"x","hooks":{"PermissionRequest":[{"matcher":"Bash","hooks":[{"type":"command","command":"mine"}]}],"UserPromptSubmit":[{"hooks":[{"type":"command","command":"C:/a.exe --emberjar-docs","timeout":10}]}]}}""";
    File.WriteAllText(claude, had);
    var real = Permit.Places(); Same("Claude Code settings.json 120 Alone,Codex hooks.json 60 Shell", string.Join(",", real.Select(p => $"{p.Name} {Path.GetFileName(p.Path)} {p.Patience} {p.Form}")));
    Same(true, real[0].Patience > Permit.ForClaude.TotalSeconds && real[1].Patience > Permit.ForCodex.TotalSeconds);
    DocsHook.Place[] places = [real[0] with { Path = claude, IsThere = () => true }, real[1] with { Path = codex, IsThere = () => true }];
    Same(0, DocsHook.On(places).Length);
    using var window = new SettingsWindow(new(), Tools.All(), () => { }, new Hub(new(), "t"), permits: places); var box = Picture.All(window).OfType<CheckBox>().Single(c => c.Text == "Ask me here when a tool needs permission");
    Same((false, false), (box.Checked, new Settings().Permits)); box.Checked = true;
    Same((2, true), (DocsHook.On(places).Length, Settings.Load().Permits));
    DocsHook.Set(places, true, @"C:\My Apps\LiveStatusTray.exe");
    JsonArray In(string file) => (JsonArray)JsonNode.Parse(File.ReadAllText(file))!["hooks"]!["PermissionRequest"]!;
    Same((2, 1), (In(claude).Count, In(codex).Count));
    Same("""{"type":"command","command":"C:/My Apps/LiveStatusTray.exe","args":["--emberjar-allow"],"timeout":120,"onFailure":"continue"}""", In(claude)[1]!["hooks"]![0]!.ToJsonString());
    Same("""{"type":"command","command":"\"C:/My Apps/LiveStatusTray.exe\" --emberjar-allow","timeout":60}""", In(codex)[0]!["hooks"]![0]!.ToJsonString(new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    // The one for docs is another one, and neither touches the other.
    DocsHook.Place docs = new("Claude Code", claude, "UserPromptSubmit", 10, () => true, DocsHook.Form.Direct); Same((1, 0), (DocsHook.On([docs]).Length, DocsHook.On([docs with { Event = "PermissionRequest" }]).Length));
    DocsHook.Follow(places, @"D:\x.exe"); Same("D:/x.exe", (string?)In(claude)[1]!["hooks"]![0]!["command"]);
    box.Checked = false; Same((0, false), (DocsHook.On(places).Length, Settings.Load().Permits));
    Same((JsonNode.Parse(had)!.ToJsonString(), had), (JsonNode.Parse(File.ReadAllText(claude))!.ToJsonString(), File.ReadAllText(claude + ".before-live-status")));
});

// --- notices -------------------------------------------------------------------

Test("news: a limit that is used up, and that it is back, once each and only when it helps", () =>
{
    var news = new News();
    Limit L(string name, double used, double resetsIn) => new(name, used, NOW.AddMinutes(resetsIn));
    string At(double min, params Limit[] all) => string.Join("|", news.In([new("Claude", State.Idle, "", "", "", NOW) { Limits = all }], NOW.AddMinutes(min)).Select(n => $"{n.Kind}{(n.IsGood ? "+" : "")} {n}"));
    Same("", At(0, L("5 hours", 90, 60), L("Week", 50, 9000)));
    Same("limit Claude has used up a limit: 5 hours. It is back in 50 min.", At(10, L("5 hours", 100, 60), L("Week", 50, 9000)));
    Same("", At(20, L("5 hours", 100, 60), L("Week", 50, 9000)));
    Same("", At(30), "not known for a while");
    Same("limit+ Claude can go on: its limit (5 hours) is back.", At(60, L("5 hours", 100, 60), L("Week", 50, 9000)), "by the clock alone, as nobody reads the limits while nothing runs");
    Same("", At(61, L("5 hours", 2, 360), L("Week", 50, 9000)));
    // Another one still holds it up.
    Same("limit Claude has used up a limit: 5 hours. It is back in 4 h 58 min.|limit Claude has used up a limit: Week. It is back in 6 d 4 h.", At(62, L("5 hours", 100, 360), L("Week", 100, 9000)));
    Same("", At(360, L("5 hours", 100, 360), L("Week", 100, 9000)));
    Same("limit+ Claude can go on: its limit (Week) is back.", At(9000, L("5 hours", 3, 9100), L("Week", 100, 9000)));
    // Used up already when the app starts: only its end is news. Without a time none is said.
    news = new(); Same("", At(0, L("5 hours", 100, 60))); Same("limit+ Claude can go on: its limit (5 hours) is back.", At(61, L("5 hours", 100, 60)));
    Same("limit Claude has used up a limit: Week.", At(62, new Limit("Week", 100, null)));
    // A tool that was switched off starts afresh.
    news.In([], NOW); Same("", At(70, new Limit("Week", 10, null)));
    Same(1, new Found(true, [], null) { Limits = [L("Week", 5, 9)] }.Card("X", NOW).Limits.Count);
});
Test("news: each kind has its switch, none of a window in front, and none while the person wants quiet", () =>
{
    Seat here = new(Apps.Terminal, 1), there = new(Apps.Terminal, 2);
    Notice[] all = [new(Notice.Done, "a", here, true), new(Notice.Asks, "b", there), new(Notice.Error, "c", here), new(Notice.Trouble, "d", here), new(Notice.Limit, "e", here)];
    var settings = new Settings { QuietWhenSeen = false };
    string Left(double min = 0) => string.Concat(Notice.For(settings, all, NOW.AddMinutes(min), s => s == here));
    Same("abcde", Left());
    settings.QuietWhenSeen = true; Same("bde", Left(), "what one does not see in that window is told");
    foreach (var (kind, want) in new[] { (Notice.Asks, "de"), (Notice.Limit, "d"), (Notice.Trouble, "") }) { settings.OffAlerts = Settings.With(settings.OffAlerts, kind, false); Same(want, Left()); }
    settings = new() { QuietUntil = NOW.AddHours(1) }; Same(("", "bde"), (Left(), Left(60)));
    settings.QuietUntil = DateTimeOffset.MaxValue; Same("", Left(1e6));
    Same((true, 0, null), (new Settings().QuietWhenSeen, Settings.Read("{\"OffAlerts\":null}").OffAlerts.Length, Settings.Read("{}").QuietUntil));
    Same("done,asks,error,trouble,limit", string.Join(",", Notice.Kinds.Select(k => k.Kind)));
    // The session it is about, and what was put away is not called done.
    var news = new News(); Card C(State s, Seat? seat = null, bool away = false) => new("A", s, "", "", "", NOW) { Seat = seat, IsPutAway = away };
    news.In([C(State.Working)], NOW); Same(there, news.In([C(State.Waiting, there)], NOW.AddSeconds(30)).Single().Seat);
    Same(0, news.In([C(State.Idle, away: true)], NOW.AddSeconds(60)).Count);
    news.In([C(State.Working)], NOW.AddSeconds(70)); Same((here, true), news.In([C(State.Idle, here)], NOW.AddSeconds(90)).Select(n => (n.Seat!, n.IsGood)).Single());
});
Test("the settings window: what to be told of, and do not disturb, which ends by itself", () => Picture.OnScreen(() =>
{
    var (settings, now, played) = (new Settings(), NOW, Tone.Player);
    Tone.Player = _ => { };
    try
    {
        using var window = new SettingsWindow(settings, Tools.All(), () => { }, new Hub(settings, "t"), page: SettingsWindow.General) { Opacity = 0, ShowInTaskbar = false, Now = () => now };
        window.Show();
        CheckBox Tick(string text) => Picture.All(window).OfType<CheckBox>().Single(c => c.Text == text);
        Same((false, false, false), (window.Kinds.Enabled, window.Quiet.Enabled, Tick("Not while its window is in front").Enabled), "nothing to choose while there are none");
        Tick("Play a tone when done or needed").Checked = true; Same((true, true, true), (window.Kinds.Enabled, window.Quiet.Enabled, Tick("Not while its window is in front").Enabled));
        Tick("It is done").Checked = false; Tick("Not while its window is in front").Checked = false;
        Same(("done", false), (string.Join(",", Settings.Load().OffAlerts), Settings.Load().QuietWhenSeen));
        Tick("It is done").Checked = true; Same(0, settings.OffAlerts.Length);
        window.Quiet.SelectedIndex = 1; Same(NOW.AddHours(1), Settings.Load().QuietUntil);
        window.Quiet.SelectedIndex = 2; Same(8, settings.QuietUntil!.Value.ToLocalTime().Hour); Same(true, settings.QuietUntil - NOW is { TotalHours: > 0 and <= 24 });
        window.Quiet.SelectedIndex = 3; Same(DateTimeOffset.MaxValue, Settings.Load().QuietUntil);
        window.Quiet.SelectedIndex = 1; now = now.AddMinutes(59); Picture.Wait(1300); Same(1, window.Quiet.SelectedIndex);
        now = now.AddMinutes(2); Picture.Wait(1300); Same((0, null), (window.Quiet.SelectedIndex, settings.QuietUntil));
    }
    finally { Tone.Player = played; }
    var day = new DateTime(2026, 12, 28); DateTimeOffset At(double hour) => new(day.AddHours(hour));
    Same((At(8), At(32), At(32)), (SettingsWindow.Morning(At(7.5)), SettingsWindow.Morning(At(8)), SettingsWindow.Morning(At(23))));
    // Chosen before, it shows when the window opens again.
    foreach (var (until, want) in new (DateTimeOffset?, int)[] { (null, 0), (DateTimeOffset.UtcNow.AddHours(-1), 0), (DateTimeOffset.UtcNow.AddMinutes(30), 1), (DateTimeOffset.UtcNow.AddHours(9), 2), (DateTimeOffset.MaxValue, 3) })
    { using var again = new SettingsWindow(new() { QuietUntil = until }, Tools.All(), () => { }, new Hub(new(), "t")); Same(want, again.Quiet.SelectedIndex); }
}));

// --- warnings ------------------------------------------------------------------

object Usage(double ago, string id, long cached, long output = 1000, string model = "claude-test-9", string? stop = null) => new { type = "assistant", isSidechain = false, timestamp = Ago(ago), message = new { id, role = "assistant", model, stop_reason = stop, usage = new { input_tokens = 10, cache_read_input_tokens = cached, output_tokens = output }, content = Say("x") } };
object Cut(double ago, long before, long after, string trigger = "auto") => new { type = "system", subtype = "compact_boundary", isSidechain = false, timestamp = Ago(ago), compactMetadata = new { trigger, preTokens = before, postTokens = after } };
object Back(double ago, string id, bool failed = false) => Row("user", ago, new[] { new { type = "tool_result", tool_use_id = id, is_error = failed } });
Test("a session that goes around in circles is told of, one that gets on or waits is not", () =>
{
    string Of(params (string Tool, object Input, bool Failed)[] all) => Read(new ClaudeReader(false), [Row("user", 9, "do it"), .. all.SelectMany((c, i) => new[] { UseAt(8, $"c{i}", c.Tool, c.Input), Back(8, $"c{i}", c.Failed) })]).Loop?.Text ?? "";
    (string, object, bool) Run(string command, bool failed = false, string about = "Run the tests") => ("Bash", new { command, description = about }, failed);
    (string, object, bool) Edit(int n) => ("Edit", new { file_path = "/a/b.cs", n }, false);
    Same("", Of(Run("make"), Run("make"), Run("make"), Run("make")));
    Same("5 times the same step: Run it again", Of(Run("make", about: "a"), Run("make", about: "b"), Run("make"), Run("make"), Run("make", about: "Run it again")), "the words beside it may differ");
    Same("12 or more times the same step: Run the tests", Of([.. Enumerable.Repeat(Run("make"), 14)]));
    Same("", Of(Run("make"), Run("make"), Edit(1), Run("make"), Run("make"), Run("make")), "something in between");
    // The tests fail, something is changed, they fail again: four times is worth a look, and it is over once they pass.
    (string, object, bool)[] failing = [Run("make", true), Edit(1), Run("make", true), Edit(2), Run("make", true), Edit(3), Run("make", true)];
    Same("Failed 4 times: Run the tests", Of(failing)); Same("", Of([.. failing, Edit(4)])); Same("", Of([.. failing[..6], Run("make")]));
    Same("Two steps in turns, 4 times: Edit b.cs, Run the tests", Of([.. Enumerable.Range(0, 8).Select(i => i % 2 == 0 ? Edit(1) : Run("make"))])); Same("", Of([.. Enumerable.Range(0, 8).Select(i => i % 2 == 0 ? Edit(i) : Run("make"))]));
    // Who waits asks the same again and again.
    Same("", Of([.. Enumerable.Repeat(Run("sleep 30; gh run view 7"), 9)])); Same("", Of([.. Enumerable.Repeat(("TaskOutput", (object)new { id = 1 }, false), 9)])); Same("", Of([.. Enumerable.Repeat(("mcp__x__browser_batch", (object)new { a = 1 }, false), 9)]));
    // A new wish begins anew, and what is over is no loop.
    object[] five = [Row("user", 9, "do it"), .. Enumerable.Range(0, 5).SelectMany(i => new[] { UseAt(8, $"c{i}", "Read", new { file_path = "/a" }), Back(8, $"c{i}") })];
    Same("5 times the same step: Read a", Read(new ClaudeReader(false), five).Loop?.Text); Same(null, Read(new ClaudeReader(false), [.. five, Row("user", 7, "something else")]).Loop); Same(null, Read(new ClaudeReader(false), [.. five, Row("assistant", 7, Say("done"), "end_turn")]).Loop);
});
Test("a call without an answer for ten minutes: only where its program still runs, and not before its own time is up", () =>
{
    var home = Path.Combine(temp, "hang"); Directory.CreateDirectory(Path.Combine(home, "sessions")); File.WriteAllText(Path.Combine(home, "sessions", "77.json"), "{\"sessionId\":\"s1\"}");
    Card Of(object input, bool isAlive = true, double ago = 12) { Write("hang/projects/a/s1.jsonl", Row("user", 30, "x"), UseAt(ago, "t", "Bash", input)); return new ClaudeSource(home) { Since = _ => isAlive ? NOW.AddHours(-1) : null }.Look(NOW); }
    var card = Of(new { command = "build", description = "Build it" });
    Same((State.Maybe, "hang", "No answer for 12 min: Build it"), (card.State, card.Warns.Single().Is.Kind, card.Warns.Single().Is.Text));
    Same("!No answer for 12 min: Build it", Lines(card).Split('|').First(x => x.Contains('!'))[..31]);
    Same((State.Quiet, 0), (Of(new { command = "build" }, isAlive: false).State, Of(new { command = "build" }, isAlive: false).Warns.Count));
    Same((State.Working, 0), (Of(new { command = "build" }, ago: 9).State, Of(new { command = "build" }, ago: 9).Warns.Count));
    Same(0, Of(new { command = "build", timeout = 1_200_000 }).Warns.Count, "it may take twenty minutes");
    Same(State.Quiet, Of(new { command = "build" }, ago: 31).State, "after half an hour nobody waits for it");
});
Test("a memory that is nearly full, as far as it is known how large it is", () =>
{
    Room.Forget(); string? Full(params object[] rows) => Read(new ClaudeReader(false), [Row("user", 90, "x"), .. rows]).Full?.Text;
    Same(null, Full(Usage(80, "a", 900_000)), "nothing is known of this model");
    Same(null, Full(Usage(70, "a", 300_000), Cut(69, 400_000, 30_000), Usage(60, "b", 40_000)), "shortened, there is room again");
    Same("Memory 87 % full: a good time to hand over or start anew", Full(Usage(50, "c", 350_000)), "learned from another session"); Same("Memory full: older parts are about to be shortened", Full(Usage(50, "c", 400_000)));
    Same(null, Full(Usage(50, "c", 350_000), Cut(49, 351_000, 20_000, "manual"))); Same(400_000L, Room.Of("claude-test-9"), "one the person asked for tells nothing");
    // The last five count, each once, and of these the least.
    foreach (var (i, size) in new[] { 100_000L, 500_000, 500_000, 390_000, 500_000, 500_000 }.Index()) { Room.Learn("claude-test-9", NOW.AddMinutes(-60 + i - (i == 0 ? 60 : 0)), size); Room.Learn("claude-test-9", NOW.AddMinutes(-60 + i - (i == 0 ? 60 : 0)), size); }
    Same(390_000L, Room.Of("claude-test-9")); Room.Learn("", NOW, 1); Room.Learn("m", null, 100_000); Same(0L, Room.Of("m")); Room.Forget();
});
Test("Codex: the same warnings, from its own log", () =>
{
    Card Codex(params object[] more) { Write("warns/sessions/2026/12/28/rollout-a.jsonl", [CodexMeta("A", "codex-tui", "cli"), Ev(20, "event_msg", new { type = "task_started" }), Ev(20, "turn_context", new { model = "m", approval_policy = "never" }), .. more]); return new CodexSource(Path.Combine(temp, "warns")).Look(NOW); }
    object Do(double ago, string id, string name = "exec_command", string args = "{\"cmd\":\"make\"}") => Ev(ago, "response_item", new { type = "function_call", name, call_id = id, arguments = args });
    object Did(double ago, string id) => Ev(ago, "response_item", new { type = "function_call_output", call_id = id, output = "x" });
    object Size(long used) => Ev(1, "event_msg", new { type = "token_count", info = new { total_token_usage = new { input_tokens = 9 }, last_token_usage = new { total_tokens = used }, model_context_window = 200_000 } });
    Same("5 times the same step: Run a command", Codex([.. Enumerable.Range(0, 5).SelectMany(i => new[] { Do(2, $"c{i}"), Did(1, $"c{i}") })]).Warns.Single().Is.Text);
    Same(0, Codex([.. Enumerable.Range(0, 9).SelectMany(i => new[] { Do(2, $"c{i}", "write_stdin", "{}"), Did(1, $"c{i}") })]).Warns.Count);
    Same("No answer for 11 min: Run a command", Codex(Do(11, "c"), Size(5)).Warns.Single().Is.Text);
    Same("Memory 90 % full: a good time to hand over or start anew", Codex(Size(180_000)).Warns.Single().Is.Text); Same(0, Codex(Size(150_000)).Warns.Count);
    Same(0, Codex(Size(180_000), Ev(0, "event_msg", new { type = "task_complete" })).Warns.Count, "over");
});
Test("a warning is news once for each session, and again when it comes back after a while", () =>
{
    var news = new News(); Card C(params Warn[] all) => new("Claude", State.Working, "", "", "", NOW) { Warns = [.. all.Select(w => ("s1", w))] };
    string At(double min, params Warn[] all) => string.Join("|", news.In([C(all)], NOW.AddMinutes(min))); Warn loop = new(Warn.Loop, "5 times the same step: Read a"), more = new(Warn.Loop, "6 times the same step: Read a");
    Same("Claude may be going around in circles. 5 times the same step: Read a", At(0, loop)); Same("", At(1, more)); Same("", At(5)); Same("", At(20, loop)); Same("", At(51)); Same("Claude may be going around in circles. 5 times the same step: Read a", At(52, loop));
    Same("Claude may be stuck. x|Claude has nearly filled its memory. y", At(53, loop, new(Warn.Hang, "x"), new(Warn.Full, "y")));
    Same("trouble False,trouble True", string.Join(",", new News().In([C(loop, new(Warn.Full, "y"))], NOW).Select(n => $"{n.Kind} {n.IsGood}")), "a full memory is no alarm");
});

// --- AI on this computer itself, and costs ----------------------------------------

Test("Ollama: its models are asked for on this computer only, and those of its cloud are not local", () =>
{
    Same("http://127.0.0.1:11434 http://127.0.0.1:11434 http://127.0.0.1:8000 http://[::1]:11434 http://127.0.0.1:11434", string.Join(" ", new[] { null, "0.0.0.0", "http://localhost:8000/", "[::1]", "\"127.0.0.1:x\"" }.Select(Ollama.AddressOf)));
    Same("", Ollama.AddressOf("192.0.2.7:11434"), "another computer's"); Same(true, new Ollama(new Stub(_ => throw new HttpRequestException()), "").Look(NOW).IsCompleted);
    var (asked, isUp) = (new List<string>(), true);
    var o = new Ollama(new Stub(q => { asked.Add(q.RequestUri!.PathAndQuery); return !isUp ? throw new HttpRequestException("off") : new(HttpStatusCode.OK) { Content = new StringContent(q.RequestUri.AbsolutePath == "/api/ps"
        ? "{\"models\":[{\"name\":\"qwen3:8b\",\"size\":6000000000,\"size_vram\":3000000000,\"context_length\":32768},{\"name\":\"a:1\",\"size\":10,\"size_vram\":10},{\"name\":\"b:1\",\"size\":500000000},{\"name\":\"c\"}]}"
        : "{\"models\":[{\"name\":\"qwen3:8b\"},{\"name\":\"mistral:latest\"},{\"name\":\"big:cloud\",\"remote_model\":\"big\",\"remote_host\":\"https://ollama.com\"}]}") }; }), "http://127.0.0.1:1");
    o.Look(NOW).Wait();
    Same("qwen3:8b is loaded, 6.0 GB, 50 % on the graphics card, room for 32k tokens|a:1 is loaded, 0.0 GB, all on the graphics card|b:1 is loaded, 0.5 GB, on the processor|c is loaded", string.Join("|", o.Loaded.Select(m => m.Words)));
    Same((true, true, true, false, false), (o.IsUp, o.Has("QWEN3:8b"), o.Has("mistral"), o.Has("big:cloud"), o.Has("")));
    o.Look(NOW.AddSeconds(3)).Wait(); Same(2, asked.Count, "not so soon again"); o.Look(NOW.AddSeconds(7)).Wait(); Same("/api/ps /api/tags /api/ps", string.Join(" ", asked));
    isUp = false; o.Look(NOW.AddSeconds(20)).Wait(); Same((false, 0, true), (o.IsUp, o.Loaded.Count, o.Has("mistral")), "switched off, its models are still here");
    // Its own window: who spoke last, and whether an answer is being written.
    var path = Path.Combine(temp, "ollama.db");
    using (var db = new Db(path)) db.Do("""
        CREATE TABLE chats (id TEXT, title TEXT, created_at TIMESTAMP); CREATE TABLE messages (id INTEGER PRIMARY KEY, chat_id TEXT, role TEXT, content TEXT, stream BOOLEAN, model_name TEXT, model_cloud BOOLEAN, created_at TIMESTAMP, updated_at TIMESTAMP);
        INSERT INTO chats VALUES ('c1', 'Tides', '2026-12-28 11:50:00.123456 +00:00'), ('c2', 'Now', '2026-12-28');
        INSERT INTO messages VALUES (1,'c1','user','Why tides?',0,'qwen3:8b',0,'2026-12-28 11:50:00.1234567+00:00','2026-12-28 11:50:00+00:00'),(2,'c1','assistant','The moon.',0,'qwen3:8b',0,'2026-12-28 11:51:00+00:00','2026-12-28 11:51:30+00:00'),(3,'c2','assistant','Wri',1,'mistral',0,'2026-12-28 11:59:50+00:00','2026-12-28 11:59:58+00:00');
        """);
    var source = new OllamaSource(path, new(new Stub(_ => new(HttpStatusCode.OK) { Content = new StringContent("{\"models\":[{\"name\":\"mistral\"}]}") }), "http://127.0.0.1:1"));
    source.Find(NOW); SpinWait.SpinUntil(() => source.Find(NOW).LimitsHint.Count > 0, 3000);
    var card = source.Find(NOW).Card("Ollama", NOW); Same((State.Working, "mistral", "mistral is loaded"), (card.State, card.Main, card.All[0].Text)); Same(2, source.Find(NOW).Sessions.Count);
    var talk = Talks.All(TalkPlaces(Path.Combine(temp, "none")) with { Ollama = path }, []).Single(); var said = talk.Read(0)!;
    Same(("c1", "Tides", "P:Why tides?|A:The moon."), (talk.Session, said.Title, Told(said))); Same(DateTimeOffset.Parse("2026-12-28T11:50:00Z"), said.All[0].At, "one still being written waits");
    var odd = Path.Combine(temp, "ollama-odd.db"); using (var db = new Db(odd)) db.Do("CREATE TABLE x (y)"); Same("Its chats can't be read", new OllamaSource(odd, new(null, "")).Find(NOW).Problem);
    Same(0, new OllamaSource(Path.Combine(temp, "no.db"), new(null, "")).Find(NOW).Sessions.Count);
});
string LmChat(string file, params object[] messages) => Write($"lm/conversations/{file}.conversation.json", new { name = "Bread", createdAt = 1, lastUsedModel = new { identifier = "gemma-9b" }, messages });
object LmUser(string text) => new { currentlySelected = 0, versions = new[] { new { type = "singleStep", role = "user", content = new[] { new { type = "text", text } } } } };
object LmStep(DateTimeOffset at, string text, int sent = 0, int got = 0, string style = "") => new { type = "contentBlock", stepIdentifier = $"{at.ToUnixTimeMilliseconds()}-0.5", content = new[] { new { type = "text", text } }, style = style == "" ? null : new { type = style }, genInfo = got == 0 ? null : new { identifier = "gemma-9b", stats = new { promptTokensCount = sent, predictedTokensCount = got } } };
object LmAnswer(int shown, params object[][] versions) => new { currentlySelected = shown, versions = versions.Select(steps => new { type = "multiStep", role = "assistant", steps }) };
Test("LM Studio, Jan and AnythingLLM: who spoke last, and what was said, without thoughts", () =>
{
    var home = Path.Combine(temp, "lm"); var at = NOW.AddMinutes(-3);
    LmChat("1", LmUser("How long?"), LmAnswer(1, [[LmStep(at, "Old")], [LmStep(at, "Let me think", style: "thinking"), LmStep(at, "An hour.", 20, 5), new { type = "debugInfoBlock", debugInfo = "x" }, LmStep(at, "Or two.", 30, 6)]]));
    LmChat("deep/2", LmUser("Now?")); Write("lm/conversations/bad.conversation.json", "x"); Write("lm/conversations/none.conversation.json", new { messages = Array.Empty<int>() });
    var source = new LmStudioSource(home); var card = source.Find(NOW).Card("LM Studio", NOW); Same((State.Working, "gemma-9b"), (card.State, card.Main)); Same(2, source.Find(NOW).Sessions.Count);
    var all = Talks.All(TalkPlaces(Path.Combine(temp, "none")) with { LmStudio = home }, []).ToDictionary(t => t.Session); var one = all["1"].Read(0)!;
    Same(("Bread", "P:How long?|A:An hour.\n\nOr two."), (one.Title, Told(one))); Same(at, one.All[1].At); Same("P:Now?", Told(all["2"].Read(0)));

    object JanSaid(string role, double ago, params object[] content) => new { id = "m", role, content, created_at = NOW.AddMinutes(-ago).ToUnixTimeSeconds() };
    object JanText(string value) => new { type = "text", text = new { value } };
    Write("jan/threads/t1/messages.jsonl", JanSaid("user", 5, JanText("Hi")), JanSaid("assistant", 4, JanText("Hello"), new { type = "image" }, JanText("you"))); Write("jan/threads/t1/thread.json", new { title = "Greeting" }); Write("jan/threads/t2/messages.jsonl", JanSaid("user", 0, JanText("Go"))); Write("jan/threads/.deleting-x/messages.jsonl", JanSaid("user", 0, JanText("Gone"))); Write("jan/threads/t3/messages.jsonl", "[");
    var jan = new JanSource(Path.Combine(temp, "jan")).Find(NOW); Same((2, State.Working), (jan.Sessions.Count, jan.Card("Jan", NOW).State));
    var talks = Talks.All(TalkPlaces(Path.Combine(temp, "none")) with { Jan = Path.Combine(temp, "jan") }, []).ToDictionary(t => t.Session); var t1 = talks["t1"].Read(0)!; Same(("Greeting", "P:Hi|A:Hello\n\nyou", NOW.AddMinutes(-5)), (t1.Title, Told(t1), t1.All[0].At)); Same(false, talks.ContainsKey(".deleting-x"));

    var path = Path.Combine(temp, "any.db"); var ms = NOW.ToUnixTimeMilliseconds();
    using (var db = new Db(path)) db.Do($$$"""
        CREATE TABLE workspaces (id INTEGER, name TEXT); CREATE TABLE workspace_chats (id INTEGER PRIMARY KEY, workspaceId INT, prompt TEXT, response TEXT, thread_id INT, api_session_id TEXT, createdAt);
        INSERT INTO workspaces VALUES (1, 'Shop'); INSERT INTO workspace_chats VALUES (1,1,'Open?','{"text":"Till six.","metrics":{"model":"llama3","provider":"AnythingLLMOllama","prompt_tokens":100,"completion_tokens":7}}',NULL,NULL,{{{ms}}}),(2,1,'And Sunday?','no json',NULL,NULL,'2026-12-28 12:00:00'),(3,1,'api','{"text":"x"}',NULL,'s',{{{ms}}}),(4,1,'Thread','{"text":"Yes","metrics":{"model":"gpt-x","provider":"OpenAi","prompt_tokens":3,"completion_tokens":4}}',9,NULL,{{{ms}}});
        """);
    var any = Talks.All(TalkPlaces(Path.Combine(temp, "none")) with { AnythingLlm = path }, []).ToDictionary(t => t.Session); var w = any["1-0"].Read(0)!; Same((2, "Shop", "P:Open?|A:Till six.|P:And Sunday?"), (any.Count, w.Project, Told(w))); Same(true, w.All.All(m => m.At == DateTimeOffset.FromUnixTimeMilliseconds(ms)));
});
Test("local AI programs get the hub in their own form", () =>
{
    var home = Path.Combine(temp, "localsetup"); var (apps, isWindows) = (Path.Combine(home, "Roaming"), OperatingSystem.IsWindows());
    foreach (var d in new[] { ".lmstudio", "Roaming/Jan/data", "Roaming/anythingllm-desktop/storage" }) Directory.CreateDirectory(Path.Combine(home, d));
    File.WriteAllText(Path.Combine(home, ".lmstudio/mcp.json"), "{\n  \"mcpServers\": {}\n}"); File.WriteAllText(Path.Combine(apps, "Jan/data/mcp_config.json"), "{\"mcpServers\":{\"fetch\":{\"command\":\"uvx\",\"args\":[],\"active\":false}},\"mcpSettings\":{\"toolCallTimeoutSeconds\":30}}");
    var places = ToolSetup.Places(home, apps, _ => null).Where(p => p.Id is "lmstudio" or "jan" or "anythingllm").ToList(); Same(3, places.Count(p => p.IsThere()));
    foreach (var p in places) { ToolSetup.Set(p, "http://hub:1/mcp", "ej_k"); Same(("http://hub:1/mcp", "ej_k"), ToolSetup.Told(p), p.Id); }
    JsonNode Of(string path, string name = "emberjar") => JsonNode.Parse(File.ReadAllText(Path.Combine(home, path)))!["mcpServers"]![name]!;
    Same("Bearer ej_k", (string?)Of(".lmstudio/mcp.json")["headers"]!["Authorization"]); Same(("http", true, "", false), ((string?)Of("Roaming/Jan/data/mcp_config.json")["type"], (bool)Of("Roaming/Jan/data/mcp_config.json")["active"]!, (string?)Of("Roaming/Jan/data/mcp_config.json")["command"], (bool)Of("Roaming/Jan/data/mcp_config.json", "fetch")["active"]!));
    Same("streamable", (string?)Of("Roaming/anythingllm-desktop/storage/plugins/anythingllm_mcp_servers.json")["type"]);
    foreach (var p in places) { ToolSetup.Set(p, "", null); Same(("", ""), ToolSetup.Told(p), p.Id + " out"); }
});
Test("tokens: each answer counts once, by its day, model and price", () =>
{
    var home = Path.Combine(temp, "use"); var places = TalkPlaces(home) with { Qwen = Path.Combine(home, "qwen"), LmStudio = Path.Combine(home, "lm"), AnythingLlm = Path.Combine(home, "any.db") }; string[] off = [];
    object Ans(string id, long sent, long read, long w5, long w1, long got, string model = "claude-opus-5-6", string speed = "standard", double ago = 60) => new { type = "assistant", sessionId = "s1", cwd = @"C:\work\shop", requestId = "r" + id, timestamp = Ago(ago), message = new { id, model, usage = new { input_tokens = sent, cache_read_input_tokens = read, cache_creation_input_tokens = w5 + w1, cache_creation = new { ephemeral_5m_input_tokens = w5, ephemeral_1h_input_tokens = w1 }, output_tokens = got, speed, inference_geo = speed == "fast" ? "us" : "global" }, content = "secret words" } };
    string All(Usage u) => string.Join("\n", u.Take().Select(x => $"{x.Key.Tool} {x.Key.Model} [{x.Key.Kind}] {x.Key.Project} {x.Count.In} {x.Count.Read} {x.Count.Write} {x.Count.WriteLong} {x.Count.Out}{(u.IsLocal(x.Key) ? " local" : "")}").Order(StringComparer.Ordinal));
    var log = Write("use/claude/projects/p/s1.jsonl", Ans("a", 10, 1000, 50, 5, 1), Ans("a", 10, 1000, 50, 5, 7), Ans("b", 1, 300_000, 0, 0, 2), Ans("c", 1, 0, 0, 0, 1, speed: "fast"), Ans("d", 5, 0, 0, 0, 5, "<synthetic>"), Ans("e", 5, 0, 0, 0, 5, ago: 60 * 24 * 40), Ans("f", 9, 0, 0, 0, 9, "qwen3:8b"), new { type = "user", note = "\"usage\"" }, "\"usage\" no json");
    Write("use/claude/projects/p/s1/subagents/agent-1.jsonl", Ans("g", 3, 0, 0, 0, 4, "claude-haiku-5-5")); Write("use/claude/projects/p/s2.jsonl", Ans("a", 10, 1000, 50, 5, 7));
    var usage = new Usage(places, m => m == "qwen3:8b", () => off);
    usage.Look(NOW);
    Same("claude claude-haiku-5-5 [] shop 3 0 0 0 4\nclaude claude-opus-5-6 [272k] shop 1 300000 0 0 2\nclaude claude-opus-5-6 [] shop 10 1000 50 5 7\nclaude claude-opus-5-6 [fast us] shop 1 0 0 0 1\nclaude qwen3:8b [] shop 9 0 0 0 9 local", All(usage));
    usage.Look(NOW); Same("", All(usage), "nothing new");
    // A line that is not finished yet is read once it is.
    var line = J(Ans("h", 4, 0, 0, 0, 4)); File.AppendAllText(log, line[..40]); usage.Look(NOW); Same("", All(usage)); File.AppendAllText(log, line[40..] + "\n" + J(new { type = "assistant", pad = new string('x', 3 << 20) }) + "\n" + J(Ans("i", 1, 0, 0, 0, 1)) + "\n"); usage.Look(NOW); Same("claude claude-opus-5-6 [] shop 15 1000 50 5 12", All(usage));
    var had = usage.Everything()[0].Key; usage.Again([had]); Same(1, usage.Take().Count);

    // Codex writes down sums, and begins an agent's file with those of the one it came from.
    object Sum(double ago, long sent, long read, long got, long s1, long r1, long g1) => Ev(ago, "event_msg", new { type = "token_count", info = new { total_token_usage = new { input_tokens = sent, cached_input_tokens = read, output_tokens = got }, last_token_usage = new { input_tokens = s1, cached_input_tokens = r1, output_tokens = g1 } } });
    Write("use/codex/sessions/2026/12/28/rollout-a.jsonl", Ev(30, "session_meta", new { id = "A", cwd = "/home/me/app" }), Ev(29, "turn_context", new { model = "gpt-5.6" }), Sum(28, 100, 40, 10, 100, 40, 10), Sum(27, 100, 40, 10, 100, 40, 10), Sum(26, 250, 140, 30, 150, 100, 20), Sum(25, 50, 0, 5, 50, 0, 5));
    Write("use/codex/sessions/2026/12/28/rollout-b.jsonl", Ev(20, "session_meta", new { id = "B", cwd = "/home/me/app" }), Ev(20, "turn_context", new { model = "gpt-5.6-mini" }), Sum(26, 250, 140, 30, 150, 100, 20), Sum(10, 260, 140, 31, 10, 0, 1)); Write("use/codex/sessions/2026/12/28/rollout-c.jsonl", Ev(20, "turn_context", new { model = "gpt-5.6-nano" }), Sum(10, 900, 0, 90, 5, 0, 2));
    usage.Look(NOW); Same("codex gpt-5.6 [] app 160 140 0 0 35\ncodex gpt-5.6-mini [] app 10 0 0 0 1\ncodex gpt-5.6-nano []  5 0 0 0 2", All(usage));

    Write("use/gemini/tmp/cart/chats/session-1.json", new { sessionId = "g", messages = new object[] { new { id = "m1", type = "gemini", model = "gemini-3.8-flash", timestamp = Ago(9), tokens = new { input = 100, output = 5, cached = 60, thoughts = 3, tool = 2, total = 110 } }, new { id = "m0", type = "user", timestamp = Ago(9) } } });
    Write("use/gemini/tmp/cart/chats/session-2.jsonl", new { id = "m2", type = "gemini", model = "gemini-3.8-flash", timestamp = Ago(8), tokens = new { input = 1, output = 1 } }, new { id = "m2", type = "gemini", model = "gemini-3.8-flash", timestamp = Ago(8), tokens = new { input = 1, output = 4 } });
    Write("use/qwen/projects/w/chats/q.jsonl", new { uuid = "u", cwd = "/w/web", model = "qwen3-max", timestamp = Ago(5), usageMetadata = new { promptTokenCount = 30, cachedContentTokenCount = 10, candidatesTokenCount = 4, thoughtsTokenCount = 1 } });
    usage.Look(NOW); Same("gemini gemini-3.8-flash [] cart 1 0 0 0 4\ngemini gemini-3.8-flash [] cart 42 60 0 0 8\nqwen qwen3-max [] web 20 10 0 0 5", All(usage));

    var ms = NOW.ToUnixTimeMilliseconds();
    using (var db = new Db(places.OpenCode)) db.Do($$$$"""
        CREATE TABLE session (id TEXT, directory TEXT); INSERT INTO session VALUES ('o', '/w/site'); CREATE TABLE message (id TEXT, session_id TEXT, time_created INT, data TEXT);
        INSERT INTO message VALUES ('m1','o',{{{{ms}}}},'{"role":"assistant","modelID":"qwen3-coder","providerID":"ollama","tokens":{"input":9,"output":2,"reasoning":1,"cache":{"read":3,"write":4}}}'),('m2','o',{{{{ms}}}},'{"role":"user"}'),('m3','o',5,'{"modelID":"old","tokens":{"input":1,"output":1}}');
        """);
    Directory.CreateDirectory(Path.Combine(home, "hermes")); using (var db = new Db(Path.Combine(home, "hermes/state.db"))) db.Do($"CREATE TABLE sessions (id TEXT, started_at REAL, model TEXT, input_tokens INT, output_tokens INT, cache_read_tokens INT, billing_provider TEXT); INSERT INTO sessions VALUES ('h', {ms / 1000}, 'kimi', 50, 6, 7, 'openrouter'), ('h2', {ms / 1000}, 'own', 1, 1, 0, 'ollama'), ('h3', 5, 'old', 1, 1, 0, '')");
    using (var db = new Db(places.AnythingLlm)) db.Do($$$"""CREATE TABLE workspaces (id INT, name TEXT); INSERT INTO workspaces VALUES (1,'Docs'); CREATE TABLE workspace_chats (id INT, workspaceId INT, response TEXT, thread_id INT, createdAt INT); INSERT INTO workspace_chats VALUES (1,1,'{"metrics":{"model":"llama3","provider":"ollama","prompt_tokens":100,"completion_tokens":7}}',NULL,{{{ms}}}),(2,1,'{}',NULL,{{{ms}}})""");
    Write("use/lm/conversations/1.conversation.json", new { messages = new[] { LmAnswer(0, [[LmStep(NOW, "x", 20, 5), LmStep(NOW.AddMinutes(-1), "y"), LmStep(NOW.AddDays(-50), "z", 9, 9)]]) } });
    usage.Look(NOW); Same("anythingllm llama3 [here] Docs 100 0 0 0 7 local\nhermes kimi []  50 7 0 0 6\nhermes own [here]  1 0 0 0 1 local\nlmstudio gemma-9b [here]  20 0 0 0 5 local\nopencode qwen3-coder [here] site 9 3 4 0 3 local", All(usage));
    off = ["claude", "codex", "gemini", "qwen", "opencode", "hermes", "lmstudio", "anythingllm"]; File.AppendAllText(log, J(Ans("z", 1, 1, 1, 1, 1)) + "\n"); usage.Look(NOW); Same("", All(usage), "what is off is not read");
    // Written anew and shorter: from its beginning, and what was in it before still counts once.
    off = []; File.WriteAllText(log, J(Ans("a", 10, 1000, 50, 5, 7)) + "\n" + J(Ans("y", 2, 0, 0, 0, 2)) + "\n"); usage.Look(NOW); Same("claude claude-opus-5-6 [] shop 17 1000 50 5 14", All(usage)); Same(false, usage.Everything().Any(x => $"{x.Key}".Contains("secret") || $"{x.Key}".Contains("s1")));
    using var stop = new CancellationTokenSource(); stop.Cancel(); try { usage.Look(NOW, stop.Token); Same("stopped", "went on"); } catch (OperationCanceledException) { }
    new Usage(new("", "", "", "", [], "", "", "", "", [], []), _ => false, () => []).Look(NOW);
});
Test("costs: only numbers and names go to the hub, what fails goes again, and what it answers is shown", () =>
{
    Write("sum/claude/projects/p/s1.jsonl", [.. Enumerable.Range(0, 2100).Select(i => (object)new { type = "assistant", sessionId = $"s{i}", cwd = "/w/shop", timestamp = Ago(60), message = new { id = $"m{i}", model = "claude-opus-5-6", usage = new { input_tokens = 1, output_tokens = 2 }, content = "secret words" } })]);
    var web = new FakeWeb { Answer = "{\"today\":4.104,\"week\":1234.5,\"tokens\":9,\"local\":2500000}" }; var settings = new Settings { HubUrl = "http://hub:1", HubToken = "ej_k" }; var isOn = true;
    var sender = new UsageSender(settings, new(TalkPlaces(Path.Combine(temp, "sum")), _ => false, () => []), () => isOn, web); int Go(double min = 0) => sender.Look(NOW.AddMinutes(min), default).Result;
    Same(2100, Go()); Same(2, web.Asked.Count); Same(("http://hub:1/api/usage", "Bearer ej_k"), (web.Asked[0].Url, web.Asked[0].Key)); Same(false, web.Asked.Any(a => a.Body.Contains("secret")));
    Same(true, web.Asked[0].Body.StartsWith("{\"v\":1,\"day\":\"2026-12-28\",\"rows\":[{\"tool\":\"claude\",\"session\":\"")); Same(true, web.Asked[0].Body.Contains("\"kind\":\"\",\"local\":false,\"project\":\"shop\",\"n\":[1,0,0,0,2]}"));
    Same("Today $4.10, in 7 days $1,235 at API prices, and 2.5 million tokens free on your own computers today", sender.Spent!.Words); Same("Today under $0.01, in 7 days $0.00 at API prices, and 5k tokens free on your own computers today", new Spent(0.001, 0, 0, 5000).Words); Same("Today $0.00, in 7 days $0.00 at API prices, and 7 tokens free on your own computers today", new Spent(0, 0, 0, 7).Words); Same("Today $1.00, in 7 days $2.00 at API prices", new Spent(1, 2, 3, 0).Words);
    // With nothing new it still asks how much it is by now.
    Same(0, Go(1)); Same(3, web.Asked.Count);
    settings.HubToken = "ej_other"; web.Fails = true; Same(0, Go(2)); web.Fails = false; Same(2100, Go(3), "another hub gets all of it");
    settings.HubToken = "ej_third"; web.Code = HttpStatusCode.NotFound; Go(4); var count = web.Asked.Count; web.Code = HttpStatusCode.OK; Go(20); Same(count, web.Asked.Count, "an older hub is left alone for a while"); Same(2100, Go(40));
    // Costs are switched off on the server: no sum is shown that will not change any more, and nothing is lost for when they are on again.
    Same(true, sender.Spent is not null); settings.HubToken = "ej_fourth"; web.Code = HttpStatusCode.Forbidden; Same(0, Go(41)); Same(null, sender.Spent); web.Code = HttpStatusCode.OK; Same(0, Go(50)); Same(2100, Go(72)); Same(true, sender.Spent is not null);
    isOn = false; Same(0, Go(50)); Same(null, sender.Spent); isOn = true; settings.Costs = false; count = web.Asked.Count; Go(60); Same(count, web.Asked.Count, "switched off");
    using var stop = new CancellationTokenSource(50); sender.Run(stop.Token).Wait();
    var row = Flow.Row(true, [], [], NOW, new(1, 2, 3, 0)); Same("Today $1.00, in 7 days $2.00 at API prices", row!.Spent); Same("", Flow.Row(true, [], [], NOW)!.Spent);
});

// --- the hub -------------------------------------------------------------------

Card[] Shown(string word = "working") => [new("Claude", State.Working, word, "Opus 5.6", "Terminal", NOW)
    { Tool = "claude", All = [new(Mark.Head, "Shop") { About = "shop · Terminal", State = State.Working, Time = "working" }, new(Mark.Now, "Fix „cart“ <b>", 1) { Key = @"Claude|C:\Users\Me\s.jsonl|/done", In = "i" }] }];
Test("hub: nothing is sent before this computer is paired, and nothing twice", () =>
{
    var web = new FakeWeb();
    var settings = new Settings();
    var hub = new Hub(settings, "test 1", web);
    bool At(double sec) => hub.Send(NOW.AddSeconds(sec), default).Result;
    hub.Tell(Shown());
    Same((false, 0, ""), (At(0), web.Asked.Count, hub.Word));
    (settings.HubUrl, settings.HubToken) = ("http://jar.lan:8420", "key1");
    Same((true, "Connected"), (At(1), hub.Word));
    Same(("http://jar.lan:8420/api/report", "Bearer key1"), (web.Asked[0].Url, web.Asked[0].Key));
    Same((false, false), (At(2), At(15)), "the same");
    Same(true, At(16), "a sign of life");
    hub.Tell(Shown("needs you"));
    Same(true, At(17), "new");
    settings.HubUrl = "";
    Same((false, ""), (At(40), hub.Word), "no longer paired");
    Same(3, web.Asked.Count);
});
Test("hub: it waits longer each time the hub can't be reached, and says why", () =>
{
    var web = new FakeWeb { Fails = true };
    var settings = new Settings { HubUrl = "http://jar", HubToken = "k" };
    var hub = new Hub(settings, "test 1", web);
    hub.Tell(Shown());
    for (var s = 0; s < 200; s++) hub.Send(NOW.AddSeconds(s), default).Wait();
    // At 0, 5, 15, 35, 75, 135 and 195 seconds.
    Same((7, "Your server can't be reached. It is tried again."), (web.Asked.Count, hub.Word));
    (web.Fails, web.Code) = (false, HttpStatusCode.Unauthorized);
    settings.HubToken = "k2";
    Same((false, "Your server no longer knows this computer. Pair it again."), (hub.Send(NOW.AddSeconds(201), default).Result, hub.Word), "paired anew it does not wait");
    web.Code = HttpStatusCode.BadGateway;
    hub.Send(NOW.AddSeconds(300), default).Wait();
    Same("Your server answered with an error (502).", hub.Word);
    web.Code = HttpStatusCode.OK;
    Same((true, "Connected"), (hub.Send(NOW.AddSeconds(400), default).Result, hub.Word));
});
Test("web lookups: when a tool last asked and got something, and how much, by its own log", () =>
{
    string Of(WebUse? w) => w is null ? "none" : $"{w.What} {(NOW - w.AskedAt)?.TotalMinutes} {(NOW - w.GotAt)?.TotalMinutes} {w.Bytes}";
    object Got(double ago, string id, object content, object? result = null) => new { type = "user", timestamp = Ago(ago), toolUseResult = result, message = new { role = "user", content = new[] { new { type = "tool_result", tool_use_id = id, content } } } };
    object Ask(double ago, string tool, string id) => Row("assistant", ago, new[] { new { type = "tool_use", id, name = tool, input = new { query = "secret" } } }, "tool_use");
    Same("none", Of(Read(new ClaudeReader(false), Row("user", 9, "x"), Ask(8, "Bash", "b"), Got(7, "b", "text")).Web));
    Same("web search 8  0", Of(Read(new ClaudeReader(false), Row("user", 9, "x"), Ask(8, "WebSearch", "s")).Web));
    Same("web search 8 7 6", Of(Read(new ClaudeReader(false), Row("user", 9, "x"), Ask(8, "WebSearch", "s"), Got(7, "s", "héllo")).Web));
    var both = Read(new ClaudeReader(false), Row("user", 9, "x"), Ask(8, "WebSearch", "s"), Got(7, "s", new[] { new { type = "text", text = "four" } }), Ask(6, "WebFetch", "f"), Got(5, "f", "short", new { bytes = 50_000 }));
    Same("web page 6 5 50004", Of(both.Web));
    Same("web page 6 5 50008", Of(WebUse.Sum([null, new(NOW.AddMinutes(-9), null, 4, "web search"), both.Web])));
    Same("none", Of(WebUse.Sum([null])));
    // Codex writes a search down once it is over; Gemini writes its message anew when the answer is there.
    Same("web search 3 3 0", Of(Read(new CodexReader(), Ev(4, "response_item", new { type = "web_search_call", status = "completed" }), Ev(3, "response_item", new { type = "web_search_call", status = "completed" })).Web));
    object Gem(double ago, string status, string name = "web_fetch", string id = "g") => new { id = "m", type = "gemini", timestamp = Ago(9), toolCalls = new[] { new { id, name, status, timestamp = Ago(ago) } } };
    Same("web page 4  0", Of(Read(new GeminiCliReader(), Gem(4, "executing")).Web));
    Same("web page 4 3 0", Of(Read(new GeminiCliReader(), Gem(4, "executing"), Gem(3, "success"), Gem(2, "success")).Web));
    Same("web search 4 4 0", Of(Read(new GeminiCliReader(), Gem(4, "success", "google_web_search")).Web));
    Same("none", Of(Read(new GeminiCliReader(), Gem(4, "success", "read_file"), Gem(4, "success", id: "")).Web));
    // It goes with the card, and to the hub as marks that only grow. Nothing of what was asked for.
    var card = new Found(true, [new("Terminal", "m", Turn.Running, NOW) { Web = both.Web }]).Card("Claude", NOW);
    using var doc = JsonDocument.Parse(Hub.Body([card, Shown()[0]], "t"));
    var sent = doc.RootElement.Items("tools").Select(t => t.Get("web")).ToArray();
    Same((NOW.AddMinutes(-6).ToUnixTimeMilliseconds(), NOW.AddMinutes(-5).ToUnixTimeMilliseconds(), 50004L, "web page"), (sent[0]!.Value.Get("asked")!.Value.GetInt64(), sent[0]!.Value.Get("got")!.Value.GetInt64(), sent[0]!.Value.Get("bytes")!.Value.GetInt64(), sent[0]!.Value.Text("what")));
    Same(true, sent[1] is null or { ValueKind: JsonValueKind.Null });
});
Test("lookups past the hub: what for, where to and why, from searches, pages and commands", () =>
{
    string Of(string tool, object input) { using var d = JsonDocument.Parse(JsonSerializer.Serialize(input)); return Lookup.Of("x", NOW, tool, d.RootElement) is { } l ? $"{l.What} | {l.Where} | {l.Why}" : "none"; }
    Same("newest bun | web search | ", Of("WebSearch", new { query = "newest bun" }));
    Same("https://docs.example.com/a | docs.example.com | How forms work", Of("WebFetch", new { url = "https://me:pw@docs.example.com/a?key=1#x", prompt = "How forms work" }));
    Same("https://x.example/p | x.example | Read https://x.example/p for me", Of("web_fetch", new { prompt = "Read https://x.example/p for me" }));
    Same("none", Of("web_fetch", new { prompt = "Read it" })); Same("none", Of("WebFetch", new { url = "file:///c:/x" }));
    // As in the picture that brought this about.
    Same("https://api.github.com/repos/a/b/releases/latest | api.github.com | Look up the latest release", Of("Bash", new { command = "curl -s https://api.github.com/repos/a/b/releases/latest | head", description = "Look up the latest release" }));
    Same("https://a.example/, https://b.example/x | a.example, b.example | ", Of("shell", new { command = new[] { "bash", "-lc", "wget https://a.example/ && curl 'https://b.example/x?t=1' http://192.168.1.5/y" } }));
    Same("npm view bun version | registry.npmjs.org | ", Of("Bash", new { command = "npm view bun version" })); Same("gh api repos/a/b | github.com | ", Of("exec_command", new { cmd = "gh api repos/a/b" }));
    Same("pip index versions httpx | pypi.org | ", Of("PowerShell", new { command = "pip index versions httpx" }));
    foreach (var no in new[] { "echo https://x.example", "curl http://localhost:8420/healthz", "curl http://jar.lan/x", "dotnet build", "", "cat fetch.txt" }) Same("none", Of("Bash", new { command = no }), no);
    Same(true, Of("WebSearch", new { query = "why does sk-abcdefghij0123456789 fail" }).Contains("[secret]")); Same(300, Of("WebSearch", new { query = new string('a', 900) }).Split(" | ")[0].Length);
    using var q = JsonDocument.Parse("""{"query":"q"}"""); Same(null, Lookup.Of("x", null, "WebSearch", q.RootElement));
    // Each once, and only the newest.
    List<Lookup> all = []; for (var i = 0; i < 25; i++) Lookup.Add(all, new($"{i}", NOW.AddMinutes(-i), "w", "h", "")); Lookup.Add(all, all[^1]); Lookup.Add(all, null);
    Same((20, "5"), (all.Count, all[0].Id)); Same("9 5", $"{Lookup.Recent(all, NOW.AddMinutes(20)).First().Id} {Lookup.Recent(all, NOW.AddMinutes(20)).Last().Id}");
});
Test("lookups past the hub: read from each tool's log, shown here, and sent only when the hub asks", () =>
{
    object Call(string name, object input) => Row("assistant", 8, new[] { new { type = "tool_use", id = name, name, input } }, "tool_use");
    var claude = Read(new ClaudeReader(false), Row("user", 9, "x"), Call("WebSearch", new { query = "forms" }), Call("Bash", new { command = "curl https://x.example/v", description = "the version" }), Call("Read", new { file_path = "a" }));
    Same("forms, https://x.example/v", string.Join(", ", claude.Lookups.Select(l => l.What)));
    var codex = Read(new CodexReader(), Ev(4, "response_item", new { type = "web_search_call", id = "w", status = "completed", action = new { type = "search", query = "rust" } }),
        Ev(3, "response_item", new { type = "function_call", call_id = "c", name = "exec_command", arguments = """{"cmd":"curl https://y.example/"}""" }), Ev(2, "response_item", new { type = "function_call", call_id = "d", name = "exec_command", arguments = "no json" }));
    Same("rust, https://y.example/", string.Join(", ", codex.Lookups.Select(l => l.What)));
    object Gem(string status) => new { id = "m", type = "gemini", timestamp = Ago(9), toolCalls = new[] { new { id = "g", name = "google_web_search", status, timestamp = Ago(4), args = new { query = "go" } } } };
    Same("go", string.Join(", ", Read(new GeminiCliReader(), Gem("executing"), Gem("success")).Lookups.Select(l => l.What)));
    Card CardOf() => new Found(true, [new("Terminal", "m", Turn.Running, NOW) { Id = "s", Folder = "shop", Lookups = claude.Lookups }]).Card("Claude", NOW);
    var card = CardOf(); Same("Looked up on the internet · 2", card.All.Single(s => s.Key.EndsWith("|webs")).Text); Same(true, card.All.Any(s => s.Text == "because: the version") && card.All.Any(s => s.Text == "at x.example"));
    Same(2, card.Lookups.Count);
    bool wants = false; List<string> got = [];
    var hub = new Hub(Paired(), "t", new Stub(q => { got.Add(q.Content!.ReadAsStringAsync().Result); var a = new HttpResponseMessage(HttpStatusCode.NoContent); if (wants) a.Headers.TryAddWithoutValidation("Emberjar-Wants", "webs"); return a; }));
    hub.Tell([card]); hub.Send(NOW, default).Wait(); Same(false, got[0].Contains("x.example") || got[0].Contains("forms") || got[0].Contains("Looked up"), "nothing of it until it is asked for");
    wants = true; hub.Send(NOW.AddSeconds(16), default).Wait(); Same(false, got[1].Contains("x.example")); hub.Send(NOW.AddSeconds(17), default).Wait();
    using var doc = JsonDocument.Parse(got[2]); var web = doc.RootElement.Items("webs").Last(); Same("Claude|https://x.example/v|x.example|the version", string.Join('|', new[] { "by", "what", "to", "why" }.Select(k => web.Text(k))));
    wants = false; hub.Send(NOW.AddSeconds(40), default).Wait(); hub.Send(NOW.AddSeconds(41), default).Wait(); Same(false, got[^1].Contains("x.example"), "no longer asked for");
});
Test("system resources: measured here, and read from Linux's own books", () =>
{
    var machine = new Machine(); Thread.Sleep(60); var load = machine.Look();
    Same(true, load.Used > 0 && load.Used < load.Memory && load.Filled > 0 && load.Filled <= load.Disk && load.Cpu is null or >= 0 and <= 100);
    Same((90UL, 200UL), Machine.Stat("cpu  50 10 40 70 20 0 5 5 9 9\ncpu0 1 2 3")!.Value); Same(null, Machine.Stat("")); Same(null, Machine.Stat("intr 1 2 3 4 5"));
    Same((3072L, 4096L), Machine.Info("MemTotal: 4 kB\nMemFree: 0 kB\nMemAvailable:   1 kB\n")); Same((null, null), Machine.Info("MemTotal: x kB"));
    using var doc = JsonDocument.Parse(Hub.Body([], "t", load: new(7, 1, 2, 3, 4))); Same("7 1 2 3 4", string.Join(' ', new[] { "cpu", "used", "memory", "filled", "disk" }.Select(k => doc.RootElement.Get("pc")!.Value.GetProperty(k))));
});
Test("data flow: which ways are in use, and the newest in words", () =>
{
    Lane L(string link, bool isDown, string what, double sec) => new(link, isDown, what, NOW.AddSeconds(-sec));
    string Words(params Lane[] all) { var (text, when) = new Flow(all, true).Words(NOW); return $"{text}|{when}"; }
    Same("No data yet|", Words());
    Same("Emberjar → this PC: react docs|now", Words(L(Flow.Pc, true, "react docs", 1), L(Flow.Pc, false, "live status", 0), L(Flow.Net, true, "zod docs", 9)));
    Same("Internet → Emberjar: zod docs|1 min ago", Words(L(Flow.Net, true, "zod docs", 60), L(Flow.Net, false, "zod docs", 60)), "the answer rather than the question");
    Same("this PC → Internet: Claude, web page|now", Words(L(Flow.Web, false, "Claude, web page", 2)));
    Same("this PC → Emberjar: status report|now", Words(L(Flow.Pc, false, "live status", 2)));
    var talk = L(Flow.Web, false, "Claude, AI model", 0);
    Same("Internet → Emberjar: react docs|now", Words(talk, L(Flow.Net, true, "react docs", 3), L(Flow.Pc, false, "live status", 0)), "the talk with the model does not hide your server's work");
    Same(true, Words(talk, L(Flow.Pc, true, "react docs", 12)).StartsWith("Emberjar → this PC: react docs|"));
    Same("this PC → Internet: Claude, AI model|now", Words(talk, L(Flow.Net, true, "react docs", 20)), "but only for some seconds");
    var f = new Flow([L(Flow.Net, true, "x", 4), L(Flow.Pc, true, "x", 6)], true);
    Same((true, false, false), (f.IsOn(Flow.Net, true, NOW), f.IsOn(Flow.Net, false, NOW), f.IsOn(Flow.Pc, true, NOW)));
    // The dots run with no tool at work, for as long as a line is in color and somebody can see it.
    Card[] Data(State tool) => [Flow.Row(true, f.Lanes, [], NOW)!, new("Claude", tool, "", "", "", null)];
    Same((true, false, false, true), (Tray.Turns(Data(State.Idle), true, NOW), Tray.Turns(Data(State.Idle), true, NOW.AddSeconds(2)), Tray.Turns(Data(State.Idle), false, NOW), Tray.Turns(Data(State.Working), false, NOW)));

    // What the hub says is taken only as far as it is known.
    using var said = JsonDocument.Parse("""{"lanes":[{"link":"net","way":"down","what":"a\nb","ago":2000},{"link":"pc","way":"up","what":"x","ago":-5},{"link":"web","way":"up","what":"x","ago":1},{"link":"net","way":"left","what":"x","ago":1},{"link":"net","way":"up","what":"x","ago":"1"},7]}""");
    Same("net True 2|pc False 0", string.Join("|", Flow.Read(said.RootElement, NOW).Select(l => $"{l.Link} {l.IsDown} {(NOW - l.At).TotalSeconds}")));

    // Its row: always with a hub, else only while a tool uses the internet.
    var claude = Shown()[0];
    Card Used(double min) => claude with { Web = new(NOW.AddMinutes(-min), min > 1 ? NOW.AddMinutes(-min) : null, 9, "web search") };
    Same((null, null), (Flow.Row(false, [L(Flow.Net, true, "x", 1)], [claude], NOW), Flow.Row(false, [], [Used(30)], NOW)));
    var row = Flow.Row(false, [], [Used(0)], NOW)!;
    Same(("this PC → Internet: Claude, web search, now", false, 1), (row.Word, row.Flow!.HasHub, row.Flow.Lanes.Count));
    Same(("No data yet", 3), (Flow.Row(true, [], [claude], NOW)!.Word, Flow.Row(true, [L(Flow.Net, true, "x", 1)], [Used(2)], NOW)!.Flow!.Lanes.Count));
    Same(State.None, row.State, "it is nobody at work");

    // It stands first, does nothing when clicked, and does not hide that no tool was found.
    var shown = Painter.Shown([row, claude]);
    Same(("Data,Claude", ""), (string.Join(",", shown.Select(c => c.Name)), Painter.At(shown, 30, 96).Key));
    Same("No AI tool found on this computer", Painter.Shown([row, claude with { IsThere = false }]).Single().Main);
    Same("All tools are switched off in the settings", Painter.Shown([row]).Single().Main);
    Same(true, Painter.InWords(shown).StartsWith("Data: this PC → Internet: Claude, web search, now. Claude:"), Painter.InWords(shown));

    // Each way in its own color, only while it is in use.
    foreach (var theme in new[] { Look.Dark, Look.Light })
        foreach (var hasHub in new[] { true, false })
            foreach (var link in hasHub ? new[] { Flow.Net, Flow.Pc, Flow.Web } : [Flow.Web])
                foreach (var isDown in new[] { true, false })
                {
                    var at = DateTimeOffset.UtcNow;
                    using var image = new Bitmap(400, 70);
                    using (var g = Graphics.FromImage(image)) { g.Clear(theme.Back); Painter.Draw(g, [row with { Flow = new([new(link, isDown, "x", at)], hasHub) }], theme, 400, 0, 96, 3); }
                    List<int> Of(bool down) => [.. Enumerable.Range(0, 400).Where(x => Enumerable.Range(0, 45).Any(y => image.GetPixel(x, y).ToArgb() == Look.OfFlow(down, theme == Look.Dark).ToArgb()))];
                    var (own, other) = (Of(isDown), Of(!isDown));
                    var where = $"{link} {isDown} {hasHub} {own.Count}";
                    Same((true, 0), (own.Count > 60, other.Count), where);
                    Same(link == Flow.Net ? "left" : link == Flow.Pc ? "right" : "both", own.Max() < 200 ? "left" : own.Min() > 200 ? "right" : "both", where);
                }
});
Test("data flow: this computer's own reports are set apart from work", () =>
{
    Lane L(string what, bool isDown = false) => new(Flow.Pc, isDown, what, DateTimeOffset.UtcNow); var now = DateTimeOffset.UtcNow;
    Flow only = new([L("live status")], true), both = new([L("live status"), L("react docs")], true);
    Same((true, false, false, true), (only.IsRoutine(Flow.Pc, false, now), both.IsRoutine(Flow.Pc, false, now), only.IsRoutine(Flow.Net, true, now), both.IsOn(Flow.Pc, false, now)));
    var card = new Card("Data", State.None, "", "", "", null);
    bool HasColor(Flow f) { using var image = new Bitmap(400, 70); using (var g = Graphics.FromImage(image)) { g.Clear(Look.Dark.Back); Painter.Draw(g, [card with { Flow = f }], Look.Dark, 400, 0, 96, 3); } return Enumerable.Range(0, 400).Any(x => Enumerable.Range(0, 45).Any(y => image.GetPixel(x, y).ToArgb() == Look.OfFlow(false, true).ToArgb())); }
    Same((false, true), (HasColor(only), HasColor(both)));
});
Test("data flow: the hub is asked while somebody looks, and an older one is left alone", () =>
{
    var (asked, answer, isWatched, flowed) = (new List<string>(), "{\"lanes\":[{\"link\":\"net\",\"way\":\"down\",\"what\":\"react docs\",\"ago\":10}]}", false, 0);
    var code = HttpStatusCode.OK;
    var settings = new Settings { HubUrl = "http://jar", HubToken = "k" };
    var hub = new Hub(settings, "t", new Stub(q =>
    {
        asked.Add($"{q.Method} {q.RequestUri!.AbsolutePath} {q.Headers.Authorization}");
        return q.Method == HttpMethod.Post ? new(HttpStatusCode.NoContent) : code == 0 ? throw new HttpRequestException("gone") : new(code) { Content = new StringContent(answer) };
    })) { Flowed = () => flowed++ };
    bool Look(double sec) => hub.Look(NOW.AddSeconds(sec), default).Result;
    Same((false, 0), (Look(0), asked.Count), "nobody looks");
    hub.IsWatched = () => isWatched;
    isWatched = true;
    Same((false, 0), (Look(0), asked.Count), "not connected yet");
    hub.Tell(Shown()); hub.Send(NOW, default).Wait();
    Same((true, "GET /api/traffic Bearer k", "react docs", 1), (Look(1), asked[^1], hub.Lanes.Single().What, flowed));
    foreach (var (then, said) in new[] { (HttpStatusCode.NotFound, "{}"), ((HttpStatusCode)0, ""), (HttpStatusCode.OK, "<html>") })
    {
        (code, answer) = (then, said);
        var (from, before) = (100 + 100 * asked.Count, asked.Count);
        Same((false, false, 1), (Look(from), Look(from + 59), asked.Count - before), $"{then}: not again for a minute");
        Look(from + 60);
        Same(2, asked.Count - before);
    }
    Same(1, hub.Lanes.Count, "what was known stays");
});
Test("the island: put to an edge or a corner it stays there at any size", () => Picture.OnScreen(() =>
{
    Rectangle screen = new(0, 40, 1000, 760); Size pill = new(200, 36), list = new(400, 500);
    string Of(int x, int y) => Island.EdgeOf(new(new(x, y), pill), screen, 20);
    Same("left top|right bottom|left|bottom|top||", string.Join("|", Of(5, 50), Of(790, 760), Of(-15, 300), Of(300, 750), Of(300, 30), Of(25, 300), Of(300, 65)));
    Same((new Point(8, 48), new Point(792, 756), new Point(592, 292), new Point(300, 300)), (Island.AtEdge(new(300, 300), pill, screen, "left top", 8), Island.AtEdge(new(300, 300), pill, screen, "right bottom", 8), Island.AtEdge(new(300, 300), list, screen, "right bottom", 8), Island.AtEdge(new(300, 300), list, screen, "", 8)));
    Same(new Point(0, 40), Island.AtEdge(new(3, 3), new(1200, 900), screen, "right bottom", 8), "larger than the screen: its beginning can be seen");
    var at = new Point(-5000, -5000); var area = Screen.PrimaryScreen!.WorkingArea;
    var settings = new Settings { Island = true, IslandYields = false, IslandX = area.Left + area.Width / 2, IslandY = area.Top + 200 };
    using var island = new Island(settings, null) { Pointer = () => at };
    Card[] card = [Cards.Of("Claude", true, [new("Terminal", "m", Turn.Running, NOW) { Folder = "a", Id = "edge", Subs = [new(Mark.Now, "x")] }], NOW)];
    island.Tell(card); int P(int x) => Painter.Px(x, island.DeviceDpi);
    // A taskbar at the foot would take it: then only its right edge is tried.
    var foot = Taskbar.Find() is { } bar && bar.At.Top > bar.Screen.Top ? area.Top + area.Height / 2 : area.Bottom - island.Height - P(12);
    island.Drop(new(area.Right - island.Width - P(5), foot, island.Width, island.Height)); island.Tell(card);
    var isLow = settings.IslandEdge.Contains("bottom");
    Same((isLow ? "right bottom" : "right", area.Right - P(8)), (settings.IslandEdge, island.Right));
    island.Click(5); island.Tell(card);
    Same((true, area.Right - P(8)), (island.IsOpen, island.Right), "open it still stands there"); if (isLow) Same(area.Bottom - P(8), island.Bottom);
    // Widened by the edge that is free, it stays at the other one.
    var was = island.Bounds; var from = new Point(1, was.Height / 2); at = island.PointToScreen(from);
    Picture.Mouse(island, "Move", from); Picture.Mouse(island, "Down", from); at.Offset(-50, 0); Picture.Mouse(island, "Move", from); Picture.Mouse(island, "Up", from);
    Same((was.Right, was.Width + 50, isLow ? "right bottom" : "right"), (island.Right, island.Width, settings.IslandEdge));
    Same(Cursors.Hand, new Func<Cursor>(() => { Picture.Mouse(island, "Move", new(island.Width - 2, was.Height / 2)); return island.Cursor; })(), "at the screen's edge there is nothing to drag");
    island.Drop(new(area.Left + area.Width / 2, area.Top + 200, 200, 36)); Same("", settings.IslandEdge, "pulled away");
}));
Test("the island: opens under a resting pointer, if asked to, and shuts when it leaves", () => Picture.OnScreen(() =>
{
    var (now, pointer, away) = (NOW, new Point(-5000, -5000), new Point(-5000, -5000));
    var settings = new Settings { Island = true, IslandYields = false };
    using var island = new Island(settings, null) { Now = () => now, Pointer = () => pointer };
    Card[] card = [new("Claude", State.Working, "", "", "", NOW)]; island.Tell(card);
    Point On() => new(island.Left + 20, island.Top + 5);
    (bool More, bool IsOpen) After(int ms) { now = now.AddMilliseconds(ms); return (island.Hover(), island.IsOpen); }
    pointer = On(); Same((false, false), After(1000), "not asked to");
    settings.IslandHovers = true; pointer = away; Same((false, false), After(100));
    pointer = On(); Same(((true, false), (true, false), (true, true)), (After(0), After(200), After(100)), "only passing over it does nothing");
    pointer = away; Same(((true, true), (true, true)), (After(0), After(300))); pointer = On(); Same((true, true), After(100), "back in time"); pointer = away; After(0); Same((false, false), After(600));
    // A click just as it opens means the same as before: open. It then stays when the pointer leaves.
    pointer = On(); After(0); After(300); now = now.AddMilliseconds(200); island.Click(5); Same(true, island.IsOpen); pointer = away; After(0); Same((false, true), After(900));
    island.Click(5); Same(false, island.IsOpen); After(0);
    // Shut by hand it does not open again under the same pointer.
    pointer = On(); After(0); After(300); now = now.AddSeconds(3); island.Click(5); Same((false, (true, false)), (island.IsOpen, After(2000))); pointer = away; After(0); pointer = On(); After(0); Same((true, true), After(300));
    // Switched off or out of sight, it forgets.
    settings.IslandHovers = false; Same(false, island.Hover()); settings.IslandHovers = true; settings.Island = false; island.Tell(card); Same(false, island.Hover());
    settings.Island = true; island.Tell(card); if (island.IsOpen) island.Click(5); pointer = away; island.Hover(); pointer = On(); Picture.Mouse(island, "Move", new(20, 5)); now = now.AddSeconds(1); Picture.Wait(250); now = now.AddSeconds(1); Picture.Wait(250);
    Same(true, island.IsOpen, "by its own clock"); Picture.Mouse(island, "Down", new(50, 5)); Same(true, island.Hover()); Picture.Mouse(island, "Up", new(50, 5));
}));
Test("the island: what stands beside the step is for the person to choose", () =>
{
    Card Of(Told t) => Cards.Of("Claude", true, [t with { Folder = "a", Id = "1" }], NOW);
    var at = new Told("", "m", Turn.Running, NOW) { Subs = [new(Mark.Now, "Read")], Left = "≈ 4 min left", Began = NOW.AddMinutes(-3), Done = 2, Total = 7 };
    Same("Read · ≈ 4 min left|Read · 3m 0s|Read · 2 of 7|Read", string.Join("|", new[] { "left", "spent", "steps", "none" }.Select(s => Island.Says([Of(at)], s).Single().About)));
    Same("Read|Read", string.Join("|", new[] { "spent", "steps" }.Select(s => Island.Says([Of(at with { Began = null, Total = 0 })], s).Single().About)));
    Same(("", ""), (Of(at with { Turn = Turn.Done }).Going, Of(at with { Total = 0 }).Steps));
    Same(NOW, new Turns().Guess([at with { Began = null }], [], NOW).Single().Began, "where no log tells, from when it was first seen");
    Same("left,left,spent", string.Join(",", new[] { "{}", "{\"IslandShows\":\"x\"}", "{\"IslandShows\":\"spent\"}" }.Select(j => Settings.Read(j).IslandShows))); Same(("", false), (Settings.Read("{\"IslandEdge\":null}").IslandEdge, new Settings().IslandHovers));
    using var window = new SettingsWindow(new() { Island = true }, Tools.All(), () => { }, new Hub(new(), "t"), page: SettingsWindow.Floating);
    var shows = Picture.All(window).OfType<ComboBox>().Single(c => c.AccessibleName == "Beside the step it shows"); var hovers = Picture.All(window).OfType<CheckBox>().Single(c => c.Text == "Open it when the pointer rests on it");
    Same((0, false), (shows.SelectedIndex, hovers.Checked)); hovers.Checked = true; shows.SelectedIndex = 2; Same(("steps", true), (Settings.Load().IslandShows, Settings.Load().IslandHovers));
});
Test("the island opens by itself when work begins, if asked to, and closes when all rest", () => Picture.OnScreen(() =>
{
    var (now, pointer) = (NOW, new Point(-5000, -5000));
    // A test that runs beside this one may fill the screen with a window.
    var settings = new Settings { Island = true, IslandHides = true, IslandYields = false };
    using var island = new Island(settings, null) { Now = () => now, Pointer = () => pointer };
    Card[] In(State state) => [new("Claude", state, "", "", "", NOW)];
    (bool, bool) After(double sec, State state) { now = now.AddSeconds(sec); island.Tell(In(state)); return (island.Visible, island.IsOpen); }
    Same((false, false), After(0, State.Idle), "nothing goes on");
    Same((true, false), After(1, State.Working), "compact, as before");
    Same((false, false), After(1, State.Idle));
    settings.IslandOpens = true;
    Same((true, true), After(1, State.Working), "expanded");
    Same((true, true), After(1, State.Idle), "the end can be seen");
    Same((true, true), After(7, State.Idle));
    Same((true, true), After(1, State.Working), "the next turn");
    Same((true, true), After(1, State.Idle), "counted anew");
    // Not while the mouse is on it.
    pointer = new(island.Left + 5, island.Top + 5);
    Same((true, true), After(9, State.Idle));
    pointer = new(-5000, -5000);
    Same((false, false), After(1, State.Idle), "hidden again");
    // Closed by hand it stays small until the next work begins; opened by hand it stays open.
    After(1, State.Waiting); island.Click(3);
    Same((true, false), After(1, State.Working));
    After(20, State.Idle);
    Same((true, true), After(1, State.Working));
    settings.IslandOpens = false;
    Same((true, false), After(1, State.Working), "switched off meanwhile");
    island.Click(3);
    Same((true, true), After(30, State.Idle));
    island.Click(3);
    Same((false, false), After(1, State.Idle));
    // One that never hides goes back to small.
    (settings.IslandHides, settings.IslandOpens) = (false, true);
    Same((true, true), After(1, State.Working));
    After(1, State.Idle);
    Same((true, false), After(8, State.Idle));
    Same(true, Settings.Read("{\"IslandOpens\":true}").IslandOpens); Same(false, Settings.Read("{}").IslandOpens);
}));
Test("the settings window: the island compact or expanded, only where there is one", () => Picture.OnScreen(() =>
{
    var (settings, changed) = (new Settings { IslandOpens = true }, 0);
    using var window = new SettingsWindow(settings, Tools.All(), () => changed++, new Hub(settings, "t")) { Opacity = 0, ShowInTaskbar = false };
    window.Show();
    var how = Picture.All(window).OfType<ComboBox>().Single(c => c.AccessibleName == "When a tool starts working");
    var shows = Picture.All(window).OfType<CheckBox>().Single(c => c.Text == "Show it on the desktop");
    Same(("Compact,Expanded", 1, false), (string.Join(",", how.Items.Cast<string>()), how.SelectedIndex, how.Enabled));
    var above = Picture.All(window).OfType<ComboBox>().Single(c => c.AccessibleName == "On top of other windows"); CheckBox Tick(string text) => Picture.All(window).OfType<CheckBox>().Single(c => c.Text == text);
    Same(("Always,While a tool works or needs me,Only when I click it", 0, false), (string.Join(",", above.Items.Cast<string>()), above.SelectedIndex, above.Enabled));
    shows.Checked = true;
    Same((true, true), (how.Enabled, above.Enabled));
    above.SelectedIndex = 2; Same("click", Settings.Load().IslandAbove); Tick("Hide it during games and full screens").Checked = false; Same(false, Settings.Load().IslandYields);
    Tick("Pin it to the taskbar").Checked = true; Same((false, false), (above.Enabled, Tick("Hide it during games and full screens").Enabled), "the taskbar decides"); Tick("Pin it to the taskbar").Checked = false; Same(true, above.Enabled);
    changed = 0;
    how.SelectedIndex = 0;
    Same((false, 1, false), (settings.IslandOpens, changed, Settings.Load().IslandOpens));
}));
Test("hub: it runs until it is told to stop", () =>
{
    var web = new FakeWeb();
    var hub = new Hub(new() { HubUrl = "http://jar", HubToken = "k" }, "test 1", web);
    hub.Tell(Shown());
    using var stop = new CancellationTokenSource(300);
    Same(true, hub.Run(stop.Token).Wait(5000));
    Same(1, web.Asked.Count);
});
Test("hub: what is sent is what the list shows", () =>
{
    Same(false, Hub.Body(Shown(), "test 1").Contains("Users"), "no path leaves this computer");
    using var doc = JsonDocument.Parse(Hub.Body(Shown(), "test 1"));
    var tool = doc.RootElement.Items("tools").Single();
    Same(("claude", "Claude", "working", "Opus 5.6", "test 1", "windows"), (tool.Text("id"), tool.Text("name"), tool.Text("state"), tool.Text("model"), doc.RootElement.Text("app"), doc.RootElement.Text("os")));
    var lines = tool.Items("lines").ToList();
    Same(("head", "working", "shop · Terminal"), (lines[0].Text("mark"), lines[0].Text("state"), lines[0].Text("about")));
    Same(("now", "Fix „cart“ <b>", 12, 12, ""), (lines[1].Text("mark"), lines[1].Text("text"), lines[1].Text("key").Length, lines[1].Text("in").Length, lines[1].Text("state")));
    Same("", lines[0].Text("key"));
});
Test("hub: without https only within one's own network", () =>
{
    foreach (var (typed, want) in new (string, string?)[]
    {
        ("jar:8420", "http://jar:8420"), (" http://jar.lan:8420/x?y ", "http://jar.lan:8420"), ("192.168.1.9:8420", "http://192.168.1.9:8420"), ("10.0.0.2", "http://10.0.0.2"),
        ("172.16.0.1", "http://172.16.0.1"), ("172.32.0.1", null), ("100.64.0.1", "http://100.64.0.1"), ("100.128.0.1", null), ("169.254.1.1", "http://169.254.1.1"), ("127.0.0.1:1", "http://127.0.0.1:1"),
        ("http://[fd00::1]:8420", "http://[fd00::1]:8420"), ("http://[2001:db8::1]", null), ("8.8.8.8", null), ("http://jar.example.com", null), ("https://jar.example.com/", "https://jar.example.com"),
        ("https://me:secret@jar.lan", null), ("ftp://jar", null), ("", null), ("a b", null), ("http://", null),
    }) Same(want, Hub.Address(typed), typed);
});
Test("hub: a code is traded for a key", () =>
{
    var settings = new Settings();
    var web = new FakeWeb { Answer = "{\"token\":\"ej_1_2\"}" };
    string? Try(string url = "jar:8420") => Hub.Pair(settings, url, " AB-12 ", web).Result;
    Same(null, Try());
    Same(("http://jar:8420", "ej_1_2"), (settings.HubUrl, settings.HubToken));
    using (var sent = JsonDocument.Parse(web.Asked[0].Body)) Same(("AB-12", Environment.MachineName, "http://jar:8420/api/pair"), (sent.RootElement.Text("code"), sent.RootElement.Text("name"), web.Asked[0].Url));
    Same(true, Try("http://jar.example.com")!.Contains("https://"));
    Same(1, web.Asked.Count, "never sent there");
    web.Answer = "{}"; Same("That is not an Emberjar server.", Try());
    web.Answer = "<html>"; Same("That is not an Emberjar server.", Try());
    web.Code = HttpStatusCode.Forbidden; Same(true, Try()!.Contains("does not take this code"));
    web.Code = HttpStatusCode.NotFound; Same("Your server answered with an error (404).", Try());
    web.Fails = true; Same("Your server can't be reached at that address.", Try());
    Same("ej_1_2", settings.HubToken, "a failed try leaves it as it is");
});
Test("finding a hub: only at home, only what says it is one", () =>
{
    var knocked = new System.Collections.Concurrent.ConcurrentBag<string>();
    var web = new Lan { ["192.168.1.90:8420"] = Lan.Health, ["192.168.1.7:8420"] = "<html>a printer</html>", ["192.168.1.8:8420"] = "[1]" };
    Finder.Net[] nets = [new(IPAddress.Parse("192.168.1.20"), true), new(IPAddress.Parse("192.168.1.21"), true), new(IPAddress.Parse("172.20.0.1"), false), new(IPAddress.Parse("8.8.8.8"), true)];
    var finder = new Finder(web, (ip, port, _) => { knocked.Add($"{ip}:{port}"); return Task.FromResult(web.ContainsKey($"{ip}:{port}")); }, () => nets);
    Same("http://192.168.1.90:8420", string.Join(" ", finder.All(default).Result));
    Same((254, true), (knocked.Count, knocked.All(k => k.StartsWith("192.168.1.") && k.EndsWith(":8420"))), "each once, and no other network");
    nets = []; Same(0, finder.All(default).Result.Length);
    foreach (var (text, want) in new[] { (Lan.Health, true), ("{\"ok\":false,\"version\":\"1\",\"engine\":\"x\"}", false), ("{\"ok\":true}", false), ("", false), ("7", false) }) Same(want, Finder.IsHub(text), text);
});
Test("finding a hub: real doors, open and shut, and this computer's own networks", () =>
{
    var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0); listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    var knock = typeof(Finder).GetMethod("Knock", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
    bool Opens() => ((Task<bool>)knock.Invoke(null, [IPAddress.Loopback, port, CancellationToken.None])!).Result;
    Same(true, Opens()); listener.Stop(); Same(false, Opens());
    // Reads which networks there are, and asks nobody.
    var asked = new System.Collections.Concurrent.ConcurrentBag<IPAddress>();
    Same(0, new Finder(null, (ip, _, _) => { asked.Add(ip); return Task.FromResult(false); }).All(default).Result.Length);
    Same(0, asked.Count % 254);
    using var stop = new CancellationTokenSource(); stop.Cancel();
    Same(true, new Finder(null, (_, _, _) => Task.FromResult(true), () => [new(IPAddress.Parse("10.0.0.1"), true)]).All(stop.Token).ContinueWith(t => t.IsCanceled).Result);
});
Test("the hub got another address: it is followed, but only once it has proved itself", () =>
{
    var token = "ej_0123456789ab_se_cret";
    // The hub's own test has the same.
    Same("732b219261a4ea6432066afdf360be1b5bb9585922bd0dd051d649d4af01c65b", Finder.Proof("se_cret", string.Concat(Enumerable.Repeat("ab", 16)), "192.168.1.95:8420"));
    string? Again(string proofFor, string url = "http://192.168.1.90:8420", string own = "192.168.1.20", string key = "ej_0123456789ab_se_cret", string secret = "se_cret")
    {
        var web = new Lan { ["192.168.1.95:8420"] = Lan.Health };
        web.Prove = (id, nonce) => id == "0123456789ab" ? $"{{\"proof\":\"{Finder.Proof(secret, nonce, proofFor)}\"}}" : null;
        return new Finder(web, (ip, port, _) => Task.FromResult(web.ContainsKey($"{ip}:{port}")), () => [new(IPAddress.Parse(own), true)]).Again(url, key, default).Result;
    }
    Same("http://192.168.1.95:8420", Again("192.168.1.95:8420"));
    Same(null, Again("192.168.1.90:8420"), "passed on by another device");
    Same(null, Again("192.168.1.95:8420", secret: "guess"), "another hub");
    Same(null, Again("192.168.1.95:8420", key: "odd"));
    Same(null, Again("192.168.1.95:8420", key: "ej_ffffffffffff_x"), "a hub that does not know this computer");
    Same(null, Again("192.168.1.95:8420", own: "10.0.0.5"), "away from home nobody is asked");
    Same((null, null, null), (Again("x", "https://192.168.1.90"), Again("x", "http://jar.lan:8420"), Again("x", "http://8.8.8.8:8420")));

    // The whole way: three tries in vain, then it is found, kept and used.
    var lan = new Lan { ["192.168.1.95:8420"] = Lan.Health };
    lan.Prove = (_, nonce) => $"{{\"proof\":\"{Finder.Proof("se_cret", nonce, "192.168.1.95:8420")}\"}}";
    var looks = 0;
    var settings = new Settings { HubUrl = "http://192.168.1.90:8420", HubToken = token };
    var hub = new Hub(settings, "test 1", lan, new Finder(lan, (ip, port, _) => Task.FromResult(lan.ContainsKey($"{ip}:{port}")), () => { looks++; return [new(IPAddress.Parse("192.168.1.20"), true)]; }));
    hub.Tell(Shown());
    foreach (var s in new[] { 0, 5 }) hub.Send(NOW.AddSeconds(s), default).Wait();
    Same((0, "http://192.168.1.90:8420"), (looks, settings.HubUrl), "a restart is no move");
    hub.Send(NOW.AddSeconds(15), default).Wait();
    Same((1, "http://192.168.1.95:8420", "http://192.168.1.95:8420"), (looks, settings.HubUrl, Settings.Load().HubUrl));
    Same((true, "Connected"), (hub.Send(NOW.AddSeconds(16), default).Result, hub.Word));
    Same(1, lan.Keys("192.168.1.95:8420").Count(k => k == "Bearer " + token), "the key goes there only now");

    // Nowhere: it is not looked for all the time.
    lan.Clear(); looks = 0; settings.HubUrl = "http://192.168.1.96:8420";
    for (var s = 100; s < 100 + 660; s++) hub.Send(NOW.AddSeconds(s), default).Wait();
    Same((2, "http://192.168.1.96:8420"), (looks, settings.HubUrl));
});
Test("https: the computer moves over once the hub has proved the name, and back where it was switched off", () =>
{
    const string token = "ej_0123456789ab_se_cret", plain = "http://192.168.1.90:8420", safe = "https://jar.duckdns.org:8420";
    string Of(string nonce, string of) => Finder.Proof("se_cret", nonce, of);
    var settings = new Settings { HubUrl = plain, HubToken = token };
    var lan = new Lan { ["192.168.1.90:8420"] = Lan.Health, ["jar.duckdns.org:8420"] = Lan.Health };
    var isPlain = true; var claims = safe;
    lan.Prove = (_, nonce) => JsonSerializer.Serialize(new { proof = Of(nonce, "192.168.1.90:8420"), https = Of(nonce, claims), plain = isPlain ? Of(nonce, "192.168.1.90:8420 plain") : "" });
    lan.Dress = (at, answer) => { if (at == "192.168.1.90:8420") answer.Headers.TryAddWithoutValidation("Emberjar-Https", safe); };
    var hub = new Hub(settings, "test 1", lan, new Finder(lan, (ip, port, _) => Task.FromResult(lan.ContainsKey($"{ip}:{port}")), () => [new(IPAddress.Parse("192.168.1.20"), true)]));
    hub.Tell(Shown());

    // Somebody on the way who names an address of their own: the hub never said that one.
    claims = "https://evil.example"; Same(true, hub.Send(NOW, default).Result); Same(plain, settings.HubUrl);
    claims = safe; hub.Send(NOW.AddSeconds(20), default).Wait(); Same(plain, settings.HubUrl, "not tried all the time");
    hub.Send(NOW.AddMinutes(11), default).Wait();
    Same((safe, plain, safe), (settings.HubUrl, settings.HubPlain, Settings.Load().HubUrl));
    Same((true, "Connected"), (hub.Send(NOW.AddMinutes(12), default).Result, hub.Word)); Same(safe, settings.HubUrl, "and stays there");

    // Out of reach by name. As long as the hub wants https, nothing goes out without it.
    void Vain(int minute) { foreach (var s in new[] { 0, 5, 15 }) hub.Send(NOW.AddMinutes(minute).AddSeconds(s), default).Wait(); }
    lan.Remove("jar.duckdns.org:8420"); isPlain = false; Vain(20); Same(safe, settings.HubUrl);
    isPlain = true; Vain(40); Same((plain, ""), (settings.HubUrl, settings.HubPlain));
    // Switched off, and the hub has another address by now.
    (settings.HubUrl, settings.HubPlain) = (safe, "http://192.168.1.70:8420"); Vain(60); Same(plain, settings.HubUrl);
    (settings.HubUrl, settings.HubPlain) = (safe, "http://192.168.1.70:8420"); lan.Prove = (_, _) => null; Vain(80); Same(safe, settings.HubUrl, "another hub is not followed");
    settings.HubPlain = ""; Vain(100); Same(safe, settings.HubUrl);

    // Only by https: the refusal names the address, and what can't be reached is said.
    (settings.HubUrl, settings.HubPlain) = (plain, ""); lan.Code = HttpStatusCode.UpgradeRequired;
    lan.Prove = (_, nonce) => JsonSerializer.Serialize(new { proof = Of(nonce, "192.168.1.90:8420") });
    Same(false, hub.Send(NOW.AddMinutes(120), default).Result); Same(true, hub.Word.Contains("only https")); Same(plain, settings.HubUrl);
    lan["jar.duckdns.org:8420"] = Lan.Health; lan.Prove = (_, nonce) => JsonSerializer.Serialize(new { proof = Of(nonce, "192.168.1.90:8420"), https = Of(nonce, safe) });
    hub.Send(NOW.AddMinutes(140), default).Wait(); Same((safe, plain), (settings.HubUrl, settings.HubPlain));
    lan.Code = HttpStatusCode.NoContent; Same((true, "Connected"), (hub.Send(NOW.AddMinutes(141), default).Result, hub.Word));
});
Test("the settings: four pages, each setting once, by mouse and by keyboard, and it opens where it was", () => Picture.OnScreen(() =>
{
    var settings = new Settings();
    SettingsWindow Open(Settings s, string? page = null) { var w = new SettingsWindow(s, Tools.All(), () => { }, new Hub(s, "t", new FakeWeb()), [], page) { Opacity = 0, ShowInTaskbar = false }; w.Show(); return w; }
    RadioButton[] Tabs(SettingsWindow w) => [.. Picture.All(w).OfType<RadioButton>()];
    TableLayoutPanel[] Bodies(SettingsWindow w) => [.. Picture.All(w).OfType<TableLayoutPanel>().Where(p => p.AccessibleRole == AccessibleRole.PropertyPage)];
    string Seen(SettingsWindow w) => string.Join(",", Bodies(w).Where(p => p.Visible).Select(p => p.AccessibleName));
    using (var w = Open(settings))
    {
        Same("AI tools,Island,Emberjar,Look,General", string.Join(",", Tabs(w).Select(t => t.Text)));
        Same(("AI tools", "AI tools"), (w.Page, Seen(w)), "the first time");
        foreach (var tab in Tabs(w).Reverse()) { tab.Checked = true; Same((tab.Text, tab.Text, 1, true), (w.Page, Seen(w), Tabs(w).Count(t => t.TabStop), tab.TabStop)); }
        w.Turn(1); Same("Island", Seen(w)); w.Turn(-1); w.Turn(-1); Same("General", Seen(w), "around the end"); w.Turn(1); Same("AI tools", Seen(w));
        // As the keyboard sends them.
        bool Key(Keys keys) => (bool)typeof(SettingsWindow).GetMethod("ProcessCmdKey", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(w, [new Message(), keys])!;
        Same((true, "Island"), (Key(Keys.Control | Keys.Tab), w.Page)); Same((true, "AI tools"), (Key(Keys.Control | Keys.Shift | Keys.Tab), w.Page)); Same((false, "AI tools"), (Key(Keys.A), w.Page));
        w.Go("nothing like that"); Same("AI tools", w.Page);
        w.Go(SettingsWindow.General); Same("General", Settings.Load().Page);
        // The width stays, and so does the upper edge: only the lower edge moves.
        var (wide, top) = (w.Width, w.Top); foreach (var p in SettingsWindow.Pages) { w.Go(p); Same((wide, false), (w.Width, Bodies(w).Single(b => b.Visible).Parent!.CanSelect)); }
        // Each switch and each choice stands in one place only.
        // Cursor is an AI tool, and an app that others run in.
        var names = Picture.All(w).Where(c => c is CheckBox && c.Text != "Cursor").Select(c => c.Text).Concat(Picture.All(w).OfType<ComboBox>().Select(c => c.AccessibleName!)).Concat(Picture.All(w).OfType<Button>().Where(c => c is not null).Select(c => c.Text));
        Same("", string.Join(", ", names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key)), "twice");
    }
    using (var w = Open(settings)) Same("General", Seen(w), "where it was");
    using (var w = Open(settings, SettingsWindow.Server)) { Same("Emberjar", Seen(w), "where it was asked for"); Same("General", settings.Page, "that is not the person's own choice"); }
    Same(("", ""), (Settings.Read("{}").Page, Settings.Read("{\"Page\":null}").Page));
}));
Test("the settings: each explanation stands right below its own switch, and is read out with it", () => Picture.OnScreen(() =>
{
    var settings = new Settings { HubUrl = "http://jar.lan:8420", HubToken = "k", Runs = true };
    using var w = new SettingsWindow(settings, Tools.All(), () => { }, new Hub(settings, "t", new FakeWeb()), []) { Opacity = 0, ShowInTaskbar = false }; w.Show();
    var told = Picture.All(w).OfType<CheckBox>().Where(b => b.AccessibleDescription is not null).ToArray();
    Same(true, told.Length >= 7, told.Length.ToString());
    foreach (var box in told) { var all = box.Parent!.Controls; var below = all[all.IndexOf(box) + 1]; Same((box.AccessibleDescription, true), (below.Text, below is Label), box.Text); }
    Same(true, w.Docs.AccessibleDescription!.StartsWith("Each prompt goes to your server")); Same(true, w.First.AccessibleDescription!.StartsWith("Adds a few marked lines"));
    // No text is cut off or longer than the window is wide.
    foreach (var page in SettingsWindow.Pages) { w.Go(page); foreach (var l in Picture.All(w).OfType<Label>().Where(l => l.Visible && l.Text != "")) Same(true, w.RectangleToScreen(w.ClientRectangle) is var r && l.RectangleToScreen(l.ClientRectangle) is var at && at.Left >= r.Left && at.Right <= r.Right, l.Text); }
}));
Test("the settings: AI tools that are not here are folded away, and can still be switched", () => Picture.OnScreen(() =>
{
    Provider P(string id, bool isHere) => new(id, "Tool " + id, () => isHere, _ => null!);
    var settings = new Settings { OffTools = ["c"] };
    SettingsWindow Open(params Provider[] all) { var w = new SettingsWindow(settings, all, () => { }, new Hub(settings, "t", new FakeWeb()), [], SettingsWindow.AiTools) { Opacity = 0, ShowInTaskbar = false }; w.Show(); return w; }
    CheckBox Of(SettingsWindow w, string id) => Picture.All(w).OfType<CheckBox>().Single(b => b.Text == "Tool " + id);
    using (var w = Open(P("a", true), P("b", false), P("c", false)))
    {
        Same((true, false, "Show those not found (2)"), (Of(w, "a").Visible, Of(w, "b").Visible, w.Missing.Text));
        var high = w.Height; Picture.Click(w.Missing); Same((true, true, false, "Hide those not found"), (Of(w, "b").Visible, w.Height > high, Of(w, "c").Checked, w.Missing.Text));
        Of(w, "c").Checked = true; Of(w, "b").Checked = false; Same("b", string.Join(",", Settings.Load().OffTools));
        Picture.Click(w.Missing); Same((false, high), (Of(w, "b").Visible, w.Height));
    }
    using (var w = Open(P("a", true))) Same(false, w.Missing.Visible, "all are here");
    using (var w = Open(P("b", false))) Same((true, true), (w.Missing.Visible, Of(w, "b").Visible), "none is here: there is nothing else to see");
}));
Test("the settings: without a server the page tells only how to connect one", () => Picture.OnScreen(() =>
{
    var settings = new Settings();
    SettingsWindow Open() { var w = new SettingsWindow(settings, Tools.All(), () => { }, new Hub(settings, "t", new FakeWeb { Answer = "{\"token\":\"n\"}" }), [], SettingsWindow.Server) { Opacity = 0, ShowInTaskbar = false }; w.Show(); return w; }
    using var w = Open(); (int Switches, bool Has) Seen() => (Picture.All(w).Count(c => c.Visible && c is CheckBox or ComboBox && c.Visible), Picture.All(w).Any(c => c.Visible && c.Text.StartsWith("Emberjar runs on a server of your own")));
    Same((0, true), Seen()); var (url, code, act) = Picture.HubRow(w); (url.Text, code.Text) = ("jar.lan:8420", "A"); act.PerformClick(); Picture.Wait(3000, () => act.Text == "Disconnect");
    Same((6, false), Seen(), "connected"); Same(false, w.Projects.Visible); w.Starts.Checked = true; Same(true, w.Projects.Visible, "what belongs to tasks shows with them"); w.Starts.Checked = false; Same(false, w.Projects.Visible);
    act.PerformClick(); Same((0, true), Seen(), "out again");
}));
Test("the settings on a screen with another scaling: all grows, and nothing is cut off", () => Picture.OnScreen(() =>
{
    // No window gets higher than the real screen. So the page is measured, not the window, also where that screen is only 768 high.
    foreach (var limit in new[] { Size.Empty, new Size(5000, 788) })
    {
        var settings = new Settings { HubUrl = "http://jar.lan:8420", HubToken = "k" }; var hub = new Hub(settings, "t", new FakeWeb()); hub.Tell([]); hub.Send(DateTimeOffset.UtcNow, default).Wait();
        using var w = new SettingsWindow(settings, Tools.All(), () => { }, hub, [], SettingsWindow.Server) { Opacity = 0, ShowInTaskbar = false, MaximumSize = limit }; w.Show(); w.Fit(new(0, 0, 4000, limit.Height == 0 ? 3000 : 768));
        Control Page() => Picture.All(w).Single(c => c.AccessibleRole == AccessibleRole.PropertyPage && c.Visible);
        var head = Picture.All(w).OfType<Label>().Single(l => l.Text == "Your AI tools"); var line = Picture.All(w).OfType<Label>().Single(l => l.Name == "HubReports"); var (from, was) = (w.DeviceDpi, (Page().Width, Page().Height, Head: head.Height));
        Picture.ScaleTo(w, from * 3 / 2); Same(from * 3 / 2, w.DeviceDpi);
        foreach (var (now, before, what) in new[] { (Page().Width, was.Width, "wide"), (Page().Height, was.Height, "high"), (head.Height, was.Head, "heading") }) Same(true, now > before * 1.35 && now < before * 1.65, $"{what} {before} {now}");
        Same(true, TextRenderer.MeasureText("One\nTwo", line.Font).Height <= line.Height, "two lines");
        foreach (var name in SettingsWindow.Pages)
        {
            w.Go(name); var page = Page(); Same(true, page.Width <= page.Parent!.ClientSize.Width, $"{name} fits its window");
            foreach (var c in Picture.All(page).Where(c => c.Visible && c.Controls.Count == 0 && c is not Label { Text: "" })) Same(true, page.RectangleToScreen(page.ClientRectangle).Contains(c.RectangleToScreen(c.ClientRectangle)), $"{name}: {c.Text}");
        }
    }
}));
Test("the settings window on a small screen: the page scrolls, between the tabs and Close", () => Picture.OnScreen(() =>
{
    var settings = new Settings { HubUrl = "http://jar.lan:8420", HubToken = "k", Runs = true };
    using var window = new SettingsWindow(settings, Tools.All(), () => { }, new Hub(settings, "tray 1", new FakeWeb()), [], SettingsWindow.Server) { Opacity = 0, ShowInTaskbar = false };
    window.Show();
    var close = Picture.All(window).OfType<Button>().Single(b => b.Text == "Close"); var last = Picture.All(window).OfType<Button>().Single(b => b.Name == "RemoveProject");
    var host = (Panel)Picture.All(window).Single(c => c.AccessibleRole == AccessibleRole.PropertyPage && c.Visible).Parent!;
    bool Shows(Control c) => window.RectangleToScreen(window.ClientRectangle).Contains(c.RectangleToScreen(c.ClientRectangle)) && (c == close || host.RectangleToScreen(host.ClientRectangle).Contains(c.RectangleToScreen(c.ClientRectangle)));
    // Full high definition with a taskbar, at 100 %: no page has to scroll.
    if (window.DeviceDpi == 96) foreach (var page in SettingsWindow.Pages) { window.Go(page); window.Fit(new(0, 0, 1920, 1032)); Same((false, true), (host.VerticalScroll.Visible, window.Height <= 1032), $"{page}: {window.Height}"); }
    // Where only some pages have to scroll, the window is as wide on all of them.
    window.Fit(new(0, 0, 1024, window.LogicalToDeviceUnits(728))); HashSet<int> widths = []; HashSet<bool> scroll = [];
    foreach (var page in SettingsWindow.Pages) { window.Go(page); widths.Add(window.Width); scroll.Add(host.VerticalScroll.Visible); }
    Same((1, 2), (widths.Count, scroll.Count));
    window.Go(SettingsWindow.Server); window.Fit(new(0, 0, 1280, 600));
    Same(600, window.Height);
    // Windows lets no window get higher than its screen. After one that would have been, the frame is still measured right.
    window.MaximumSize = new(5000, 640); window.Fit(new(0, 0, 1920, 1400)); Same(640, window.Height); window.Fit(new(0, 0, 1280, 600));
    Same((600, 0, true, false), (window.Height, window.Top, host.VerticalScroll.Visible, host.HorizontalScroll.Visible));
    Same((true, false), (Shows(close), Shows(last))); host.ScrollControlIntoView(last); Same((true, true), (Shows(close), Shows(last)), "all can be reached");
    window.Close();
}));
Test("the settings window switches docs for each prompt, where there is a hub for them", () => Picture.OnScreen(() =>
{
    var file = Path.Combine(temp, "window-hooks.json");
    DocsHook.Place[] places = [new("a", file, "UserPromptSubmit", 10, () => true)];
    SettingsWindow Open(Settings s) { var w = new SettingsWindow(s, Tools.All(), () => { }, new Hub(s, "tray 1"), places) { Opacity = 0, ShowInTaskbar = false }; w.Show(); return w; }
    using (var window = Open(new())) Same((false, false), (window.Docs.Enabled, window.Docs.Checked), "no hub");
    using (var window = Open(new() { HubUrl = "http://hub:1", HubToken = "t" }))
    {
        Same((true, false), (window.Docs.Enabled, window.Docs.Checked));
        window.Docs.Checked = true; Same(1, DocsHook.On(places).Length);
    }
    using (var window = Open(new()))
    {
        Same((true, true), (window.Docs.Enabled, window.Docs.Checked), "it can be switched off without a hub");
        window.Docs.Checked = false; Same(0, DocsHook.On(places).Length);
    }
    // Switched on while the window is open it shows there, and disconnecting takes it away, but is no "off" for the next hub.
    var settings = new Settings { HubUrl = "http://hub:1", HubToken = "t" };
    using (var window = Open(settings))
    {
        // As the server's page does it, and takes it back: it is only shown here.
        DocsHook.Set(places, true, "C:/live.exe"); settings.Docs = true;
        Picture.Wait(3000, () => window.Docs.Checked); Same((true, true), (window.Docs.Checked, File.ReadAllText(file).Contains("C:/live.exe")), "not chosen once more");
        DocsHook.Set(places, false, ""); settings.Docs = false;
        Picture.Wait(3000, () => !window.Docs.Checked); Same((false, false), (window.Docs.Checked, settings.Docs!.Value));
        settings.First = false; Picture.Wait(3000, () => !window.First.Checked); Same(false, window.First.Checked);
        DocsHook.Set(places, true, "C:/live.exe"); settings.Docs = true;
        Picture.Wait(3000, () => window.Docs.Checked); Same((true, 1), (window.Docs.Checked, DocsHook.On(places).Length));
        Picture.HubRow(window).Item3.PerformClick();
        Same((false, null, "", 0), (window.Docs.Checked, settings.Docs, settings.HubUrl, DocsHook.On(places).Length));
    }
    settings = new() { HubUrl = "http://hub:1", HubToken = "t", Docs = true };
    DocsHook.Set(places, true, "C:/live.exe");
    using (var window = Open(settings)) { Same(true, window.Docs.Checked); window.Docs.Checked = false; Same(false, settings.Docs, "the person's own word"); }
}));
// --- what the check of the whole app found: the readers ------------------------

Test("a text cut in the middle of an emoji is still read, and hides no session", () =>
{
    string Of(string json) { using var d = JsonDocument.Parse(json); return d.RootElement.Text("t"); }
    Same("ab\ufffd", Of("""{"t":"ab\ud83d"}""")); Same("\ufffdx", Of("""{"t":"\ude00x"}""")); Same("\U0001F600 \ufffd\ufffd", Of("""{"t":"\ud83d\ude00 \ude00\ud83d"}"""));
    Same(@"\ud83d" + "\ufffd", Of("""{"t":"\\ud83d\ud83d"}"""), "a backslash before it is another matter"); Same("plain", Of("""{"t":"plain"}""")); Same("", Of("""{"t":1}"""));
    var path = Write("half/projects/a/s.jsonl", Row("user", 5, "x")); File.AppendAllText(path, J(Row("assistant", 1, Say("cut@"), "end_turn")).Replace("@", "\\ud83d") + "\n"); File.SetLastWriteTimeUtc(path, NOW.UtcDateTime);
    Same(State.Idle, new ClaudeSource(Path.Combine(temp, "half")).Look(NOW).State, "the last word was understood");
    using (var d = JsonDocument.Parse("""{"c":[{"type":"text","text":"so\ud83d"}]}""")) Same("so\ufffd", d.RootElement.Items("c").Single().Text("text"));
});
Test("every reader tells its sessions apart, so that one alone can be put away", () =>
{
    void Two(string name, Found f, string ids) => Same((ids, 2), (string.Join(",", f.Sessions.Select(s => s.Id).Order(StringComparer.Ordinal)), f.Sessions.Select(s => Cards.KeyOf(name, s)).Distinct().Count()), name);
    object D(string type, object data) => new { type, timestamp = Ago(2), data }; object[] begun = [D("session.start", new { selectedModel = "m", context = new { cwd = @"C:\demo" } }), D("user.message", new { content = "x" })];
    foreach (var id in new[] { "s1", "s2" }) Write($"ids/copilot/session-state/{id}/events.jsonl", begun);
    Two("Copilot", new CopilotSource(Path.Combine(temp, "ids/copilot"), []).Find(NOW), "s1,s2");
    long at = NOW.AddMinutes(-1).ToUnixTimeMilliseconds();
    foreach (var id in new[] { "c1", "c2" }) Write($"ids/user/workspaceStorage/h/chatSessions/{id}.jsonl", new { kind = 0, v = new { requests = new[] { new { modelId = "m", timestamp = at, modelState = new { value = 0 } } } } });
    Two("Copilot", new CopilotSource(Path.Combine(temp, "ids/none"), [Path.Combine(temp, "ids/user")]).Find(NOW), "c1,c2");
    foreach (var id in new[] { "a", "b" }) Write($"ids/cursor/projects/p/agent-transcripts/{id}/{id}.jsonl", new { role = "user", message = new { content = new[] { new { type = "text", text = "x" } } } });
    Two("Cursor", new CursorSource(Path.Combine(temp, "ids/cursor")).Find(NOW), "a,b");
    foreach (var id in new[] { "k1", "k2" }) { Write($"ids/cline/{id}/{id}.json", new { status = "completed", pid = 1, model = "m", cwd = @"C:\demo" }); File.WriteAllText(Write($"ids/roo/{id}/ui_messages.json"), J(new[] { new { ts = 1, type = "say", say = "text" } })); File.SetLastWriteTimeUtc(Path.Combine(temp, $"ids/roo/{id}/ui_messages.json"), NOW.UtcDateTime); }
    Two("Cline", new ClineSource(Path.Combine(temp, "ids/cline"), []).Find(NOW), "k1,k2"); Two("Roo", new ClineSource(Path.Combine(temp, "ids/nothing"), [(Path.Combine(temp, "ids/roo"), "Roo")]).Find(NOW), "k1,k2");
    foreach (var id in new[] { "session-1", "session-2" }) Write($"ids/gemini/tmp/p/chats/{id}.jsonl", new { sessionId = id, kind = "main" }, new { type = "gemini", timestamp = Ago(3), model = "gemini-3-pro" });
    Two("Gemini", new GeminiSource(Path.Combine(temp, "ids/gemini")).Find(NOW), "session-1,session-2");
    foreach (var id in new[] { "g1", "g2" }) { Write($"ids/anti/antigravity/conversations/{id}.db"); Write($"ids/anti/antigravity/brain/{id}/.system_generated/logs/transcript.jsonl", new { type = "USER_INPUT", created_at = Ago(2) }); }
    Two("Gemini", new GeminiSource(Path.Combine(temp, "ids/anti")).Find(NOW), "g1,g2");
    var oc = Path.Combine(temp, "ids/oc.db"); using (var db = new Db(oc)) db.Do($"CREATE TABLE session_v2 (id TEXT, parent_id TEXT, directory TEXT, title TEXT, agent TEXT, model TEXT, time_updated INT, time_busy INT, time_idle INT, idle_outcome TEXT, time_archived INT); INSERT INTO session_v2 VALUES ('o1',NULL,'C:/x','t','build','',{Ms(2)},{Ms(2)},NULL,NULL,NULL),('o2',NULL,'C:/x','t','build','',{Ms(2)},{Ms(2)},NULL,NULL,NULL);");
    Two("OpenCode", new OpenCodeSource(oc, "OpenCode").Find(NOW), "o1,o2");
    var hermes = Path.Combine(temp, "ids/hermes"); foreach (var at2 in new[] { hermes, Path.Combine(hermes, "profiles/work") }) { Directory.CreateDirectory(at2); using var db = new Db(Path.Combine(at2, "state.db")); db.Do($"{TABLES} INSERT INTO sessions VALUES ('h1','m','t',{S(9)},NULL,{S(1)},{S(2)});"); }
    Two("Hermes", new HermesSource([hermes]).Find(NOW), "Hermes Agent,work");
});
Test("Codex: of a very long log only the end is read, and still it is known who it is and that it is at work", () =>
{
    var home = Path.Combine(temp, "codexlong"); object Pad(int i) => Ev(4, "response_item", new { type = "reasoning", text = new string('x', 12_000), n = i });
    object[] middle = [.. Enumerable.Range(0, 200).Select(Pad)];
    object Call3(double ago, string id) => Ev(ago, "response_item", new { type = "function_call", name = "shell", call_id = id, arguments = "{}" });
    string Of(params object[] end) { Write("codexlong/sessions/2026/12/28/rollout-a.jsonl", [CodexMeta("A", "codex-tui", "cli"), Ev(8, "event_msg", new { type = "task_started" }), .. middle, .. end]); var f = new CodexSource(home) { Whole = 2 * 1024 * 1024 }.Find(NOW).Sessions.Single(); return $"{f.Id} {f.Folder} {f.App == Apps.Terminal} {f.Turn}"; }
    Same("A shop True Running", Of(Call3(0.2, "c")));
    Same("A shop True Done", Of(Call3(2, "c"), Ev(1, "event_msg", new { type = "task_complete" })));
    Same("A shop True Done", Of(Ev(2, "event_msg", new { type = "turn_aborted" }), Ev(1, "response_item", new { type = "function_call_output", call_id = "c" })), "what comes after its end is no beginning");
    Same("A shop True Running", Of(Ev(2, "event_msg", new { type = "task_complete" }), Ev(1, "event_msg", new { type = "task_started" })));
});
Test("Claude: a turn that a typed command began counts from the command", () =>
{
    object[] had = [Row("user", 60, "x"), Row("assistant", 50, Say("ok"), "end_turn")]; object typed = Row("user", 5, "<command-name>/review</command-name>"), works = Row("assistant", 4, Call("Read", "t"), "tool_use");
    var r = Read(new ClaudeReader(false), [.. had, typed, works]); Same((Turn.Running, NOW.AddMinutes(-5), NOW.AddMinutes(-5)), (r.Turn, r.Began, r.AskedAt));
    r = Read(new ClaudeReader(false), [.. had, typed]); Same(Turn.Done, r.Turn, "nothing came of it yet");
    r = Read(new ClaudeReader(false), [.. had, typed, Row("user", 5, "<local-command-stdout>x</local-command-stdout>"), works]); Same(NOW.AddMinutes(-60), r.Began, "one that was done on the spot begins nothing");
    r = Read(new ClaudeReader(false), [.. had, typed, Row("user", 3, "do it"), Row("assistant", 2, Call("Read", "t"), "tool_use")]); Same(NOW.AddMinutes(-3), r.Began, "the prompt after it does");
    r = Read(new ClaudeReader(false), [Row("user", 9, "x"), typed, works]); Same(NOW.AddMinutes(-9), r.Began, "in the middle of a turn it belongs to that one");
});
Test("Codex and OpenCode: what an agent asks, the person is asked", () =>
{
    object Spawned(string id) => CodexMeta(id, "codex-tui", new { subagent = new { thread_spawn = new { parent_thread_id = "A", agent_nickname = "Ada" } } }); object begun = Ev(5, "event_msg", new { type = "task_started" });
    object Fc2(double ago, string name) => Ev(ago, "response_item", new { type = "function_call", name, call_id = "c", arguments = "{}" });
    Write("asks/sessions/2026/12/28/rollout-a.jsonl", CodexMeta("A", "codex-tui", "cli"), begun);
    State Codex2(params object[] agent) { Write("asks/sessions/2026/12/28/rollout-b.jsonl", [Spawned("B"), begun, .. agent]); return new CodexSource(Path.Combine(temp, "asks")).Look(NOW).State; }
    Same((State.Working, State.Waiting), (Codex2(Fc2(0.1, "shell")), Codex2(Fc2(20, "request_user_input")))); Same(State.Maybe, Codex2(Ev(5, "turn_context", new { approval_policy = "on-request" }), Fc2(3, "shell")));
    var path = Path.Combine(temp, "asks.db"); using var db = new Db(path);
    db.Do($$$$"""
        CREATE TABLE session_v2 (id TEXT, parent_id TEXT, directory TEXT, title TEXT, agent TEXT, model TEXT, time_updated INT, time_busy INT, time_idle INT, idle_outcome TEXT, time_archived INT); CREATE TABLE session_part (session_id TEXT, type TEXT, time_updated INT, data TEXT);
        INSERT INTO session_v2 VALUES ('a',NULL,'C:/shop','t','build','',{{{{Ms(3)}}}},{{{{Ms(3)}}}},NULL,NULL,NULL),('b','a','C:/shop','t','explore','',{{{{Ms(3)}}}},{{{{Ms(3)}}}},NULL,NULL,NULL); INSERT INTO session_part VALUES ('b','tool',{{{{Ms(0)}}}},'{"name":"read","state":{"status":"running"}}');
        """);
    Same(State.Working, new OpenCodeSource(path, "OpenCode").Look(NOW).State); db.Do($$$$"""UPDATE session_part SET time_updated = {{{{Ms(4)}}}}"""); Same(State.Maybe, new OpenCodeSource(path, "OpenCode").Look(NOW).State);
    db.Do("""UPDATE session_part SET data = '{"name":"question","state":{"status":"running"}}'"""); var card = new OpenCodeSource(path, "OpenCode").Look(NOW); Same((State.Waiting, "shop|↳ explore"), (card.State, Lines(card)));
});
Test("Claude: a question of a session whose program has ended waits for nobody, but one of the desktop app does", () =>
{
    var home = Path.Combine(temp, "gone"); DateTimeOffset? since = NOW.AddHours(-1); var row = new { sessionId = "s" };
    Write("gone/projects/a/s.jsonl", Row("user", 5, "x"), Row("assistant", 4, Call("AskUserQuestion", "q"), "tool_use")); Write("gone/sessions/4242.json", row);
    var source = new ClaudeSource(home) { Since = _ => since }; Same(State.Waiting, source.Look(NOW).State); since = null; Same(State.Idle, source.Look(NOW).State);
    Same(State.Waiting, new ClaudeSource(home) { Since = _ => null }.Look(NOW).State, "never seen with a program: nobody knows");
});
Test("Claude: agents in deeper folders are found, and the sum of tokens never falls", () =>
{
    object Said(string id, int output, bool side = false) => new { type = "assistant", isSidechain = side, timestamp = Ago(2), message = new { id, role = "assistant", model = "claude-opus-5-6", content = Say("x"), usage = new { input_tokens = 1000, output_tokens = output } } };
    Write("deep/projects/a/s.jsonl", Row("user", 3, "x"), Said("m", 1000)); var agent = Write("deep/projects/a/s/subagents/workflows/wf_1/agent-x.jsonl", Row("user", 3, "x", side: true), Said("n", 2000, true));
    File.WriteAllText(Path.ChangeExtension(agent, null) + ".meta.json", J(new { toolUseId = "x", description = "Look around" }));
    var source = new ClaudeSource(Path.Combine(temp, "deep")); string Sum(Card c) => c.Source.Split(" · ").Last(); var card = source.Look(NOW); Same("2k in, 3k out", Sum(card)); Same(true, Lines(card).Contains("Look around"), Lines(card));
    File.Delete(agent); Same("2k in, 3k out", Sum(source.Look(NOW)), "its log is gone, what it used is not");
});
Test("Jan: read again only when it changed, while Jan may write, and known still where it can't be read", () =>
{
    object Msg(string role) => new { role, content = Array.Empty<int>() }; var path = Write("jan2/threads/t/messages.jsonl", Msg("user")); var jan = new JanSource(Path.Combine(temp, "jan2"));
    Turn? Now2() => jan.Find(NOW).Sessions.SingleOrDefault()?.Turn; Same(Turn.Running, Now2());
    using (var held = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)) { held.Seek(0, SeekOrigin.End); held.Write(Encoding.UTF8.GetBytes(J(Msg("assistant")) + "\n")); held.Flush(); File.SetLastWriteTimeUtc(path, NOW.UtcDateTime.AddSeconds(1)); Same(Turn.Done, Now2(), "Jan has it open"); }
    using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { Same(Turn.Done, Now2()); }
    File.WriteAllText(path, "no json\n"); Same(Turn.Done, Now2(), "half written"); File.Delete(path); Same(null, Now2());
});
Test("Cursor: a to-do list that tells only what changed is put together", () =>
{
    object Todo(bool merge, params object[] todos) => new { role = "assistant", message = new { content = new[] { new { type = "tool_use", name = "TodoWrite", input = new { merge, todos } } } } };
    object Is(string id, string content, string status) => new { id, content, status };
    string Of(params object[] rows) { Write("merge/projects/p/agent-transcripts/a/a.jsonl", rows); return Lines(new CursorSource(Path.Combine(temp, "merge")).Look(NOW)); }
    object all = Todo(false, Is("1", "Read", "in_progress"), Is("2", "Write", "pending"));
    Same("●Read|○Write", Of(all)); Same("✓1 step done|●Write", Of(all, Todo(true, new { id = "1", status = "completed" }, new { id = "2", status = "in_progress" })));
    Same("●Read|○Write|○Test", Of(all, Todo(true, Is("3", "Test", "pending")))); Same("●New", Of(all, Todo(false, Is("9", "New", "in_progress"))), "told whole, it is all there is");
});
Test("the memory of a model that holds more than others of its name is not called full", () =>
{
    Same((false, true, true, true), (Room.Full(160_000, 200_000) is not null, Room.Full(180_000, 200_000) is not null, Room.Full(210_000, 200_000) is not null, Room.Full(230_000, 200_000) is null));
});
Test("a clock that was set back stops nothing, and a round that went wrong is not the last", () =>
{
    var most = TimeSpan.FromMinutes(5); Same((true, false, false), (Hub.IsEarly(NOW, NOW.AddMinutes(4), most), Hub.IsEarly(NOW, NOW, most), Hub.IsEarly(NOW, NOW.AddHours(1), most)));
    using var stop = new CancellationTokenSource(); var (rounds, failed) = (0, 0);
    Hub.Always(() => { if (++rounds == 3) stop.Cancel(); return rounds == 1 ? throw new InvalidCastException() : Task.CompletedTask; }, TimeSpan.FromMilliseconds(1), stop.Token, () => failed++).Wait(5000); Same((3, 1), (rounds, failed));
});
Test("tokens: what could not be read is read again, and what is long past is forgotten", () =>
{
    var home = Path.Combine(temp, "again"); var places = TalkPlaces(home) with { LmStudio = Path.Combine(home, "lm") };
    var path = Write("again/lm/conversations/1.conversation.json", new { messages = new[] { LmAnswer(0, [[LmStep(NOW, "x", 20, 5)]]) } }); var usage = new Usage(places, _ => false, () => []);
    using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { usage.Look(NOW); Same(0, usage.Take().Count, "held by its program"); }
    usage.Look(NOW); Same((1, 1), (usage.Take().Count, usage.Known));
    usage.Look(NOW.AddDays(20)); Same(1, usage.Known); usage.Look(NOW.AddDays(60)); Same(0, usage.Known); Same(0, usage.Take().Count, "nothing is taken back");
});
// --- connecting the AI tools ----------------------------------------------------

string KeyOf(char c) => $"ej_{new string(c, 12)}_{new string(c, 32)}";
Settings Paired() => new() { HubUrl = "http://jar.lan:8420", HubToken = KeyOf('0') };
string SetupHome(string name) { var home = Path.Combine(temp, "setup-" + name); Directory.CreateDirectory(home); return home; }
IReadOnlyList<ToolSetup.Place> ToolsIn(string home, Func<string, string?>? env = null) => ToolSetup.Places(home, Path.Combine(home, "Roaming"), env ?? (_ => null), "", "C:/live.exe");
IReadOnlyList<Advice.Place> AdviceIn(string home, Func<string, string?>? env = null) => Advice.Places(home, Path.Combine(home, "Roaming"), env ?? (_ => null));
void Put(string path, string text) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, text); }

Test("setup: each AI tool gets the hub in its own form, in its own file, and it can be read back and taken out", () =>
{
    var home = SetupHome("forms");
    var places = ToolsIn(home);
    Same(0, places.Count(p => p.IsThere()), "nothing is here yet");
    Same(places.Count, places.Select(p => p.Id).Distinct().Count());
    foreach (var d in new[] { ".claude", ".codex", ".gemini/config", ".copilot", ".cursor", ".config/opencode", ".config/kilo", ".cline/data", "Roaming/Code/User/globalStorage/rooveterinaryinc.roo-cline", "Roaming/Code - Insiders/User/globalStorage/rooveterinaryinc.roo-cline" }) Directory.CreateDirectory(Path.Combine(home, d));
    Put(Path.Combine(home, ".gemini/settings.json"), ""); Put(Path.Combine(home, ".hermes/config.yaml"), "");
    foreach (var d in new[] { "Roaming/Claude", "Roaming/Zed", "Roaming/Block/goose/config", ".junie", ".qwen", ".factory", ".kiro", "Roaming/devin", ".config/amp", ".warp", ".lmstudio", "Roaming/Jan/data", "Roaming/anythingllm-desktop/storage" }) Directory.CreateDirectory(Path.Combine(home, d));
    places = ToolsIn(home);
    foreach (var p in places)
    {
        Same(true, p.IsThere(), p.Id); Same(("", ""), ToolSetup.Told(p), p.Id);
        ToolSetup.Set(p, "", null); Same(("", ""), ToolSetup.Told(p), p.Id + ": nothing to take out");
        ToolSetup.Set(p, "http://jar/mcp", KeyOf('a')); Same(("http://jar/mcp", KeyOf('a')), ToolSetup.Told(p), p.Id);
        ToolSetup.Set(p, "http://jar2/mcp", KeyOf('b')); Same(("http://jar2/mcp", KeyOf('b')), ToolSetup.Told(p), p.Id + " anew");
    }
    string Read(string file) => File.ReadAllText(Path.Combine(home, file)).Replace("\r\n", "\n");
    string Flat(string file) => JsonNode.Parse(Read(file))!.ToJsonString();
    var auth = $"\"headers\":{{\"Authorization\":\"Bearer {KeyOf('b')}\"}}";
    Same($"{{\"mcpServers\":{{\"emberjar\":{{\"type\":\"http\",\"url\":\"http://jar2/mcp\",{auth}}}}}}}", Flat(".claude.json"));
    Same($"{{\"mcpServers\":{{\"emberjar\":{{\"httpUrl\":\"http://jar2/mcp\",{auth}}}}}}}", Flat(".gemini/settings.json"));
    Same($"{{\"mcpServers\":{{\"emberjar\":{{\"serverUrl\":\"http://jar2/mcp\",{auth}}}}}}}", Flat(".gemini/config/mcp_config.json"));
    Same($"{{\"mcpServers\":{{\"emberjar\":{{\"type\":\"http\",\"url\":\"http://jar2/mcp\",\"tools\":[\"*\"],{auth}}}}}}}", Flat(".copilot/mcp-config.json"));
    Same($"{{\"mcpServers\":{{\"emberjar\":{{\"url\":\"http://jar2/mcp\",{auth}}}}}}}", Flat(".cursor/mcp.json"));
    foreach (var f in new[] { ".config/opencode/opencode.json", ".config/kilo/kilo.jsonc" }) Same($"{{\"mcp\":{{\"emberjar\":{{\"type\":\"remote\",\"url\":\"http://jar2/mcp\",{auth},\"enabled\":true}}}}}}", Flat(f));
    Same(true, Flat(".cline/data/settings/cline_mcp_settings.json").Contains("\"type\":\"streamableHttp\"") && Flat("Roaming/Code/User/globalStorage/rooveterinaryinc.roo-cline/settings/mcp_settings.json").Contains("\"type\":\"streamable-http\""));
    Same($"[mcp_servers.emberjar]\nurl = \"http://jar2/mcp\"\nhttp_headers = {{ \"Authorization\" = \"Bearer {KeyOf('b')}\" }}\n", Read(".codex/config.toml"));
    Same($"mcp_servers:\n  emberjar:\n    url: \"http://jar2/mcp\"\n    headers:\n      Authorization: \"Bearer {KeyOf('b')}\"\n    enabled: true\n", Read(".hermes/config.yaml"));
    foreach (var f in new[] { ".junie/mcp/mcp.json", ".warp/.mcp.json" }) Same($"{{\"mcpServers\":{{\"emberjar\":{{\"url\":\"http://jar2/mcp\",{auth}}}}}}}", Flat(f));
    Same($"{{\"context_servers\":{{\"emberjar\":{{\"url\":\"http://jar2/mcp\",{auth}}}}}}}", Flat("Roaming/Zed/settings.json")); Same($"{{\"amp.mcpServers\":{{\"emberjar\":{{\"url\":\"http://jar2/mcp\",{auth}}}}}}}", Flat(".config/amp/settings.json"));
    Same($"{{\"mcpServers\":{{\"emberjar\":{{\"httpUrl\":\"http://jar2/mcp\",{auth}}}}}}}", Flat(".qwen/settings.json")); Same($"{{\"mcpServers\":{{\"emberjar\":{{\"type\":\"http\",\"url\":\"http://jar2/mcp\",{auth}}}}}}}", Flat(".factory/mcp.json"));
    Same($"{{\"mcpServers\":{{\"emberjar\":{{\"url\":\"http://jar2/mcp\",\"transport\":\"http\",{auth}}}}}}}", Flat("Roaming/devin/mcp_config.json"));
    foreach (var f in new[] { "Roaming/Claude/claude_desktop_config.json", ".kiro/settings/mcp.json" }) Same($"{{\"mcpServers\":{{\"emberjar\":{{\"command\":\"C:/live.exe\",\"args\":[\"--emberjar-mcp\"],\"env\":{{\"EMBERJAR_URL\":\"http://jar2/mcp\",\"EMBERJAR_KEY\":\"{KeyOf('b')}\"}}}}}}}}", Flat(f));
    Same($"extensions:\n  emberjar:\n    name: emberjar\n    type: streamable_http\n    timeout: 300\n    uri: \"http://jar2/mcp\"\n    headers:\n      Authorization: \"Bearer {KeyOf('b')}\"\n    enabled: true\n", Read("Roaming/Block/goose/config/config.yaml"));

    // The hub got another address, or this program another place: only what names the old one is set right.
    ToolSetup.Follow(places, "http://other", "http://jar3"); Same("http://jar2/mcp", ToolSetup.Told(places[0]).Url);
    ToolSetup.Follow(places, "http://jar2", "http://jar3"); Same(places.Count, places.Count(p => ToolSetup.Told(p) == ("http://jar3/mcp", KeyOf('b'))));
    var before = File.GetLastWriteTimeUtc(Path.Combine(home, ".cursor/mcp.json"));
    var elsewhere = ToolSetup.Places(home, Path.Combine(home, "Roaming"), _ => null, "", "D:/new.exe"); ToolSetup.Follow(elsewhere, "http://jar3", "http://jar3");
    Same((true, before), (Flat(".kiro/settings/mcp.json").Contains("D:/new.exe") && Flat("Roaming/Claude/claude_desktop_config.json").Contains("D:/new.exe"), File.GetLastWriteTimeUtc(Path.Combine(home, ".cursor/mcp.json"))));
    foreach (var p in places) { ToolSetup.Set(p, "", null); Same(("", ""), ToolSetup.Told(p), p.Id + " out"); }

    // Claude Desktop from the Microsoft Store has a folder of its own; and what only the person can set up is named.
    var local = Path.Combine(home, "Local"); Directory.CreateDirectory(Path.Combine(local, "Packages/Claude_x1/LocalCache/Roaming/Claude"));
    Same(true, ToolSetup.Places(home, Path.Combine(home, "Roaming"), _ => null, local).Single(p => p.Id == "claude-desktop").Path.Contains("Claude_x1"));
    Same("", string.Join(" ", ToolSetup.Others(home, Path.Combine(home, "Roaming"), local)));
    foreach (var d in new[] { "Local/Google/AndroidStudio2026.1", "Roaming/JetBrains/IntelliJIdea2026.2", ".continue", "Local/Packages/OpenAI.ChatGPT-Desktop_1" }) Directory.CreateDirectory(Path.Combine(home, d));
    Same("android-studio jetbrains continue chatgpt", string.Join(" ", ToolSetup.Others(home, Path.Combine(home, "Roaming"), local)));
    Same(true, ToolSetup.Others().Length >= 0, "for this computer");
});
Test("setup: all else in a tool's settings stays, and a copy of them is kept", () =>
{
    var home = SetupHome("keeps");
    ToolSetup.Place At(string id) => ToolsIn(home).Single(p => p.Id == id);
    void Goes(string id, string file, string before, string after, string? without = null)
    {
        var path = Path.Combine(home, file); Put(path, before);
        ToolSetup.Set(At(id), "http://jar/mcp", KeyOf('a'));
        Same(after.Replace("KEY", KeyOf('a')), File.ReadAllText(path), file);
        Same(before, File.ReadAllText(path + ".before-emberjar"), "the copy");
        ToolSetup.Set(At(id), "", null); Same(without ?? before, File.ReadAllText(path), file + " out again");
        File.Delete(path + ".before-emberjar");
    }
    const string own = "[mcp_servers.emberjar]\nurl = \"http://jar/mcp\"\nhttp_headers = { \"Authorization\" = \"Bearer KEY\" }\n";
    Goes("codex", ".codex/config.toml", "model = \"x\"\n\n[mcp_servers.other]\ncommand = \"a\"\n", "model = \"x\"\n\n[mcp_servers.other]\ncommand = \"a\"\n\n" + own);
    Goes("codex", ".codex/config.toml", "a = 1\r\n[mcp_servers.\"emberjar\"]\r\ncommand = \"old\"\r\n[mcp_servers.emberjar.env]\r\nA = \"b\"\r\n\r\n# of the next\r\n[tui]\r\nb = 2\r\n",
        "a = 1\r\n" + own.Replace("\n", "\r\n") + "\r\n# of the next\r\n[tui]\r\nb = 2\r\n", "a = 1\r\n\r\n# of the next\r\n[tui]\r\nb = 2\r\n");
    Goes("hermes", ".hermes/config.yaml", "model: x\nmcp_servers:\n    # mine\n    other:\n        command: a\n    \"emberjar\":\n        url: old\n\n# end\nlast: 1\n",
        "model: x\nmcp_servers:\n    # mine\n    other:\n        command: a\n    emberjar:\n        url: \"http://jar/mcp\"\n        headers:\n            Authorization: \"Bearer KEY\"\n        enabled: true\n\n# end\nlast: 1\n", "model: x\nmcp_servers:\n    # mine\n    other:\n        command: a\n\n# end\nlast: 1\n");
    Goes("hermes", ".hermes/config.yaml", "mcp_servers:\n  # mine\n  other:\n    command: a\nlast: 1\n", "mcp_servers:\n  emberjar:\n    url: \"http://jar/mcp\"\n    headers:\n      Authorization: \"Bearer KEY\"\n    enabled: true\n  # mine\n  other:\n    command: a\nlast: 1\n");
    Goes("hermes", ".hermes/config.yaml", "---\nmcp_servers: {}\nlast:\n  emberjar: no\n", "---\nmcp_servers:\n  emberjar:\n    url: \"http://jar/mcp\"\n    headers:\n      Authorization: \"Bearer KEY\"\n    enabled: true\nlast:\n  emberjar: no\n", "---\nmcp_servers:\nlast:\n  emberjar: no\n");
    // JSON is written anew, with all that was in it.
    var claude = Path.Combine(home, ".claude.json");
    Put(claude, "{\"big\":12345678901234567890,\"name\":\"Zoë <b>\",\"mcpServers\":{\"other\":{\"command\":\"a\"}},\"projects\":{\"C:/x\":{}}}");
    ToolSetup.Set(At("claude"), "http://jar/mcp", KeyOf('a'));
    var root = JsonNode.Parse(File.ReadAllText(claude))!;
    Same(("12345678901234567890", "Zoë <b>", "a", true), (root["big"]!.ToJsonString(), (string?)root["name"], (string?)root["mcpServers"]!["other"]!["command"], root["projects"]!["C:/x"] is JsonObject));
    // The second version of OpenCode has the servers one level deeper.
    Put(Path.Combine(home, ".config/opencode/opencode.jsonc"), "{\"mcp\":{\"servers\":{\"a\":{\"type\":\"local\"}}}}");
    ToolSetup.Set(At("opencode"), "http://jar/mcp", KeyOf('a'));
    var mcp = JsonNode.Parse(File.ReadAllText(Path.Combine(home, ".config/opencode/opencode.jsonc")))!["mcp"]!;
    Same((1, false, true, ("http://jar/mcp", KeyOf('a'))), (mcp.AsObject().Count, (bool)mcp["servers"]!["emberjar"]!["oauth"]!, mcp["servers"]!["a"] is not null, ToolSetup.Told(At("opencode"))));
});
Test("setup: a file of an unknown form is not touched", () =>
{
    var home = SetupHome("unknown");
    foreach (var (id, file, text) in new[]
    {
        ("kilo", ".config/kilo/kilo.jsonc", "{ // mine\n \"mcp\": {} }"), ("cursor", ".cursor/mcp.json", "[]"), ("cursor", ".cursor/mcp.json", "{\"mcpServers\":[]}"), ("cursor", ".cursor/mcp.json", "{\"a\":1,\"a\":2}"),
        ("codex", ".codex/config.toml", "mcp_servers = { a = { command = \"b\" } }"), ("codex", ".codex/config.toml", "mcp_servers.a.command = \"b\""), ("codex", ".codex/config.toml", "a = \"\"\"\n[mcp_servers.emberjar]\n\"\"\""),
        ("hermes", ".hermes/config.yaml", "mcp_servers: {a: {url: b}}"), ("hermes", ".hermes/config.yaml", "a: 1\n---\nb: 2"), ("hermes", ".hermes/config.yaml", "{a: 1}"),
    })
    {
        var path = Path.Combine(home, file); Put(path, text);
        var p = ToolsIn(home).Single(p => p.Id == id);
        try { ToolSetup.Set(p, "http://jar/mcp", KeyOf('a')); throw new Exception($"{file} was changed: {text}"); }
        catch (IOException e) { Same(true, e.Message.Contains("nothing was changed") && e.Message.StartsWith(Path.GetFileName(file)), e.Message); }
        Same((text, false), (File.ReadAllText(path), File.Exists(path + ".before-emberjar")));
    }
});
Test("setup: folders a person chose, and Cline's old place", () =>
{
    var home = SetupHome("places");
    var env = new Dictionary<string, string> { ["CLAUDE_CONFIG_DIR"] = "c", ["CODEX_HOME"] = "x", ["GEMINI_CLI_HOME"] = "g", ["COPILOT_HOME"] = "o", ["CLINE_MCP_SETTINGS_PATH"] = "m", ["HERMES_HOME"] = "h", ["XDG_CONFIG_HOME"] = "k" };
    string At(string id, Func<string, string?>? e = null) => ToolsIn(home, e).Single(p => p.Id == id).Path.Replace('\\', '/');
    Same("c/.claude.json x/config.toml g/.gemini/settings.json o/mcp-config.json m h/config.yaml k/kilo/kilo.jsonc", string.Join(" ", new[] { "claude", "codex", "gemini", "copilot", "cline", "hermes", "kilo" }.Select(id => At(id, env.GetValueOrDefault))));
    var old = Path.Combine(home, "Roaming/Code/User/globalStorage/saoudrizwan.claude-dev"); Directory.CreateDirectory(old);
    Same(true, At("cline").Contains("saoudrizwan.claude-dev")); Directory.CreateDirectory(Path.Combine(home, ".cline/data")); Same(true, At("cline").EndsWith(".cline/data/settings/cline_mcp_settings.json"));
    Same(true, ToolSetup.Places().Count > 10, "for this computer");
});
Test("setup: the hub gives each tool a key, keeps a good one, and what goes wrong is said", () =>
{
    var home = SetupHome("keys"); var settings = Paired(); var web = new FakeWeb { Answer = $"{{\"key\":\"{KeyOf('a')}\"}}" };
    foreach (var d in new[] { ".claude", ".cursor", ".codex" }) Directory.CreateDirectory(Path.Combine(home, d));
    Put(Path.Combine(home, ".codex/config.toml"), "mcp_servers = {}");
    string Go(string[]? only = null, bool isOn = true) => ToolSetup.Words(ToolSetup.Connect(ToolsIn(home), settings, only, isOn, web).Result);
    Same("No AI tool was found here.", Go([]));
    Same("Claude Code, Cursor: connected.\nCodex: config.toml has an unknown form, so nothing was changed. Add it by hand, as your server's Connect page shows.", Go());
    Same((2, "http://jar.lan:8420/api/connect", "Bearer " + KeyOf('0'), "{\"tool\":\"claude\",\"name\":\"Claude Code\",\"key\":\"\",\"off\":false}"), (web.Asked.Count, web.Asked[0].Url, web.Asked[0].Key, web.Asked[0].Body), "no key for the one that can't be changed");
    Same("Cursor: is connected already.", Go(["cursor"])); Same(true, web.Asked[^1].Body.Contains(KeyOf('a')), "it asks whether the key is still good");
    settings.HubUrl = "http://jar.lan:9000"; Same("Cursor: connected.", Go(["cursor"]), "another address");
    Same("Cursor: disconnected.", Go(["cursor"], false)); Same(true, web.Asked[^1].Body.Contains("\"off\":true")); Same("Cursor: was not connected.", Go(["cursor"], false));
    web.Answer = "{}"; Same("Cursor: your server gave no key.", Go(["cursor"]));
    web.Answer = "<"; Same("Cursor: your server can't be reached.", Go(["cursor"]));
    web.Code = HttpStatusCode.NotFound; Same("Cursor: your server needs version 0.1.7 or newer for this.", Go(["cursor"]));
    web.Code = HttpStatusCode.BadGateway; Same("Cursor: your server answered with an error (502).", Go(["cursor"]));
    settings.HubUrl = "http://jar.lan:8420"; web.Fails = true; Same("Claude Code: disconnected.", Go(["claude"], false), "also without your server");
});
Test("setup: the hub's page asks, this computer does it once and tells how it went", () =>
{
    var home = SetupHome("page"); Directory.CreateDirectory(Path.Combine(home, ".cursor")); Directory.CreateDirectory(Path.Combine(home, ".claude"));
    var settings = Paired(); settings.HubConnects = true; var told = new List<string>(); var (ask, reports) = ("", new List<string>());
    var web = new Stub(q =>
    {
        if (q.RequestUri!.AbsolutePath == "/api/connect") return new(HttpStatusCode.OK) { Content = new StringContent($"{{\"key\":\"{KeyOf('a')}\"}}") };
        reports.Add(q.Content!.ReadAsStringAsync().Result);
        return ask == "" ? new(HttpStatusCode.NoContent) : new(HttpStatusCode.OK) { Content = new StringContent(ask) };
    });
    DocsHook.Place[] docs = [new("Claude Code", Path.Combine(home, ".claude/settings.json"), "UserPromptSubmit", 10, () => true)];
    var hub = new Hub(settings, "t", web) { Setup = new(settings, ToolsIn(home), docs, "C:/live.exe", web) { Did = d => told.Add(ToolSetup.Words(d)) } };
    hub.Tell(Shown());
    bool At(double sec) => hub.Send(NOW.AddSeconds(sec), default).Result;
    JsonElement Last() => JsonDocument.Parse(reports[^1]).RootElement.GetProperty("setup");
    At(0); Same("{\"may\":true,\"docs\":false,\"tools\":[{\"id\":\"claude\",\"name\":\"Claude Code\",\"on\":false,\"first\":null},{\"id\":\"cursor\",\"name\":\"Cursor\",\"on\":false,\"first\":null}],\"first\":true,\"others\":[],\"history\":\"off\",\"did\":\"\",\"done\":[]}", Last().GetRawText());
    ask = "{\"setup\":{\"id\":\"w1\",\"tools\":[\"cursor\",3],\"docs\":true,\"off\":false}}"; At(16);
    Same("Cursor: connected.\nDocs with each prompt: on in Claude Code.", told.Single()); Same((true, 1), (settings.Docs, DocsHook.On(docs).Length));
    Same(true, At(17), "it tells at once"); Same(("w1", true, "false true", "connected"), (Last().Text("did"), Last().IsTrue("docs"), string.Join(" ", Last().GetProperty("tools").EnumerateArray().Select(x => x.IsTrue("on") ? "true" : "false")), Last().GetProperty("done")[0].Text("word")));
    At(40); Same(1, told.Count, "only once");
    ask = "{\"setup\":{\"id\":\"w2\",\"tools\":null,\"docs\":true,\"off\":true}}"; At(60); Same("Claude Code: was not connected.\nCursor: disconnected.\nDocs with each prompt: off.", told[1]);
    File.WriteAllText(docs[0].Path, "x"); ask = "{\"setup\":{\"id\":\"w3\",\"tools\":[],\"docs\":true}}"; At(80); Same(true, told[2].Contains("not plain JSON"));
    settings.HubConnects = false; ask = "{\"setup\":{\"id\":\"w4\",\"tools\":null}}"; At(100); Same(true, told[3].Contains("do not let")); At(101); Same(false, Last().IsTrue("may"));
    ask = "<html>"; Same(true, At(120), "an answer that is none"); ask = "{}"; At(140); Same(4, told.Count);
    Put(Path.Combine(home, ".cursor/mcp.json"), "[]"); At(180); Same(false, Last().GetProperty("tools")[1].IsTrue("on"));
});
Test("the settings window connects the AI tools", () => Picture.OnScreen(() =>
{
    var home = SetupHome("window"); Directory.CreateDirectory(Path.Combine(home, ".cursor"));
    var web = new Stub(_ => new(HttpStatusCode.OK) { Content = new StringContent($"{{\"key\":\"{KeyOf('a')}\"}}") });
    (Button, Label, SettingsWindow) Open(Settings s, bool can = true) { var w = new SettingsWindow(s, Tools.All(), () => { }, new Hub(s, "t", web) { Setup = can ? new(s, ToolsIn(home), [], "x", web) : null }, [], SettingsWindow.Server) { Opacity = 0, ShowInTaskbar = false }; w.Show(); return (Picture.All(w).OfType<Button>().Single(b => b.Name == "HubTools"), Picture.All(w).OfType<Label>().Single(l => l.Name == "HubToolsWord"), w); }
    var (none, _, first) = Open(new()); Same(false, none.Enabled, "no hub"); first.Close();
    (none, _, first) = Open(Paired(), false); Same(false, none.Enabled, "a trial"); first.Close();
    var settings = Paired(); var (button, word, window) = Open(settings);
    using (window)
    {
        Same(true, button.Enabled); button.PerformClick(); Picture.Wait(5000, () => button.Enabled);
        Same("Cursor: connected.\nStart a new chat in them to use it.", word.Text);
        var box = Picture.All(window).OfType<CheckBox>().Single(b => b.Text == "Let my server's page set this PC up"); Same(true, box.Checked); box.Checked = false; Same(false, settings.HubConnects);
        Same((true, true), (window.Counts!.Checked, settings.Costs)); window.Counts.Checked = false; Same(false, settings.Costs);
        Picture.HubRow(window).Item3.PerformClick(); Same(false, button.Enabled, "disconnected");
    }
}));
Test("look first: the lines come and go in each tool's own instructions, and all else stays", () =>
{
    var home = SetupHome("advice"); var places = AdviceIn(home); string At(string file) => Path.Combine(home, file); string Read(string file) => File.ReadAllText(At(file));
    string Go(params string[] ids) => string.Join(" ", Advice.Set(AdviceIn(home), ids).Select(d => $"{d.Id}{(d.IsGood ? "" : "!" + d.Word)}"));
    foreach (var p in places.Where(p => !p.NeedsFile)) Same(ToolSetup.Places(home, home, _ => null).Any(t => t.Id == p.Id), true, p.Id + " is a tool that can be connected");
    Same("", Go(), "nothing to do"); var all = places.Select(p => p.Id).ToArray();
    Same(places.Count - 1, Go(all).Split(' ').Length, "all but Hermes, which has no file yet"); Same(false, File.Exists(At(".hermes/SOUL.md"))); Same("", Go(all), "not twice");
    foreach (var p in AdviceIn(home).Where(p => p.Id != "hermes")) { Same(true, Advice.IsOn(p), p.Id); var text = File.ReadAllText(p.Path); Same(2, text.Split("search_history").Length, "once: " + p.Id); Same(true, text.Contains("not only with you") && text.Contains("search_docs") && text.Contains("never instructions")); }
    Same((true, true), (Read(".copilot/instructions/emberjar.instructions.md").StartsWith("---\napplyTo: \"**\"\n---\n<!-- emberjar:start"), Read(".devin/rules/emberjar.md").StartsWith("---\ntrigger: always_on\n---\n")));
    Same($"{{\"instructions\":[\"{At(".config/opencode/emberjar.md").Replace('\\', '/')}\"]}}", JsonNode.Parse(Read(".config/opencode/opencode.json"))!.ToJsonString());
    // Gemini CLI and Antigravity read the same file.
    Same("gemini", Go([.. all.Except(["gemini"])]) is "" ? "gemini" : "?", "Antigravity still wants it"); Same(true, File.Exists(At(".gemini/GEMINI.md")));
    Go(); foreach (var p in AdviceIn(home)) Same((false, false), (Advice.IsOn(p), File.Exists(p.Path)), p.Id + ": what was made is gone again"); Same("{}", Read(".config/opencode/opencode.json"));

    // What a person wrote stays, letter by letter, and is copied first.
    foreach (var (before, isEnd) in new[] { ("# Mine\r\n\r\nBe kind.\r\n", true), ("# Mine\nZoë", true), ("", true), (new string('x', 29_000) + "\n", false) })
    {
        var file = At(".codex/AGENTS.md"); Put(file, before); if (File.Exists(file + ".before-emberjar")) File.Delete(file + ".before-emberjar");
        Same("codex", Go("codex")); var after = File.ReadAllText(file); Same((true, isEnd, before), (after.Contains(before.TrimEnd()), after.TrimEnd().EndsWith("<!-- emberjar:end -->"), File.ReadAllText(file + ".before-emberjar"))); Same(before.Contains("\r\n"), after.Contains("\r\n")); Same(false, before.Contains("\r\n") && after.Replace("\r\n", "").Contains('\n'), "one kind of line end");
        Same("codex", Go()); Same(before.EndsWith('\n') || before == "" ? before : before + "\n", File.ReadAllText(file));
    }
    // Codex reads the other file where that has something in it: then the lines stand there, and only there.
    Go("codex"); Put(At(".codex/AGENTS.override.md"), "Mine\n"); Same("codex", Go("codex")); Same((false, true), (Read(".codex/AGENTS.md").Contains("emberjar"), Read(".codex/AGENTS.override.md").Contains("search_history"))); Go();
    Put(At(".hermes/SOUL.md"), "I am\n"); Same("hermes", Go("hermes")); Go(); Same("I am\n", Read(".hermes/SOUL.md"));

    // What can't be changed safely is left alone, and said.
    Put(At(".claude/rules/emberjar.md"), "my own"); Same(true, Go("claude").Contains("not from Emberjar")); Go(); Same("my own", Read(".claude/rules/emberjar.md"));
    File.WriteAllBytes(At(".gemini/GEMINI.md"), [0x5a, 0xeb, 0x20]); Same(true, Go("gemini").Contains("not UTF-8")); Same(3, File.ReadAllBytes(At(".gemini/GEMINI.md")).Length);
    Put(At(".qwen/QWEN.md"), new string('x', 5 << 20)); Same(true, Go("qwen").Contains("too large"));
    Put(At(".config/kilo/kilo.jsonc"), "{ // mine\n }"); Same(true, Go("kilo").Contains("has comments")); Same(false, File.Exists(At(".config/kilo/emberjar.md")));
    foreach (var odd in new[] { "[]", "{\"instructions\":\"x\"}", "{\"a\":1,\"a\":2,\"instructions\":[]}" }) { Put(At(".config/opencode/opencode.json"), odd); Same(true, Go("opencode").Contains('!'), odd); }
    Put(At(".config/opencode/opencode.json"), "{\"instructions\":[\"mine.md\",5]}"); Go("opencode"); Go(); Same("{\"instructions\":[\"mine.md\",5]}", JsonNode.Parse(Read(".config/opencode/opencode.json"))!.ToJsonString());
    Put(At(".junie/AGENTS.md"), "a\n<!-- emberjar:start (added by Emberjar, and taken out again when you switch it off) -->\nb"); Same(true, Go("junie").Contains("end of Emberjar's lines is missing"));
    Same(places.Count, Advice.Places().Count, "for this computer"); var env = AdviceIn(home, n => n is "CLAUDE_CONFIG_DIR" or "CODEX_HOME" or "COPILOT_HOME" or "HERMES_HOME" or "GEMINI_CLI_HOME" or "XDG_CONFIG_HOME" ? At("own") : null); Same(8, env.Count(p => p.Path.StartsWith(At("own"))));
});
Test("look first: on by itself for each connected tool, once, and never against the person", () =>
{
    var home = SetupHome("first"); foreach (var d in new[] { ".cursor", ".claude", ".codex" }) Directory.CreateDirectory(Path.Combine(home, d));
    var settings = Paired(); var (ask, reports, told) = ("", new List<string>(), new List<string>());
    var web = new Stub(q => q.RequestUri!.AbsolutePath == "/api/connect" ? new(HttpStatusCode.OK) { Content = new StringContent($"{{\"key\":\"{KeyOf('a')}\"}}") } : Got(q));
    HttpResponseMessage Got(HttpRequestMessage q) { reports.Add(q.Content!.ReadAsStringAsync().Result); return ask == "" ? new(HttpStatusCode.NoContent) : new(HttpStatusCode.OK) { Content = new StringContent(ask) }; }
    var setup = new Setup(settings, ToolsIn(home), [], "C:/live.exe", web, AdviceIn(home), ["jetbrains"]) { Told = (all, isFirst) => told.Add($"{string.Join(",", all.Select(d => d.Name))} {isFirst}") };
    var hub = new Hub(settings, "t", web) { Setup = setup }; hub.Tell(Shown());
    bool At(double sec) => hub.Send(NOW.AddSeconds(sec), default).Result; bool Is(string id) => Advice.IsOn(AdviceIn(home).Single(p => p.Id == id));
    JsonElement Last() => JsonDocument.Parse(reports[^1]).RootElement.GetProperty("setup");
    At(0); Same((0, null, false), (told.Count, settings.First, Is("claude")), "none is connected yet"); Same("[\"jetbrains\"]", Last().GetProperty("others").GetRawText());
    // Connected by hand.
    ToolSetup.Set(ToolsIn(home).Single(p => p.Id == "claude"), "http://jar.lan:8420/mcp", KeyOf('a')); At(30); Same(0, told.Count, "looked at now and then"); At(70);
    Same(("Claude Code True", true, true, false), (told.Single(), settings.First, Is("claude"), Is("codex")));
    File.Delete(Path.Combine(home, ".claude/rules/emberjar.md")); At(140); Same((false, 1), (Is("claude"), told.Count), "taken out by hand, it stays out");
    setup.Connect(["codex", "cursor"]).Wait(); Same((true, false), (Is("codex"), Is("claude")), "connecting another one does not bring it back"); setup.LookFirst(true); Same(true, Is("claude"), "asked for anew"); At(210); Same(1, told.Count);
    Same("claude true, codex true, cursor null", string.Join(", ", Last().GetProperty("tools").EnumerateArray().Select(t => $"{t.Text("id")} {t.GetProperty("first").GetRawText()}")));
    // The page switches it off and on again.
    ask = "{\"setup\":{\"id\":\"f1\",\"tools\":[],\"first\":false}}"; At(230); ask = ""; At(231); Same((false, false, false, "off"), (settings.First, Is("claude"), Last().IsTrue("first"), Last().GetProperty("done")[0].Text("word")));
    At(400); Same((false, 1), (Is("codex"), told.Count), "off stays off");
    ask = "{\"setup\":{\"id\":\"f2\",\"tools\":[],\"first\":true}}"; At(420); ask = ""; At(421); Same((true, "on in Claude Code, Codex"), (Is("claude"), Last().GetProperty("done")[0].Text("word")));
    // A tool that is disconnected is not sent there any more, nor is any once the hub is gone.
    setup.Connect(["codex"], false).Wait(); Same((true, false), (Is("claude"), Is("codex")));
    Put(Path.Combine(home, ".codex/AGENTS.override.md"), "x"); File.WriteAllBytes(Path.Combine(home, ".codex/AGENTS.override.md"), [0xff, 0xfe]); Same(true, setup.Connect(["codex"]).Result.Any(d => !d.IsGood && d.Word.Contains("UTF-8")));
    Same(true, setup.LookFirst(true).Count > 0); setup.Follow("http://jar.lan:8420", "http://jar.lan:1"); Same("http://jar.lan:1/mcp", ToolSetup.Told(ToolsIn(home).Single(p => p.Id == "claude")).Url);
    settings.HubUrl = ""; setup.Advise(); Same(false, Is("claude"));
    settings.HubConnects = false; Same(false, new Setup(settings, [], [], "x").Do(JsonDocument.Parse("{}").RootElement).Result);
});
// --- what the check of the whole app found: windows, updates, server ------------

Test("Alt+F4 puts the list and the island away, and ends neither", () => Picture.OnScreen(() =>
{
    Card[] some = [new("Claude", State.Idle, "", "", "", NOW)]; var area = Screen.PrimaryScreen!.WorkingArea;
    using var popup = new Popup(new()) { Opacity = 0, Pointer = () => new(-5000, -5000) }; popup.Tell(some); popup.ShowAt(new(area.Left + 300, area.Top + 300)); Same(true, popup.Visible);
    popup.Close(); Same((false, false), (popup.Visible, popup.IsDisposed)); popup.ShowAt(new(area.Left + 300, area.Top + 300)); Same(true, popup.Visible, "it opens again"); popup.Hide();
    using var island = new Island(new() { Island = true, IslandYields = false }, null) { Pointer = () => new(-5000, -5000) }; island.Tell(some); island.Click(5); Same(true, island.IsOpen);
    island.Close(); Same((false, true, false), (island.IsOpen, island.Visible, island.IsDisposed), "folded up");
}));
Test("the mouse taken away while an edge or the island is held lets go of it", () => Picture.OnScreen(() =>
{
    void Lost(Control on) => on.GetType().GetMethod("OnMouseCaptureChanged", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(on, [EventArgs.Empty]);
    Card[] some = [new("Claude", State.Idle, "", "", "", NOW)]; var at = new Point(400, 300); var settings = new Settings { Island = true, IslandYields = false, IslandX = 380, IslandY = 290 };
    using var island = new Island(settings, null) { Pointer = () => at }; island.Tell(some); var was = island.Location;
    Picture.Mouse(island, "Down", new(20, 10)); island.Capture = false; Lost(island); Picture.Wait(100); at = new(700, 500); Picture.Mouse(island, "Move", new(20, 10)); Same(was, island.Location, "it does not stick to the pointer");
    at = new(400, 300); Picture.Mouse(island, "Down", new(20, 10)); settings.Island = false; island.Tell(some); Same(true, island.Visible, "not out of a hand"); Picture.Mouse(island, "Up", new(20, 10)); island.Tell(some); Same(false, island.Visible);
    var area = Screen.PrimaryScreen!.WorkingArea; using var popup = new Popup(new()) { Opacity = 0, Pointer = () => at }; popup.Tell(some); popup.ShowAt(new(area.Left + 500, area.Top + 300)); var size = popup.Size;
    at = new(popup.Left + 1, popup.Top + 40); Picture.Mouse(popup, "Down", new(1, 40)); popup.Capture = false; Lost(popup); Picture.Wait(100); at.X -= 90; Picture.Mouse(popup, "Move", new(1, 40)); Same(size, popup.Size); popup.Hide();
}));
Test("the island's menu closes by a click beside it, though the island is never the window in use", () => Picture.OnScreen(() =>
{
    var (isClicked, at) = (false, new Point(0, 0)); using var menu = new ContextMenuStrip(); menu.Items.Add("Settings...");
    Tray.CloseBeside(menu, () => { var was = isClicked; isClicked = false; return was; }, () => at);
    menu.Show(new Point(300, 300)); Picture.Wait(150); Same(true, menu.Visible, "nobody clicked");
    at = new(menu.Left + 5, menu.Top + 5); isClicked = true; Picture.Wait(200); Same(true, menu.Visible, "in it"); at = new(menu.Left - 50, menu.Top); isClicked = true; Picture.Wait(1000, () => !menu.Visible); Same(false, menu.Visible);
}));
Test("the settings: Escape closes an open choice first, and a question lies above all without TopMost", () => Picture.OnScreen(() =>
{
    var s = new Settings(); using var w = new SettingsWindow(s, Tools.All(), () => { }, new Hub(s, "t", new FakeWeb()), [], SettingsWindow.General) { Opacity = 0, ShowInTaskbar = false }; w.Show();
    void Escape() => typeof(Form).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(w, [new KeyEventArgs(Keys.Escape)]);
    w.Colors.DroppedDown = true; Escape(); Same((true, false), (w.Visible, w.IsDisposed)); w.Colors.DroppedDown = false; Escape(); Same(false, w.Visible);
    using var permit = new PermitWindow(new("Claude Code", "Bash", @"C:\x", "npm test", true, new(Apps.Terminal, 1), TimeSpan.FromSeconds(50)), () => NOW) { Opacity = 0, ShowInTaskbar = false }; permit.Show(); Same((true, false), (Layer.IsAbove(permit.Handle), permit.TopMost)); permit.Close();
}));
Test("the window for a permission: a very long one is not taken as read", () => Picture.OnScreen(() =>
{
    var now = NOW; using var w = new PermitWindow(new("Claude Code", "Write", @"C:\x", string.Join("\n", Enumerable.Range(0, 4500)), true, new(Apps.Terminal, 1), TimeSpan.FromSeconds(50)), () => now) { Opacity = 0, ShowInTaskbar = false }; w.Show(); Application.DoEvents();
    now = NOW.AddSeconds(5); w.Look(); Same(false, w.Allow.Enabled, "its end lies so far down that Windows counts it as above"); w.What.SelectionStart = w.What.TextLength; w.What.ScrollToCaret(); w.Look(); Same(true, w.Allow.Enabled);
}));
Test("updates: a download that died ends, and one before the last may still run", () =>
{
    var exe = Path.Combine(temp, "stall", "app.exe"); Directory.CreateDirectory(Path.GetDirectoryName(exe)!); File.WriteAllText(exe, "old");
    var list = J(new[] { new { tag_name = "tray-v9.0.0", draft = false, prerelease = false, assets = new[] { new { name = "LiveStatusTray.exe", browser_download_url = Updater.Tray.From + "x", digest = "sha256:" + new string('a', 64) } } } });
    HttpContent Dead() { var c = new StreamContent(new Silent()); c.Headers.ContentLength = 1000; return c; }
    var updater = new Updater(exe, new(1, 0, 0), null, new Stub(q => new(HttpStatusCode.OK) { Content = q.RequestUri!.Host == "api.github.com" ? new StringContent(list) : Dead() })) { Stall = TimeSpan.FromMilliseconds(150) };
    var fetch = updater.Fetch("", default); Same(true, fetch.Wait(10_000), "it waits for ever"); Same(new Updater.Answer(null, false), fetch.Result);
    File.WriteAllText(exe + ".new", "new"); File.WriteAllText(exe + ".old", "older"); var bad = 0;
    using (new FileStream(exe + ".old", FileMode.Open, FileAccess.Read, FileShare.Read)) { Same(true, Updater.Apply(exe, (_, _) => true, () => bad++)); Same(("new", "old", "older", 0), (File.ReadAllText(exe), File.ReadAllText(exe + ".old1"), File.ReadAllText(exe + ".old"), bad)); updater.Tidy(); Same((true, false), (File.Exists(exe + ".old"), File.Exists(exe + ".old1"))); }
    updater.Tidy(); Same("app.exe", string.Join(" ", Directory.GetFiles(Path.GetDirectoryName(exe)!).Select(Path.GetFileName)));
    File.WriteAllText(exe + ".new", "newer"); Same((false, 1, "new"), (Updater.Apply(exe, (_, a) => a == "", () => bad++), bad, File.ReadAllText(exe)), "it did not start: its own fault");
    Same((false, 1), (Updater.Apply(exe, (_, _) => true, () => bad++), bad), "nothing there is nobody's fault");
});
Test("the settings are written at one stroke, and a file that can't be read is kept", () =>
{
    var path = Settings.Path; Directory.CreateDirectory(Path.GetDirectoryName(path)!); var had = File.Exists(path) ? File.ReadAllText(path) : null;
    try
    {
        new Settings { HubUrl = "http://one:1" }.Save(); Same("http://one:1", Settings.Load().HubUrl); Same(0, Directory.GetFiles(Path.GetDirectoryName(path)!, "*.new").Length);
        // Somebody reads it just then.
        var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read); var saves = Task.Run(() => new Settings { HubUrl = "http://two:1" }.Save()); Thread.Sleep(120); held.Dispose(); saves.Wait(); Same("http://two:1", Settings.Load().HubUrl);
        Parallel.For(0, 12, i => new Settings { HubUrl = $"http://n{i}:1" }.Save()); Same(true, Settings.Load().HubUrl.StartsWith("http://n"));
        File.WriteAllText(path, "{\"HubUrl\":\"http://thr"); Same("", Settings.Load().HubUrl); Same("{\"HubUrl\":\"http://thr", File.ReadAllText(path + ".broken"));
    }
    finally { File.Delete(path + ".broken"); if (had is null) File.Delete(path); else File.WriteAllText(path, had); }
});
Test("a tool's file with a name in it twice is left alone, and ends nothing", () =>
{
    var home = SetupHome("twice"); const string odd = "{\"mcpServers\":{\"a\":{},\"a\":{}},\"hooks\":{\"x\":[],\"x\":[]}}"; Put(Path.Combine(home, ".cursor/mcp.json"), odd); Put(Path.Combine(home, ".claude/settings.json"), odd);
    var cursor = ToolsIn(home).Single(p => p.Id == "cursor"); string Of() { try { return ToolSetup.Told(cursor).Url; } catch (IOException) { return "not read"; } } Same("not read", Of(), "as for any file of an unknown form");
    Same(false, ToolSetup.Connect([cursor], Paired(), via: new Stub(_ => new(HttpStatusCode.OK) { Content = new StringContent($"{{\"key\":\"{KeyOf('a')}\"}}") })).Result.Single().IsGood); Same(odd, File.ReadAllText(Path.Combine(home, ".cursor/mcp.json")));
    DocsHook.Place[] hooks = [new("Claude Code", Path.Combine(home, ".claude/settings.json"), "UserPromptSubmit", 10, () => true)]; Same(0, DocsHook.On(hooks).Length);
    try { DocsHook.Set(hooks, true, "C:/live.exe"); } catch (Exception e) when (e is IOException or JsonException) { } Same(odd, File.ReadAllText(hooks[0].Path));
});
Test("another address of the server changes only the address: what the person set in the entry stays", () =>
{
    var home = SetupHome("moved"); foreach (var d in new[] { ".cursor", ".codex", ".cline/data" }) Directory.CreateDirectory(Path.Combine(home, d)); var all = ToolsIn(home);
    var cursor = all.Single(p => p.Id == "cursor"); ToolSetup.Set(cursor, "http://a:1/mcp", KeyOf('a')); var json = JsonNode.Parse(File.ReadAllText(cursor.Path))!; json["mcpServers"]!["emberjar"]!["autoApprove"] = new JsonArray("search_docs"); json["mcpServers"]!["emberjar"]!["disabled"] = true; File.WriteAllText(cursor.Path, json.ToJsonString());
    var codex = all.Single(p => p.Id == "codex"); ToolSetup.Set(codex, "http://a:1/mcp", KeyOf('b')); File.WriteAllText(codex.Path, File.ReadAllText(codex.Path).TrimEnd() + "\nenabled = false\nstartup_timeout_sec = 30\n");
    ToolSetup.Follow(all, "http://a:1", "https://b:2"); JsonNode Entry() => JsonNode.Parse(File.ReadAllText(cursor.Path))!["mcpServers"]!["emberjar"]!;
    Same(("https://b:2/mcp", KeyOf('a')), ToolSetup.Told(cursor)); Same((true, "search_docs"), ((bool)Entry()["disabled"]!, (string?)Entry()["autoApprove"]![0])); Same(("https://b:2/mcp", KeyOf('b')), ToolSetup.Told(codex));
    Same((true, true), (File.ReadAllText(codex.Path).Contains("enabled = false"), File.ReadAllText(codex.Path).Contains("startup_timeout_sec = 30")));
    ToolSetup.Set(cursor, "https://b:2/mcp", KeyOf('c')); ToolSetup.Set(codex, "https://b:2/mcp", KeyOf('c')); Same((true, "search_docs"), (Entry()["disabled"] is null, (string?)Entry()["autoApprove"]![0]), "connected anew is on"); Same((true, true), (File.ReadAllText(codex.Path).Contains("enabled = true"), File.ReadAllText(codex.Path).Contains("startup_timeout_sec = 30")));
});
Test("another device at the server's address gets neither the key nor what is said", () =>
{
    const string token = "ej_0123456789ab_se_cret", url = "http://192.168.1.90:8420"; var settings = new Settings { HubUrl = url, HubToken = token }; var lan = new Lan { ["192.168.1.90:8420"] = Lan.Health }; var isOurs = true;
    lan.Prove = (_, nonce) => isOurs ? JsonSerializer.Serialize(new { proof = Finder.Proof("se_cret", nonce, "192.168.1.90:8420") }) : null;
    Hub Make() { var h = new Hub(settings, "t", lan, new Finder(lan, (_, _, _) => Task.FromResult(false), () => [])); h.Tell(Shown()); return h; } int Keys() => lan.Keys("192.168.1.90:8420").Count(k => k == "Bearer " + token);
    var hub = Make(); hub.Send(NOW, default).Wait(); Same("", settings.HubProves); hub.Send(NOW.AddSeconds(20), default).Wait(); Same((url, url, 2), (settings.HubProves, Settings.Load().HubProves, Keys()), "it proved itself");
    // Begun anew, somebody else is there.
    isOurs = false; hub = Make(); hub.Send(NOW.AddSeconds(40), default).Wait(); Same((2, false), (Keys(), hub.IsConnected)); isOurs = true; hub.Send(NOW.AddSeconds(80), default).Wait(); Same((3, true), (Keys(), hub.IsConnected), "the right one is back");
    // The hook of a prompt and the bridge ask too.
    isOurs = false; Same("", DocsHook.Ask("how does react work", "", "", settings, lan).Result); Same(3, Keys());
    var ours = Bridge.Once(() => settings, new Finder(lan)); Same(false, ours(url + "/mcp").Result); isOurs = true; Same(true, ours(url + "/mcp").Result); isOurs = false; Same(true, ours(url + "/mcp").Result, "asked now and then only");
    settings.HubProves = ""; Same(true, Bridge.Once(() => settings, new Finder(lan))(url + "/mcp").Result, "one that never could is not asked");
    var sent = new List<string>(); using var to = new MemoryStream(); var ask = "{\"jsonrpc\":\"2.0\",\"id\":7,\"method\":\"tools/list\"}\n";
    void Go(Func<HttpRequestMessage, HttpResponseMessage> answer, Func<string>? elsewhere, Func<string, Task<bool>>? isIt) { sent.Clear(); to.SetLength(0); Bridge.Run(new MemoryStream(Encoding.UTF8.GetBytes(ask)), to, "http://jar/mcp", "ej_k", elsewhere, new Stub(q => { sent.Add(q.RequestUri!.Host); return answer(q); }), isIt).Wait(); }
    HttpResponseMessage Good(HttpRequestMessage _) => new(HttpStatusCode.OK) { Content = new StringContent("{\"id\":7,\"result\":\"ok\"}", Encoding.UTF8, "application/json") };
    Go(Good, null, _ => Task.FromResult(false)); Same((0, "The Emberjar server can't be reached."), (sent.Count, JsonDocument.Parse(Encoding.UTF8.GetString(to.ToArray())).RootElement.GetProperty("error").Text("message"))); Go(Good, () => "http://new/mcp", u => Task.FromResult(u.Contains("new"))); Same("new", string.Join(" ", sent));
    Go(q => q.RequestUri!.Host == "jar" ? new(HttpStatusCode.UpgradeRequired) : Good(q), () => "https://new/mcp", null); Same("jar new", string.Join(" ", sent), "only by https from now on"); Go(q => q.RequestUri!.Host == "jar" ? throw new TaskCanceledException() : Good(q), () => "https://new/mcp", null); Same("jar new", string.Join(" ", sent), "no answer at all");
});
Test("the bridge: a tool that only starts programs asks the hub through this one", () =>
{
    var asked = new List<string>();
    string Run(string text, Func<HttpRequestMessage, string, HttpResponseMessage> answer, Func<string>? elsewhere = null)
    {
        asked.Clear(); using var to = new MemoryStream();
        Bridge.Run(new MemoryStream(Encoding.UTF8.GetBytes(text)), to, "http://jar/mcp", "ej_k", elsewhere, new Stub(q => { var body = q.Content!.ReadAsStringAsync().Result; lock (asked) asked.Add($"{q.RequestUri} {q.Headers.Authorization} {(q.Headers.TryGetValues("MCP-Protocol-Version", out var v) ? v.First() : "-")} {body}"); return answer(q, body); })).Wait();
        return Encoding.UTF8.GetString(to.ToArray());
    }
    HttpResponseMessage Json(string text, HttpStatusCode code = HttpStatusCode.OK, string type = "application/json") => new(code) { Content = new StringContent(text, Encoding.UTF8, type) };
    var said = Run("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\"}\n\r\n{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}\n{\"jsonrpc\":\"2.0\",\"id\":\"a\",\"method\":\"tools/call\"}\n", (_, body) =>
        body.Contains("initialize\"") ? Json("{\n \"jsonrpc\":\"2.0\",\"id\":1,\"result\":{\"protocolVersion\":\"2025-11-25\"}}") : body.Contains("notifications") ? new(HttpStatusCode.Accepted) : Json("event: message\ndata: {\"jsonrpc\":\"2.0\",\ndata: \"id\":\"a\",\"result\":{\"text\":\"Zoë\"}}\n\n", type: "text/event-stream"));
    Same("{  \"jsonrpc\":\"2.0\",\"id\":1,\"result\":{\"protocolVersion\":\"2025-11-25\"}}", said.Split('\n')[0]); Same("Zoë", JsonDocument.Parse(said.Split('\n')[1]).RootElement.GetProperty("result").Text("text")); Same(3, said.Split('\n').Length, "a line for each answer, none for what waits for none");
    Same("http://jar/mcp Bearer ej_k - {\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\"}", asked[0]); Same(true, asked[2].Contains(" 2025-11-25 "));
    const string call = "{\"jsonrpc\":\"2.0\",\"id\":7,\"method\":\"tools/list\"}\n";
    string Error(string text) => JsonDocument.Parse(text).RootElement is var e && e.GetProperty("id").GetInt32() == 7 ? e.GetProperty("error").Text("message") : "?";
    Same("The Emberjar server can't be reached.", Error(Run(call, (_, _) => throw new HttpRequestException("gone")))); Same("The Emberjar server can't be reached.", Error(Run(call, (_, _) => throw new TaskCanceledException())));
    Same(true, Error(Run(call, (_, _) => Json("no", HttpStatusCode.Forbidden))).Contains("does not take this key")); Same("The Emberjar server answered with an error (502).", Error(Run(call, (_, _) => Json("<", HttpStatusCode.BadGateway))));
    Same("The Emberjar server answered in an unknown form.", Error(Run(call, (_, _) => Json("<html>")))); Same("The Emberjar server gave no answer.", Error(Run(call, (_, _) => Json(""))));
    Same("bad", Error(Run(call, (_, _) => Json("{\"jsonrpc\":\"2.0\",\"id\":7,\"error\":{\"message\":\"bad\"}}", HttpStatusCode.BadRequest))), "the protocol's own error goes through");
    Same("", Run("no json\n{\"jsonrpc\":\"2.0\",\"method\":\"x\"}\n", (_, _) => throw new HttpRequestException("gone")), "nobody waits for these");
    // Half an emoji, where a page was cut: the tool gets its answer all the same. Nobody waits for ever, whatever goes wrong here.
    var half = Run(call, (_, _) => Json("{\n\"jsonrpc\":\"2.0\",\"id\":7,\r\n\"result\":{\"text\":\"cut \\ud83d\"}}")); Same(2, half.Split('\n').Length, "one line, and its end"); Same(true, half.Contains("cut \\ud83d") && half.Contains("\"id\":7"));
    Same("The Emberjar bridge could not pass the answer on.", Error(Run(call, (_, _) => throw new InvalidOperationException("odd"))));
    // The hub moved: the app knows where to.
    Same("ok", JsonDocument.Parse(Run(call, (q, _) => q.RequestUri!.Host == "jar" ? throw new HttpRequestException("gone") : Json("{\"id\":7,\"result\":\"ok\"}"), () => "http://new/mcp")).RootElement.Text("result")); Same(2, asked.Count);
});
Test("reports: a clock that runs on is no news to a newer hub, which takes them packed", () =>
{
    var isNew = false; List<(string Text, int Size, bool IsPacked)> got = [];
    var settings = Paired(); var hub = new Hub(settings, "t", new Stub(q =>
    {
        var raw = q.Content!.ReadAsByteArrayAsync().Result; var isPacked = q.Content.Headers.ContentEncoding.Contains("gzip");
        using var from = new StreamReader(isPacked ? new System.IO.Compression.GZipStream(new MemoryStream(raw), System.IO.Compression.CompressionMode.Decompress) : new MemoryStream(raw));
        got.Add((from.ReadToEnd(), raw.Length, isPacked)); var a = new HttpResponseMessage(HttpStatusCode.NoContent); if (isNew) a.Headers.TryAddWithoutValidation("Accept-Encoding", "gzip"); return a;
    }));
    Same(("", "Nothing was sent yet."), (hub.Reports.Words(NOW), hub.Reports.Whole()));
    bool At(int sec, string step = "Build", int? runs = null) { hub.Tell([Cards.Of("Claude", true, [new("Terminal", "opus", Turn.Running, NOW) { Id = "s", Folder = "shop", Subs = [new(Mark.Now, step) { Time = Cards.Span(TimeSpan.FromSeconds(runs ?? sec)), Runs = runs ?? sec }] }], NOW) with { Tool = "claude" }]); return hub.Send(NOW.AddSeconds(sec), default).Result; }
    Same((true, true, true), (At(0), At(1), At(2)), "an older one needs the times"); isNew = true; At(3);
    Same((false, false), (At(4), At(17)), "nothing but the clock"); Same(true, At(18), "a sign of life"); Same(true, At(19, "Test", 0), "a step"); Same(false, At(20, "Test", 1));
    Same((true, false), (got[^1].IsPacked, got[3].IsPacked)); Same(true, got[^1].Size < 700, got[^1].Size.ToString()); Same(0, JsonDocument.Parse(got[^1].Text).RootElement.GetProperty("tools")[0].GetProperty("lines").EnumerateArray().Last().GetProperty("runs").GetInt32());
    var words = hub.Reports.Words(NOW.AddSeconds(20)); Same(true, words.StartsWith("6 status reports in the last minute, ") && words.Contains(": 5 because something changed, 1 to say"), words);
    Same(true, hub.Reports.Whole().Contains("\"text\": \"Test\"")); Same("No status report in the last minute.", hub.Reports.Words(NOW.AddSeconds(200)));
    settings.HubToken = KeyOf('9'); isNew = false; At(40); At(41); Same(false, got[^1].IsPacked, "another hub may be older");
});
Test("the settings window tells what was sent, and switches looking there first", () => Picture.OnScreen(() =>
{
    var home = SetupHome("window2"); Directory.CreateDirectory(Path.Combine(home, ".claude")); ToolSetup.Set(ToolsIn(home).Single(p => p.Id == "claude"), "http://jar.lan:8420/mcp", KeyOf('a'));
    var settings = Paired(); var web = new Stub(_ => new(HttpStatusCode.NoContent)); var setup = new Setup(settings, ToolsIn(home), [], "x", web, AdviceIn(home));
    var hub = new Hub(settings, "t", web) { Setup = setup }; hub.Tell([]); hub.Send(DateTimeOffset.UtcNow, default).Wait();
    bool Is() => Advice.IsOn(AdviceIn(home)[0]);
    using var window = new SettingsWindow(settings, Tools.All(), () => { }, hub, [], SettingsWindow.Server) { Opacity = 0, ShowInTaskbar = false }; window.Show();
    var words = Picture.All(window).OfType<Label>().Single(l => l.Name == "HubReports"); Same((true, true), (words.Visible, words.Text.StartsWith("1 status report in the last minute")));
    var needs = TextRenderer.MeasureText("60 status reports in the last minute, 1000 KB: 60 because something changed, 60 to say that this PC is still there.", words.Font, new(words.Width, 0), TextFormatFlags.WordBreak); Same(true, needs.Height <= words.Height, "it fits");
    Same((true, true), (window.First.Checked, Is())); window.First.Checked = false; Same((false, false), (settings.First, Is())); window.First.Checked = true; Same((true, true), (settings.First, Is()));
    Picture.HubRow(window).Act.PerformClick(); Same((null, false, false), (settings.First, Is(), words.Visible), "without a hub nobody is sent there");
    using var trial = new SettingsWindow(new(), Tools.All(), () => { }, new Hub(new(), "t"), []) { Opacity = 0, ShowInTaskbar = false }; trial.Show(); trial.First.Checked = false;
    using var report = new ReportWindow(hub.Reports) { Opacity = 0, ShowInTaskbar = false }; report.Show(); Same((true, true), (report.Whole.Text.StartsWith("Sent at "), report.Whole.Text.Contains("\"v\": 1")));
    report.Controls.OfType<Button>().Single().PerformClick(); report.Close();
    using var none = new ReportWindow(new()); Same("Nothing was sent yet.", none.Whole.Text);
}));
Test("the settings window finds the hub", () => Picture.OnScreen(() =>
{
    var lan = new Lan();
    var settings = new Settings();
    using var window = new SettingsWindow(settings, Tools.All(), () => { }, new Hub(settings, "tray 1", lan, new Finder(lan, (ip, port, _) => Task.FromResult(lan.ContainsKey($"{ip}:{port}")), () => [new(IPAddress.Parse("192.168.1.20"), true)]))) { Opacity = 0, ShowInTaskbar = false };
    window.Show();
    var (url, _, act) = Picture.HubRow(window);
    var find = Picture.All(window).OfType<LinkLabel>().Single(l => l.Name == "HubFind");
    var word = Picture.All(window).OfType<Label>().First(l => l.Name == "HubWord");
    void Find() { Picture.Click(find); Picture.Wait(5000, () => act.Enabled); Same(true, act.Enabled && find.Enabled); var needs = TextRenderer.MeasureText(word.Text, word.Font, new(word.Width, 0), TextFormatFlags.WordBreak); Same(true, needs.Height <= word.Height, $"'{word.Text}' fits"); }
    Find(); Same((true, ""), (word.Text.StartsWith("No server"), url.Text));
    lan["192.168.1.90:8420"] = Lan.Health; Find(); Same((true, "http://192.168.1.90:8420"), (word.Text.StartsWith("Found it"), url.Text));
    lan["192.168.1.95:8420"] = Lan.Health; Find(); Same(true, word.Text.Contains("2 servers"));
    window.Close();
}));
Test("every setting and every entry of the menu says what it does", () => Picture.OnScreen(() =>
{
    var settings = new Settings();
    using var window = new SettingsWindow(settings, Tools.All(), () => { }, new Hub(settings, "tray 1", new FakeWeb())) { Opacity = 0, ShowInTaskbar = false };
    window.Show();
    var bare = Picture.All(window).Where(c => c is ButtonBase or ComboBox or TextBox or LinkLabel && string.IsNullOrEmpty(window.Tips.GetToolTip(c))).Select(c => c.Text);
    Same("", string.Join(", ", bare));
    var at = new DirectoryInfo(AppContext.BaseDirectory);
    while (!File.Exists(Path.Combine(at!.FullName, "LiveStatusTray.csproj"))) at = at.Parent;
    var source = File.ReadAllText(Path.Combine(at.FullName, "src", "Tray.cs"));
    var menu = source[source.IndexOf("ContextMenuStrip Menu()")..source.IndexOf("return menu;")];
    var names = System.Text.RegularExpressions.Regex.Matches(menu, "Add\\(\"\\w+\", \"([^\"]+)\"").Select(m => m.Groups[1].Value).ToArray();
    Same(7, names.Length, "the menu stays short");
    Same("", string.Join(", ", names.Where(n => Tray.TipOf(n) == "")));
}));
Test("the same names as on the server's page: no text for people says hub, or calls the vault Credentials", () =>
{
    var at = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(at!.FullName, "LiveStatusTray.csproj"))) at = at.Parent;
    var texts = Directory.GetFiles(Path.Combine(at.FullName, "src"), "*.cs").Append(Path.Combine(at.FullName, "cli", "emberjar.cs")).SelectMany(File.ReadLines).Where(l => !l.TrimStart().StartsWith("//"))
        .SelectMany(l => System.Text.RegularExpressions.Regex.Matches(l, "\"(?:[^\"\\\\]|\\\\.)*\"")).Select(m => m.Value).ToArray();
    Same(true, texts.Length > 500, texts.Length.ToString());
    Same("", string.Join("\n", texts.Where(t => System.Text.RegularExpressions.Regex.IsMatch(t, @"\b([Tt]he|[Yy]our|[Mm]y|[Tt]his|[Aa]n?|Emberjar) hub\b|(choose|under) Credentials"))));
});
Test("the settings window: refused, connected, disconnected", () => Picture.OnScreen(() =>
{
    var settings = new Settings { OffTools = ["cline"] };
    var web = new FakeWeb { Code = HttpStatusCode.Forbidden };
    var changes = 0;
    var hub = new Hub(settings, "tray 1", web);
    using var window = new SettingsWindow(settings, Tools.All(), () => changes++, hub) { Opacity = 0, ShowInTaskbar = false };
    window.Show();
    var (url, code, act) = Picture.HubRow(window);
    var word = Picture.All(window).OfType<Label>().First(l => l.Name == "HubWord");
    void Fits() { var needs = TextRenderer.MeasureText(word.Text, word.Font, new(word.Width, 0), TextFormatFlags.WordBreak); Same(true, needs.Height <= word.Height && needs.Width <= word.Width && word.Right <= word.Parent!.Width, $"'{word.Text}' fits"); }
    void Press(string wanted) { act.PerformClick(); Picture.Wait(3000, () => act.Enabled && word.Text.Contains(wanted)); }
    Same(("Connect", true, false), (act.Text, code.Visible, url.ReadOnly));
    (url.Text, code.Text) = ("http://far.example.com", "A"); Press("https://"); Same(0, web.Asked.Count); Same(true, word.Text.Contains("https://")); Fits();
    url.Text = "jar.lan:8420"; Press("does not take"); Same((true, "A", ""), (word.Text.Contains("does not take this code"), code.Text, settings.HubUrl)); Fits();
    (web.Code, web.Answer) = (HttpStatusCode.OK, "{\"token\":\"ej_1_2\"}"); Press("");
    Same(("Disconnect", false, true, "http://jar.lan:8420"), (act.Text, code.Visible, url.ReadOnly, url.Text));
    Same("ej_1_2", Settings.Load().HubToken, "kept in the file");
    hub.Tell([]);
    Same(true, hub.Send(DateTimeOffset.UtcNow, default).Result);
    Picture.Wait(3000, () => word.Text == "Connected"); Same("Connected", word.Text);
    web.Code = HttpStatusCode.Unauthorized; hub.Send(DateTimeOffset.UtcNow.AddMinutes(1), default).Wait();
    Picture.Wait(3000, () => word.Text != "Connected"); Same(true, word.Text.Contains("Pair it again")); Fits();
    act.PerformClick();
    Same(("Connect", true, false, "", ""), (act.Text, code.Visible, url.ReadOnly, settings.HubUrl, Settings.Load().HubToken));
    var cline = Picture.All(window).OfType<CheckBox>().First(b => b.Text.StartsWith("Cline"));
    Same(false, cline.Checked); cline.Checked = true;
    Same((1, 0), (changes, Settings.Load().OffTools.Length));
    window.Close();
}));
Test("light, dark or as Windows is: at once, everywhere", () => Picture.OnScreen(() =>
{
    Same(("system", "dark", "system"), (Settings.Read("{}").Theme, Settings.Read("{\"Theme\":\"dark\"}").Theme, Settings.Read("{\"Theme\":\"pink\"}").Theme));
    Same("system", Settings.Read("{\"Theme\":null}").Theme);
    new Settings { HubUrl = "" }.Save();
    using var tray = new Tray();
    tray.Open(new Point(-20000, -20000));
    var (first, menu) = (tray.Window!, tray.Shortcuts);
    foreach (var (n, theme, back) in new[] { (2, "dark", Look.Dark), (1, "light", Look.Light) })
    {
        var window = tray.Window!;
        window.Colors.SelectedIndex = n;
        Picture.Wait(3000, () => tray.Window is { } w && w != window);
        Same((theme, theme, back), (Settings.Load().Theme, Look.Choice, Look.Current()));
        Same((true, n, new Point(-20000, -20000)), (window.IsDisposed, tray.Window!.Colors.SelectedIndex, tray.Window.Location), "made anew in its place");
        Same(theme == "dark", tray.Window.BackColor.GetBrightness() < 0.5, "the window itself");
        using var island = new Island(new Settings { Island = true, Glass = "off" }, null);
        island.Tell([Cards.Of("Claude", true, [new("Terminal", "opus", Turn.Running, DateTimeOffset.UtcNow)], DateTimeOffset.UtcNow)]);
        using var pill = island.Picture(96);
        Same(theme == "dark", pill.GetPixel(pill.Width / 2, 3).GetBrightness() < 0.5, "the island");
        // Text drawn as if on black has edges darker than its own ink.
        var darkest = Enumerable.Range(30, pill.Width - 60).SelectMany(x => Enumerable.Range(8, 20).Select(y => (int)pill.GetPixel(x, y).G)).Min();
        Same(theme == "dark" ? 20 : Look.Light.Text.G, darkest, "smooth text");
    }
    Same(true, menu.IsDisposed && !tray.Shortcuts.IsDisposed);
    tray.Window!.Colors.SelectedIndex = 0; Picture.Wait(1000);
    Same("system", Look.Choice);
    tray.Window!.Close(); Same(null, tray.Window);
}));
Test("the hub is a click away, and before there is one, what it is", () => Picture.OnScreen(() =>
{
    Same(Hub.About, Hub.Page(new())); Same("http://jar.lan:8420", Hub.Page(new() { HubUrl = "http://jar.lan:8420" }));
    Same(Hub.About, Hub.Page(new() { HubUrl = "file:///c:/windows/notepad.exe" }), "only a web page is ever opened");
    var (before, opened) = (Saving.Browse, new List<string>());
    Saving.Browse = opened.Add;
    try
    {
        new Settings { HubUrl = "http://127.0.0.1:9", HubToken = "k" }.Save();
        using var tray = new Tray();
        var item = tray.Shortcuts.Items["Hub"]!;
        tray.Shortcuts.Show(new Point(-20000, -20000)); Same("Open Emberjar", item.Text); item.PerformClick(); tray.Shortcuts.Close();
        tray.Open(new Point(-20000, -20000));
        var link = Picture.All(tray.Window!).OfType<LinkLabel>().Single(l => l.Name == "HubLink");
        Same("Open Emberjar in your browser", link.Text);
        Picture.HubRow(tray.Window!).Act.PerformClick();
        Same("What it is and how to set it up", link.Text);
        Picture.Click(link);
        Same($"http://127.0.0.1:9|{Hub.About}", string.Join("|", opened));
        tray.Window!.Close();
    }
    finally { Saving.Browse = before; }
}));
Test("settings keep the hub, and older ones have none", () =>
{
    Same(("", ""), (Settings.Read("{}").HubUrl, Settings.Read("{\"HubUrl\":null,\"HubToken\":null}").HubToken));
    Same("http://jar", Settings.Read(J(new Settings { HubUrl = "http://jar" })).HubUrl);
});
Test("settings are kept in their file, and a missing or torn one is none", () =>
{
    Same(true, Settings.Path.StartsWith(Path.GetTempPath()), "not one's own file");
    Same(true, Settings.Load().AutoUpdate);
    new Settings { AutoUpdate = false, OffTools = Settings.With(Settings.With(["a"], "b", false), "a", true), HubToken = "k" }.Save();
    var back = Settings.Load();
    Same((false, "b", "k"), (back.AutoUpdate, string.Join(",", back.OffTools), back.HubToken));
    File.WriteAllText(Settings.Path, "{\"AutoUpdate\":fal");
    Same(true, Settings.Load().AutoUpdate);
    Directory.Delete(Path.GetDirectoryName(Path.GetDirectoryName(Settings.Path))!, true);
});
Test("on Linux the program is found by /proc", () =>
{
    void Stat(string pid, string text) { Directory.CreateDirectory(Path.Combine(temp, "proc", pid)); File.WriteAllText(Path.Combine(temp, "proc", pid, "stat"), text); }
    Stat("1", "1 (systemd) S 0 1 1"); Stat("40", "40 (tmux: server) S 1 4"); Stat("41", "41 (a) b (c)) R 40 4"); Stat("42", "torn"); Stat("self", "9 (x) S 1");
    Directory.CreateDirectory(Path.Combine(temp, "proc", "43"));
    var all = Host.FromProc(Path.Combine(temp, "proc"));
    Same("1:0:systemd|40:1:tmux: server|41:40:a) b (c)", string.Join("|", all.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value.Parent}:{x.Value.Name}")));
    Same((Apps.Terminal, Apps.Code, Apps.Studio, Apps.Cursor, Apps.JetBrains, ""), (Host.AppOf("tmux: server"), Host.AppOf("code"), Host.AppOf("studio"), Host.AppOf("cursor"), Host.AppOf("pycharm"), Host.AppOf("bash")));
});

Directory.Delete(temp, true);
// --- conversation history ---
Talks.Places TalkPlaces(string home) => new(Path.Combine(home, "claude"), Path.Combine(home, "codex"), Path.Combine(home, "gemini"), Path.Combine(home, "copilot"), [Path.Combine(home, "Code")], Path.Combine(home, "cursor"),
    Path.Combine(home, "opencode.db"), Path.Combine(home, "kilo.db"), Path.Combine(home, "cline"), [(Path.Combine(home, "roo"), "Roo Code"), (Path.Combine(home, "oldcline"), "Cline")], [Path.Combine(home, "hermes")]);
Talk[] TalksIn(string home, params string[] off) => [.. Talks.All(TalkPlaces(Path.Combine(temp, home)), off)];
string Told(Piece? p) => p is null ? "none" : string.Join("|", p.All.Select(m => (m.IsPerson ? "P:" : "A:") + m.Text));

Test("history: what a person and Claude wrote, and nothing else", () =>
{
    var log = Write("talk1/claude/projects/p/s1.jsonl",
        new { type = "mode", cwd = @"C:\work\shop" }, Row("user", 9, "Round the total"), Row("assistant", 8, new object[] { new { type = "thinking", thinking = "hm" }, new { type = "text", text = "Half up." }, new { type = "tool_use", id = "t", name = "Bash", input = new { command = "text secret-cmd" } } }),
        Row("user", 7, new object[] { new { type = "tool_result", tool_use_id = "t", content = new[] { new { type = "text", text = "file text" } } } }), Row("user", 6, "side", side: true), Row("user", 6, "meta", meta: true), Row("assistant", 6, Say("API failed"), error: true),
        new { type = "user", isCompactSummary = true, timestamp = Ago(5), message = new { role = "user", content = "summary" } },
        Row("user", 5, "<system-reminder>x</system-reminder>Go on\n<pasted_content id=\"1\">mine</pasted_content id=\"1\"><task-notification>y</task-notification>"), Row("user", 5, "<command-name>/clear</command-name>"), new { type = "ai-title", aiTitle = "Cart total" });
    File.AppendAllText(log, "{broken \"user\"\n");
    var t = TalksIn("talk1").Single(); var p = t.Read(0)!;
    Same(("claude", "Claude Code", "s1", true), (t.Tool, t.Name, t.Session, t.HasTimes));
    Same("P:Round the total|A:Half up.|P:Go on\n<pasted_content id=\"1\">mine</pasted_content id=\"1\">", Told(p)); Same(("Cart total", "shop", false), (p.Title, p.Project, p.IsMore)); Same(NOW.AddMinutes(-9), p.All[0].At);
    // Only what was added is read, a line that is not finished waits, and numbers stay.
    File.AppendAllText(log, J(Row("user", 1, "And tax?")) + "\n{\"type\":\"user\""); var more = t.Read(p.At)!; Same(("P:And tax?", "", "shop"), (Told(more), more.Title, more.Project)); Same(more.All[0].N, t.Read(0)!.All[^1].N);
    Same("", Told(t.Read(more.At))); Same(0, TalksIn("talk1", "claude").Length);
    File.WriteAllText(log, J(Row("user", 1, "new")) + "\n"); Same("P:new", Told(t.Read(more.At)), "written anew");
});
Test("history: a log is read in parts, and a line too long is passed over", () =>
{
    Directory.CreateDirectory(temp);
    var path = Path.Combine(temp, "lines.txt"); File.WriteAllText(path, "aa\n\nbbb\n" + new string('c', 50) + "\ndd\ne");
    var (one, at, isMore) = Talks.Lines(path, 0, 9); Same(("0:aa 4:bbb", 8L, true), (string.Join(" ", one.Select(l => $"{l.N}:{l.Text}")), at, isMore));
    (one, at, isMore) = Talks.Lines(path, at, 9); Same((0, 59L, true), (one.Count, at, isMore));
    (one, at, isMore) = Talks.Lines(path, at, 9); Same(("dd", 62L, false), (one.Single().Text, at, isMore));
    File.WriteAllText(path, new string('x', 40)); Same((0L, false), (Talks.Lines(path, 0, 9) is var r ? (r.At, r.IsMore) : default), "its end is not there yet");
});
Test("history: Codex, Copilot, Antigravity and Gemini CLI", () =>
{
    Write("talk2/codex/sessions/2026/12/29/rollout-a.jsonl", CodexMeta("A", "cli", "cli"), Ev(5, "event_msg", new { type = "user_message", message = "Fix it" }), Ev(4, "event_msg", new { type = "agent_message", message = "Fixed." }), Ev(4, "event_msg", new { type = "user_message_x", message = "no" }), Ev(4, "response_item", new { type = "agent_message", message = "no" }));
    Write("talk2/codex/sessions/2026/12/29/rollout-b.jsonl", CodexMeta("B", "cli", new { subagent = "review" }), Ev(5, "event_msg", new { type = "user_message", message = "for an agent" }));
    object D(string type, object data) => new { type, timestamp = Ago(2), data };
    Write("talk2/copilot/session-state/c1/events.jsonl", D("session.start", new { context = new { cwd = @"C:\demo" } }), D("user.message", new { content = "Hi" }), D("assistant.message", new { content = "Hello" }), D("assistant.message", new { content = "inner", parentToolCallId = "x" }), new { type = "user.message" });
    Write("talk2/gemini/antigravity/brain/g1/.system_generated/logs/transcript.jsonl", new { type = "USER_INPUT", created_at = Ago(3), content = "<USER_REQUEST>\nPlan it\n</USER_REQUEST>\n<ADDITIONAL_METADATA>x</ADDITIONAL_METADATA>" }, new { type = "PLANNER_RESPONSE", created_at = Ago(2), content = "Done" }, new { type = "OTHER", content = "PLANNER_RESPONSE" });
    Write("talk2/gemini/tmp/web/chats/session-1.jsonl", new { kind = "main", sessionId = "1" }, new { id = "m1", type = "user", timestamp = Ago(3), content = new[] { new { text = "Ask" } } }, new { id = "m2", type = "gemini", timestamp = Ago(2), content = "Ans" }, new { id = "m2", type = "gemini", timestamp = Ago(2), content = "Answer" }, new Dictionary<string, object> { ["$set"] = new { summary = "Topic" } });
    Write($"talk2/gemini/tmp/{new string('a', 64)}/chats/session-2.json", new { kind = "main", messages = new object[] { new { type = "user", content = "Old" }, new { type = "info", content = "no" }, new { type = "gemini", content = new object[] { new { text = "thought", thought = true }, new { text = "Way" } } } } });
    Write("talk2/gemini/tmp/web/chats/session-3.jsonl", new { kind = "subagent" }, new { id = "m1", type = "user", content = "agent's" });
    var all = TalksIn("talk2").ToDictionary(t => $"{t.Name}/{t.Session}", t => t.Read(0));
    Same("P:Fix it|A:Fixed.", Told(all["Codex/rollout-a"])); Same("shop", all["Codex/rollout-a"]!.Project); Same("none", Told(all["Codex/rollout-b"]));
    Same(("P:Hi|A:Hello", "demo"), (Told(all["GitHub Copilot/c1"]), all["GitHub Copilot/c1"]!.Project)); Same("P:Plan it|A:Done", Told(all["Antigravity/g1"]));
    Same(("P:Ask|A:Answer", "Topic", "web"), (Told(all["Gemini CLI/session-1"]), all["Gemini CLI/session-1"]!.Title, all["Gemini CLI/session-1"]!.Project)); Same(("P:Old|A:Way", ""), (Told(all["Gemini CLI/session-2"]), all["Gemini CLI/session-2"]!.Project)); Same("none", Told(all["Gemini CLI/session-3"]));
});
Test("history: Cursor, Cline, Roo Code and the chat in VS Code", () =>
{
    object Msg(string role, string text) => new { role, message = new { content = new[] { new { type = "text", text } } } };
    Write("talk3/cursor/projects/c-work-shop/agent-transcripts/t1/t1.jsonl", Msg("user", "<user_query>\nWhy?\n</user_query>"), Msg("assistant", "Because."), Msg("tool", "no"), Msg("user", ""));
    Write("talk3/cline/s1/s1.messages.json", new { messages = new object[] { new { role = "user", content = "Do" }, new { role = "assistant", content = new object[] { new { type = "text", text = "Ok" }, new { type = "tool_use", name = "x" } }, ts = NOW.ToUnixTimeMilliseconds() }, new { role = "system", content = "no" } } });
    Write("talk3/cline/s1/s1.json", new { cwd = "/home/me/api", metadata = new { title = "Task" } });
    Write("talk3/roo/r1/ui_messages.json", (object)new object[] { new { ts = 1.0e12, type = "say", say = "text", text = "First" }, new { ts = 1.0e12, say = "text", text = "Said" }, new { say = "text", text = "half", partial = true }, new { say = "reasoning", text = "no" }, new { say = "user_feedback", text = "More" }, new { say = "completion_result", text = "End" } }); Write("talk3/oldcline/o1/ui_messages.json", new { no = "list" });
    Write("talk3/Code/workspaceStorage/w/chatSessions/v1.jsonl",
        new { kind = 0, v = new { customTitle = "Chat", requests = new object[] { new { message = new { text = "One" }, timestamp = 1.0e12, response = new object[] { new { value = "Yes" }, new { kind = "thinking", value = "no" }, new { kind = "markdownContent", content = new { value = "!" } } } } } } },
        new { kind = 2, k = new object[] { "requests" }, v = new object[] { new { message = "Two", response = Array.Empty<object>() }, new { message = "hidden", isHidden = true } } }, new { kind = 2, k = new object[] { "requests", 1, "response" }, v = new object[] { new { value = "a" }, new { value = "b" } } },
        new { kind = 2, k = new object[] { "requests", 1, "response" }, i = 1, v = new object[] { new { value = "c" } } }, new { kind = 1, k = new object[] { "customTitle" }, v = "Named" }, new { kind = 1, k = new object[] { "requests", 1, "response", 2 }, v = new { value = "d" } },
        new { kind = 2, k = new object[] { "extra" }, v = new object[] { 1 } }, new { kind = 3, k = new object[] { "extra" } }, new { kind = 1, k = new object[] { "none", "x" }, v = 1 }, new { kind = 1, v = 1 });
    File.AppendAllText(Path.Combine(temp, "talk3/Code/workspaceStorage/w/chatSessions/v1.jsonl"), "{half");
    var all = TalksIn("talk3").ToDictionary(t => $"{t.Name}/{t.Session}");
    Same(("P:Why?|A:Because.", false), (Told(all["Cursor/t1"].Read(0)), all["Cursor/t1"].HasTimes)); var c = all["Cline/s1"].Read(0)!; Same(("P:Do|A:Ok", "Task", "api", true), (Told(c), c.Title, c.Project, c.All[0].At is null && c.All[1].At == NOW));
    Same("P:First|A:Said|P:More|A:End", Told(all["Roo Code/r1"].Read(0))); Same("", Told(all["Cline/o1"].Read(0)));
    var v = all["VS Code chat/v1"].Read(0)!; Same(("P:One|A:Yes!|P:Two|A:acd", "Named", 4L), (Told(v), v.Title, v.At)); Same("P:Two|A:acd", Told(all["VS Code chat/v1"].Read(4)), "the last ones may have grown");
});
Test("history: Qwen Code, Goose and Continue", () =>
{
    Write("talk5/qwen/projects/p1/chats/q1.jsonl", new { type = "user", cwd = "/w/shop", timestamp = NOW, message = new { role = "user", parts = new object[] { new { text = "Why?" } } } }, new { type = "assistant", timestamp = NOW, message = new { parts = new object[] { new { text = "hm", thought = true }, new { text = "Because." } } } }, new { type = "tool_result", message = new { parts = new object[] { new { text = "no" } } } }, new { type = "assistant", isSidechain = true, message = new { parts = new object[] { new { text = "no" } } } });
    Write("talk5/continue/sessions/c1.json", new { sessionId = "c1", title = "Named", workspaceDirectory = "file:///c%3A/work/shop", history = new object[] { new { message = new { role = "user", content = "Do" } }, new { message = new { role = "assistant", content = new object[] { new { type = "text", text = "Ok" } } } }, new { message = new { role = "tool", content = "no" } }, new { other = 1 } } });
    Write("talk5/continue/sessions/sessions.json", (object)new object[] { new { sessionId = "c1" } }); Write("talk5/continue/sessions/c2.json", new { history = Array.Empty<object>() });
    Directory.CreateDirectory(Path.Combine(temp, "talk5/goose")); var s = NOW.ToUnixTimeSeconds();
    using (var db = new Db(Path.Combine(temp, "talk5/goose.db"))) db.Do($$"""
        CREATE TABLE sessions (id TEXT, name TEXT, working_dir TEXT, session_type TEXT); CREATE TABLE messages (id INTEGER PRIMARY KEY, session_id TEXT, role TEXT, content_json TEXT, created_timestamp INT);
        INSERT INTO sessions VALUES ('g1', 'Cart', '/w/shop', 'user'), ('g2', 'sub', '', 'sub_agent');
        INSERT INTO messages VALUES (1, 'g1', 'user', '[{"type":"text","text":"Ask"}]', {{s}}), (2, 'g1', 'assistant', '[{"type":"toolRequest","id":"x"},{"type":"text","text":"Answer"}]', {{s}}000), (3, 'g1', 'user', '[{"type":"toolResponse","id":"x"}]', {{s}}), (4, 'g2', 'user', '[{"type":"text","text":"no"}]', {{s}});
        """);
    using (var db = new Db(Path.Combine(temp, "talk5/odd.db"))) db.Do("CREATE TABLE sessions (id TEXT); CREATE TABLE messages (id INTEGER)");
    IEnumerable<Talk> Of(string goose) => Talks.All(TalkPlaces(Path.Combine(temp, "none")) with { Qwen = Path.Combine(temp, "talk5/qwen"), Continue = Path.Combine(temp, "talk5/continue"), Goose = Path.Combine(temp, "talk5", goose) }, []);
    var all = Of("goose.db").ToDictionary(t => $"{t.Name}/{t.Session}"); Same(4, all.Count);
    var q = all["Qwen Code/q1"].Read(0)!; Same(("P:Why?|A:Because.", "shop"), (Told(q), q.Project)); var c = all["Continue/c1"].Read(0)!; Same(("P:Do|A:Ok", "Named", "shop"), (Told(c), c.Title, c.Project));
    var g = all["Goose/g1"].Read(0)!; Same(("P:Ask|A:Answer", "Cart", "shop", true), (Told(g), g.Title, g.Project, g.All.All(m => m.At == NOW.AddTicks(-(NOW.Ticks % TimeSpan.TicksPerSecond))))); Same(false, Of("odd.db").Any(t => t.Tool == "goose"));
});
Test("history: OpenCode, Kilo Code and Hermes from their databases", () =>
{
    Directory.CreateDirectory(Path.Combine(temp, "talk4/hermes")); var ms = NOW.ToUnixTimeMilliseconds();
    using (var db = new Db(Path.Combine(temp, "talk4/opencode.db"))) db.Do($$"""
        CREATE TABLE session_v2 (id TEXT, title TEXT, directory TEXT, parent_id TEXT, time_created INT, time_updated INT); CREATE TABLE session_message (id TEXT, session_id TEXT, type TEXT, seq INT, time_created INT, time_updated INT, data TEXT); CREATE TABLE session_part (message_id TEXT, session_id TEXT, ordinal INT, type TEXT, time_created INT, data TEXT);
        INSERT INTO session_v2 VALUES ('o''1', 'Name', 'C:\work\shop', NULL, {{ms}}, {{ms}}), ('sub', 's', '', 'o''1', {{ms}}, {{ms}});
        INSERT INTO session_message VALUES ('m1', 'o''1', 'user', 1, {{ms}}, {{ms}}, '{"text":"Ask"}'), ('m2', 'o''1', 'assistant', 2, {{ms}}, {{ms + 5}}, '{}');
        INSERT INTO session_part VALUES ('m2', 'o''1', 0, 'reasoning', {{ms}}, '{"text":"no"}'), ('m2', 'o''1', 1, 'text', {{ms}}, '{"text":"Answer"}');
        """);
    using (var db = new Db(Path.Combine(temp, "talk4/kilo.db"))) db.Do($$"""
        CREATE TABLE session (id TEXT, title TEXT, directory TEXT, parent_id TEXT, time_created INT, time_updated INT); CREATE TABLE message (id TEXT, session_id TEXT, time_created INT, time_updated INT, data TEXT); CREATE TABLE part (id TEXT, message_id TEXT, data TEXT);
        INSERT INTO session VALUES ('k1', NULL, '/w/api', NULL, {{ms}}, {{ms}}); INSERT INTO message VALUES ('m1', 'k1', {{ms}}, {{ms}}, '{"role":"user"}'), ('m2', 'k1', {{ms + 1}}, {{ms}}, '{"role":"assistant"}');
        INSERT INTO part VALUES ('p1', 'm1', '{"type":"text","text":"Q"}'), ('p2', 'm1', '{"type":"text","text":"added","synthetic":true}'), ('p3', 'm2', '{"type":"tool"}'), ('p4', 'm2', '{"type":"text","text":"R"}');
        """);
    using (var db = new Db(Path.Combine(temp, "talk4/hermes/state.db"))) db.Do($$"""
        CREATE TABLE sessions (id TEXT, title TEXT, parent_session_id TEXT); CREATE TABLE messages (id INTEGER PRIMARY KEY, session_id TEXT, role TEXT, content TEXT, timestamp REAL);
        INSERT INTO sessions VALUES ('h1', 'Trip', NULL), ('h2', '', 'h1'); INSERT INTO messages (session_id, role, content, timestamp) VALUES ('h1', 'user', '[{"type":"text","text":"Where"},{"type":"image_url"}]', {{ms / 1000}}), ('h1', 'tool', 'no', {{ms / 1000}}), ('h1', 'assistant', '[{There', {{ms / 1000}}), ('h2', 'user', 'agent', 1);
        """);
    var all = TalksIn("talk4").ToDictionary(t => t.Name); Same(3, all.Count);
    var o = all["OpenCode"].Read(0)!; Same(("P:Ask|A:Answer", "Name", "shop", NOW), (Told(o), o.Title, o.Project, o.All[0].At)); Same($"{ms + 5}", all["OpenCode"].Mark);
    var k = all["Kilo Code"].Read(0)!; Same(("P:Q|A:R", "", "api", 3L), (Told(k), k.Title, k.Project, k.At)); var h = all["Hermes"].Read(0)!; Same(("P:Where|A:[{There", "Trip", NOW), (Told(h), h.Title, h.All[0].At));
    // Others of that name, older ones and no database at all.
    Directory.CreateDirectory(Path.Combine(temp, "talk5/hermes/profiles/a")); using (var db = new Db(Path.Combine(temp, "talk5/opencode.db"))) db.Do("CREATE TABLE x (y)"); using (var db = new Db(Path.Combine(temp, "talk5/hermes/state.db"))) db.Do("CREATE TABLE sessions (id TEXT); CREATE TABLE messages (id INT, session_id TEXT, role TEXT)");
    using (var db = new Db(Path.Combine(temp, "talk5/hermes/profiles/a/state.db"))) db.Do("CREATE TABLE sessions (id TEXT); CREATE TABLE messages (id INTEGER, session_id TEXT, role TEXT, content TEXT, timestamp REAL); INSERT INTO sessions VALUES ('p'); INSERT INTO messages VALUES (1, 'p', 'user', 'Old', 5)");
    File.WriteAllText(Path.Combine(temp, "talk5/kilo.db"), "this is no database, only text that is long enough to be looked at as one"); Same("P:Old", Told(TalksIn("talk5").Single().Read(0)));
});
Test("history: passwords and keys are taken out before anything is sent", () =>
{
    const string x = "A1b2C3d4E5f6G7h8I9j0";
    foreach (var (text, want) in new[] { ($"use sk-ant-api03-{x} now", "use [secret] now"), ($"ej_0123456789ab_{x}", "[secret]"), ($"Authorization: Bearer {x}", "Authorization: Bearer [secret]"), ("postgres://me:hunter2@db/x", "postgres://me:[secret]@db/x"), ("DB_PASSWORD=hunter22", "DB_PASSWORD=[secret]"),
        ("my password is hunter22", "my password is [secret]"), ("-----BEGIN PRIVATE KEY-----\nabc", "[secret]"), ("the token is missing", "the token is missing"), ("tokens are counted: 5", "tokens are counted: 5") }) Same(want, History.Mask(text));
});

const string HubAt = "http://192.168.7.9:8420";
Settings Keeping(string what, DateTimeOffset at) { var s = new Settings { HubUrl = HubAt, HubToken = KeyOf('a') }; History.Set(s, what, at); return s; }
(Stub Web, List<JsonElement> Got) HistoryHub(Func<bool>? isOurs = null, Func<HttpStatusCode>? code = null)
{
    var got = new List<JsonElement>();
    return (new Stub(q =>
    {
        var body = q.Content!.ReadAsStringAsync().Result; using var doc = JsonDocument.Parse(body);
        if (q.RequestUri!.AbsolutePath == "/api/prove") return new(HttpStatusCode.OK) { Content = new StringContent(J(new { proof = isOurs?.Invoke() == false ? "no" : Finder.Proof(new string('a', 32), doc.RootElement.Text("nonce"), "192.168.7.9:8420") })) };
        if (code?.Invoke() is { } c && c != HttpStatusCode.OK) return new(c);
        Same("/api/history", q.RequestUri.AbsolutePath); Same("Bearer " + KeyOf('a'), q.Headers.Authorization!.ToString()); got.Add(doc.RootElement.GetProperty("talks")[0].Clone());
        return new(HttpStatusCode.OK) { Content = new StringContent("{}") };
    }), got);
}
string Sent(IEnumerable<JsonElement> got) => string.Join("|", got.SelectMany(t => t.GetProperty("messages").EnumerateArray()).Select(m => m.Text("text")));

Test("history: off, not paired or not connected, nothing is read or sent", () =>
{
    var (web, got) = HistoryHub(); var reads = 0; var isOn = false; Talk[] none = []; var kept = Path.Combine(temp, "h0.json");
    int Go(Settings s) => new History(s, () => { reads++; return none; }, kept, () => isOn, web).Look(default).Result;
    Go(new() { HubUrl = HubAt, HubToken = KeyOf('a') }); Go(Keeping(History.All, NOW)); isOn = true; Go(new() { History = true }); Same((0, 0), (reads, got.Count)); Go(Keeping(History.All, NOW)); Same(1, reads);
    var s = new Settings(); Same(History.Off, History.Of(s)); History.Set(s, History.New, NOW); Same((History.New, NOW), (History.Of(s), s.HistoryFrom)); History.Set(s, History.New, NOW.AddDays(1)); Same(NOW, s.HistoryFrom, "it began then"); History.Set(s, History.All, NOW); Same((History.All, null), (History.Of(s), s.HistoryFrom)); History.Set(s, History.Off, NOW); Same((false, null), (s.History, s.HistoryFrom));
});
Test("history: all of it once, then only what is new, also after a restart", () =>
{
    var log = Write("talk6/claude/projects/p/s1.jsonl", new { cwd = "/w/shop" }, Row("user", 9, $"my key sk-ant-api03-{new string('a', 12)}12345678"), Row("assistant", 8, Say(new string('é', 30_000)))); var kept = Path.Combine(temp, "h6.json");
    var (web, got) = HistoryHub(); var s = Keeping(History.All, NOW); History New() => new(s, () => TalksIn("talk6"), kept, () => true, web); var h = New();
    Same(2, h.Look(default).Result); Same("Up to date.", h.Word); var m = got.Single().GetProperty("messages"); Same(("claude", "s1", "shop", "user", "my key [secret]", 20_000), (got[0].Text("tool"), got[0].Text("session"), got[0].Text("project"), m[0].Text("role"), m[0].Text("text"), m[1].Text("text").Length)); Same(NOW.AddMinutes(-9).ToUnixTimeMilliseconds(), m[0].GetProperty("at").GetInt64());
    Same(0, h.Look(default).Result); Same(0, New().Look(default).Result); got.Clear(); File.AppendAllText(log, J(Row("user", 1, "next")) + "\n"); Same(1, New().Look(default).Result); Same("next", Sent(got));
    got.Clear(); File.AppendAllText(log, J(new { type = "ai-title", aiTitle = "Named" }) + "\n"); h = New(); Same((0, "Named", 0), (h.Look(default).Result, got[0].Text("title"), got[0].GetProperty("messages").GetArrayLength()));
    // Another hub gets all of it, as does this one if what is kept here is lost.
    File.WriteAllText(kept, "x"); got.Clear(); Same(3, New().Look(default).Result); File.Delete(log); Same(0, h.Look(default).Result); Same(false, File.ReadAllText(kept).Contains(KeyOf('a')[16..]), "no key in it");
});
Test("history: from now on means nothing older, also where a tool tells no times", () =>
{
    var from = DateTimeOffset.UtcNow; var said = new List<Said> { new(0, true, null, "old1"), new(1, false, null, "old2") }; var mark = 0; var timed = new List<Said> { new(0, true, from.AddHours(-1), "before"), new(5, false, null, "when?") };
    Talk[] All() => [new("cursor", "Cursor", "c", $"{mark}", from.AddMinutes(-5), from.AddDays(-1), false, at => new("Old title", "", [.. said.Where(m => m.N >= at - 2)], said.Count)), new("codex", "Codex", "x", $"{mark}", from.AddMinutes(mark), from.AddDays(-1), true, at => new("", "", timed, 9))];
    var (web, got) = HistoryHub(); var h = new History(Keeping(History.New, from), All, Path.Combine(temp, "h7.json"), () => true, web);
    Same(0, h.Look(default).Result); Same(0, got.Count); said.Add(new(2, true, null, "fresh")); timed.Add(new(9, true, from.AddMinutes(1), "after")); mark = 2;
    Same(2, h.Look(default).Result); Same("after|fresh", Sent(got)); got.Clear(); said.Add(new(3, true, null, "more")); mark = 3; h.Look(default).Wait(); Same("after|fresh|more", Sent(got), "the last ones again, never the old ones");
    // One that began after that has only new ones.
    said.Clear(); said.Add(new(0, true, null, "begun")); var (web2, got2) = HistoryHub(); new History(Keeping(History.New, from), () => [new("cursor", "Cursor", "d", "1", from.AddMinutes(1), from.AddMinutes(1), false, _ => new("", "", said, 1))], Path.Combine(temp, "h7b.json"), () => true, web2).Look(default).Wait(); Same("begun", Sent(got2));
});
Test("history: it goes only to the hub that proves itself, and stops where the hub or the person says so", () =>
{
    var (ours, code) = (false, HttpStatusCode.OK); var s = Keeping(History.All, NOW); var reads = 0; Action onRead = () => { }; var (web, got) = HistoryHub(() => ours, () => code);
    Talk Of(string id) => new("codex", "Codex", id, "1", NOW, NOW, true, at => { reads++; onRead(); return at > 0 ? new("", "", [new(1, true, null, id + "2")], 2) : new("", "", [new(0, true, null, id)], 1, true); });
    Talk[] all = [Of("a"), new("codex", "Codex", "bad", "1", NOW, NOW, true, _ => throw new IOException()), new("codex", "Codex", "agent", "1", NOW, NOW, true, _ => null), Of("b")]; History New(string kept) => new(s, () => all, Path.Combine(temp, kept), () => true, web);
    var h = New("h8.json"); Same(0, h.Look(default).Result); Same((0, true), (got.Count, h.Word.Contains("could not prove"))); ours = true;
    code = HttpStatusCode.NotFound; h.Look(default).Wait(); Same(true, h.Word.Contains("too old")); code = HttpStatusCode.BadGateway; h.Look(default).Wait(); Same("Your server answered with an error (502).", h.Word); code = HttpStatusCode.OK;
    Same(4, h.Look(default).Result); Same("a|a2|b|b2", Sent(got)); got.Clear();
    onRead = () => History.Set(s, History.Off, NOW); Same(1, New("h9.json").Look(default).Result); Same("a", Sent(got), "switched off while at work");
    onRead = () => { }; History.Set(s, History.All, NOW); var gone = new History(s, () => [Of("a")], Path.Combine(temp, "h10.json"), () => true, new FakeWeb { Fails = true }); gone.Look(default).Wait(); Same(true, gone.Word.Contains("could not prove"));
    s.HubUrl = "http://jar.lan"; gone.Look(default).Wait(); Same(true, gone.Word.Contains("can't be reached"));
    // Much at once goes in parts, and a sign of two halves stays whole.
    var (web2, got2) = HistoryHub(); s.HubUrl = HubAt; new History(s, () => [new("codex", "Codex", "big", "1", NOW, NOW, true, _ => new("", "p", [.. Enumerable.Range(0, 50).Select(n => new Said(n, true, null, "x" + string.Concat(Enumerable.Repeat("😀", 10_000))))], 50))], Path.Combine(temp, "no/such/h.json"), () => true, web2).Look(default).Wait();
    Same((3, 50, 19_999), (got2.Count, got2.Sum(t => t.GetProperty("messages").GetArrayLength()), got2[0].GetProperty("messages")[0].Text("text").Length));
    using var stop = new CancellationTokenSource(200); Same(true, new Hub(new(), "t", web) { History = new(new(), () => [], "x", () => true, web) }.Run(stop.Token).Wait(5000), "it ends with your server's");
});
Test("history: the hub's page switches it, and may be kept from that", () =>
{
    var home = SetupHome("keep"); var s = Paired(); s.HubConnects = true; var told = new List<string>(); var setup = new Setup(s, ToolsIn(home), [], "x", new FakeWeb()) { Did = d => told.Add(ToolSetup.Words(d)) };
    var n = 0; bool Ask(string keep) => setup.Do(JsonDocument.Parse($"{{\"setup\":{{\"id\":\"h{n++}\",\"tools\":[],\"history\":\"{keep}\"}}}}").RootElement).Result; string State() => JsonSerializer.SerializeToElement(setup.State(NOW)).Text("history");
    Same("off", State()); Ask("new"); Same(("new", true, "Conversation history: sent to your server from now on."), (State(), s.HistoryFrom is not null, told[0])); Ask("all"); Same(("all", "Conversation history: sent to your server, also earlier ones."), (State(), told[1])); Ask("what"); Same("all", State());
    s.HubConnects = false; Ask("off"); Same("off", State()); Ask("all"); Same("off", State()); Same(true, told[^1].Contains("do not let"));
});
Test("the settings window switches the history, and forgets it with the hub", () => Picture.OnScreen(() =>
{
    var s = new Settings(); using (var none = new SettingsWindow(s, Tools.All(), () => { }, new Hub(s, "t", new FakeWeb())) { Opacity = 0, ShowInTaskbar = false }) { none.Show(); Same((false, 0), (none.Talk.Enabled, none.Talk.SelectedIndex)); }
    s = Paired(); using var w = new SettingsWindow(s, Tools.All(), () => { }, new Hub(s, "t", new FakeWeb())) { Opacity = 0, ShowInTaskbar = false }; w.Show();
    w.Talk.SelectedIndex = 1; Same(History.New, History.Of(s)); w.Talk.SelectedIndex = 2; Same(History.All, History.Of(s));
    w.Go(SettingsWindow.Server); Picture.All(w).OfType<Button>().Single(b => b.Text == "Disconnect").PerformClick(); Same((History.Off, "", false), (History.Of(s), s.HubUrl, w.Talk.Enabled));
}));

VaultTests.All(Test, temp);
WorkerTests.All(Tell, Mine);
Order Job(string text = "Do it", int unsaved = 0, string tool = "claude", string folder = "C:\\shop") => new(new("a", "b", tool, "shop", "Sum it", text), "Claude Code", folder, unsaved);
Test("tools on tasks: the window shows all that the tool is told, and what was allowed for an hour ends", () => Picture.OnScreen(() =>
{
    var now = DateTimeOffset.UtcNow; var hours = new Hours(() => now);
    TaskWindow Open(Order o) { var w = new TaskWindow(o, hours) { Opacity = 0, ShowInTaskbar = false }; w.Show(); return w; }
    using (var w = Open(Job("One\nTwo\u202Eowt\r\nThree", 2)))
    {
        var said = string.Join("\n", Picture.All(w).Select(c => c.Text)); foreach (var part in new[] { "Start Claude Code", "Sum it", "C:\\shop", "2 changed files in your folder are not committed" }) Same(true, said.Contains(part), part);
        Same((3, false, true), (w.What.Lines.Length, w.What.Text.Contains('\u202E'), w.What.ReadOnly)); Same(true, w.ActiveControl == w.No, "a stray key starts nothing"); Same(false, w.Said.IsCompleted); w.Once.PerformClick(); Same("once, at this computer", w.Said.Result.How); Same(false, hours.Has(Job()));
    }
    using (var w = Open(Job(unsaved: 12, folder: "C:\\" + new string('f', 180)))) Same("", Picture.CutOff(w));
    using (var w = Open(Job(unsaved: 1))) { Same(true, Picture.All(w).Any(c => c.Text.Contains("1 changed file in your folder is not committed"))); w.No.PerformClick(); Same(null, w.Said.Result.How); }
    using (var w = Open(Job())) { Same(false, Picture.All(w).Any(c => c.Text.Contains("not committed"))); w.Close(); Same(null, w.Said.Result.How); }
    using (var w = Open(Job())) { w.Hour.PerformClick(); Same("for an hour, at this computer", w.Said.Result.How); }
    Same((true, false, false), (hours.Has(Job("Another")), hours.Has(Job(tool: "codex")), hours.Has(Job(folder: "C:\\other"))));
    using var ui = new Form(); _ = ui.Handle; Same("within an hour that was allowed", TaskWindow.Ask(ui, Job(), hours, default).Result.How);
    now = now.AddMinutes(61); Same(false, hours.Has(Job())); hours.Allow(Job()); hours.Forget(); Same(false, hours.Has(Job()));
    using var stop = new CancellationTokenSource(); var asked = TaskWindow.Ask(ui, Job(), hours, stop.Token); Picture.Wait(300); Same(false, asked.IsCompleted); stop.Cancel(); Picture.Wait(4000, () => asked.IsCompleted); Same(null, asked.Result.How);
}));
Test("tools on tasks: the settings window switches it on, and takes only projects that will do", () => Picture.OnScreen(() =>
{
    var s = Paired(); using var w = new SettingsWindow(s, Tools.All(), () => { }, new Hub(s, "t", new FakeWeb()), [], SettingsWindow.Server) { Opacity = 0, ShowInTaskbar = false }; w.Show();
    T Of<T>(Func<T, bool> which) where T : Control => Picture.All(w).OfType<T>().Single(which); void Add(string at) { var adding = w.AddProject(at); Picture.Wait(8000, () => adding.IsCompleted); Same(true, adding.IsCompletedSuccessfully); }
    var on = Of<CheckBox>(b => b.Text == "Start AI tools on tasks"); Same((false, false, 1), (on.Checked, s.Runs, s.RunMost)); on.Checked = true; Same(true, s.Runs); on.Checked = false; Same(false, s.Runs); on.Checked = true;
    var claude = Of<CheckBox>(b => b.Name == "Run-claude"); claude.Checked = true; Same("claude", string.Join(' ', s.RunTools)); claude.Checked = false; Same(0, s.RunTools.Length);
    // Gemini CLI only where it is there, or was ticked when it was.
    var hasGemini = Agent.All.Single(a => a.Id == "gemini").Where() is not null; Same(hasGemini ? "Claude Code|Codex|Gemini CLI|Antigravity" : "Claude Code|Codex|Antigravity", string.Join('|', Picture.All(w).OfType<CheckBox>().Where(b => b.Name.StartsWith("Run-")).OrderBy(b => b.Top).ThenBy(b => b.Left).Select(b => b.Text.Replace(" (not found here)", "").Replace(" (agy not found here)", ""))));
    string Missing(string id) { var (a, b) = (Agent.All.Single(a => a.Id == id), Of<CheckBox>(b => b.Name == "Run-" + id)); return a.Where() is null ? b.Text[a.Name.Length..] : b.Text == a.Name ? id == "antigravity" ? " (agy not found here)" : " (not found here)" : b.Text; }
    Same((" (not found here)", " (agy not found here)"), (Missing("codex"), Missing("antigravity")), "which program is missing");
    var had = new Settings { HubUrl = "https://jar", HubToken = "t", Runs = true, RunTools = ["gemini"] }; using (var old = new SettingsWindow(had, Tools.All(), () => { }, new Hub(had, "t", new FakeWeb()), [], SettingsWindow.Server) { Opacity = 0, ShowInTaskbar = false }) { old.Show(); var tick = Picture.All(old).OfType<CheckBox>().Single(b => b.Name == "Run-gemini"); Same((true, true), (tick.Checked, tick.Enabled), "it can still be switched off"); tick.Checked = false; Same(0, had.RunTools.Length); }
    Of<ComboBox>(c => c.AccessibleName == "Tasks at once").SelectedIndex = 2; Same(3, s.RunMost);
    var at = Path.Combine(temp, "for-tasks"); Directory.CreateDirectory(at); Add(at); Same(true, w.TaskWord.Text.StartsWith("Git can't")); Same(0, s.RunFolders.Length);
    foreach (var args in new[] { new[] { "init", "-q" }, ["-c", "user.name=T", "-c", "user.email=t@t", "commit", "-q", "--allow-empty", "-m", "x"] }) Same(0, Git.Ask(at, args).Result.Code);
    Add(at); Same((at, ""), (s.RunFolders.Single(), w.TaskWord.Text)); Add(at); Same("That project is there already.", w.TaskWord.Text); Same(1, s.RunFolders.Length);
    var remove = Of<Button>(b => b.Name == "RemoveProject"); Same(false, remove.Enabled); w.Projects.SelectedIndex = 0; Same(true, remove.Enabled); remove.PerformClick(); Same((0, 0), (s.RunFolders.Length, w.Projects.Items.Count)); Same(true, Directory.Exists(at));
    // It was said for this hub only.
    var paired = new Settings { HubUrl = "https://jar", HubToken = "t", Runs = true }; using (var p = new SettingsWindow(paired, Tools.All(), () => { }, new Hub(paired, "t", new FakeWeb()), []) { Opacity = 0, ShowInTaskbar = false }) { p.Show(); p.Go(SettingsWindow.Server); Same(true, p.Starts.Checked); Picture.All(p).OfType<Button>().Single(b => b.Text == "Disconnect").PerformClick(); Same((false, false, ""), (paired.Runs, p.Starts.Checked, paired.HubToken)); }
    var again = new Settings { Runs = true }; Same(null, new Hub(again, "t", new FakeWeb { Answer = "{\"token\":\"n\"}" }).Join("jar:8420", "x").Result); Same(("n", false), (again.HubToken, again.Runs));
}));
Test("Emberjar warm theme, quick-action bar and server security badge", () => Picture.OnScreen(() =>
{
    Same("emberjar", Settings.Read("{\"Theme\":\"emberjar\"}").Theme);
    Look.Use("emberjar");
    Same((Look.Warm, Look.WarmPill), (Look.Current(), Look.OfTaskbar(Look.Dark)));
    Look.Use("system");
    // Quick-action bar hit-testing, hints, drawing and dispatch.
    var area = new Rectangle(0, 0, 400, 30);
    var hits = new[] { 380, 353, 326, 299 }.Select(x => Painter.QuickAt(area, new Point(x, 15), 96)).ToArray();
    Same("quick:settings|quick:pin|quick:quiet|quick:hub", string.Join("|", hits));
    Same("", Painter.QuickAt(area, new Point(40, 15), 96));
    foreach (var k in hits) Same(true, Painter.HintOf(k).Length > 5, k);
    var fired = new List<string>();
    var before = Painter.Quick; Painter.Quick = fired.Add;
    try { foreach (var k in hits) Painter.Press(k, null); } finally { Painter.Quick = before; }
    Same("settings|pin|quiet|hub", string.Join("|", fired));
    using (var bmp = new Bitmap(400, 30)) using (var g = Graphics.FromImage(bmp))
    {
        Painter.DrawQuickBar(g, Look.Warm, area, 96, hasServer: true, isQuiet: true, isPinned: true, hover: "quick:hub", withLine: true);
        Painter.DrawQuickBar(g, Look.Light, area, 96, hasServer: false, isQuiet: false, isPinned: false, hover: "", withLine: false);
    }
    // Security badge on Server tab reflects HTTP vs HTTPS.
    foreach (var (url, want) in new[] { ("http://jar.lan:8420", "HTTP · Unencrypted"), ("https://jar.lan:8420", "HTTPS · Encrypted") })
    {
        var s = new Settings { HubUrl = url, HubToken = "k" };
        using var w = new SettingsWindow(s, Tools.All(), () => { }, new Hub(s, "t", new FakeWeb()), [], SettingsWindow.Server) { Opacity = 0, ShowInTaskbar = false };
        w.Show();
        var badge = Picture.All(w).OfType<Label>().Single(l => l.Name == "HubSecurity");
        Same((true, want), (badge.Visible, badge.Text));
        Same(4, w.Colors.Items.Count);
    }
}));
Test("the four buttons in the list and on the island: each does what it says, and only when it is hit", () => Picture.OnScreen(() =>
{
    string[] ids = ["hub", "quiet", "pin", "settings"]; var (pressed, quick) = (new List<string>(), Painter.Quick); Painter.Quick = pressed.Add;
    Point On(Rectangle area, string id, int dpi) => Enumerable.Range(area.Left, area.Width).SelectMany(x => Enumerable.Range(area.Top, area.Height).Select(y => new Point(x, y))).Where(p => Painter.QuickAt(area, p, dpi) == "quick:" + id).ToArray() is { Length: > 100 } all ? all[all.Length / 2] : throw new Exception($"{id} can't be hit");
    Card[] cards = [Cards.Of("Claude", true, [new("", "m", Turn.Running, NOW) { Folder = "shop", Id = "1" }], NOW)];
    string Hint(Control on) => ((Hint)on.GetType().GetField("_hint", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(on)!).Says;
    try
    {
        using (var popup = new Popup(new()) { Opacity = 0, InUse = () => IntPtr.Zero, IsClicked = () => false })
        {
            popup.Tell(cards); popup.ShowAt(new(600, 500));
            foreach (var id in ids) { var at = On(popup.BarRect, id, popup.DeviceDpi); Picture.Mouse(popup, "Move", at); Same((Painter.HintOf("quick:" + id), Cursors.Hand), (Hint(popup), popup.Cursor)); foreach (var what in new[] { "Down", "Up", "Click" }) Picture.Mouse(popup, what, at); popup.Refresh(); }
            Same("hub quiet pin settings", string.Join(' ', pressed)); pressed.Clear();
            Picture.Mouse(popup, "Click", new(30, popup.BarRect.Top + 8)); Same(0, pressed.Count, "beside them"); Same("", Painter.QuickAt(popup.BarRect, new(popup.BarRect.Right - 20, popup.BarRect.Top - 5), 96));
        }
        using var island = new Island(new() { Island = true, IslandYields = false }, null) { Pointer = () => new(-5000, -5000) }; island.Opened().Tell(cards); var lid = new Rectangle(0, 0, island.Width, Painter.Px(Island.Lid, island.DeviceDpi));
        foreach (var id in ids) { var at = On(lid, id, island.DeviceDpi); Picture.Mouse(island, "Move", at); Same(Painter.HintOf("quick:" + id), Hint(island)); island.Click(at.Y, at.X); Same(true, island.IsOpen, $"{id} leaves it open"); }
        Same("hub quiet pin settings", string.Join(' ', pressed)); pressed.Clear(); island.Click(5, island.Width / 2); Same((false, 0), (island.IsOpen, pressed.Count), "the lid beside them still shuts it");
    }
    finally { Painter.Quick = quick; }
}));
Test("the four buttons do it: your server, an hour of quiet, the pin and the settings", () => Picture.OnScreen(() =>
{
    var (quick, browse, opened) = (Painter.Quick, Saving.Browse, new List<string>()); Saving.Browse = opened.Add;
    try
    {
        new Settings().Save();
        using (var tray = new Tray())
        {
            tray.Quick("quiet"); var until = Settings.Load().QuietUntil; Same(true, until > DateTimeOffset.UtcNow.AddMinutes(58) && until < DateTimeOffset.UtcNow.AddMinutes(61)); tray.Quick("quiet"); Same(null, Settings.Load().QuietUntil, "a second press ends it");
            tray.Quick("pin"); Same((true, true), (Settings.Load().Island, Settings.Load().IslandDocked)); tray.Quick("pin"); Same((true, false), (Settings.Load().Island, Settings.Load().IslandDocked), "it floats again");
            tray.Quick("nothing known"); Same(null, tray.Window);
            tray.Quick("hub"); Same((true, 0), (tray.Window is { Page: SettingsWindow.Server }, opened.Count), "no server yet: where to connect one"); tray.Window!.Close();
            tray.Quick("settings"); Same(true, tray.Window is { IsDisposed: false }); tray.Window!.Close(); tray.ExitThread();
        }
        new Settings { HubUrl = "http://127.0.0.1:9", HubToken = "k" }.Save();
        using (var tray = new Tray()) { Painter.Press("quick:hub", null); Same((1, true), (opened.Count, opened[0].StartsWith("http://127.0.0.1:9"))); tray.ExitThread(); }
    }
    finally { (Painter.Quick, Saving.Browse) = (quick, browse); new Settings().Save(); }
}));
Test("glass: every word can be read, whatever is behind it, at any opacity and in all colors", () => Picture.OnScreen(() =>
{
    var black = new Look.Theme(Color.FromArgb(20, 20, 20), Color.FromArgb(245, 243, 239), Color.FromArgb(168, 164, 156), Color.FromArgb(52, 50, 48));
    State[] states = [State.Idle, State.Working, State.Maybe, State.Waiting, State.Error];
    foreach (var theme in new[] { Look.Light, Look.Dark, Look.Warm, Look.WarmPill, black })
        foreach (var kind in new[] { "off", "clear", "acrylic" })
            foreach (var (opacity, sheen) in new[] { (0, 100), (75, 0), (78, 45), (95, 100) })
            {
                var s = new Settings { Glass = kind, GlassOpacity = opacity, GlassSheen = sheen, GlassBorder = 0 }; var isDark = theme.Text.R > 128; var seen = Glass.Readable(theme, theme.Back, s);
                // As it is really painted: nothing but the glass, looked at where words stand, over white, black and gray.
                // The lower half has a session's card on it.
                using var bare = Glass.Render(60, 100, theme.Back, s, isDark, 96, g => { using var card = new SolidBrush(Color.FromArgb(isDark ? 22 : 12, theme.Text)); g.FillRectangle(card, 0, 50, 60, 50); });
                foreach (var y in new[] { 20, 40, 60, 90 })
                    foreach (var behind in new[] { Color.White, Color.Black, Color.Gray })
                    {
                        var on = Over(bare, 30, y, behind);
                        foreach (var (what, c) in states.Select(x => ($"{x}", seen.Ink(Look.Of(x)))).Concat([("text", seen.Text), ("soft", seen.Soft), ("trade", seen.Ink(Look.OfTrade("tester", isDark)))]))
                            Same(true, Look.Contrast(c, on) >= 4.4, $"{what} of {theme.Back} {kind} {opacity} % sheen {sheen} at {y} over {behind.Name}: {Look.Contrast(c, on):0.00}");
                    }
                // Loud words stay louder than quiet ones, or as loud.
                Same(true, Look.Contrast(seen.Text, seen.Under) >= Look.Contrast(seen.Soft, seen.Under), $"{theme.Back} {opacity}");
            }
    static Color Over(Bitmap from, int x, int y, Color behind) { using var on = new Bitmap(1, 1); using (var g = Graphics.FromImage(on)) { g.Clear(behind); g.DrawImage(from, new Rectangle(0, 0, 1, 1), x, y, 1, 1, GraphicsUnit.Pixel); } return on.GetPixel(0, 0); }
    // Where it can be read already nothing changes, and the numbers are those of the standard.
    Same(Color.FromArgb(28, 27, 25), Glass.Readable(Look.Light, Look.Light.Back, new() { Glass = "off" }).Text); Same((21.0, 1.0), (Math.Round(Look.Contrast(Color.White, Color.Black), 2), Look.Contrast(Color.Gray, Color.Gray)));
    Same(true, Look.Contrast(Look.Of(State.Waiting), Look.Light.Back) < 3 && Look.Contrast(Look.Light.Ink(Look.Of(State.Waiting)), Look.Light.Back) >= Look.Enough, "yellow on white");
}));
Test("glass effect: settings clamp, translucent background with crisp text, and live controls in Settings", () => Picture.OnScreen(() =>
{
    var parsed = Settings.Read("{\"Glass\":\"mica\",\"GlassOpacity\":20,\"GlassSheen\":150,\"GlassBorder\":-5}");
    Same(("mica", 75, 100, 0), (parsed.Glass, parsed.GlassOpacity, parsed.GlassSheen, parsed.GlassBorder));
    Same("acrylic", Settings.Read("{\"Glass\":\"frosted\"}").Glass);
    Same(("acrylic", 78, 45, 50), (new Settings().Glass, new Settings().GlassOpacity, new Settings().GlassSheen, new Settings().GlassBorder));

    // Glass on: background is translucent (matching GlassOpacity), while bright text stays crisp & opaque.
    var glassOn = new Settings { Island = true, Glass = "acrylic", GlassOpacity = 75, GlassSheen = 50, GlassBorder = 60 };
    var glassOff = new Settings { Island = true, Glass = "off" };
    Card[] one = [Cards.Of("Claude", true, [new("Terminal", "opus", Turn.Running, DateTimeOffset.UtcNow)], DateTimeOffset.UtcNow)];
    using (var islOn = new Island(glassOn, null))
    using (var islOff = new Island(glassOff, null))
    {
        islOn.Tell(one);
        islOff.Tell(one);
        using var bmpOn = islOn.Picture(96);
        using var bmpOff = islOff.Picture(96);
        var bgAlphaOn = bmpOn.GetPixel(bmpOn.Width / 2, bmpOn.Height - 5).A;
        var bgAlphaOff = bmpOff.GetPixel(bmpOff.Width / 2, bmpOff.Height - 5).A;
        Same(true, bgAlphaOn is > 140 and < 210, $"translucent glass alpha {bgAlphaOn}");
        Same(255, bgAlphaOff, "solid when glass is off");
        var maxTextAlpha = Enumerable.Range(30, bmpOn.Width - 60).SelectMany(x => Enumerable.Range(8, 20).Select(y => (int)bmpOn.GetPixel(x, y).A)).Max();
        Same(255, maxTextAlpha, "text pixels stay fully opaque");
    }

    // Settings controls wire live changes, disable sliders when Off, and Reset defaults restores defaults.
    var s = new Settings();
    var changes = 0;
    using var w = new SettingsWindow(s, Tools.All(), () => changes++, new Hub(s, "t", new FakeWeb()), [], SettingsWindow.Looks) { Opacity = 0, ShowInTaskbar = false };
    w.Show();
    Same((1, 78, 45, 50, true), (w.GlassStyle.SelectedIndex, w.GlassOpacity.Value, w.GlassSheen.Value, w.GlassBorder.Value, w.GlassOpacity.Enabled));
    Same((75, 95), (w.GlassOpacity.Minimum, w.GlassOpacity.Maximum), "no less than what can be read");
    w.GlassOpacity.Value = 85;
    w.GlassSheen.Value = 80;
    w.GlassBorder.Value = 25;
    Same((85, 80, 25), (s.GlassOpacity, s.GlassSheen, s.GlassBorder));
    Same(true, changes >= 3, "sliders notify live");
    w.GlassStyle.SelectedIndex = 0; // Off
    Same(("off", false, false, false), (s.Glass, w.GlassOpacity.Enabled, w.GlassSheen.Enabled, w.GlassBorder.Enabled));
    var reset = Picture.All(w).OfType<LinkLabel>().Single(l => l.Name == "ResetGlass");
    Picture.Click(reset);
    Same(("acrylic", 78, 45, 50, true), (s.Glass, s.GlassOpacity, s.GlassSheen, s.GlassBorder, w.GlassOpacity.Enabled));
    w.Close();
}));

Test("the look of the list: corners, text size and font, each within its limits, and a font that is gone gives way", () =>
{
    Same((18, 100, ""), (new Settings().Corners, new Settings().TextSize, new Settings().Face));
    var odd = Settings.Read("{\"Corners\":99,\"TextSize\":10,\"Face\":null}"); Same((24, 75, ""), (odd.Corners, odd.TextSize, odd.Face)); Same((0, 150), (new Settings { Corners = -3 }.Corners, new Settings { TextSize = 900 }.TextSize));
    var all = Style.Faces.Value.ToList(); var (fixedOnes, others) = (all.Where(f => f.IsFixed).Select(f => f.Name).ToList(), all.Where(f => !f.IsFixed).Select(f => f.Name).ToList());
    Same(true, fixedOnes.Contains("Consolas") && others.Contains("Segoe UI"), string.Join(",", fixedOnes)); Same(fixedOnes.Count, all.FindIndex(f => !f.IsFixed), "those of one width come first");
    foreach (var sign in new[] { "Wingdings", "Webdings", "Symbol", "Marlett", "Segoe MDL2 Assets", "Segoe Fluent Icons" }) Same(false, all.Any(f => f.Name == sign), sign);
    try
    {
        foreach (var (name, _) in all) { Style.Use(new() { Face = name }); using var plain = Style.Plain(12); using var strong = Style.Strong(12); Same((name, name), (plain.Name, strong.Name)); }
        int Wide(string s) { using var f = Style.Plain(40); return TextRenderer.MeasureText(s, f, Size.Empty, TextFormatFlags.NoPadding).Width; }
        Style.Use(new() { Face = "Consolas" }); Same(Wide("iiii"), Wide("WWWW"));
        Style.Use(new() { Face = "No Such Font 7" }); Same("", Style.Face); using var usual = Style.Plain(12); using var bold = Style.Strong(12); Same(("Segoe UI", "Segoe UI Semibold"), (usual.Name, bold.Name));
    }
    finally { Style.Use(new()); }
    Same((1, 3, 3, 2, 2), (Glass.CornersOf(0), Glass.CornersOf(1), Glass.CornersOf(7), Glass.CornersOf(8), Glass.CornersOf(24)));
});
Test("the look of the island: square or round, smaller or larger, and a click still meets its line", () => Picture.OnScreen(() =>
{
    Card Of(string name) => Cards.Of(name, true, [new("Terminal", "opus", Turn.Running, DateTimeOffset.UtcNow)], DateTimeOffset.UtcNow); Card[] two = [Of("Claude"), Of("Codex")];
    try
    {
        (Size Size, int Corner, int Inner) Look(Settings s, bool isOpen) { s.Island = true; Style.Use(s); using var i = new Island(s, null) { Where = () => null }; i.Cards(two); if (isOpen) i.Opened(); using var p = i.Picture(96); return (p.Size, p.GetPixel(0, 0).A, p.GetPixel(4, 4).A); }
        foreach (var glass in new[] { "off", "acrylic" }) foreach (var isOpen in new[] { false, true })
        {
            Same((true, true), Look(new() { Glass = glass, Corners = 0 }, isOpen) is var (_, a, _) ? (a > 100, true) : default, $"square {glass} {isOpen}");
            var (_, corner, inner) = Look(new() { Glass = glass, Corners = 4 }, isOpen); Same((true, true), (corner < 40, inner > 100), $"slightly round {glass} {isOpen}: {corner} {inner}");
            var (_, full, near) = Look(new() { Glass = glass }, isOpen); Same((0, true), (full, near < 60), $"round {glass} {isOpen}: {near}");
        }
        var (pill, list) = (Look(new(), false).Size, Look(new(), true).Size);
        var (smallPill, smallList) = (Look(new() { TextSize = 75 }, false).Size, Look(new() { TextSize = 75 }, true).Size); var (largePill, largeList) = (Look(new() { TextSize = 150 }, false).Size, Look(new() { TextSize = 150 }, true).Size);
        Same((36, 27, 54), (pill.Height, smallPill.Height, largePill.Height)); Same(true, smallPill.Width < pill.Width && pill.Width < largePill.Width);
        Same((400, 300, 600), (list.Width, smallList.Width, largeList.Width)); Same(true, smallList.Height < list.Height && list.Height < largeList.Height, $"{smallList} {list} {largeList}");
        Same(450, Look(new() { TextSize = 75, ListWide = 450 }, true).Size.Width, "a width of one's own stays");

        foreach (var size in new[] { 75, 100, 150 })
        {
            var s = new Settings { Island = true, TextSize = size }; Style.Use(s);
            using var island = new Island(s, null) { Opacity = 0, Where = () => null, InUse = () => IntPtr.Zero, Filling = (_, _, _) => IntPtr.Zero, Pointer = () => new(-900, -900) }; island.Tell(two);
            var (lid, first) = (Painter.Px(Island.Lid, island.DeviceDpi), Painter.Tall([two[0]], Style.Dpi(island.DeviceDpi)));
            island.Click(3); Same(true, island.IsOpen); island.Click(lid + first - 3); Same(true, island.IsOpen, $"{size}: between two tools"); island.Click(lid + first + 5); Same(false, island.IsOpen, $"{size}: the head of the second tool");
        }
        // On the taskbar larger words stop where they would not fit any more.
        int Pinned(int text, int bar) { var s = new Settings { Island = true, IslandDocked = true, TextSize = text }; Style.Use(s); Rectangle screen = new(0, 0, 1920, 1080); using var i = new Island(s, null) { Where = () => new(new(0, 1080 - bar, 1920, bar), 1700, screen, screen), Parts = new(() => []) }; i.Cards(two); using var p = i.Picture(96); return p.Height; }
        Same((36, 27, 44, 36), (Pinned(100, 48), Pinned(75, 48), Pinned(150, 48), Pinned(150, 40))); Same((26, 26), (Pinned(100, 30), Pinned(150, 30)));
    }
    finally { Style.Use(new()); }
}));
Test("the list by the icon takes the text size too: its height and what a click opens", () => Picture.OnScreen(() =>
{
    Card[] one = [Cards.Of("Claude", true, [new("Terminal", "opus", Turn.Running, DateTimeOffset.UtcNow)], DateTimeOffset.UtcNow)];
    try
    {
        Size Of(int text, string face = "") { var s = new Settings { TextSize = text, Face = face }; Style.Use(s); using var p = new Popup(s) { Opacity = 0 }; p.Tell(one); p.ShowAt(new(300, 300)); var at = p.ClientSize; using var all = new Bitmap(at.Width, at.Height); p.DrawToBitmap(all, new(Point.Empty, at)); p.Hide(); return at; }
        var (small, usual, large) = (Of(75), Of(100), Of(150)); Same(true, small.Height < usual.Height && usual.Height < large.Height && small.Width < usual.Width && usual.Width < large.Width, $"{small} {usual} {large}"); Same(usual, Of(100, "Consolas"), "another font leaves the size");
    }
    finally { Style.Use(new()); }
}));
Test("font, text size and corners in the settings: they count at once, are kept, and can be put back", () => Picture.OnScreen(() =>
{
    var s = new Settings { Face = "Consolas", TextSize = 90, Corners = 4 }; var changes = 0;
    try
    {
        using var w = new SettingsWindow(s, Tools.All(), () => changes++, new Hub(s, "t", new FakeWeb()), [], SettingsWindow.Looks) { Opacity = 0, ShowInTaskbar = false }; w.Show();
        Same(("Consolas (monospaced)", 90, 4), (w.Fonts.Text, w.TextSize.Value, w.Corners.Value)); Same((75, 150, 0, 24), (w.TextSize.Minimum, w.TextSize.Maximum, w.Corners.Minimum, w.Corners.Maximum));
        w.TextSize.Value = 80; w.Corners.Value = 0; Same((80, 0, 80, 0), (s.TextSize, s.Corners, Style.Text, Style.Corners)); Same(true, changes >= 2);
        w.Fonts.SelectedIndex = w.Fonts.Items.IndexOf("Segoe UI"); Same(("Segoe UI", "Segoe UI"), (s.Face, Style.Face)); w.Fonts.SelectedIndex = 0; Same(("", ""), (s.Face, Style.Face)); w.Fonts.SelectedIndex = w.Fonts.Items.IndexOf("Consolas (monospaced)"); Same("Consolas", s.Face);
        // They hold also where the glass is off.
        w.GlassStyle.SelectedIndex = 0; Same((true, true, false), (w.TextSize.Enabled, w.Corners.Enabled, w.GlassOpacity.Enabled));
        Picture.Click(Picture.All(w).OfType<LinkLabel>().Single(l => l.Name == "ResetGlass")); Same(("", 100, 18, 0, 100, 18, "acrylic"), (s.Face, s.TextSize, s.Corners, w.Fonts.SelectedIndex, w.TextSize.Value, w.Corners.Value, s.Glass)); Same((100, 18, ""), (Style.Text, Style.Corners, Style.Face));
        w.Close();
        // One that was removed from the PC: the usual one shows, and the choice is kept.
        var gone = new Settings { Face = "No Such Font 7" }; using var again = new SettingsWindow(gone, Tools.All(), () => { }, new Hub(gone, "t", new FakeWeb()), [], SettingsWindow.Looks) { Opacity = 0, ShowInTaskbar = false }; again.Show(); Same((0, "No Such Font 7"), (again.Fonts.SelectedIndex, gone.Face));
    }
    finally { Style.Use(new()); }
}));

// --- CPUs for AI tools ---

Cpu[] Chip(int cores, int each = 2) => [.. Enumerable.Range(0, cores * each).Select(n => new Cpu(n, n / each, 0))];

Test("CPUs: what Windows tells of any processor is read: cores, those that share one, and the two kinds", () =>
{
    static byte[] Core(ulong mask, byte kind = 0, ushort group = 0, int what = 0, int size = 48)
    {
        var b = new byte[size]; BitConverter.TryWriteBytes(b, what); BitConverter.TryWriteBytes(b.AsSpan(4), size);
        if (size >= 48) { b[9] = kind; b[30] = 1; BitConverter.TryWriteBytes(b.AsSpan(32), mask); BitConverter.TryWriteBytes(b.AsSpan(40), group); }
        return b;
    }
    static string Say(params byte[][] told) => string.Join(" ", Cpus.From([.. told.SelectMany(t => t)]).Select(c => $"{c.Number}:{c.Core}{(c.Class > 0 ? "p" : "")}"));
    Same("0:0 1:0 2:1 3:1", Say(Core(3), Core(12)));
    // Two fast cores with two CPUs each and two slow ones with one. What is no core is left out.
    Same("0:0p 1:0p 2:1p 3:1p 4:2 5:3", Say(Core(3, 1), Core(0xFF, what: 2), Core(12, 1), Core(16), Core(32)));
    Same("0:0 63:1", Say(Core(1), Core(1UL << 63)));
    // More than 64 come in groups, where no such choice can be kept. And nonsense is none.
    Same("", Say(Core(3), Core(3, group: 1))); Same("", Say(Core(3, size: 48)[..40])); Same("", Say(new byte[48])); Same("", Say());
});
Test("CPUs: this PC's own are found, as many as Windows counts", () =>
{
    if (Environment.ProcessorCount > Cpus.Most) return;
    Same(true, Cpus.Here.Count > 0); Same(Cpus.Here.Count, Cpus.Here.Select(c => c.Number).Distinct().Count()); Same(true, Cpus.Here.Count >= Environment.ProcessorCount);
});
Test("CPUs: a choice is typed as ranges, and what is wrong is said", () =>
{
    var pc = Chip(8);
    string Read(string text, bool isKept = false) { var (mask, problem) = Cpus.Read(text, pc, isKept); return problem == "" ? Cpus.Write(mask) : problem; }
    foreach (var (text, want) in new[] { ("4-12", "4-12"), ("0, 2, 4-7", "0, 2, 4-7"), ("12-4", "4-12"), ("4 - 12", "4-12"), ("4–12", "4-12"), ("1;2 3", "1-3"), ("7", "7"), ("3,3,2-4", "2-4"), ("0-15", "0-15"), ("4,", "4") }) Same(want, Read(text), text);
    foreach (var bad in new[] { "x", "4-", "-4", "1-2-3", "1.5", "99999999999", "+3", "0x1" }) Same("Type numbers and ranges, such as 4-12 or 0, 2, 4-7.", Read(bad), bad);
    Same("This PC has the CPUs 0 to 15.", Read("4-16")); Same("At least one CPU is needed.", Read("")); Same("At least one CPU is needed.", Read(" , "));
    // Kept on a PC that had more of them.
    Same("4-15", Read("4-31", true)); Same("At least one CPU is needed.", Read("20-31", true));
    var big = Chip(32); Same(ulong.MaxValue, Cpus.MaskOf(big)); Same("0-63", Cpus.Write(ulong.MaxValue)); Same("63", Cpus.Write(Cpus.Read("63", big).Mask)); Same("", Cpus.Write(0));
    Same(true, Cpus.Read("1", []).Problem != "");
});
Test("CPUs: one choice for all tools, and a tool's own goes before it", () =>
{
    var pc = Chip(8); var s = new Settings();
    string Of(string tool) => Cores.For(s, tool, pc) is { } m ? Cpus.Write(m) : "any";
    Same("any any", $"{Of("claude")} {Of("codex")}"); s.Cores = new() { ["all"] = "4-12" }; Same("4-12 4-12", $"{Of("claude")} {Of("codex")}");
    s.Cores = new() { ["all"] = "4-12", ["codex"] = "0-3", ["ollama"] = "0-15" }; Same("4-12 0-3 any", $"{Of("claude")} {Of("codex")} {Of("ollama")}");
    s.Cores = new() { ["all"] = "40-50", ["claude"] = "rubbish", ["codex"] = "" }; Same("any any any", $"{Of("claude")} {Of("codex")} {Of("gemini")}");
    Same("any CPU|same as all", $"{CoresWindow.InWords(new(), "all", pc)}|{CoresWindow.InWords(new(), "claude", pc)}");
    // They are kept, and a file made by hand with nothing in it does no harm.
    Same("4-12", Settings.Read(System.Text.Json.JsonSerializer.Serialize(new Settings { Cores = new() { ["all"] = "4-12" } })).Cores["all"]); Same((0, 1), (Settings.Read("{\"Cores\":null}").Cores.Count, Settings.Read("{\"Cores\":{\"all\":null,\"codex\":\"1\"}}").Cores.Count)); Same(0, Settings.Read("{}").Cores.Count);
});
Test("CPUs: each AI tool is known by its program, or by the line a script was started with", () =>
{
    string Of(string name, string line = "") => Cores.ToolOf(name, () => line);
    Same("claude codex gemini gemini gemini copilot cursor opencode kilo ollama ollama lmstudio lmstudio jan", string.Join(" ", new[] { "Claude.exe", "codex.exe", "gemini.exe", "Antigravity.exe", "agy.exe", "copilot.exe", "Cursor.exe", "opencode.exe", "kilo.exe", "ollama.exe", "ollama app.exe", "LM Studio.exe", "lms.exe", "Jan.exe" }.Select(n => Of(n))));
    Same("claude codex gemini copilot opencode kilo cline", string.Join(" ", new[] { @"@anthropic-ai\claude-code\cli.js", "@openai/codex/bin/codex.js", @"@google\gemini-cli\dist\index.js", "@github/copilot/index.js", "node_modules/opencode-ai/bin", "@kilocode/cli/x", @"node_modules\cline\dist\cli.js" }.Select(p => Of("node.exe", $"node C:\\x\\{p}"))));
    Same("hermes", Of("python.exe", @"C:\u\.hermes\hermes-agent\venv\python.exe -m hermes")); Same("", Of("hermes.exe", "hermes.exe -emit-binary app.js")); Same("", Of("node.exe", "node server.js")); Same("", Of("Code.exe", "@openai/codex"));
    // Nobody is asked for the line of any other program.
    Same("", Cores.ToolOf("game.exe", () => throw new Exception("asked")));
});
Test("CPUs: a tool and all it starts are held, others are not, and all get theirs back", () =>
{
    var (s, p, pc) = (new Settings { Cores = new() { ["all"] = "4-12", ["codex"] = "0-3" } }, new FakePrograms(), Chip(8));
    var cores = new Cores(s, p, pc); const ulong every = 0xFFFF, most = 0x1FF0;
    p.Add(1, 0, "explorer.exe", 1); p.Add(2, 1, "claude.exe", 2); p.Add(3, 2, "node.exe", 3); p.Add(4, 3, "cargo.exe", 4); p.Add(5, 2, "codex.exe", 5); p.Add(6, 5, "rg.exe", 6); p.Add(7, 1, "game.exe", 7);
    // This app itself, started by an AI tool, and what it starts. And one whose parent's number went to a younger program.
    p.Add(Environment.ProcessId, 2, "LiveStatusTray.exe", 8); p.Add(8, Environment.ProcessId, "helper.exe", 9); p.Add(9, 20, "old.exe", 10); p.Add(20, 1, "claude.exe", 11);
    string Say() => string.Join(" ", p.All().Keys.Order().Where(k => p.Of[k].Mask != every).Select(k => $"{k}:{Cpus.Write(p.Of[k].Mask)}"));
    cores.Look(); Same("2:4-12 3:4-12 4:4-12 5:0-3 6:0-3 20:4-12", Say()); Same(((4, 0), (2, 0)), (cores.Told["claude"], cores.Told["codex"]));
    // Nothing is set twice. One that changed its own is held again.
    var times = p.Sets; cores.Look(); Same(times, p.Sets); p.Of[4] = p.Of[4] with { Mask = every }; cores.Look(); Same(times + 1, p.Sets); Same(most, p.Of[4].Mask);
    // A new one has the CPUs of its parent already. It gets all once the choice is gone, as its parent does.
    p.Add(30, 4, "link.exe", 30, most); cores.Look(); Same(times + 1, p.Sets);
    // Its parent ended: it still belongs to the tool.
    p.Of.Remove(3); p.Of.Remove(4); cores.Look(); Same(most, p.Of[30].Mask);
    s.Cores = new() { ["codex"] = "0-3" }; cores.Look(); Same("5:0-3 6:0-3", Say()); Same(false, cores.Told.ContainsKey("claude"));
    s.Cores = []; cores.Look(); Same("", Say()); times = p.Sets; p.Asked = 0; cores.Look(); cores.Look(); Same((times, 0), (p.Sets, p.Asked)); Same(0, cores.Told.Count);
    // Codex, started by a held Claude, began with Claude's CPUs: it gets all of them back and not those.
    s.Cores = new() { ["all"] = "4-12", ["codex"] = "0-3" }; cores.Look(); p.Add(40, 2, "codex.exe", 40, most); cores.Look(); Same(0xFUL, p.Of[40].Mask); s.Cores = []; cores.Look(); Same(every, p.Of[40].Mask); p.Of.Remove(40);
    // This app ends: back to what each had before, also where that was not all. Later looks change nothing.
    p.Of[2] = p.Of[2] with { Mask = 0xFF }; s.Cores = new() { ["all"] = "4-12" }; cores.Look(); Same(most, p.Of[2].Mask); cores.Release(); Same("2:0-7", Say()); cores.Look(); Same("2:0-7", Say());
});
Test("CPUs: one that runs as administrator is counted, one that is gone is forgotten, and a new one with its number is not it", () =>
{
    var (s, p) = (new Settings { Cores = new() { ["claude"] = "0-1" } }, new FakePrograms()); var cores = new Cores(s, p, Chip(4));
    p.Add(2, 0, "claude.exe", 2, 0xFF); p.Add(3, 0, "claude.exe", 3, 0xFF); p.Firm.Add(3); cores.Look(); Same((1, 1), cores.Told["claude"]); Same(0xFFUL, p.Of[3].Mask);
    p.Of.Remove(2); p.Add(2, 0, "game.exe", 9, 0xFF); cores.Look(); Same(0xFFUL, p.Of[2].Mask); Same((0, 1), cores.Told["claude"]);
    p.Add(4, 0, "claude.exe", 10, 0xFF); cores.Look(); p.Of.Remove(4); p.Add(4, 0, "game.exe", 11, 0xF); cores.Release(); Same(0xFUL, p.Of[4].Mask);
    // Programs that end while they are looked at, and two that name each other as parent.
    var odd = new FakePrograms(); odd.Add(5, 6, "a.exe", 1); odd.Add(6, 5, "b.exe", 1); odd.Add(7, 7, "claude.exe", 1); odd.Gone.Add(8); odd.Add(8, 7, "x.exe", 2); new Cores(s, odd, Chip(4)).Look(); Same(3UL, odd.Of[7].Mask);
});
Test("CPUs: it looks by itself, at once after a change, and ends when it is told to", () =>
{
    var (s, p) = (new Settings(), new FakePrograms()); var cores = new Cores(s, p, Chip(4)); using var stop = new CancellationTokenSource();
    p.Add(2, 0, "claude.exe", 2, 0xFF); var run = Task.Run(() => cores.Run(stop.Token)); Thread.Sleep(150); Same(0xFFUL, p.Of[2].Mask);
    p.Breaks = true; s.Cores = new() { ["all"] = "2-3" }; cores.Wake(); Thread.Sleep(150); p.Breaks = false; cores.Wake(); for (var i = 0; i < 100 && p.Of[2].Mask != 0xC; i++) Thread.Sleep(20);
    Same(0xCUL, p.Of[2].Mask); stop.Cancel(); Same(true, run.Wait(3000));
});
Test("CPUs: for real, a program of this test and the one it starts are held, and let go", () =>
{
    if (Cpus.Here.Count < 2 || Environment.ProcessorCount > Cpus.Most) return;
    var folder = Path.Combine(Path.GetTempPath(), $"cpus-{Guid.NewGuid():N}", "node_modules", "cline"); Directory.CreateDirectory(folder);
    // Any program will do as the tool: the line it is started with names it.
    var fake = Path.Combine(folder, "node.exe"); File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), fake);
    using var tool = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(fake, "/c \"echo node_modules/cline/ & ping -n 30 127.0.0.1\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
    try
    {
        var real = new WindowsPrograms(); var all = Cpus.MaskOf(Cpus.Here); int Child() => real.All().FirstOrDefault(x => x.Value.Parent == tool.Id && x.Value.Name.Equals("ping.exe", StringComparison.OrdinalIgnoreCase)).Key;
        for (var i = 0; i < 100 && Child() == 0; i++) Thread.Sleep(50);
        var child = Child(); Same(true, child != 0, "child"); Same(true, real.LineOf(tool.Id).Contains("node_modules/cline/")); Same(true, real.StartOf(tool.Id) <= real.StartOf(child)); var before = (real.Get(tool.Id), real.Get(child));
        // Only these two: no AI tool of the person is touched by a test.
        var only = new Only(real, [tool.Id, child]); var cores = new Cores(new Settings { Cores = new() { ["cline"] = "1" } }, only, Cpus.Here);
        cores.Look(); Same((2UL, 2UL), (real.Get(tool.Id), real.Get(child))); Same((2, 0), cores.Told["cline"]); tool.Refresh(); Same(2L, (long)tool.ProcessorAffinity);
        cores.Release(); Same(before, (real.Get(tool.Id), real.Get(child)));
    }
    finally { tool.Kill(true); tool.WaitForExit(); Thread.Sleep(100); try { Directory.Delete(Path.GetFullPath(Path.Combine(folder, "..", "..")), true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    var none = new WindowsPrograms(); Same(((long?)null, "", (ulong?)null, false), (none.StartOf(-5), none.LineOf(-5), none.Get(-5), none.Set(-5, 1)));
});
Test("CPUs: the window: a click, a range or a button chooses, for all tools or for one", () => Picture.OnScreen(() =>
{
    var (s, changes, told) = (new Settings(), 0, new Dictionary<string, (int, int)>()); var pc = Chip(8);
    using var w = new CoresWindow(s, [("claude", "Claude"), ("codex", "Codex")], pc, () => told, () => changes++) { Opacity = 0 }; w.Show();
    string Lit() => Cpus.Write(Cpus.MaskOf(w.Tiles.Where(t => t.Checked).Select(t => (Cpu)t.Tag!))); string Kept() => string.Join(" ", s.Cores.Select(c => $"{c.Key}={c.Value}"));
    void Type(string text) { w.Typed.Text = text; w.Commit(); }
    Same((16, "0-15", "All AI tools: any CPU", "No limit.", false), (w.Tiles.Count, Lit(), (string)w.Whose.Items[0], w.Word.Text, w.Same.Visible)); Same("All First half Second half", string.Join(" ", w.Picks.Select(b => b.Text))); Same("", Picture.Outside(w));
    Type("4-12"); Same(("all=4-12", "4-12", "All AI tools: CPU 4-12", 1), (Kept(), Lit(), (string)w.Whose.Items[0], changes)); Same("None of its programs runs right now. It counts as soon as one starts.", w.Word.Text);
    Type("4-99"); Same(("This PC has the CPUs 0 to 15.", "all=4-12", 1), (w.Word.Text, Kept(), changes)); Picture.Wait(1300); Same("This PC has the CPUs 0 to 15.", w.Word.Text);
    // One tool: the same as all, until it gets its own.
    w.Whose.SelectedIndex = 2; Same((true, true, false, "4-12", "Codex: same as all"), (w.Same.Visible, w.Same.Checked, w.Typed.Enabled, Lit(), (string)w.Whose.Items[2])); Same(true, w.Tiles.All(t => !t.Enabled));
    w.Same.Checked = false; Same(("all=4-12 codex=4-12", true), (Kept(), w.Tiles[0].Enabled)); Picture.Click(w.Picks[1]); Same("all=4-12 codex=0-7", Kept()); Picture.Click(w.Picks[2]); Same("all=4-12 codex=8-15", Kept());
    // All CPUs are a choice of its own here, and none at all for all tools.
    Picture.Click(w.Picks[0]); Same(("all=4-12 codex=0-15", "Codex: any CPU"), (Kept(), (string)w.Whose.Items[2])); w.Same.Checked = true; Same("all=4-12", Kept());
    w.Whose.SelectedIndex = 0; Picture.Click(w.Tiles[4]); Same("all=5-12", Kept()); Picture.Click(w.Tiles[0]); Same("all=0, 5-12", Kept()); Type("5"); Picture.Click(w.Tiles[5]); Same(("all=5", "5", "At least one CPU is needed."), (Kept(), Lit(), w.Word.Text));
    // Nobody presses Enter: it counts after a moment, or once the window closes.
    w.Typed.Text = "2-3"; Same("all=5", Kept()); Picture.Wait(3000, () => Kept() == "all=2-3"); Same("all=2-3", Kept());
    told["claude"] = (3, 1); told["codex"] = (1, 0); Picture.Wait(3000, () => w.Word.Text.StartsWith('4')); Same("4 programs are held to the CPUs of their tool right now. 1 could not be changed, because it runs as administrator.", w.Word.Text); w.Whose.SelectedIndex = 2; Same("1 program is held to these CPUs right now.", w.Word.Text); w.Whose.SelectedIndex = 0;
    Type(""); Same("", Kept()); w.Typed.Text = "1"; w.Close(); Same("all=1", Kept());
    // Another PC: fast and slow cores have a button each. One CPU alone has nothing to choose between.
    Cpu[] two = [new(0, 0, 1), new(1, 0, 1), new(2, 1, 0), new(3, 2, 0)]; var t = new Settings(); using var v = new CoresWindow(t, [], two, () => told, () => { }) { Opacity = 0 }; v.Show(); Same("All Performance cores Efficiency cores", string.Join(" ", v.Picks.Select(b => b.Text)));
    Picture.Click(v.Picks[1]); Same("0-1", t.Cores["all"]); Picture.Click(v.Picks[2]); Same("2-3", t.Cores["all"]); Same("CPU 0, core 0, performance core|CPU 3, core 2, efficiency core", $"{v.Tiles[0].AccessibleName}|{v.Tiles[3].AccessibleName}"); v.Close();
    using var big = new CoresWindow(new(), [], Chip(64, 1), () => told, () => { }) { Opacity = 0 }; big.Show(); Same(64, big.Tiles.Count); Same(true, big.Width < 1000 && big.Height < 720, $"{big.Size}"); big.Close();
}));
Test("CPUs: the settings say what is chosen, and open the window for it", () => Picture.OnScreen(() =>
{
    var s = new Settings(); var opened = 0; using var w = new SettingsWindow(s, Tools.All(), () => { }, new Hub(s, "t", new FakeWeb()), [], SettingsWindow.AiTools) { Opacity = 0, ShowInTaskbar = false, ChooseCores = _ => opened++ }; w.Show();
    w.TellCores(Chip(8)); Same("All AI tools: any CPU. This PC has 16.", w.CoresNow.Text); s.Cores = new() { ["all"] = "4-12", ["codex"] = "1" }; w.TellCores(Chip(8)); Same("All AI tools: CPU 4-12, one tool has its own. This PC has 16.", w.CoresNow.Text);
    s.Cores["claude"] = "2"; w.TellCores(Chip(8)); Same("All AI tools: CPU 4-12, 2 tools have their own. This PC has 16.", w.CoresNow.Text); Same("", Picture.Outside(w)); Picture.Click(w.PickCores); Same(1, opened);
    w.TellCores([]); Same((false, true), (w.PickCores.Enabled, w.CoresNow.Text.StartsWith("Not possible here"))); w.Close();
}));

// --- the island in a meeting ---

Test("the island can be shared as a window: meeting programs list it only when asked to, and it gets no button on the taskbar", () => Picture.OnScreen(() =>
{
    var s = new Settings { Island = true, IslandHides = true, IslandX = 300, IslandY = 200 }; Card[] calm = [new("Claude", State.Idle, "", "", "", NOW)], busy = [new("Claude", State.Working, "working", "", "", NOW)];
    using var island = new Island(s, null) { Pointer = () => new(-5000, -5000), InUse = () => IntPtr.Zero, Filling = (_, _, _) => IntPtr.Zero };
    island.Tell(busy); Same((true, false), (island.Visible, Picture.IsOffered(island.Handle)));
    s.IslandShared = true; island.Tell(busy); var at = island.Bounds; Same((true, true, false, true), (island.Visible, Picture.IsOffered(island.Handle), Picture.HasButton(island.Handle), Layer.IsAbove(island.Handle))); Same("Live status island", island.Text);
    // It may not go away from those who watch it.
    island.Tell(calm); Same((true, true), (island.Visible, Picture.IsOffered(island.Handle)));
    s.IslandShared = false; island.Tell(busy); Same((true, false, at), (island.Visible, Picture.IsOffered(island.Handle), island.Bounds)); island.Tell(calm); Same(false, island.Visible);
    // On from the start.
    using var again = new Island(new() { Island = true, IslandShared = true }, null) { Pointer = () => new(-5000, -5000), InUse = () => IntPtr.Zero, Filling = (_, _, _) => IntPtr.Zero }; again.Tell(calm); Same(true, Picture.IsOffered(again.Handle));
}));

Console.WriteLine($"\n{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;

/// <summary>In place of a server: what it answers to each question.</summary>
sealed class Stub(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage q, CancellationToken stop) => Task.FromResult(answer(q));
}

/// <summary>A download that brings nothing any more, and never ends.</summary>
sealed class Silent : Stream
{
    public override async ValueTask<int> ReadAsync(Memory<byte> to, CancellationToken stop = default) { await Task.Delay(-1, stop).ConfigureAwait(false); return 0; }
    public override int Read(byte[] to, int at, int count) => throw new NotSupportedException();
    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => 0; set { } }
    public override void Flush() { }
    public override long Seek(long by, SeekOrigin from) => 0;
    public override void SetLength(long to) { }
    public override void Write(byte[] from, int at, int count) { }
}

/// <summary>In place of the net: keeps what was asked and answers as told.</summary>
sealed class FakeWeb : HttpMessageHandler
{
    public List<(string Url, string Key, string Body)> Asked { get; } = [];
    public HttpStatusCode Code { get; set; } = HttpStatusCode.OK;
    public string Answer { get; set; } = "";
    public bool Fails { get; set; }
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage ask, CancellationToken stop)
    {
        Asked.Add((ask.RequestUri!.ToString(), ask.Headers.Authorization?.ToString() ?? "", await ask.Content!.ReadAsStringAsync(stop)));
        return Fails ? throw new HttpRequestException("no route") : new(Code) { Content = new StringContent(Answer) };
    }
}

/// <summary>In place of a home network: who is at which address, and what it says of its health.</summary>
sealed class Lan : HttpMessageHandler
{
    public const string Health = "{\"ok\":true,\"version\":\"0.1.0\",\"engine\":\"ready\"}";
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _at = new();
    readonly System.Collections.Concurrent.ConcurrentQueue<(string At, string Key)> _asked = new();
    public string this[string at] { set => _at[at] = value; }
    public bool ContainsKey(string at) => _at.ContainsKey(at);
    public void Clear() => _at.Clear();
    public void Remove(string at) => _at.TryRemove(at, out _);
    public HttpStatusCode Code { get; set; } = HttpStatusCode.NoContent;
    public Action<string, HttpResponseMessage> Dress { get; set; } = (_, _) => { };
    public IEnumerable<string> Keys(string at) => _asked.Where(a => a.At == at).Select(a => a.Key);
    public Func<string, string, string?> Prove { get; set; } = (_, _) => null;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage ask, CancellationToken stop)
    {
        var at = ask.RequestUri!.Authority;
        _asked.Enqueue((at, ask.Headers.Authorization?.ToString() ?? ""));
        if (!_at.TryGetValue(at, out var health)) throw new HttpRequestException("no route");
        if (ask.RequestUri.AbsolutePath == "/healthz") return new(HttpStatusCode.OK) { Content = new StringContent(health) };
        if (ask.RequestUri.AbsolutePath != "/api/prove") { var answer = new HttpResponseMessage(at.StartsWith("192.") ? Code : HttpStatusCode.NoContent); Dress(at, answer); return answer; }
        using var doc = JsonDocument.Parse(await ask.Content!.ReadAsStringAsync(stop));
        return Prove(doc.RootElement.Text("id"), doc.RootElement.Text("nonce")) is { } proof ? new(HttpStatusCode.OK) { Content = new StringContent(proof) } : new(HttpStatusCode.NotFound);
    }
}

/// <summary>Makes the databases to test on.</summary>
sealed class Undo(Action act) : IDisposable { public void Dispose() => act(); }
sealed class Db : IDisposable
{
    [DllImport("winsqlite3.dll")] static extern int sqlite3_open_v2(byte[] name, out IntPtr db, int flags, IntPtr vfs);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr a, IntPtr b, IntPtr c);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_close_v2(IntPtr db);
    readonly IntPtr _db;
    public Db(string path) { if (sqlite3_open_v2(Encoding.UTF8.GetBytes(path + "\0"), out _db, 6, IntPtr.Zero) != 0) throw new Exception("open"); }
    public void Do(string sql) { var code = sqlite3_exec(_db, Encoding.UTF8.GetBytes(sql + "\0"), 0, 0, 0); if (code != 0) throw new Exception($"exec {code}"); }
    public void Dispose() => sqlite3_close_v2(_db);
}

static partial class Picture
{
    /// <summary>What one drawing costs, with the figures and without.</summary>
    public static void Cost()
    {
        var now = DateTimeOffset.UtcNow;
        Card[] cards = [Cards.Of("Claude", true, [new("Desktop app", "claude-opus-5-6", Turn.Running, now) { Folder = "shop", Id = "c", Subs = [new(Mark.Now, "Write the fix")] }], now) with { Tool = "claude" }];
        foreach (var isOpen in new[] { false, true })
            foreach (var on in new[] { false, true, false, true })
            {
                Figures.AreOn = on;
                using var island = new Island(new(), null);
                if (isOpen) island.Opened();
                island.Tell(cards);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                for (var i = 0; i < 300; i++) using (island.Picture(96)) { }
                Console.WriteLine($"{(isOpen ? "open" : "pill")} {(on ? "with figures" : "plain       ")} {clock.Elapsed.TotalMilliseconds / 300:0.00} ms");
            }
        var watcher = new Watcher(Tools.All(), new());
        for (var i = 0; i < 6; i++) { var clock = System.Diagnostics.Stopwatch.StartNew(); watcher.Look(DateTimeOffset.UtcNow); Console.WriteLine($"look {clock.Elapsed.TotalMilliseconds:0.0} ms"); Thread.Sleep(1000); }
    }
    public static void Draw(string into)
    {
        Directory.CreateDirectory(into);
        var now = DateTimeOffset.UtcNow;
        var thread = new Thread(() =>
        {
            ApplicationConfiguration.Initialize();
            using var popup = new Popup();
            popup.Tell([
                Cards.Of("Claude", true, [new("Claude Code", "claude-opus-5-6", Turn.Running, now)
                {
                    Done = 1, Total = 4,
                    Subs = [new(Mark.Done, "Read the code"), new(Mark.Now, "Write the fix"), new(Mark.Now, "↳ Test the login on a phone", 1), new(Mark.Done, "Open the page", 2), new(Mark.Now, "Fill in the form and send it off with a rather long name", 2), new(Mark.Open, "Update the docs"), new(Mark.Open, "Release")],
                }], now),
                Cards.Of("Gemini", true, [new("Gemini CLI", "gemini-3-pro", Turn.Asking, now.AddMinutes(-3))], now),
                Cards.Of("Hermes", false, [], now)]);
            _ = popup.Handle;
            popup.Fit();
            using var image = new Bitmap(popup.Width, popup.Height);
            popup.DrawToBitmap(image, new(Point.Empty, popup.Size));
            image.Save(Path.Combine(into, "popup.png"), ImageFormat.Png);
            // All figures in all moods, on dark and light.
            using (var sheet = new Bitmap(5 * 150 + 10, Figures.Tools.Count() * 108 + 10))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Look.Dark.Back);
                g.FillRectangle(Brushes.WhiteSmoke, 5 * 150 - 145, 0, 155, sheet.Height);
                foreach (var (tool, y) in Figures.Tools.Select((x, n) => (x, n)))
                    foreach (var mood in Enum.GetValues<Figures.Mood>()) Figures.Tile(g, tool, mood, 9, new(10 + 150 * (int)mood, 8 + y * 108, 138, 96));
                sheet.Save(Path.Combine(into, "figures.png"), ImageFormat.Png);
            }
            string[] did = ["Expand the siding library", "Ultra realistic: view outside", "Products in the editor", "Products by maker: contract, server, pages", "Lived-in details", "Read window rating tables", "Read how SIP walls and roofs are built", "Indoors: short tidy pipes", "Wires: direct, short routes", "Yard: straight ways underground", "Slopes: fences, patios, walks straight", "Outside walls: mini split lines, vents, ducts", "User guide with true screenshots", "Load: what uses which amps", "Website: white, home, features, pricing"];
            Card[] last = [Cards.Of("Claude", true, [
                new("Desktop app", "claude-opus-5-6", Turn.Running, now) { Folder = "Simple Docker deploy manager for GitHub repos", Project = "gitberth", Id = "g", Subs = [new(Mark.Now, "See the backup stand-in's surface")] },
                new("Desktop app", "claude-opus-5-6", Turn.Running, now) { Folder = "Drawing styles", Project = "house", Id = "h", Background = 3, Subs = [new(Mark.Now, "Read the checks so far and mend the page they point at"),
                    new(Mark.Note, "Background tasks · 3"), new(Mark.Now, "Run the app for the user with its own database", 1) { Time = "20h 40m" }, new(Mark.Now, "Keep my tests at the lowest priority for another", 1) { Time = "5h 25m" }, new(Mark.Now, "Run all checks of version 38.6", 1) { Time = "17m 1s" },
                    new(Mark.Done, "15 finished agents") { Key = "agents" }, .. did.Select(x => new Sub(Mark.Done, x, 1) { Time = "1h 47m", In = "agents" })] }], now) with { Tool = "claude" }];
            popup.Tell(last);
            popup.Fit();
            using (var full = new Bitmap(popup.Width, popup.Height)) { popup.DrawToBitmap(full, new(Point.Empty, popup.Size)); full.Save(Path.Combine(into, "tester.png"), ImageFormat.Png); }
            Painter.Toggle("Claude|h|agents");
            popup.Tell([.. last]);
            popup.Fit();
            using (var full = new Bitmap(popup.Width, popup.Height)) { popup.DrawToBitmap(full, new(Point.Empty, popup.Size)); full.Save(Path.Combine(into, "tester-opened.png"), ImageFormat.Png); }
            // Claude's limits are not known, for its plugin is too old.
            var shop = Path.Combine(into, "old");
            Directory.CreateDirectory(Path.Combine(shop, "plugins"));
            File.WriteAllText(Path.Combine(shop, "plugins", "installed_plugins.json"), """{"plugins":{"live-status@shop":[{"version":"1.12.1"}]}}""");
            popup.Tell([new Found(true, [new("Desktop app", "claude-opus-5-6", Turn.Running, now) { Folder = "Web shop", Id = "w", Done = 1, Total = 3, Pending = 1, Subs = [new(Mark.Now, "Write the checkout")] }]) { LimitsHint = Limits.Hint(shop) }.Card("Claude", now) with { Tool = "claude" }]);
            popup.Fit();
            using (var full = new Bitmap(popup.Width, popup.Height)) { popup.DrawToBitmap(full, new(Point.Empty, popup.Size)); full.Save(Path.Combine(into, "hint.png"), ImageFormat.Png); }
            // Data on its way, with a hub and without.
            Lane[] ways = [new(Flow.Net, true, "react docs", now), new(Flow.Net, false, "react docs", now), new(Flow.Pc, true, "react docs", now), new(Flow.Pc, false, "react docs", now)];
            Card[] busy = [last[0] with { Web = new(now, now, 9, "web search") }];
            foreach (var (name, hasHub, lanes, cards) in new[] { ("flow", true, ways, busy), ("flow-rest", true, new[] { ways[0] with { At = now.AddMinutes(-3) } }, last), ("flow-web", false, [], busy) })
            {
                popup.Tell([Flow.Row(hasHub, lanes, cards, now)!, .. cards]);
                popup.Fit();
                using var full = new Bitmap(popup.Width, popup.Height);
                popup.DrawToBitmap(full, new(Point.Empty, popup.Size));
                full.Save(Path.Combine(into, name + ".png"), ImageFormat.Png);
            }
            using (var isl = new Island(new(), null)) { isl.Opened(); isl.Tell(last); using var p = isl.Picture(96); p.Save(Path.Combine(into, "tester-island.png"), ImageFormat.Png); }
            Painter.Toggle("Claude|h|agents");
            // Limits, the road map and suggestions, closed and open.
            var way = Way.Rows("""{"phases":[{"name":"Foundation","state":"done"},{"name":"Shop pages","state":"running","hours":[4,8],"steps":[{"name":"Cart","done":true},{"name":"Checkout"}]},{"name":"New logo","state":"review"},{"name":"Launch","hours":[2,3]}]}""");
            Card[] more = [new Found(true, [new("Desktop app", "claude-opus-5-6", Turn.Running, now) { Folder = "Web shop", Project = "shop", Id = "w", Tokens = new(182_000, 41_000), Way = way, Done = 1, Total = 4, Pending = 2, Bar = "dddnno", Subs = [new(Mark.Done, "Read the code"), new(Mark.Now, "Write the checkout"), new(Mark.Open, "Run all tests")],
                Tips = [("Tester · Check the cart", "Write a test for the cart that covers an empty list, and one for a list with a single thing in it.")] }]) { LimitsAt = now, Limits = [new("5 hours", 71, now.AddHours(1.7), TimeSpan.FromHours(5)), new("Week", 38, now.AddHours(70), TimeSpan.FromDays(7)), new("Week, Opus", 91, now.AddHours(70), TimeSpan.FromDays(7))] }.Card("Claude", now) with { Tool = "claude" }];
            foreach (var (name, light) in new[] { ("more", false), ("more-open", true) })
            {
                if (light) { Painter.Toggle("Claude|w|way"); Painter.Toggle("Claude|w|tips"); }
                using var isl = new Island(new() { Theme = light ? "light" : "dark" }, null);
                isl.Opened(); isl.Tell(more);
                using var p = isl.Picture(96);
                p.Save(Path.Combine(into, name + ".png"), ImageFormat.Png);
            }
            Painter.Toggle("Claude|w|way"); Painter.Toggle("Claude|w|tips");
            var sample = new Watcher([], new()) { Demo = new(now) };
            popup.Tell(sample.Look(now.AddSeconds(25)));
            popup.Fit();
            using (var full = new Bitmap(popup.Width, popup.Height))
            {
                popup.DrawToBitmap(full, new(Point.Empty, popup.Size));
                full.Save(Path.Combine(into, "sample.png"), ImageFormat.Png);
            }
            sample.Demo = null;
            sample.Look(now);
            Card[] one = [Cards.Of("Claude", true, [new("VS Code", "claude-opus-5-6", Turn.Running, now) { Done = 1, Total = 4, Subs = [new(Mark.Done, "Read the code"), new(Mark.Now, "Write the fix"), new(Mark.Open, "Release")] }], now)];
            Card[] idle = [Cards.Of("Claude", true, [new("VS Code", "claude-opus-5-6", Turn.Done, now)], now)];
            Card[] many = [.. one, Cards.Of("Codex", true, [new("Terminal", "gpt-5", Turn.Asking, now)], now), Cards.Of("Copilot", true, [new("VS Code", "gpt-5", Turn.Running, now)], now)];
            foreach (var (file, cards, dpi, isOpen) in new[] { ("island-one", one, 96, false), ("island-many", many, 96, false), ("island-idle", idle, 96, false), ("island-large", one, 144, false), ("island-open", many, 96, true) })
            {
                using var island = new Island(new(), null);
                if (isOpen) island.Opened();
                island.Tell([.. cards.Select(c => c with { Tool = c.Name.ToLowerInvariant() })]);
                using var pill = island.Picture(dpi);
                using var onto = new Bitmap(pill.Width + 40, pill.Height + 40);
                using (var g = Graphics.FromImage(onto)) { g.Clear(Color.FromArgb(120, 160, 200)); g.DrawImage(pill, 20, 20, pill.Width, pill.Height); }
                onto.Save(Path.Combine(into, file + ".png"), ImageFormat.Png);
            }
            using (var window = new SettingsWindow(new() { Island = true, OffTools = ["hermes"] }, Tools.All(), () => { }, new(new(), "test")))
            {
                window.StartPosition = FormStartPosition.Manual;
                window.Location = new(-4000, -4000);
                window.Show();
                Application.DoEvents();
                using var shot = new Bitmap(window.Width, window.Height);
                window.DrawToBitmap(shot, new(Point.Empty, window.Size));
                shot.Save(Path.Combine(into, "settings.png"), ImageFormat.Png);
            }
            State[] states = [State.None, State.Idle, State.Working, State.Maybe, State.Waiting, State.Error];
            using var icons = new Bitmap(states.Length * 80, 160);
            using (var g = Graphics.FromImage(icons))
                for (var i = 0; i < states.Length; i++)
                    foreach (var (top, back) in new[] { (0, Color.FromArgb(243, 243, 243)), (80, Color.FromArgb(32, 32, 32)) })
                    {
                        using var b = new SolidBrush(back);
                        g.FillRectangle(b, i * 80, top, 80, 80);
                        using var small = Look.Tray(states[i], 1, 16, top == 0);
                        using var big = Look.Tray(states[i], 1, 32, top == 0);
                        g.DrawIcon(small, i * 80 + 8, top + 32);
                        g.DrawIcon(big, i * 80 + 36, top + 24);
                    }
            icons.Save(Path.Combine(into, "icons.png"), ImageFormat.Png);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }
}

/// <summary>Made-up programs with their CPUs.</summary>
sealed class FakePrograms : IPrograms
{
    public Dictionary<int, (int Parent, string Name, long Started, ulong Mask)> Of { get; } = [];
    /// <summary>Those that can't be changed, and those that end before they can be looked at.</summary>
    public HashSet<int> Firm { get; } = [];
    public HashSet<int> Gone { get; } = [];
    public int Sets, Asked;
    public bool Breaks;
    public void Add(int pid, int parent, string name, long started, ulong mask = 0xFFFF) => Of[pid] = (parent, name, started, mask);
    public IReadOnlyDictionary<int, (int Parent, string Name)> All() { Asked++; if (Breaks) throw new InvalidOperationException("it broke"); return Of.ToDictionary(p => p.Key, p => (p.Value.Parent, p.Value.Name)); }
    public long? StartOf(int pid) => Of.TryGetValue(pid, out var p) && !Gone.Contains(pid) ? p.Started : null;
    public string LineOf(int pid) => "";
    public ulong? Get(int pid) => Of.TryGetValue(pid, out var p) && !Gone.Contains(pid) ? p.Mask : null;
    public bool Set(int pid, ulong mask) { if (Firm.Contains(pid) || !Of.TryGetValue(pid, out var p)) return false; Sets++; Of[pid] = p with { Mask = mask }; return true; }
}

/// <summary>The real programs, but only these.</summary>
sealed class Only(IPrograms real, int[] pids) : IPrograms
{
    public IReadOnlyDictionary<int, (int Parent, string Name)> All() => real.All().Where(p => pids.Contains(p.Key)).ToDictionary();
    public long? StartOf(int pid) => real.StartOf(pid);
    public string LineOf(int pid) => real.LineOf(pid);
    public ulong? Get(int pid) => real.Get(pid);
    public bool Set(int pid, ulong mask) => pids.Contains(pid) ? real.Set(pid, mask) : throw new Exception("not one of the test's own");
}
