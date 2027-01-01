using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace LiveStatus;

/// <summary>What a command gets to read besides its arguments. Open: nothing yet, but there may come something.</summary>
public enum Input { None, Some, Open }
/// <summary>What the person is asked about: which program wants to run what, where, with which credentials.</summary>
public sealed record Wish(string By, string[] Above, string Program, string[] Args, string Folder, string Why, Credential[] With)
{
    /// <summary>Whether something is passed on to the command that the question does not show.</summary>
    public Input Input { get; init; }
    public string Command => string.Join(' ', Args.Prepend(Args.Length == 0 ? Program : Path.GetFileName(Program)).Select(Quoted));
    public static string Quoted(string a) => a != "" && !a.Any(c => char.IsWhiteSpace(c) || c == '"') ? a : $"\"{a.Replace("\"", "\\\"")}\"";
    /// <summary>So that nothing in it can look like something else: signs that can't be seen, or that turn the direction around, are written out.</summary>
    public static string Plain(string s) => string.Concat(s.EnumerateRunes().Select(r => Rune.IsControl(r) || Rune.GetUnicodeCategory(r) is System.Globalization.UnicodeCategory.Format or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator ? $"\\u{r.Value:x4}" : r.ToString()));
    /// <summary>These do whatever their arguments or a file say, also something with the credential itself.</summary>
    public bool IsOpenEnded => Path.GetFileNameWithoutExtension(Program).ToLowerInvariant() is "cmd" or "powershell" or "pwsh" or "bash" or "sh" or "wsl" or "node" or "python" or "py" or "python3" or "ruby" or "perl" or "npx" or "npm" or "bun" or "deno" or "make" or "dotnet";
}
/// <summary>The person's answer. Without a key it was no.</summary>
public sealed record Verdict(byte[]? Key, bool IsForAnHour = false, bool IsLate = false);

/// <summary>
/// Runs commands that need a credential. The emberjar program only passes on which command, where and why, and gets back what it printed. The
/// command itself is started here, so neither that program nor the AI tool that called it ever has the credential.
/// </summary>
public sealed class Runner(Vault vault, Func<Wish, CancellationToken, Task<Verdict>> ask, string? name = null, Func<DateTimeOffset>? clock = null) : IDisposable
{
    /// <summary>For what emberjar itself says no to.</summary>
    public const int Refused = 125;
    const int Largest = 1 << 20, MostWaiting = 5;
    static readonly TimeSpan Hour = TimeSpan.FromHours(1);
    sealed class No(string words, string how = "") : Exception(words) { public string How => how; }
    readonly CancellationTokenSource _end = new();
    readonly SemaphoreSlim _one = new(1);
    readonly Dictionary<string, (DateTimeOffset Until, string[] Boxes, string[] Values)> _allowed = [];
    int _waiting, _going;
    /// <summary>A command runs, or waits for an answer.</summary>
    public bool IsBusy => Volatile.Read(ref _waiting) + Volatile.Read(ref _going) > 0;

    public static string PipeName() => "emberjar-" + WindowsIdentity.GetCurrent().User!.Value;
    /// <summary>Only for programs of the same person on this PC. Said outright, as Windows would name the administrators where the app was started as one, and emberjar takes only the person's own.</summary>
    public static PipeSecurity Access()
    {
        var (me, access) = (WindowsIdentity.GetCurrent().User!, new PipeSecurity());
        access.SetOwner(me);
        access.AddAccessRule(new(me, PipeAccessRights.FullControl, AccessControlType.Allow));
        return access;
    }
    DateTimeOffset Now => clock?.Invoke() ?? DateTimeOffset.UtcNow;

