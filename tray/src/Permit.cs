using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LiveStatus;

/// <summary>What a tool asks permission for. Text is all it told of it; IsWhole is false where that is more than can be shown.</summary>
public sealed record Plea(string By, string Tool, string Folder, string Text, bool IsWhole, Seat Seat, TimeSpan Patience);
/// <summary>None leaves it to the tool's own question.</summary>
public enum Reply { None, Allow, Deny }

/// <summary>
/// Lets a person answer Claude Code's and Codex's questions for permission here. Off unless it was switched on. The tool then runs this app for each such
/// question; it passes the question on to the app that is running, over a pipe only the same person on this PC can use, and gives back their answer. With no
/// answer, for whatever reason, the tool asks as it always does: nothing is ever allowed but by a click. Nothing of it is kept or leaves this PC.
/// </summary>
public static class Permit
{
    public const string Argument = "--emberjar-allow";
    const int Largest = 1 << 20, MostShown = 20_000, LongestName = 300, LongestFolder = 1000;
    // These want more than a yes: an answer, or a plan that was read.
    static readonly string[] Never = ["AskUserQuestion", "ExitPlanMode"];
    /// <summary>Shorter than the tools themselves wait. Codex does not show its own question before this one is over.</summary>
    public static readonly TimeSpan ForClaude = TimeSpan.FromSeconds(110), ForCodex = TimeSpan.FromSeconds(50);

    public static IReadOnlyList<DocsHook.Place> Places() =>
    [
        new("Claude Code", Path.Combine(ClaudeSource.DefaultHome(), "settings.json"), "PermissionRequest", 120, () => Directory.Exists(ClaudeSource.DefaultHome()), DocsHook.Form.Alone, Argument),
        new("Codex", Path.Combine(CodexSource.DefaultHome(), "hooks.json"), "PermissionRequest", 60, () => Directory.Exists(CodexSource.DefaultHome()), DocsHook.Form.Shell, Argument),
    ];

    /// <summary>Whether it is asked here. Else the tool asks by itself: also where the person wants quiet, plays, or sits right before it.</summary>
    public static bool IsWanted(Settings settings, Plea plea, DateTimeOffset now, Func<Seat, bool> isSeen, Func<bool> isFilled) => settings.Permits && !settings.IsQuiet(now) && !isSeen(plea.Seat) && !isFilled();

    public static string PipeName() => "live-status-allow-" + WindowsIdentity.GetCurrent().User!.Value;

    // ---- Run by the tool ----

    /// <summary>Its answer is a yes or a no only where a person gave it. All else is no answer.</summary>
    public static async Task Run(Stream from, Stream to, string? name = null, TimeSpan? patience = null)
    {
        try
        {
            using var stop = new CancellationTokenSource(patience ?? ForClaude + TimeSpan.FromSeconds(5));
            using var all = new MemoryStream();
            var part = new byte[16384];
            for (int n; (n = await from.ReadAsync(part, stop.Token).ConfigureAwait(false)) > 0;) { all.Write(part, 0, n); if (all.Length > Largest) return; }
            if (Read(all.ToArray(), 0) is null) return;
            using var pipe = new NamedPipeClientStream(".", name ?? PipeName(), PipeDirection.InOut, PipeOptions.Asynchronous);
            await pipe.ConnectAsync(1000, stop.Token).ConfigureAwait(false);
            if (!IsMine(pipe.GetAccessControl())) return;
            await pipe.WriteAsync((byte[])[.. BitConverter.GetBytes((int)all.Length), .. all.ToArray()], stop.Token).ConfigureAwait(false);
            var said = new byte[1];
            if (await pipe.ReadAsync(said, stop.Token).ConfigureAwait(false) == 1 && Answer((Reply)said[0]) is { Length: > 0 } answer) await to.WriteAsync(Encoding.UTF8.GetBytes(answer), stop.Token).ConfigureAwait(false);
        }
        // The app does not run, or has ended.
        catch (Exception e) when (e is IOException or TimeoutException or OperationCanceledException or UnauthorizedAccessException or ObjectDisposedException) { }
    }

    /// <summary>Whether this person's own app is at the other end. Windows' own check for this takes the administrators for the person where the tool was started as one, and would then refuse the app.</summary>
    public static bool IsMine(PipeSecurity line) => WindowsIdentity.GetCurrent().User!.Equals(line.GetOwner(typeof(SecurityIdentifier)));

    public static string Answer(Reply say) => say is not (Reply.Allow or Reply.Deny) ? "" : new JsonObject
    {
        ["hookSpecificOutput"] = new JsonObject
        {
            ["hookEventName"] = "PermissionRequest",
            ["decision"] = say == Reply.Allow ? new JsonObject { ["behavior"] = "allow" }
                : new JsonObject { ["behavior"] = "deny", ["message"] = "The person said no to this. Do not try the same in another way: ask them what to do instead." },
        },
    }.ToJsonString();

    // ---- What is asked ----

    /// <summary>Null where it is no question this app answers.</summary>
    public static Plea? Read(byte[] json, int pid)
    {
        try
        {
            using var doc = JsonDocument.Parse(new ReadOnlyMemory<byte>(json));
            var e = doc.RootElement;
            if (e.ValueKind != JsonValueKind.Object || e.Text("hook_event_name") != "PermissionRequest" || e.Text("tool_name") is not { Length: > 0 } tool || Never.Contains(tool)) return null;
            var (text, folder, isCodex) = (Words(e.Get("tool_input")), e.Text("cwd") ?? "", e.Get("turn_id") is not null);
            // Of the apps with many chats nobody can say which one is in front.
            var app = pid > 0 && Host.Of(pid) is { Length: > 0 } known ? known : Apps.Desktop;
            var link = app == Apps.Code && !isCodex ? Seat.ClaudeInCode(e.Text("session_id")) : "";
            static string Start(string s, int most) => s.Length > most ? s[..most] + "…" : s;
            return new(isCodex ? "Codex" : "Claude Code", Start(tool, LongestName), Start(folder, LongestFolder), text.Length > MostShown ? text[..MostShown] : text, text.Length <= MostShown && tool.Length <= LongestName && folder.Length <= LongestFolder, new(app, pid, Files.NameOf(folder), link), isCodex ? ForCodex : ForClaude);
        }
        catch (JsonException) { return null; }
    }

