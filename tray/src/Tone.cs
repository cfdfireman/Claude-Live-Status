namespace LiveStatus;

/// <summary>The two tones of the panel: a short one when a tool is done, a double one when it needs the person.</summary>
public static class Tone
{
    // Held on to, so that it is not cleared away while it plays.
    static System.Media.SoundPlayer? _player;

    public static bool IsAsking(string news) => news.EndsWith("needs you", StringComparison.Ordinal) || news.EndsWith("with an error", StringComparison.Ordinal) || news.Contains(" may be stuck. ") || news.Contains(" may be going around in circles. ");

    public static Stream? Of(bool isAsking) => typeof(Tone).Assembly.GetManifestResourceStream(isAsking ? "ask.wav" : "done.wav");

    public static Action<Stream> Player { get; set; } = tone => { _player = new(tone); _player.Play(); };

    public static void Play(bool isAsking)
    {
        try { if (Of(isAsking) is { } tone) Player(tone); }
        catch (Exception e) when (e is InvalidOperationException or IOException or TimeoutException) { }
    }
}
