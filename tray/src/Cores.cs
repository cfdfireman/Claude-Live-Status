using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;

namespace LiveStatus;

/// <summary>A CPU as Windows and its Task Manager number them. Two of them may share one core. Class: higher is faster, on processors with two kinds of cores.</summary>
public sealed record Cpu(int Number, int Core, int Class);

/// <summary>The CPUs of this computer, as Windows tells them, and how a choice of them is written.</summary>
public static class Cpus
{
    /// <summary>A choice is kept as one bit for each CPU, as Windows wants it.</summary>
    public const int Most = 64;

    static readonly Lazy<IReadOnlyList<Cpu>> Own = new(() => From(Ask()));
    /// <summary>Those of this PC. Empty where a choice is not possible: with more than 64, or where Windows does not tell.</summary>
    public static IReadOnlyList<Cpu> Here => Own.Value;

    /// <summary>What GetLogicalProcessorInformationEx says of the cores.</summary>
    public static IReadOnlyList<Cpu> From(ReadOnlySpan<byte> told)
    {
        List<Cpu> all = [];
        for (var core = 0; told.Length >= 8;)
        {
            var (kind, size) = (BinaryPrimitives.ReadInt32LittleEndian(told), BinaryPrimitives.ReadInt32LittleEndian(told[4..]));
            if (size < 8 || size > told.Length) return [];
            if (kind == 0 && size >= 48)
            {
                var (mask, group) = (BinaryPrimitives.ReadUInt64LittleEndian(told[32..]), BinaryPrimitives.ReadUInt16LittleEndian(told[40..]));
                // Windows puts them in groups of 64. A program can only be held within one.
                if (group != 0) return [];
                for (var n = 0; n < Most; n++) if ((mask >> n & 1) != 0) all.Add(new(n, core, told[9]));
                core++;
            }
            told = told[size..];
        }
        return [.. all.OrderBy(c => c.Number)];
    }

    static byte[] Ask()
    {
        var size = 0;
        GetLogicalProcessorInformationEx(0, null, ref size);
        if (size <= 0) return [];
        var told = new byte[size];
        return GetLogicalProcessorInformationEx(0, told, ref size) ? told : [];
    }

    public static ulong MaskOf(IEnumerable<Cpu> cpus) => cpus.Aggregate(0UL, (m, c) => m | 1UL << c.Number);

    /// <summary>"4-12" or "0, 2, 4-7" as bits, or what is wrong with it. What was kept may be from a PC with more CPUs, as before another processor was put in: then those that are left count.</summary>
    public static (ulong Mask, string Problem) Read(string text, IReadOnlyList<Cpu> cpus, bool isKept = false)
    {
        var (mask, last) = (0UL, cpus.Count == 0 ? 0 : cpus[^1].Number);
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\s*[-–]\s*", "-");
        foreach (var part in text.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var ends = part.Split('-');
            if (ends.Length > 2 || !ends.All(e => int.TryParse(e, NumberStyles.None, CultureInfo.InvariantCulture, out _))) return (0, "Type numbers and ranges, such as 4-12 or 0, 2, 4-7.");
            var (from, to) = (int.Parse(ends[0], CultureInfo.InvariantCulture), int.Parse(ends[^1], CultureInfo.InvariantCulture));
            if (from > to) (from, to) = (to, from);
            if (to > last && !isKept) return (0, $"This PC has the CPUs 0 to {last}.");
            for (var n = from; n <= Math.Min(to, last); n++) mask |= 1UL << n;
        }
        mask &= MaskOf(cpus);
        return mask == 0 ? (0, "At least one CPU is needed.") : (mask, "");
    }

    /// <summary>The same in short: "4-12".</summary>
    public static string Write(ulong mask)
    {
        List<string> parts = [];
        for (var n = 0; n < Most; n++)
        {
            if ((mask >> n & 1) == 0) continue;
            var from = n;
            while (n + 1 < Most && (mask >> n + 1 & 1) != 0) n++;
            parts.Add(from == n ? $"{n}" : $"{from}-{n}");
        }
        return string.Join(", ", parts);
    }

    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetLogicalProcessorInformationEx(int what, byte[]? told, ref int size);
}

/// <summary>The programs that run on this computer, and the CPUs each may use.</summary>
public interface IPrograms
{
    IReadOnlyDictionary<int, (int Parent, string Name)> All();
    /// <summary>When it was started. Null where it is gone.</summary>
    long? StartOf(int pid);
    /// <summary>The line it was started with, or empty.</summary>
    string LineOf(int pid);
    ulong? Get(int pid);
    /// <summary>False where Windows does not allow it, as for a program that runs as administrator.</summary>
    bool Set(int pid, ulong mask);
}

