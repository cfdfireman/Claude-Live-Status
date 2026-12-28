// dotnet run --project tray/tests               runs the tests, on made-up files in a temporary folder
// dotnet run --project tray/tests -- live       says what is found on this computer, once
// dotnet run --project tray/tests -- picture x  draws the popup and the icons, with example data, into folder x
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LiveStatus;

if (args is ["live", ..])
{
    var now = DateTimeOffset.UtcNow;
    foreach (var c in Watcher.Default().Look(now)) Console.WriteLine($"{c.Name,-7} {c.State,-8} {c.Main} | {c.Source} | {Cards.Ago(c.LastAt, now)}");
    return 0;
}
// For the test below: reads a Hermes folder in a process of its own.
if (args is ["hermes", var hermes, var when]) { var c = new HermesSource([hermes]).Look(DateTimeOffset.Parse(when)); Console.Write($"{c.State} {c.Main == "hermes-\u00fc"}"); return 0; }
if (args is ["picture", var into]) { Picture.Draw(into); return 0; }

var NOW = DateTimeOffset.Parse("2026-12-28T12:00:00Z");
var temp = Directory.CreateTempSubdirectory("live-status-tray-").FullName;
int passed = 0, failed = 0;

string Ago(double minutes) => NOW.AddMinutes(-minutes).ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
string J(object o) => JsonSerializer.Serialize(o);
void Same<T>(T want, T got, string what = "") { if (!Equals(want, got)) throw new Exception($"{what} wanted <{want}>, got <{got}>"); }
void Test(string name, Action act)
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
Test("Claude: several sessions and background agents make one card", () =>
{
    var home = Path.Combine(temp, "claude");
    Same("Not found on this computer", new ClaudeSource(home).Look(NOW).Main);
    Write("claude/projects/a/s1.jsonl", Row("user", 5, "x"), Row("assistant", 1, Say("ok"), "end_turn"));
    Same(State.Idle, new ClaudeSource(home).Look(NOW).State);
    Write("claude/projects/a/s1/subagents/agent-1.jsonl", Row("user", 3, "x", side: true), Row("assistant", 2, Call("Read", "t"), "tool_use", side: true, model: "claude-haiku-5-5"));
    var card = new ClaudeSource(home).Look(NOW);
    Same(State.Working, card.State);
    Same("Haiku 5.5", card.Main);
    Same("Agent", card.Source);
    Write("claude/projects/b/s2.jsonl", Row("user", 5, "x"), Row("assistant", 4, Call("ExitPlanMode", "p"), "tool_use"));
    card = new ClaudeSource(home).Look(NOW);
    Same(State.Waiting, card.State);
    Same("2 active", card.Source);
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

Directory.Delete(temp, true);
Console.WriteLine($"\n{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;

/// <summary>Makes the databases to test on.</summary>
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

static class Picture
{
    public static void Draw(string into)
    {
        Directory.CreateDirectory(into);
        var now = DateTimeOffset.UtcNow;
        var thread = new Thread(() =>
        {
            ApplicationConfiguration.Initialize();
            using var popup = new Popup();
            popup.Tell([
                Cards.Of("Claude", true, [new("Claude Code", "claude-opus-5-6", Turn.Running, now), new("Agent", "claude-haiku-5-5", Turn.Running, now)], now),
                Cards.Of("Gemini", true, [new("Gemini CLI", "gemini-3-pro", Turn.Asking, now.AddMinutes(-3))], now),
                Cards.Of("Hermes", false, [], now)]);
            _ = popup.Handle;
            popup.Fit();
            using var image = new Bitmap(popup.Width, popup.Height);
            popup.DrawToBitmap(image, new(Point.Empty, popup.Size));
            image.Save(Path.Combine(into, "popup.png"), ImageFormat.Png);
            State[] states = [State.None, State.Idle, State.Working, State.Waiting, State.Error];
            using var icons = new Bitmap(states.Length * 80, 160);
            using (var g = Graphics.FromImage(icons))
                for (var i = 0; i < states.Length; i++)
                    foreach (var (top, back) in new[] { (0, Color.FromArgb(243, 243, 243)), (80, Color.FromArgb(32, 32, 32)) })
                    {
                        using var b = new SolidBrush(back);
                        g.FillRectangle(b, i * 80, top, 80, 80);
                        using var small = Look.Tray(states[i], 1, 16);
                        using var big = Look.Tray(states[i], 1, 32);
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
