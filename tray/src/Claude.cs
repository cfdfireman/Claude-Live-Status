using System.Text.Json;

namespace LiveStatus;

/// <summary>
/// A session of Claude Code: ~/.claude/projects/&lt;project&gt;/&lt;session&gt;.jsonl, and its agents in &lt;session&gt;/subagents.
/// Kept of it are the model, the time, whether the turn is over and the names of its steps; what was said is not.
/// </summary>
public sealed class ClaudeReader(bool isAgent) : ISessionReader
{
    // Tools that wait for the person.
    static readonly string[] Asks = ["AskUserQuestion", "ExitPlanMode"];
    // Commands carried out on the spot write rows of the person's, but start no turn.
    static readonly string[] Local = ["<local-command", "<command-", "<bash-"];
    readonly HashSet<string> _open = [];
    Turn _turn = Turn.Done;
    // An agent may end by handing its report in with a tool, and then says nothing more.
    bool _isHandedIn;

    public Turn Turn => _open.Count > 0 ? Turn.Asking : _turn;
    public string Model { get; private set; } = "";
    public DateTimeOffset? LastAt { get; private set; }
    public bool IsMain => !isAgent;
    public StepList List { get; } = new();
    /// <summary>The calls that started an agent: by them an agent is found beneath the one that started it.</summary>
    public HashSet<string> Started { get; } = [];
    /// <summary>The folder it works in, by its last name.</summary>
    public string Folder { get; private set; } = "";
    /// <summary>What it is at in a few words, for where it keeps no steps.</summary>
    public string Doing { get; private set; } = "";
    /// <summary>When the turn began: agents that ended since belong to it.</summary>
    public DateTimeOffset? Begun { get; private set; }
    /// <summary>A session can go on in another program than it began in: the last one counts.</summary>
    public string App { get; private set; } = "";

    public bool Wants(string line) => line.Contains("\"type\":\"user\"") || line.Contains("\"type\":\"assistant\"");

    public void Add(JsonElement line)
    {
        var type = line.Text("type");
        if (type is not ("user" or "assistant") || line.IsTrue("isSidechain") != isAgent) return;
        if (line.IsTrue("isMeta") || line.IsTrue("isCompactSummary") || line.Get("message") is not { } message) return;
        if (Folder == "" && line.Text("cwd") is { Length: > 0 } cwd) Folder = Files.NameOf(cwd);
        App = line.Text("entrypoint") switch
        {
            "claude-desktop" => Apps.Desktop,
            "claude-vscode" => Apps.Code,
            "cli" or "sdk-cli" => Apps.Terminal,
            "" => App,
            _ => "",
        };
        var at = Json.Later(null, line.Text("timestamp"));
        if (type == "assistant") Answered(line, message, at);
        else if (!Asked(line, message, at)) return;
        LastAt = Json.Later(LastAt, line.Text("timestamp"));
    }

    void Answered(JsonElement line, JsonElement message, DateTimeOffset? at)
    {
        if (line.IsTrue("isApiErrorMessage")) { End(Turn.Failed); return; }
        if (message.Text("model") is { Length: > 0 } model && model[0] != '<') Model = model;
        foreach (var part in message.Items("content"))
        {
            if (part.Text("type") != "tool_use") continue;
            var (tool, id) = (part.Text("name"), part.Text("id"));
            if (tool == "SubagentHandback") _isHandedIn = true;
            else if (Asks.Contains(tool)) _open.Add(id);
            else if (tool is "Agent" or "Task") Started.Add(id);
            else if (part.Get("input") is { } input)
            {
                List.Called(tool, id, input, at);
                if (About(tool, input) is { Length: > 0 } about) Doing = about;
            }
        }
        // While it is still being written there is no reason yet.
        if (message.Text("stop_reason") is not ("" or "tool_use" or "pause_turn") || _isHandedIn) End(Turn.Done);
        else _turn = Turn.Running;
    }

    bool Asked(JsonElement line, JsonElement message, DateTimeOffset? at)
    {
        var said = message.Text("content");
        foreach (var part in message.Items("content"))
        {
            if (part.Text("type") == "tool_result")
            {
                _open.Remove(part.Text("tool_use_id"));
                List.Answered(part.Text("tool_use_id"), line.Get("toolUseResult"));
            }
            else if (said.Length == 0) said = part.Text("text");
        }
        if (said.StartsWith("[Request interrupted by user", StringComparison.Ordinal)) { End(Turn.Done); return true; }
        if (Local.Any(x => said.StartsWith(x, StringComparison.Ordinal))) return false;
        if (said.Length > 0)
        {
            _open.Clear();
            _isHandedIn = false;
            // A turn also starts by itself, when an agent reports, and a message sent into a turn belongs to it.
            if (_turn != Turn.Running && !said.StartsWith("<task-notification", StringComparison.Ordinal)) { List.Begin(); (Doing, Begun) = ("", at); }
        }
        _turn = _isHandedIn ? Turn.Done : Turn.Running;
        return true;
    }

