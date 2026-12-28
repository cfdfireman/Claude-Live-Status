namespace LiveStatus;

/// <summary>Looks at all three tools every other second, off the window's thread.</summary>
public sealed class Watcher(ClaudeSource claude, GeminiSource gemini, HermesSource hermes)
{
    static readonly TimeSpan Every = TimeSpan.FromSeconds(2);

    public static Watcher Default() => new(new(ClaudeSource.DefaultHome()), new(GeminiSource.DefaultFolder()), new(HermesSource.DefaultHomes()));

    public Card[] Look(DateTimeOffset now) =>
        [Safe("Claude", () => claude.Look(now)), Safe("Gemini", () => gemini.Look(now)), Safe("Hermes", () => hermes.Look(now))];

    public async Task Run(Action<Card[]> tell, CancellationToken stop)
    {
        using var timer = new PeriodicTimer(Every);
        try { do tell(Look(DateTimeOffset.UtcNow)); while (await timer.WaitForNextTickAsync(stop).ConfigureAwait(false)); }
        catch (OperationCanceledException) { }
    }

    // One tool's trouble must not hide the others.
    static Card Safe(string name, Func<Card> look)
    {
        try { return look(); }
        catch (Exception e) { return new(name, State.None, "", $"Can't be read ({e.GetType().Name})", "", null); }
    }
}