    public void Start() => _ = Task.Run(async () =>
    {
        while (!_end.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = NamedPipeServerStreamAcl.Create(name ?? PipeName(), PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, Access());
                await pipe.WaitForConnectionAsync(_end.Token).ConfigureAwait(false);
                var own = pipe;
                _ = Task.Run(() => Serve(own));
            }
            catch (OperationCanceledException) { pipe?.Dispose(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { pipe?.Dispose(); await Task.Delay(1000).ConfigureAwait(false); }
        }
    });
    public void Dispose() { _end.Cancel(); Forget(); }

    /// <summary>What was allowed for an hour no longer is.</summary>
    public void Forget() { lock (_allowed) _allowed.Clear(); }
    public int Allowed { get { lock (_allowed) return _allowed.Count(a => a.Value.Until > Now); } }

    // --- the line to the emberjar program: a letter, a length, and that many bytes ---
    static async Task<(char Kind, byte[] Body)?> Read(Stream s, CancellationToken stop)
    {
        var head = new byte[5];
        try
        {
            await s.ReadExactlyAsync(head, stop).ConfigureAwait(false);
            var length = BitConverter.ToInt32(head, 1);
            if (length is < 0 or > Largest) return null;
            var body = new byte[length];
            await s.ReadExactlyAsync(body, stop).ConfigureAwait(false);
            return ((char)head[0], body);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException) { return null; }
    }
    sealed class Line(Stream s)
    {
        readonly SemaphoreSlim _own = new(1);
        public async Task Send(char kind, byte[] body)
        {
            await _own.WaitAsync().ConfigureAwait(false);
            try { await s.WriteAsync((byte[])[(byte)kind, .. BitConverter.GetBytes(body.Length), .. body]).ConfigureAwait(false); }
            catch (Exception e) when (e is IOException or ObjectDisposedException) { }
            finally { _own.Release(); }
        }
        public Task Say(string words) => Send('M', Encoding.UTF8.GetBytes(words));
        public Task Quit(int code) => Send('Q', BitConverter.GetBytes(code));
    }
    static string[]? Strings(byte[] body)
    {
        try
        {
            using var r = new BinaryReader(new MemoryStream(body), Encoding.UTF8);
            var n = r.ReadInt32();
            return n is < 0 or > 2000 ? null : [.. Enumerable.Range(0, n).Select(_ => r.ReadString())];
        }
        catch (Exception e) when (e is IOException or FormatException) { return null; }
    }

    async Task Serve(NamedPipeServerStream pipe)
    {
        await using var _ = pipe.ConfigureAwait(false);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(_end.Token);
        var line = new Line(pipe);
        try
        {
            if (await Read(pipe, stop.Token).ConfigureAwait(false) is not { } first) return;
            var said = Strings(first.Body);
            if (first.Kind == 'L') { await line.Send('O', Encoding.UTF8.GetBytes(await List().ConfigureAwait(false) + "\n")).ConfigureAwait(false); await line.Quit(0).ConfigureAwait(false); }
            // Folder, why, how many names, the names, the command.
            else if (first.Kind == 'R' && said is [var folder, var why, var count, ..] && int.TryParse(count, out var n) && n is > 0 and <= 10 && said.Length > 3 + n)
            {
                GetNamedPipeClientProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out var pid);
                await line.Quit(await Run(pipe, line, stop, folder, why, said[3..(3 + n)], said[(3 + n)..], Host.Above(pid)).ConfigureAwait(false)).ConfigureAwait(false);
            }
            else { await line.Say("emberjar and the tray app do not fit together. Restart the tray app.").ConfigureAwait(false); await line.Quit(Refused).ConfigureAwait(false); }
        }
        catch (Exception e) when (e is VaultProblem or No) { await line.Say(e.Message).ConfigureAwait(false); await line.Quit(Refused).ConfigureAwait(false); }
        catch (OperationCanceledException) { }
        // One command that goes wrong must not take the tray app with it. What happened goes to the one who asked.
        catch (Exception e) { await line.Say($"That did not work: {e.GetType().Name}.").ConfigureAwait(false); await line.Quit(Refused).ConfigureAwait(false); }
        // Without this the last words can be lost when the pipe closes.
        try { pipe.WaitForPipeDrain(); } catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { }
    }

    async Task<string> List()
    {
        var all = (await vault.Here().ConfigureAwait(false)).Items;
        return all.Length == 0 ? "There are no credentials yet. The person adds them in the tray app, under Vault."
            : string.Join('\n', all.Select(c => $"{c.Name}  as {c.Env}{(c.About == "" ? "" : $"  {c.About}")}{(c.Only.Length == 0 ? "" : $"  (only for: {string.Join(", ", c.Only)})")}"));
    }

