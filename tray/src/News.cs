namespace LiveStatus;

/// <summary>Tells what is worth a notification: a longer turn that is over, or a tool that needs the person.</summary>
public sealed class News
{
    /// <summary>An answer that comes this quickly finds the person still looking.</summary>
    static readonly TimeSpan Quick = TimeSpan.FromSeconds(15);
    /// <summary>A warning that went away and is back is told again only after this long.</summary>
    static readonly TimeSpan Again = TimeSpan.FromMinutes(30);
    readonly Dictionary<string, (State State, DateTimeOffset? Since)> _before = [];
    readonly Dictionary<string, DateTimeOffset> _warned = [];

    public IReadOnlyList<string> In(IEnumerable<Card> cards, DateTimeOffset now)
    {
        var news = new List<string>();
        cards = cards.ToList();
        foreach (var old in _warned.Where(w => now - w.Value > Again).Select(w => w.Key).ToList()) _warned.Remove(old);
        // One that was switched off starts afresh.
        foreach (var gone in _before.Keys.Except(cards.Select(c => c.Name)).ToList()) _before.Remove(gone);
        foreach (var c in cards)
        {
            var isKnown = _before.TryGetValue(c.Name, out var was);
            // Counted from the first sign of work, through any question in between.
            DateTimeOffset? since = c.State is State.Working or State.Maybe or State.Waiting ? was.Since ?? now : null;
            if (isKnown && c.State != was.State)
            {
                if (c.State == State.Waiting) news.Add($"{c.Name} needs you");
                else if (c.State == State.Error) news.Add($"{c.Name} stopped with an error");
                else if (c.State == State.Idle && was.Since is { } from && now - from >= Quick) news.Add($"{c.Name} is done");
            }
            foreach (var (session, warn) in c.Warns)
            {
                var key = $"{c.Name}|{session}|{warn.Kind}";
                if (!_warned.ContainsKey(key)) news.Add($"{c.Name} {warn.News}. {warn.Text}");
                _warned[key] = now;
            }
            _before[c.Name] = (c.State, since);
        }
        return news;
    }
}