/// <summary>
/// Holds AI tools, and all they start, to the CPUs the person chose: for all tools, or for one. Windows gives a new program the CPUs of the one that
/// started it, so most is done by itself. Only the CPUs are changed, never the priority, and all gets its CPUs back once the choice is gone or this app ends.
/// </summary>
public sealed class Cores(Settings settings, IPrograms programs, IReadOnlyList<Cpu> cpus)
{
    /// <summary>In the settings: the choice for all tools that have none of their own.</summary>
    public const string All = "all";
    static readonly TimeSpan Every = TimeSpan.FromSeconds(3);

    readonly record struct Held(long Started, string Tool, ulong Before, ulong Mask);
    readonly Dictionary<int, Held> _held = [];
    readonly Dictionary<(int, long), string> _lines = [];
    readonly Lock _turn = new();
    readonly SemaphoreSlim _wake = new(0);
    volatile IReadOnlyDictionary<string, (int Held, int Refused)> _told = new Dictionary<string, (int, int)>();
    bool _isOver;

    /// <summary>For each tool how many programs are held to its CPUs, and how many Windows did not let go.</summary>
    public IReadOnlyDictionary<string, (int Held, int Refused)> Told => _told;

    /// <summary>The CPUs a tool may use, or null for any.</summary>
    public static ulong? For(Settings settings, string tool, IReadOnlyList<Cpu> cpus)
    {
        var all = settings.Cores;
        var text = all.TryGetValue(tool, out var own) ? own : all.TryGetValue(All, out var common) ? common : "";
        return text != "" && Cpus.Read(text, cpus, isKept: true) is { Problem: "" } read && read.Mask != Cpus.MaskOf(cpus) ? read.Mask : null;
    }

    /// <summary>Which AI tool a program is, or empty. Those written in JavaScript or Python are known by the line they were started with.</summary>
    public static string ToolOf(string name, Func<string> line)
    {
        name = name.ToLowerInvariant();
        switch (name)
        {
            case "claude.exe": return "claude";
            case "codex.exe": return "codex";
            case "gemini.exe" or "antigravity.exe" or "agy.exe": return "gemini";
            case "copilot.exe": return "copilot";
            case "cursor.exe" or "cursor-agent.exe": return "cursor";
            case "opencode.exe": return "opencode";
            case "kilo.exe": return "kilo";
            case "ollama.exe" or "ollama app.exe": return "ollama";
            case "lm studio.exe" or "lms.exe" or "llmster.exe": return "lmstudio";
            case "jan.exe": return "jan";
        }
        // React Native has a program of that name too.
        if (name is not ("node.exe" or "bun.exe" or "deno.exe" or "python.exe" or "pythonw.exe" or "hermes.exe")) return "";
        var said = line().Replace('\\', '/').ToLowerInvariant();
        foreach (var (part, tool) in Scripts) if (said.Contains(part, StringComparison.Ordinal)) return tool;
        return "";
    }
    static readonly (string Part, string Tool)[] Scripts =
    [
        ("@anthropic-ai/claude-code", "claude"), ("@openai/codex", "codex"), ("@google/gemini-cli", "gemini"), ("@github/copilot", "copilot"), ("cursor-agent", "cursor"),
        ("node_modules/opencode-ai", "opencode"), ("@kilocode/cli", "kilo"), ("node_modules/cline/", "cline"), ("hermes-agent", "hermes"),
    ];