    // --- one command ---
    async Task<int> Run(Stream pipe, Line line, CancellationTokenSource stop, string folder, string why, string[] names, string[] command, string[] above)
    {
        var by = AiOf(above);
        var shown = string.Join(' ', command.Select(Wish.Quoted));
        try
        {
            names = [.. names.Distinct()];
            var all = (await vault.Here().ConfigureAwait(false)).Items;
            var with = names.Select(n => all.FirstOrDefault(c => c.Name == n) ?? throw new No($"There is no credential named {n}. emberjar list shows what there is.", "")).ToArray();
            if (with.DistinctBy(c => c.Env.ToUpperInvariant()).Count() < with.Length) throw new No("Two of these credentials use the same environment variable. Use one at a time.", "refused");
            if (!Path.IsPathFullyQualified(folder) || !Directory.Exists(folder)) throw new No("That folder does not exist.", "refused");
            var path = SearchPath();
            var program = Find(command[0], folder, path) ?? throw new No($"{command[0]} was not found. Give the full path.", "refused");
            if (with.FirstOrDefault(c => !IsAllowed(c.Only, command)) is { } not) throw new No($"{not.Name} is only for commands that begin with {string.Join(" or ", not.Only)}.", "refused");
            var isScript = Path.GetExtension(program).ToLowerInvariant() is ".cmd" or ".bat";
            // cmd.exe would read these as something else than what the person was shown.
            if (isScript && command.Skip(1).Any(a => a.Any(c => "\"&|<>^%!\r\n".Contains(c)))) throw new No($"{Path.GetFileName(program)} is a batch file. With it, arguments can't have any of \" & | < > ^ % ! in them.", "refused");
            var wish = new Wish(by, above, program, command[1..], folder, why, with) { Input = await Ready(pipe, stop.Token).ConfigureAwait(false) };

            // What the person was asked about must be all there is to it: the very same command, in the same folder, by the same program file.
            var same = string.Join('\0', [folder, program, .. names, "", .. command]);
            // What it is given to read can make another command of it, so with that it is asked each time.
            var values = wish.Input == Input.Some ? null : Remembered(same, with);
            var (how, isAgain) = ("again", values is not null);
            if (values is null)
            {
                await line.Say($"Waiting for the person to allow this on {Environment.MachineName}...").ConfigureAwait(false);
                var said = await Ask(wish, pipe, stop).ConfigureAwait(false);
                if (said.Key is null) throw new No(said.IsLate ? "Nobody answered within 5 minutes, so the command did not run." : "The person said no, so the command did not run. Do not ask again in another way: ask them what to do instead.", said.IsLate ? "late" : "no");
                try { values = [.. with.Select(c => vault.Open(said.Key, c))]; } finally { Array.Clear(said.Key); }
                how = said.IsForAnHour && wish.Input != Input.Some ? "hour" : "once";
                if (how == "hour") lock (_allowed) _allowed[same] = (Now + Hour, [.. with.Select(c => c.Box)], values);
            }
            _ = vault.Used(names, how, by, shown, why);
            Interlocked.Increment(ref _going);
            try { return await Start(pipe, line, stop, wish, values, path, !isAgain).ConfigureAwait(false); } finally { Interlocked.Decrement(ref _going); }
        }
        catch (No e) { if (e.How != "") _ = vault.Used(names, e.How, by, shown, why); throw; }
    }

    string[]? Remembered(string same, Credential[] with)
    {
        lock (_allowed)
        {
            foreach (var old in _allowed.Where(a => a.Value.Until <= Now).Select(a => a.Key).ToArray()) _allowed.Remove(old);
            // Not once the credential or its rules were changed.
            return _allowed.TryGetValue(same, out var a) && a.Boxes.SequenceEqual(with.Select(c => c.Box)) ? a.Values : null;
        }
    }

