namespace LiveStatus;

/// <summary>Something worth a notice or a tone, by its kind, each of which the person can switch off. Seat is where a click on it leads.</summary>
public sealed record Notice(string Kind, string Text, Seat? Seat = null, bool IsGood = false)
{
    public const string Done = "done", Asks = "asks", Error = "error", Trouble = "trouble", Limit = "limit";
    public static readonly (string Kind, string Name, string Tip)[] Kinds =
    [
        (Done, "It is done", "When a longer turn has ended."),
        (Asks, "It needs me", "When a tool has a question, or waits for a permission its files tell of."),
        (Error, "It stopped with an error", "Such as when its AI model could not be reached."),
        (Trouble, "It may be stuck or full", "When a session goes around in circles, hangs, or has nearly filled its memory."),
        (Limit, "A usage limit is used up or back", "When a limit of your plan is reached, and when you can go on. For Claude this needs the Live Status plugin."),
    ];

    /// <summary>What is left to tell of it all: by the kinds that are on, whether the person wants quiet, and what they have before them anyway.</summary>
    public static IReadOnlyList<Notice> For(Settings settings, IReadOnlyList<Notice> all, DateTimeOffset now, Func<Seat?, bool> isSeen) => settings.IsQuiet(now) ? [] :
        [.. all.Where(n => !settings.OffAlerts.Contains(n.Kind) && !(settings.QuietWhenSeen && n.Kind is Done or Asks or Error && isSeen(n.Seat)))];

    public override string ToString() => Text;
}

/// <summary>Tells what is worth a notification: a longer turn that is over, or a tool that needs the person.</summary>
public sealed class News
{
    /// <summary>An answer that comes this quickly finds the person still looking.</summary>
    static readonly TimeSpan Quick = TimeSpan.FromSeconds(15);
    /// <summary>A warning that went away and is back is told again only after this long.</summary>
    static readonly TimeSpan Again = TimeSpan.FromMinutes(30);
    readonly Dictionary<string, (State State, DateTimeOffset? Since)> _before = [];
    readonly Dictionary<string, DateTimeOffset> _warned = [];
    // The limits that are used up, by tool and name.
    readonly HashSet<(string Tool, string Limit)> _full = [];

    public IReadOnlyList<Notice> In(IEnumerable<Card> cards, DateTimeOffset now)
    {
        var news = new List<Notice>();
        cards = cards.ToList();
        foreach (var old in _warned.Where(w => now - w.Value > Again).Select(w => w.Key).ToList()) _warned.Remove(old);
        // One that was switched off starts afresh.
        foreach (var gone in _before.Keys.Except(cards.Select(c => c.Name)).ToList()) { _before.Remove(gone); _full.RemoveWhere(f => f.Tool == gone); }
        foreach (var c in cards)
        {
            var isKnown = _before.TryGetValue(c.Name, out var was);
            // Counted from the first sign of work, through any question in between.
            DateTimeOffset? since = c.State is State.Working or State.Maybe or State.Waiting ? was.Since ?? now : null;
            // What was put away is not done, only out of sight.
            if (isKnown && c.State != was.State && !c.IsPutAway)
            {
                if (c.State == State.Waiting) news.Add(new(Notice.Asks, $"{c.Name} needs you", c.Seat));
                else if (c.State == State.Error) news.Add(new(Notice.Error, $"{c.Name} stopped with an error", c.Seat));
                else if (c.State == State.Idle && was.Since is { } from && now - from >= Quick) news.Add(new(Notice.Done, $"{c.Name} is done", c.Seat, true));
            }
            foreach (var (session, warn) in c.Warns)
            {
                var key = $"{c.Name}|{session}|{warn.Kind}";
                if (!_warned.ContainsKey(key)) news.Add(new(Notice.Trouble, $"{c.Name} {warn.News}. {warn.Text}", IsGood: warn.Kind == Warn.Full));
                _warned[key] = now;
            }
            news.AddRange(LimitsOf(c, isKnown, now));
            _before[c.Name] = (c.State, since);
        }
        return news;
    }

    // At the first look they only get known: that one is used up is then no news, that it is back will be.
    List<Notice> LimitsOf(Card c, bool isKnown, DateTimeOffset now)
    {
        List<Notice> news = [];
        bool IsFull(Limit l) => l.Used >= 100 && !(l.Resets <= now);
        foreach (var l in c.Limits)
            if (IsFull(l)) { if (_full.Add((c.Name, l.Name)) && isKnown) news.Add(new(Notice.Limit, $"{c.Name} has used up a limit: {l.Name}.{(l.Resets is { } at ? $" It is back in {Limits.Until(at - now)}." : "")}")); }
            // While another one is used up, nothing can be done yet.
            else if (_full.Remove((c.Name, l.Name)) && !c.Limits.Any(IsFull)) news.Add(new(Notice.Limit, $"{c.Name} can go on: its limit ({l.Name}) is back.", IsGood: true));
        return news;
    }
}