    void End(Turn how) { _open.Clear(); _turn = how; Doing = ""; }

    // The words Claude itself puts beside a command, or a file's name. Never the command: it may hold a password.
    static string About(string tool, JsonElement input)
    {
        string File(string verb) => Files.NameOf(input.Text("file_path")) is { Length: > 0 } name ? $"{verb} {name}" : $"{verb} a file";
        return StepList.Line(tool switch
        {
            "Bash" or "PowerShell" => input.Text("description") is { Length: > 0 } said ? said : "Run a command",
            "Read" => File("Read"),
            "Edit" or "MultiEdit" or "NotebookEdit" => File("Edit"),
            "Write" => File("Write"),
            "Grep" or "Glob" => "Search the files",
            "WebSearch" => "Search the web",
            "WebFetch" => "Read a web page",
            _ => "",
        });
    }
}

public sealed class ClaudeSource(string home)
{
    const int Most = 40, Deepest = 3;
    readonly LogSet _logs = new();
    readonly Dictionary<string, (DateTime At, string Id)> _sessionOf = [];
    readonly Dictionary<string, (string Call, string About)> _started = new(StringComparer.OrdinalIgnoreCase);

    public static string DefaultHome() =>
        Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") is { Length: > 0 } own ? own
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");

    public Card Look(DateTimeOffset now) => Find(now).Card("Claude", now);

