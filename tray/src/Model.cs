namespace LiveStatus;

/// <summary>Where a tool's newest turn stands, as its own files tell it.</summary>
/// Unsure: a call has had no answer for a while, which is a slow command or an approval the tool does not write down.
public enum Turn { Done, Running, Unsure, Asking, Failed }

/// <summary>What is shown. Ordered by urgency: the tray icon takes the highest.</summary>
public enum State { None, Quiet, Idle, Working, Error, Maybe, Waiting }

/// <summary>What one session says of itself: never what was said in it, and of its work only the names of the steps.</summary>
public sealed record Told(string Source, string Model, Turn Turn, DateTimeOffset? LastAt)
{
    public IReadOnlyList<Sub> Subs { get; init; } = [];
    public int Done { get; init; }
    public int Total { get; init; }
    public string Folder { get; init; } = "";
    /// <summary>The program it runs in, one of Apps, or empty where that is not known.</summary>
    public string App { get; init; } = "";
}

public sealed record Card(string Name, State State, string Word, string Main, string Source, DateTimeOffset? LastAt)
{
    public IReadOnlyList<Sub> Subs { get; init; } = [];
    public bool IsThere { get; init; } = true;
}

public static class Cards
{
    /// <summary>After this long without a sign, an unfinished turn is no longer called working.</summary>
    public static readonly TimeSpan Quiet = TimeSpan.FromMinutes(10);
    /// <summary>A question may stay open for longer, but not for ever: its window may be gone.</summary>
    public static readonly TimeSpan Unanswered = TimeSpan.FromHours(2);

    /// <summary>A call without an answer for this long may be waiting for the person.</summary>
    public static readonly TimeSpan Slow = TimeSpan.FromSeconds(20);
    static readonly TimeSpan Unsettled = TimeSpan.FromMinutes(30);

    const int MostSubs = 14;

    public static State StateOf(Told told, DateTimeOffset now)
    {
        var silence = told.LastAt is { } at ? now - at : TimeSpan.MaxValue;
        return told.Turn switch
        {
            Turn.Asking => silence < Unanswered ? State.Waiting : State.Quiet,
            Turn.Unsure => silence < Unsettled ? State.Maybe : State.Quiet,
            Turn.Running => silence < Quiet ? State.Working : State.Quiet,
            // An old error is no news.
            Turn.Failed => silence < Quiet ? State.Error : State.Idle,
            _ => State.Idle,
        };
    }

    /// <summary>One card for all sessions of a tool: the most urgent one that is active, or else the newest.</summary>
    public static Card Of(string name, bool isThere, IReadOnlyList<Told> sessions, DateTimeOffset now, string? problem = null)
    {
        if (sessions.Count == 0)
            return new(name, State.None, "", problem ?? (isThere ? "No session yet" : "Not found on this computer"), "", null) { IsThere = isThere };
        var all = sessions.Select(told => (told, state: StateOf(told, now))).OrderByDescending(x => x.told.LastAt).ToList();
        var active = all.Where(x => x.state >= State.Working).ToList();
        var (shown, state) = active.Count > 0 ? active.MaxBy(x => x.state) : all[0];
        var word = state switch
        {
            State.Waiting => "needs you",
            State.Maybe => "may need you",
            State.Working => "working",
            State.Error => "stopped with an error",
            State.Quiet => "no recent activity",
            _ => "idle",
        };
        var source = active.Count > 1 ? $"{active.Count} sessions" : shown.Source;
        if (state >= State.Working && active.Count == 1 && shown.Total > 0) word += $" · {shown.Done} of {shown.Total}";
        // With several at work each has its folder's name above its steps.
        var subs = active.Count < 2 ? active.SelectMany(x => x.told.Subs)
            : active.OrderByDescending(x => x.state).Where(x => x.told.Subs.Count > 0)
                .SelectMany(x => x.told.Subs.Prepend(new(Mark.Note, $"{x.told.Folder}{(x.told.Total > 0 ? $" · {x.told.Done} of {x.told.Total}" : "")}")));
        return new(name, state, word, ModelText(shown.Model), source, shown.LastAt) { Subs = Fit(subs.ToList()) };
    }

    static List<Sub> Fit(List<Sub> subs) =>
        subs.Count <= MostSubs ? subs : [.. subs.Take(MostSubs - 1), new(Mark.Note, $"{subs.Count - MostSubs + 1} more")];

    /// <summary>A model as a person calls it: claude-opus-5-6 is Opus 5.6.</summary>
    public static string ModelText(string id)
    {
        var bare = id[(id.LastIndexOf('/') + 1)..];
        if (bare.Length == 0) return "Model not known";
        var claude = System.Text.RegularExpressions.Regex.Match(bare, @"^claude-([a-z]+)-(\d+)(?:-(\d{1,2})(?!\d))?");
        if (claude.Success)
            return $"{Capital(claude.Groups[1].Value)} {claude.Groups[2].Value}{(claude.Groups[3].Success ? "." + claude.Groups[3].Value : "")}";
        return bare.StartsWith("gemini-", StringComparison.OrdinalIgnoreCase) ? string.Join(' ', bare.Split('-').Select(Capital)) : bare;
    }

    public static string Ago(DateTimeOffset? at, DateTimeOffset now)
    {
        if (at is null) return "";
        var min = (int)Math.Max(0, (now - at.Value).TotalMinutes);
        return min < 1 ? "just now" : min < 60 ? $"{min} min ago" : min < 1440 ? $"{min / 60} h ago" : $"{min / 1440} d ago";
    }

    static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