    /// <summary>Gives every program of an AI tool the CPUs it may use by now.</summary>
    public void Look()
    {
        lock (_turn)
        {
            if (_isOver) return;
            if (settings.Cores.Count == 0 && _held.Count == 0) { if (_told.Count > 0) _told = new Dictionary<string, (int, int)>(); return; }
            var all = programs.All();
            Dictionary<int, string> tools = [];
            Dictionary<int, long?> starts = [];
            long? StartOf(int pid) => starts.TryGetValue(pid, out var known) ? known : starts[pid] = programs.StartOf(pid);
            string LineOf(int pid)
            {
                if (StartOf(pid) is not { } started) return "";
                return _lines.TryGetValue((pid, started), out var known) ? known : _lines[(pid, started)] = programs.LineOf(pid);
            }
            string Of(int pid, int deep)
            {
                if (tools.TryGetValue(pid, out var known)) return known;
                // This app may have been started by an AI tool. It is none of it, and nor is what it starts.
                if (pid == Environment.ProcessId || deep > 32 || !all.TryGetValue(pid, out var p)) return "";
                var tool = ToolOf(p.Name, () => LineOf(pid));
                // A number is given anew once its program is gone: a parent is older than its child.
                if (tool == "" && Of(p.Parent, deep + 1) is { Length: > 0 } above && StartOf(p.Parent) <= StartOf(pid)) tool = above;
                // What outlived the program that started it still belongs to the tool.
                if (tool == "" && _held.TryGetValue(pid, out var held) && held.Started == StartOf(pid)) tool = held.Tool;
                return tools[pid] = tool;
            }
            foreach (var pid in _held.Keys.Where(pid => !all.ContainsKey(pid) || StartOf(pid) != _held[pid].Started).ToList()) _held.Remove(pid);
            Dictionary<string, (int Held, int Refused)> told = [];
            // From the oldest on, so that what a program had before is known once its children come.
            foreach (var pid in all.Keys.Where(pid => Of(pid, 0) != "").OrderBy(pid => StartOf(pid) ?? 0).ToList())
            {
                if (StartOf(pid) is not { } started || programs.Get(pid) is not { } now) continue;
                var (tool, isHeld) = (tools[pid], _held.TryGetValue(pid, out var held));
                if (For(settings, tool, cpus) is not { } wanted) { if (isHeld && GiveBack(pid, held.Before)) _held.Remove(pid); continue; }
                // A new one began with the CPUs its parent is held to. Without this it would have what the parent had before.
                var before = isHeld ? held.Before : _held.TryGetValue(all[pid].Parent, out var parent) && parent.Mask == now ? parent.Before : now == wanted ? Cpus.MaskOf(cpus) : now;
                var (good, bad) = told.GetValueOrDefault(tool);
                if (now == wanted || programs.Set(pid, wanted)) { _held[pid] = new(started, tool, before, wanted); told[tool] = (good + 1, bad); }
                else told[tool] = (good, bad + 1);
            }
            if (_lines.Count > 4000) foreach (var key in _lines.Keys.Where(k => !all.ContainsKey(k.Item1)).ToList()) _lines.Remove(key);
            _told = told;
        }
    }

    // Gone in the meantime, there is nothing to give back.
    bool GiveBack(int pid, ulong before) => programs.Set(pid, before) || programs.StartOf(pid) is null;

    /// <summary>Gives all their CPUs back. Nothing is held from then on.</summary>
    public void Release()
    {
        lock (_turn)
        {
            _isOver = true;
            foreach (var (pid, held) in _held) if (programs.StartOf(pid) == held.Started) programs.Set(pid, held.Before);
            _held.Clear();
        }
    }

    /// <summary>The choice was changed: look at once.</summary>
    public void Wake() => _wake.Release();

    public async Task Run(CancellationToken stop)
    {
        try
        {
            while (true)
            {
                // A program that can't be looked at must not end this for the others.
                try { Look(); } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or ArgumentException) { }
                await _wake.WaitAsync(Every, stop).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
    }
}

/// <summary>The programs of this PC, as Windows tells them.</summary>
public sealed class WindowsPrograms : IPrograms
{
    const int Ask = 0x1000, Change = 0x0200;

    public IReadOnlyDictionary<int, (int Parent, string Name)> All() => Host.Snapshot();

    static T With<T>(int pid, int rights, T other, Func<IntPtr, T> what)
    {
        var handle = OpenProcess(rights, false, pid);
        if (handle == IntPtr.Zero) return other;
        try { return what(handle); } finally { CloseHandle(handle); }
    }

    // One that has ended, but is still held open by somebody, is gone too.
    public long? StartOf(int pid) => With(pid, Ask, (long?)null, h => GetProcessTimes(h, out var from, out var to, out _, out _) && to == 0 ? from : null);

    public string LineOf(int pid) => With(pid, Ask, "", h =>
    {
        NtQueryInformationProcess(h, 60, IntPtr.Zero, 0, out var size);
        if (size is <= 0 or > 200_000) return "";
        var at = Marshal.AllocHGlobal(size);
        // First its length in bytes, and where the text lies.
        try { return NtQueryInformationProcess(h, 60, at, size, out _) == 0 ? Marshal.PtrToStringUni(Marshal.ReadIntPtr(at, IntPtr.Size), (ushort)Marshal.ReadInt16(at) / 2) : ""; }
        finally { Marshal.FreeHGlobal(at); }
    });

    public ulong? Get(int pid) => With(pid, Ask, (ulong?)null, h => GetProcessAffinityMask(h, out var mask, out _) ? (ulong)mask : null);
    public bool Set(int pid, ulong mask) => With(pid, Ask | Change, false, h => SetProcessAffinityMask(h, (UIntPtr)mask));

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int rights, bool inherits, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr process, out long from, out long to, out long kernel, out long user);
    [DllImport("kernel32.dll")] static extern bool GetProcessAffinityMask(IntPtr process, out UIntPtr mask, out UIntPtr system);
    [DllImport("kernel32.dll")] static extern bool SetProcessAffinityMask(IntPtr process, UIntPtr mask);
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr process, int what, IntPtr into, int size, out int needed);
}