    /// <summary>All of it in words: a command first, as it is, and then the rest by name. Nothing is left out, and nothing in it can pass for something else.</summary>
    public static string Words(JsonElement? input)
    {
        if (input is not { ValueKind: not JsonValueKind.Null } all) return "It did not say for what.";
        if (all.ValueKind != JsonValueKind.Object) return Clean(all.ToString());
        List<string> parts = [];
        foreach (var p in all.EnumerateObject().OrderBy(p => p.Name == "command" ? 0 : 1))
        {
            var value = Clean(p.Value.ValueKind == JsonValueKind.String ? p.Value.Words() : p.Value.GetRawText());
            parts.Add(p.Name == "command" && parts.Count == 0 && p.Value.ValueKind == JsonValueKind.String ? value : value.Contains('\n') ? $"{Clean(p.Name)}:\n{value}" : $"{Clean(p.Name)}: {value}");
        }
        return parts.Count == 0 ? "It did not say for what." : string.Join("\n\n", parts);
    }

    // Line by line, as lines are meant. Long stretches of nothing would push what comes after them out of sight.
    static string Clean(string s)
    {
        List<string> lines = [];
        var empty = 0;
        void Gap() { if (empty > 2) lines.Add($"({empty} empty lines)"); else for (var i = 0; i < empty; i++) lines.Add(""); empty = 0; }
        foreach (var raw in s.Replace("\r\n", "\n").Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(raw) && raw.All(c => c is ' ' or '\t')) { empty++; continue; }
            Gap();
            lines.Add(System.Text.RegularExpressions.Regex.Replace(Wish.Plain(raw.Replace("\t", "    ")), " {60,}", m => $" ({m.Length} spaces) "));
        }
        Gap();
        return string.Join('\n', lines);
    }
}

/// <summary>Takes the questions in, and asks the person one at a time.</summary>
public sealed class Pleas(Func<Plea, bool> wants, Func<Plea, CancellationToken, Task<Reply>> ask, string? name = null) : IDisposable
{
    const int MostWaiting = 5, Largest = 1 << 20;
    readonly CancellationTokenSource _end = new();
    readonly SemaphoreSlim _one = new(1);
    int _waiting;
    public bool IsBusy => Volatile.Read(ref _waiting) > 0;

    // Several lines are open at once: agents that work side by side ask in the same moment, and a tool waits only briefly for one.
    public void Start() { for (var i = 0; i < MostWaiting; i++) _ = Task.Run(Listen); }
    async Task Listen()
    {
        while (!_end.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = NamedPipeServerStreamAcl.Create(name ?? Permit.PipeName(), PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, Runner.Access());
                await pipe.WaitForConnectionAsync(_end.Token).ConfigureAwait(false);
                var own = pipe;
                _ = Task.Run(() => Serve(own));
            }
            catch (OperationCanceledException) { pipe?.Dispose(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { pipe?.Dispose(); await Task.Delay(1000).ConfigureAwait(false); }
        }
    }
    public void Dispose() => _end.Cancel();

    async Task Serve(NamedPipeServerStream pipe)
    {
        await using var _ = pipe.ConfigureAwait(false);
        var say = Reply.None;
        try
        {
            using var soon = CancellationTokenSource.CreateLinkedTokenSource(_end.Token);
            soon.CancelAfter(5000);
            var head = new byte[4];
            await pipe.ReadExactlyAsync(head, soon.Token).ConfigureAwait(false);
            if (BitConverter.ToInt32(head) is var length && length is <= 0 or > Largest) return;
            var body = new byte[length];
            await pipe.ReadExactlyAsync(body, soon.Token).ConfigureAwait(false);
            if (Permit.Read(body, Runner.PidOf(pipe)) is { } plea && wants(plea)) say = await Ask(plea, pipe).ConfigureAwait(false);
        }
        // Whatever goes wrong is no answer, and the tool asks by itself.
        catch (Exception) { say = Reply.None; }
        try { await pipe.WriteAsync((byte[])[(byte)say]).ConfigureAwait(false); pipe.WaitForPipeDrain(); }
        catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { }
    }

    // Once it was answered in the tool itself, the one who asked is gone, and so is the question.
    async Task<Reply> Ask(Plea plea, NamedPipeServerStream pipe)
    {
        using var gone = CancellationTokenSource.CreateLinkedTokenSource(_end.Token);
        if (Interlocked.Increment(ref _waiting) > MostWaiting) { Interlocked.Decrement(ref _waiting); return Reply.None; }
        gone.CancelAfter(plea.Patience);
        var since = System.Diagnostics.Stopwatch.StartNew();
        var leaves = Runner.Gone(pipe, gone);
        try
        {
            await _one.WaitAsync(gone.Token).ConfigureAwait(false);
            try { return wants(plea) ? await ask(plea with { Patience = plea.Patience - since.Elapsed }, gone.Token).ConfigureAwait(false) : Reply.None; } finally { _one.Release(); }
        }
        finally { Interlocked.Decrement(ref _waiting); await gone.CancelAsync().ConfigureAwait(false); await leaves.ConfigureAwait(false); }
    }
}
