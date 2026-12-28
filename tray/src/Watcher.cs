namespace LiveStatus;

/// <summary>Looks at the tools that are switched on every other second, off the window's thread.</summary>
public sealed class Watcher(IReadOnlyList<Provider> providers, Settings settings)
{
    static readonly TimeSpan Every = TimeSpan.FromSeconds(2);
    readonly SemaphoreSlim _wake = new(0);

    public Card[] Look(DateTimeOffset now)
    {
        var (offTools, offApps) = (settings.OffTools, settings.OffApps);
        return providers.Where(p => !offTools.Contains(p.Id)).Select(p => One(p, offApps, now)).ToArray();
    }

    /// <summary>Something was switched on or off: look at once.</summary>
    public void Wake() => _wake.Release();

    public async Task Run(Action<Card[]> tell, CancellationToken stop)
    {
        try
        {
            while (true)
            {
                tell(Look(DateTimeOffset.UtcNow));
                await _wake.WaitAsync(Every, stop).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
    }

    static Card One(Provider p, IReadOnlyCollection<string> offApps, DateTimeOffset now)
    {
        try
        {
            var found = p.Find(now);
            // One whose program is not known always shows.
            var shown = found.Sessions.Where(s => s.App == "" || !offApps.Contains(s.App)).ToList();
            if (shown.Count == 0 && found.Sessions.Count > 0) return new(p.Name, State.None, "", "Only in apps that are switched off", "", null);
            return (found with { Sessions = shown }).Card(p.Name, now) with { IsThere = found.IsThere };
        }
        // One tool's trouble must not hide the others.
        catch (Exception e) { return new(p.Name, State.None, "", $"Can't be read ({e.GetType().Name})", "", null); }
    }
}
