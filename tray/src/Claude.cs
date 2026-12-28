using System.Text.Json;

namespace LiveStatus;

/// <summary>
/// A session of Claude Code: ~/.claude/projects/&lt;project&gt;/&lt;session&gt;.jsonl, and its agents in &lt;session&gt;/subagents.
/// Kept of it are the model, the time and whether the turn is over; what was said is not.
/// </summary>
public sealed class ClaudeReader(bool isAgent) : ISessionReader
{
    // Tools that wait for the person.
    static readonly string[] Asks = ["AskUserQuestion", "ExitPlanMode"];
    // Commands carried out on the spot write rows of the person's, but start no turn.
    static readonly string[] Local = ["<local-command", "<command-", "<bash-"];
    readonly HashSet<string> _open = [];
    Turn _turn = Turn.Done;

    public Turn Turn => _open.Count > 0 ? Turn.Asking : _turn;
    public string Model { get; private set; } = "";
    public DateTimeOffset? LastAt { get; private set; }
    public bool IsMain => !isAgent;

    public bool Wants(string line) => line.Contains("\"type\":\"user\"") || line.Contains("\"type\":\"assistant\"");

    public void Add(JsonElement line)
    {
        var type = line.Text("type");
        if (type is not ("user" or "assistant") || line.IsTrue("isSidechain") != isAgent) return;
        if (line.IsTrue("isMeta") || line.IsTrue("isCompactSummary") || line.Get("message") is not { } message) return;
        if (type == "assistant") Answered(line, message);
        else if (!Asked(message)) return;
        LastAt = Json.Later(LastAt, line.Text("timestamp"));
    }

    void Answered(JsonElement line, JsonElement message)
    {
        if (line.IsTrue("isApiErrorMessage")) { End(Turn.Failed); return; }
        if (message.Text("model") is { Length: > 0 } model && model[0] != '<') Model = model;
        // While it is still being written there is no reason yet.
        if (message.Text("stop_reason") is not ("" or "tool_use" or "pause_turn")) { End(Turn.Done); return; }
        _turn = Turn.Running;
        foreach (var part in message.Items("content"))
            if (part.Text("type") == "tool_use" && Asks.Contains(part.Text("name"))) _open.Add(part.Text("id"));
    }

    bool Asked(JsonElement message)
    {
        var said = message.Text("content");
        foreach (var part in message.Items("content"))
        {
            if (part.Text("type") == "tool_result") _open.Remove(part.Text("tool_use_id"));
            else if (said.Length == 0) said = part.Text("text");
        }
        if (said.StartsWith("[Request interrupted by user", StringComparison.Ordinal)) { End(Turn.Done); return true; }
        if (Local.Any(x => said.StartsWith(x, StringComparison.Ordinal))) return false;
        if (said.Length > 0) _open.Clear();
        _turn = Turn.Running;
        return true;
    }

    void End(Turn how) { _open.Clear(); _turn = how; }
}

public sealed class ClaudeSource(string home)
{
    const int Most = 40;
    readonly LogSet _logs = new();

    public static string DefaultHome() =>
        Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") is { Length: > 0 } own ? own
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");

    public Card Look(DateTimeOffset now)
    {
        var root = new DirectoryInfo(Path.Combine(home, "projects"));
        if (!root.Exists) return Cards.Of("Claude", Directory.Exists(home), [], now);
        var main = new List<FileInfo>();
        var agents = new List<FileInfo>();
        foreach (var project in Files.Dirs(root))
        {
            main.AddRange(Files.In(project, "*.jsonl"));
            foreach (var session in Files.Dirs(project))
                agents.AddRange(Files.In(new(Path.Combine(session.FullName, "subagents")), "*.jsonl").Where(f => now - f.LastWriteTimeUtc < Cards.Quiet));
        }
        // The newest always, others only while they may still be at something.
        var newest = main.OrderByDescending(f => f.LastWriteTimeUtc).Take(Most).ToList();
        var paths = newest.Where((f, i) => i == 0 || now - f.LastWriteTimeUtc < Cards.Unanswered)
            .Concat(agents.OrderByDescending(f => f.LastWriteTimeUtc).Take(Most)).Select(f => f.FullName).ToList();
        var isAgent = agents.Select(f => f.FullName).ToHashSet();
        var sessions = _logs.Look(paths, p => new ClaudeReader(isAgent.Contains(p)), 4 * 1024 * 1024)
            .Where(x => x.Reader.LastAt is not null)
            .Select(x => (x.Reader.IsMain, Told: new Told(x.Reader.IsMain ? "Claude Code" : "Agent", x.Reader.Model, x.Reader.Turn, x.Reader.LastAt)))
            // An agent that is done, or failed, is its session's business.
            .Where(x => x.IsMain || x.Told.Turn == Turn.Running)
            .Select(x => x.Told).ToList();
        return Cards.Of("Claude", true, sessions, now);
    }
}

static class Files
{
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