    public Found Find(DateTimeOffset now)
    {
        var root = new DirectoryInfo(Path.Combine(home, "projects"));
        if (!root.Exists) return new(Directory.Exists(home), []);
        var main = new List<FileInfo>();
        // By the log of the session they belong to.
        var agents = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var project in Files.Dirs(root))
        {
            main.AddRange(Files.In(project, "*.jsonl"));
            foreach (var session in Files.Dirs(project))
            {
                var own = Files.In(new(Path.Combine(session.FullName, "subagents")), "*.jsonl").Where(f => now - f.LastWriteTimeUtc < Cards.Quiet)
                    .OrderBy(f => f.CreationTimeUtc).Take(Most).Select(f => f.FullName).ToList();
                if (own.Count > 0) agents[session.FullName + ".jsonl"] = own;
            }
        }
        // The newest always, others only while they or their agents may still be at something.
        var paths = main.OrderByDescending(f => f.LastWriteTimeUtc).Take(Most)
            .Where((f, i) => i == 0 || now - f.LastWriteTimeUtc < Cards.Unanswered || agents.ContainsKey(f.FullName)).Select(f => f.FullName).ToList();
        var isAgent = agents.Values.SelectMany(x => x).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var read = _logs.Look([.. paths, .. isAgent], p => new ClaudeReader(isAgent.Contains(p)), 32 * 1024 * 1024)
            .ToDictionary(x => x.Path, x => (ClaudeReader)x.Reader, StringComparer.OrdinalIgnoreCase);
        var hosts = Hosts();
        var sessions = paths.Where(p => read.TryGetValue(p, out var r) && r.LastAt is not null)
            .Select(p => Session(p, read[p], agents.GetValueOrDefault(p, []).Where(read.ContainsKey).Select(a => (a, read[a])).ToList(), hosts.GetValueOrDefault(Path.GetFileNameWithoutExtension(p), ""), now)).ToList();
        return new(true, sessions);
    }

    Told Session(string id, ClaudeReader main, List<(string Path, ClaudeReader Log)> agents, string host, DateTimeOffset now)
    {
        var atWork = agents.Where(a => a.Log.Turn == Turn.Running && now - a.Log.LastAt < Cards.Quiet).ToList();
        // What agents changed in tasks that are not their own, unless it was changed again since.
        var all = agents.Select(a => a.Log).Prepend(main).ToList();
        List<(Mark, string)> StepsOf(ClaudeReader log) => log.List.Steps.Select(s =>
        {
            var (mark, text, at) = (s.Mark, s.Text, s.At);
            if (s.Id is not null)
                foreach (var f in all.Where(x => x != log).SelectMany(x => x.List.Foreign).Where(f => f.Id == s.Id).OrderBy(f => f.At))
                {
                    if (at > f.At) continue;
                    (mark, at) = (f.Mark ?? mark, f.At);
                    if (f.Text.Length > 0) text = f.Text;
                }
            return (mark, text);
        }).ToList();

        // Those that ended in this turn stay in sight until the next.
        var ended = agents.Where(a => a.Log.Turn is Turn.Done or Turn.Failed && a.Log.LastAt >= main.Begun).ToList();
        var left = atWork.Concat(ended).ToList();
        IEnumerable<Sub> Under(ClaudeReader parent, int depth)
        {
            var (over, on) = (new List<Sub>(), new List<Sub>());
            foreach (var a in left.Where(a => parent.Started.Contains(StartOf(a.Path).Call)).ToList())
            {
                if (!left.Remove(a)) continue;
                if (!ended.Contains(a)) { on.AddRange(Agent(a, depth)); continue; }
                over.Add(new(Mark.Done, $"↳ {NameOf(a.Path)} · {(a.Log.Turn == Turn.Failed ? "error" : "done")}", depth));
                // Its own agents may go on without it.
                on.AddRange(Under(a.Log, depth).Where(s => s.Mark != Mark.Done));
            }
            return (over.Count > 3 ? [new(Mark.Done, $"↳ {over.Count} agents done", depth)] : over).Concat(on);
        }
        string NameOf(string path) => StartOf(path).About is { Length: > 0 } about ? about : "Agent";
        // Where no step says so, what it is doing right now.
        IEnumerable<Sub> Now(ClaudeReader log, List<(Mark Mark, string)> of, int depth) =>
            log.Turn == Turn.Running && log.Doing != "" && !of.Any(s => s.Mark == Mark.Now) ? [new(Mark.Now, log.Doing, depth)] : [];
        IEnumerable<Sub> Agent((string Path, ClaudeReader Log) a, int depth)
        {
            yield return new(Mark.Now, $"↳ {NameOf(a.Path)}", depth);
            var next = Math.Min(depth + 1, Deepest);
            var own = StepsOf(a.Log);
            foreach (var s in StepList.Few(own, next, Now(a.Log, own, next).Concat(Under(a.Log, next)).ToList())) yield return s;
        }
        var steps = StepsOf(main);
        var beneath = steps.Any(s => s.Item1 == Mark.Now) ? 1 : 0;
        var team = Under(main, beneath).ToList();
        // Where the one that started it is not known, or has ended.
        left.RemoveAll(ended.Contains);
        while (left.Count > 0) { var a = left[0]; left.RemoveAt(0); team.AddRange(Agent(a, beneath)); }

        // Its process tells the program it runs in, such as a terminal within Android Studio. The desktop app names itself.
        var app = main.App != Apps.Desktop && host != "" ? host : main.App;
        // While its agents work, a session is at work, however long it has said nothing itself.
        var turn = main.Turn is Turn.Done or Turn.Failed && atWork.Count > 0 ? Turn.Running : main.Turn;
        var lastAt = atWork.Select(a => a.Log.LastAt).Append(main.LastAt).Max();
        return new(Apps.NameOf(app) is { Length: > 0 } where ? where : "Claude Code", main.Model, turn, lastAt)
        {
            Id = id,
            Subs = StepList.Few(steps, 0, Now(main, steps, 0).Concat(team).ToList()).ToList(),
            Done = steps.Count(s => s.Item1 == Mark.Done),
            Total = steps.Count,
            Folder = main.Folder,
            App = app,
        };
    }

    // The sessions that are open now, by the small file each process of Claude Code keeps.
    Dictionary<string, string> Hosts()
    {
        var hosts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Files.In(new(Path.Combine(home, "sessions")), "*.json"))
        {
            if (!int.TryParse(Path.GetFileNameWithoutExtension(file.Name), out var pid)) continue;
            try
            {
                if (!_sessionOf.TryGetValue(file.FullName, out var known) || known.At != file.LastWriteTimeUtc)
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(file.FullName));
                    _sessionOf[file.FullName] = known = (file.LastWriteTimeUtc, doc.RootElement.Text("sessionId"));
                }
                if (known.Id != "" && Host.Of(pid) is { Length: > 0 } app) hosts[known.Id] = app;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        }
        return hosts;
    }

    // Which call started an agent, and its task in a few words: in a small file beside its log.
    (string Call, string About) StartOf(string log)
    {
        if (_started.TryGetValue(log, out var known)) return known;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(log, ".meta.json")));
            return _started[log] = (doc.RootElement.Text("toolUseId"), StepList.Line(doc.RootElement.Text("description")));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return ("", ""); }
    }
}

static class Files
{
    public static string Home(params string[] parts) => Path.Combine([Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), .. parts]);
    public static string NameOf(string folder) => Path.GetFileName(folder.TrimEnd('\\', '/'));
    public static IEnumerable<FileInfo> All(DirectoryInfo at, string pattern) =>
        at.EnumerateFiles(pattern, new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true });
    public static IEnumerable<DirectoryInfo> Dirs(DirectoryInfo at)
    {
        try { return at.Exists ? at.GetDirectories() : []; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }
    public static IEnumerable<FileInfo> In(DirectoryInfo at, string pattern)
    {
        try { return at.Exists ? at.GetFiles(pattern) : []; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }
}