    /// <summary>One question at a time. When the program that asked is gone, so is the question.</summary>
    async Task<Verdict> Ask(Wish wish, Stream pipe, CancellationTokenSource stop)
    {
        if (Interlocked.Increment(ref _waiting) > MostWaiting) { Interlocked.Decrement(ref _waiting); throw new No("Too many commands wait for an answer already.", "refused"); }
        using var gone = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        var leaves = Gone(pipe, gone);
        try
        {
            await _one.WaitAsync(gone.Token).ConfigureAwait(false);
            try { return await ask(wish, gone.Token).ConfigureAwait(false); } finally { _one.Release(); }
        }
        finally { Interlocked.Decrement(ref _waiting); await gone.CancelAsync().ConfigureAwait(false); await leaves.ConfigureAwait(false); }
    }
    /// <summary>Whether the other end has sent something for the command to read. It is only looked at, and left where it is.</summary>
    static async Task<Input> Ready(Stream pipe, CancellationToken stop)
    {
        var head = new byte[5];
        for (var i = 0; i < 20; i++, await Task.Delay(25, stop).ConfigureAwait(false))
            if (PeekNamedPipe(((NamedPipeServerStream)pipe).SafePipeHandle.DangerousGetHandle(), head, head.Length, out var n, 0, 0) && n == head.Length) return head[0] == 'I' && BitConverter.ToInt32(head, 1) > 0 ? Input.Some : Input.None;
        return Input.Open;
    }
    public static int PidOf(NamedPipeServerStream pipe) => GetNamedPipeClientProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out var pid) ? pid : 0;
    internal static async Task Gone(Stream pipe, CancellationTokenSource gone)
    {
        // Nothing is read here, only seen that the other end is still there: what it sends next is for the command.
        while (!gone.IsCancellationRequested)
        {
            if (!PeekNamedPipe(((NamedPipeServerStream)pipe).SafePipeHandle.DangerousGetHandle(), 0, 0, 0, 0, 0)) await gone.CancelAsync().ConfigureAwait(false);
            else try { await Task.Delay(250, gone.Token).ConfigureAwait(false); } catch (OperationCanceledException) { }
        }
    }

    static async Task<int> Start(Stream pipe, Line line, CancellationTokenSource stop, Wish wish, string[] values, string path, bool mayRead)
    {
        // With this app's own environment, not that of the caller: a variable there could send the credential elsewhere.
        var start = new ProcessStartInfo(wish.Program, wish.Args) { WorkingDirectory = wish.Folder, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.Environment["PATH"] = path;
        for (var i = 0; i < values.Length; i++) start.Environment[wish.With[i].Env] = values[i];
        Process process;
        try { process = Process.Start(start)!; }
        catch (Win32Exception e) { throw new No($"{Path.GetFileName(wish.Program)} could not be started: {e.Message}"); }
        using (process)
        {
            var input = Task.Run(async () =>
            {
                while (await Read(pipe, stop.Token).ConfigureAwait(false) is { } part)
                {
                    if (!mayRead && part is { Kind: 'I', Body.Length: > 0 })
                    {
                        await line.Say("It was allowed for an hour without input, and now it was given some. It was ended. Run it again with the input ready: then the person is asked.").ConfigureAwait(false);
                        break;
                    }
                    try
                    {
                        if (part.Kind == 'I') { await process.StandardInput.BaseStream.WriteAsync(part.Body).ConfigureAwait(false); await process.StandardInput.BaseStream.FlushAsync().ConfigureAwait(false); }
                        else if (part.Kind == 'E') process.StandardInput.Close();
                    }
                    // It has ended, or does not read.
                    catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { }
                }
                // The one who asked is gone.
                End(process);
            });
            async Task Pass(Stream from, char kind)
            {
                var (hide, part) = (new Redactor(values), new byte[16384]);
                try { for (int n; (n = await from.ReadAsync(part, stop.Token).ConfigureAwait(false)) > 0;) if (hide.Feed(part.AsSpan(0, n)) is { Length: > 0 } good) await line.Send(kind, good).ConfigureAwait(false); }
                catch (Exception e) when (e is IOException or ObjectDisposedException) { }
                if (hide.End() is { Length: > 0 } last) await line.Send(kind, last).ConfigureAwait(false);
            }
            var both = Task.WhenAll(Pass(process.StandardOutput.BaseStream, 'O'), Pass(process.StandardError.BaseStream, 'X'));
            try
            {
                await process.WaitForExitAsync(stop.Token).ConfigureAwait(false);
                // Something it left running may hold its output open.
                await Task.WhenAny(both, Task.Delay(3000)).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { End(process); throw; }
            var code = process.ExitCode;
            await line.Quit(code).ConfigureAwait(false);
            await stop.CancelAsync().ConfigureAwait(false);
            try { await input.ConfigureAwait(false); } catch (OperationCanceledException) { }
            return code;
        }
    }
    static void End(Process p) { try { p.Kill(true); } catch (Exception e) when (e is InvalidOperationException or Win32Exception or AggregateException or NotSupportedException) { } }

    // --- which program that is ---
    /// <summary>As it is for programs that start now: this app may have been started before something was installed.</summary>
    public static string SearchPath() => string.Join(';', new[] { EnvironmentVariableTarget.Machine, EnvironmentVariableTarget.User, EnvironmentVariableTarget.Process }
        .SelectMany(t => (Environment.GetEnvironmentVariable("PATH", t) ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Select(Environment.ExpandEnvironmentVariables).Distinct(StringComparer.OrdinalIgnoreCase));

    /// <summary>The file a command starts, or null. Never one that merely lies in the folder, unless its path says so.</summary>
    public static string? Find(string program, string folder, string path)
    {
        if (program == "" || program.IndexOfAny(['"', '\0', '\r', '\n']) >= 0) return null;
        string[] ends = Path.GetExtension(program).ToLowerInvariant() is ".exe" or ".com" or ".cmd" or ".bat" ? [""] : [".com", ".exe", ".bat", ".cmd"];
        var isPath = program.Contains('\\') || program.Contains('/') || program.Contains(':');
        var places = isPath ? [Path.GetFullPath(program, folder)] : path.Split(';').Where(Path.IsPathFullyQualified).Select(p => Path.Combine(p, program));
        return places.SelectMany(p => ends.Select(e => p + e)).FirstOrDefault(File.Exists);
    }

    /// <summary>Whether a command begins with one of these, word by word. A program given by its path is not the one of that name.</summary>
    public static bool IsAllowed(string[] only, string[] command) => only.Length == 0 || only.Any(o =>
    {
        var words = o.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        static string Plain(string s) => s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? s[..^4] : s;
        return words.Length > 0 && words.Length <= command.Length && Plain(words[0]).Equals(Plain(command[0]), StringComparison.OrdinalIgnoreCase) && words.Skip(1).SequenceEqual(command.Skip(1).Take(words.Length - 1));
    });

    /// <summary>The AI tool among the programs above, as far as its name tells. It is what the programs call themselves, not proven.</summary>
    public static string AiOf(string[] above)
    {
        foreach (var p in above)
            if (p.ToLowerInvariant().Replace(".exe", "") switch
            {
                "claude" => "Claude Code", "codex" => "Codex", "gemini" => "Gemini CLI", "opencode" => "OpenCode", "cursor" => "Cursor", "code" or "code - insiders" => "VS Code", "copilot" => "Copilot", "antigravity" or "agy" => "Antigravity",
                "hermes" => "Hermes", "goose" => "Goose", "amp" => "Amp", "droid" => "Factory Droid", "kiro" => "Kiro", "windsurf" => "Windsurf", "warp" => "Warp", "zed" => "Zed", "studio64" => "Android Studio", "qwen" => "Qwen Code", _ => null,
            } is { } known) return known;
        return above.Skip(1).FirstOrDefault() ?? "A program";
    }

    [DllImport("kernel32.dll")] static extern bool GetNamedPipeClientProcessId(IntPtr pipe, out int pid);
    [DllImport("kernel32.dll")] static extern bool PeekNamedPipe(IntPtr pipe, byte[] buffer, int size, out int read, IntPtr available, IntPtr left);
    [DllImport("kernel32.dll")] static extern bool PeekNamedPipe(IntPtr pipe, IntPtr buffer, int size, IntPtr read, IntPtr available, IntPtr left);
}
