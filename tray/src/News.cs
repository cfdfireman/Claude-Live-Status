namespace LiveStatus;

/// <summary>Tells what is worth a notification: a longer turn that is over, or a tool that needs the person.</summary>
public sealed class News
{
    /// <summary>An answer that comes this quickly finds the person still looking.</summary>
    static readonly TimeSpan Quick = TimeSpan.FromSeconds(15);
    readonly Dictionary<string, (State State, DateTimeOffset? Since)> _before = [];

    public IReadOnlyList<string> In(IEnumerable<Card> cards, DateTimeOffset now)
    {
        var news = new List<string>();
        cards = cards.ToList();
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
            _before[c.Name] = (c.State, since);
        }
        return news;
    }
}
