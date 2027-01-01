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
            var chosen = Settings.Load();
            Environment.ExitCode = Hub.Pair(chosen, hub, code).GetAwaiter().GetResult() is null ? 0 : 1;
            if (Environment.ExitCode == 0) chosen.Save();
            return;
        }
        var only = new Mutex(true, @"Local\LiveStatusTray" + (Settings.IsOwn ? "" : "-trial"), out var isFirst);
        if (!isFirst) return;
        if (Settings.IsOwn)
        {
            DocsHook.Follow(DocsHook.Places(), Environment.ProcessPath!);
            DocsHook.Follow(Permit.Places(), Environment.ProcessPath!);
            if (Settings.Load().HubUrl is { Length: > 0 } at) ToolSetup.Follow(ToolSetup.Places(), at, at);
        }
        ApplicationConfiguration.Initialize();
        Look.Use(Settings.Load().Theme);
        var tray = new Tray(args is [Updater.Argument]);
        Application.Run(tray);
        only.Dispose();
        if (!tray.IsReplaced || Updater.Apply(Environment.ProcessPath!, Updater.Start)) return;
        // Not that one again.
        var settings = Settings.Load();
        settings.SkipVersion = tray.Next;
        try { settings.Save(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
