namespace LiveStatus;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args is [CursorHooks.Argument])
        {
            CursorHooks.Run(Console.OpenStandardInput(), Console.OpenStandardOutput(), CursorHooks.DefaultNotes(), DateTimeOffset.UtcNow);
            return;
        }
        if (args is [DocsHook.Argument])
        {
            DocsHook.Run(Console.OpenStandardInput(), Console.OpenStandardOutput(), Settings.Load()).GetAwaiter().GetResult();
            return;
        }
        if (args is [Permit.Argument])
        {
            Permit.Run(Console.OpenStandardInput(), Console.OpenStandardOutput()).GetAwaiter().GetResult();
            return;
        }
        // An AI tool that can only start a program asks the hub through this one.
        if (args is [Bridge.Argument])
        {
            Bridge.Run(Environment.GetEnvironmentVariable).GetAwaiter().GetResult();
            return;
        }
        // The hub's installer pairs this computer before it starts the app: 0 is paired.
        if (args is [Hub.Argument, var hub, var code])
        {
            // The app that runs has settings of its own, and would write them over these. The installer ends it first.
            if (Mutex.TryOpenExisting(Only, out var runs)) { runs.Dispose(); Environment.ExitCode = 2; return; }
            var chosen = Settings.Load();
            Environment.ExitCode = Hub.Pair(chosen, hub, code).GetAwaiter().GetResult() is null ? 0 : 1;
            if (Environment.ExitCode == 0) chosen.Save();
            return;
        }
        var only = new Mutex(true, Only, out var isFirst);
        if (!isFirst) return;
        if (Settings.IsOwn)
        {
            DocsHook.Follow(DocsHook.Places(), Environment.ProcessPath!);
            DocsHook.Follow(Permit.Places(), Environment.ProcessPath!);
            if (Settings.Load().HubUrl is { Length: > 0 } at) ToolSetup.Follow(ToolSetup.Places(), at, at);
        }
        ApplicationConfiguration.Initialize();
        // A mistake in one window must not end the app, and a window with the words of a program helps nobody. Windows keeps a note of it.
        Application.ThreadException += (_, e) => { try { System.Diagnostics.EventLog.WriteEntry(".NET Runtime", $"Live Status went on after: {e.Exception}", System.Diagnostics.EventLogEntryType.Warning, 1000); } catch (Exception) { } };
        Look.Use(Settings.Load().Theme);
        Style.Use(Settings.Load());
        var tray = new Tray(args is [Updater.Argument]);
        Application.Run(tray);
        only.Dispose();
        if (tray.IsReplaced) Updater.Apply(Environment.ProcessPath!, Updater.Start, () =>
        {
            // Not that one again.
            var settings = Settings.Load();
            settings.SkipVersion = tray.Next;
            try { settings.Save(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        });
    }
    static string Only => @"Local\LiveStatusTray" + (Settings.IsOwn ? "" : "-trial");
}
