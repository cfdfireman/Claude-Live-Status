// dotnet run --project tray/tests -- desktop x  shows the island on the desktop for some seconds and clicks it, pictures into folder x
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using LiveStatus;

static partial class Picture
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr window, int what, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr window, int what);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point at);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, int which);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    public static IntPtr Desktop() => GetShellWindow();
    /// <summary>Whether one window lies before another, as Windows has them.</summary>
    public static bool IsBefore(IntPtr one, IntPtr other)
    {
        for (var i = 0; i < 2000 && (other = GetWindow(other, 3)) != IntPtr.Zero; i++) if (other == one) return true;
        return false;
    }

    static Control? _screen;
    /// <summary>
    /// Runs it as the app runs: within Windows' message loop, and always in the same thread, as Windows tells each thread that ever had a
    /// window of a change of colors and waits for it. What fails there fails here.
    /// </summary>
    public static void OnScreen(Action act, int seconds = 40)
    {
        if (_screen is null)
        {
            // As the app runs: each screen with its own scaling.
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            using var isReady = new ManualResetEventSlim();
            var thread = new Thread(() =>
            {
                var control = new Control();
                _ = control.Handle;
                _screen = control;
                isReady.Set();
                Application.Run();
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            isReady.Wait();
        }
        Exception? wrong = null;
        var work = _screen!.BeginInvoke(() => { try { act(); } catch (Exception e) { wrong = e; } });
        if (!work.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(seconds))) throw new Exception("it hangs");
        if (wrong is not null) throw new Exception(wrong.Message, wrong);
    }
    public static void Wait(int ms, Func<bool>? isDone = null) { var w = Stopwatch.StartNew(); do { Application.DoEvents(); Thread.Sleep(10); } while (w.ElapsedMilliseconds < ms && isDone?.Invoke() != true); }
    /// <summary>The words of a window that can't be read to their end: for want of room of their own, or within what they stand in.</summary>
    public static string CutOff(Form window) => string.Join("\n", All(window).OfType<Label>().Where(l => l.Visible && l.Text.Trim() != "").Where(l =>
    {
        var need = TextRenderer.MeasureText(l.Text, l.Font, new(l.Width - l.Padding.Horizontal, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
        if (l is not Words && need.Width > l.Width || need.Height > l.Height - l.Padding.Vertical || need.Width > l.Width) return true;
        for (Control at = l; at.Parent is { } on; at = on) if (!(on is ScrollableControl { AutoScroll: true } s ? s.DisplayRectangle : on.ClientRectangle).Contains(at.Bounds)) return true;
        return false;
    }).Select(l => l.Text));
    public static IEnumerable<Control> All(Control from) => from.Controls.Cast<Control>().SelectMany(c => All(c).Prepend(c));
    /// <summary>As if the mouse did it, without moving the person's own.</summary>
    public static void Mouse(Control on, string what, Point at, int clicks = 1) =>
        on.GetType().GetMethod("OnMouse" + what, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(on, [new MouseEventArgs(MouseButtons.Left, clicks, at.X, at.Y, 0)]);
    /// <summary>Labels, switches and buttons that reach over the edge of what they stand in, or are smaller than their words.</summary>
    public static string Outside(Form window) => string.Join("\n", All(window).Where(c => c is Label or ButtonBase && c.Visible && c.Text != "" && (c.AutoSize && (c.Width < c.PreferredSize.Width || c.Height < c.PreferredSize.Height) || !c.Parent!.ClientRectangle.Contains(c.Bounds))).Select(c => c.Text));
    /// <summary>As the mouse does it: a switch turns first, and then tells.</summary>
    public static void Click(ButtonBase button) => typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(button, [EventArgs.Empty]);
    /// <summary>Whether programs that share or film a window list this one. The rules are those of WebRTC (Chrome, Teams, Discord, Slack) and of OBS.</summary>
    public static bool IsOffered(IntPtr window) => GetWindow(window, 4) == IntPtr.Zero && (GetWindowLongW(window, -20) & 0x80) == 0 && (GetWindowLongW(window, -16) & 0x40000000) == 0;
    /// <summary>Whether Windows gives it a button on the taskbar.</summary>
    public static bool HasButton(IntPtr window) => GetWindowLongW(window, -20) is var s && ((s & 0x40000) != 0 || GetWindow(window, 4) == IntPtr.Zero && (s & 0x8000080) == 0);
    public static void Click(LinkLabel link) => typeof(LinkLabel).GetMethod("OnLinkClicked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(link, [new LinkLabelLinkClickedEventArgs(link.Links[0])]);
    [StructLayout(LayoutKind.Sequential)] struct Area { public int Left, Top, Right, Bottom; }
    /// <summary>What Windows tells a window that comes onto a screen with another scaling.</summary>
    public static void ScaleTo(Form window, int dpi)
    {
        var (wide, high) = (window.Width * dpi / window.DeviceDpi, window.Height * dpi / window.DeviceDpi);
        var area = Marshal.AllocHGlobal(Marshal.SizeOf<Area>());
        try { Marshal.StructureToPtr(new Area { Left = window.Left, Top = window.Top, Right = window.Left + wide, Bottom = window.Top + high }, area, false); SendMessageW(window.Handle, 0x2E0, dpi | dpi << 16, area); }
        finally { Marshal.FreeHGlobal(area); }
        Application.DoEvents();
    }
    public static (TextBox Url, TextBox Code, Button Act) HubRow(Control window)
    {
        (window as SettingsWindow)?.Go(SettingsWindow.Server);
        TextBox Named(string name) => All(window).OfType<TextBox>().First(b => b.AccessibleName == name);
        var url = Named("Server address");
        return (url, Named("Pairing code"), url.Parent!.Controls.OfType<Button>().Single());
    }

    /// <summary>The real window and a real hub: a wrong code, the right one, a report, and out again.</summary>
    public static void HubSettings(string into, string at, string pairing)
    {
        Directory.CreateDirectory(into);
        ApplicationConfiguration.Initialize();
        foreach (var isDark in new[] { false, true })
            OnScreen(() =>
            {
                var settings = new Settings { Theme = isDark ? "dark" : "light" };
                Look.Use(settings.Theme);
                var hub = new Hub(settings, $"tray {Updater.Current}");
                using var stop = new CancellationTokenSource();
                using var window = new SettingsWindow(settings, Tools.All(), () => { }, hub) { ShowInTaskbar = false };
                void Pages(string name) { foreach (var page in SettingsWindow.Pages) { window.Go(page); Shot($"{name}-{page.Replace(" ", "")}"); Console.WriteLine($"{name} {page}: {window.Size}"); } }
                void Shot(string name) { Wait(150); using var image = new Bitmap(window.Width, window.Height); window.DrawToBitmap(image, new(Point.Empty, window.Size)); image.Save(Path.Combine(into, $"{name}{(isDark ? "-dark" : "")}.png"), ImageFormat.Png); }
                // The icon's menu, as it is with a server.
                new Settings { Theme = settings.Theme, HubUrl = "http://127.0.0.1:9", HubToken = "k", Island = true }.Save();
                using (var tray = new Tray())
                {
                    var menu = tray.Shortcuts; menu.Show(new Point(-3000, 100)); Wait(200);
                    using var image = new Bitmap(menu.Width, menu.Height); menu.DrawToBitmap(image, new(Point.Empty, menu.Size)); image.Save(Path.Combine(into, $"menu{(isDark ? "-dark" : "")}.png"), ImageFormat.Png); menu.Close();
                }
                window.Show();
                Pages("new");
                // As it is on the screen: hints in empty boxes are not drawn into a picture.
                window.TopMost = true; window.Activate(); Wait(300);
                using (var image = new Bitmap(window.Width, window.Height))
                {
                    using (var g = Graphics.FromImage(image)) g.CopyFromScreen(window.Location, Point.Empty, window.Size);
                    image.Save(Path.Combine(into, $"screen{(isDark ? "-dark" : "")}.png"), ImageFormat.Png);
                }
                window.TopMost = false;
                using (var island = new Island(new() { Island = true }, null))
                {
                    var now = DateTimeOffset.UtcNow;
                    Card[] cards = [Cards.Of("Claude", true, [new("Terminal", "claude-opus-5-6", Turn.Running, now) { Done = 1, Total = 3, Subs = [new(Mark.Done, "Read the code"), new(Mark.Now, "Write the fix"), new(Mark.Open, "Release")] }], now)];
                    island.Tell(cards);
                    using (var pill = island.Picture(96)) pill.Save(Path.Combine(into, $"island{(isDark ? "-dark" : "")}.png"), ImageFormat.Png);
                    island.Opened(); using (var open = island.Picture(96)) open.Save(Path.Combine(into, $"island-open{(isDark ? "-dark" : "")}.png"), ImageFormat.Png);
                }
                hub.Tell([.. new Watcher(Tools.All(), settings).Look(DateTimeOffset.UtcNow)]);
                var run = Task.Run(() => hub.Run(stop.Token));
                var (url, code, act) = HubRow(window);
                (url.Text, code.Text) = (at, "AAAA-AAAA-AAAA"); act.PerformClick(); Wait(5000, () => act.Enabled); Shot("settings-refused");
                code.Text = pairing.Split(',')[isDark ? 1 : 0]; act.PerformClick(); Wait(5000, () => act.Enabled && act.Text == "Disconnect"); Wait(3000, () => hub.Word == "Connected"); Wait(1200); Pages("connected");
                window.Go(SettingsWindow.Server); window.Starts.Checked = true; Shot("connected-tasks"); Console.WriteLine($"with tasks: {window.Size}"); window.Starts.Checked = false;
                window.Go(SettingsWindow.AiTools); if (window.Missing.Visible) { Click(window.Missing); Shot("unfolded"); }
                ScaleTo(window, 144); Pages("large"); Console.WriteLine($"now at {window.DeviceDpi}"); ScaleTo(window, 96); window.Go(SettingsWindow.Server);
                Console.WriteLine($"paired {settings.HubUrl}, {hub.Word}, window {window.Size}, screen {Screen.FromControl(window).WorkingArea.Size}, dpi {window.DeviceDpi}");
                stop.Cancel(); run.Wait();
                act.PerformClick(); Shot("settings-out");
                Console.WriteLine($"disconnected: '{settings.HubUrl}'");
            });
    }

    /// <summary>A made-up island on the real screen. Its name is its own, so that nobody mistakes the one of the person for it.</summary>
    public static void Share(bool isShared, double seconds) => OnScreen(() =>
    {
        var s = new Settings { Island = true, IslandShared = !isShared, IslandX = 300, IslandY = 200 };
        using var island = new Island(s, null) { Text = "Made-up island" };
        // Switched while it is on the screen, as in the settings.
        island.Tell(PinCards(1)); island.Opened(); island.Tell(PinCards(1)); s.IslandShared = isShared; island.Tell(PinCards(1)); Console.WriteLine($"{island.Visible} {island.Bounds} listed {IsOffered(island.Handle)} button {HasButton(island.Handle)}"); Wait((int)(seconds * 1000));
    }, (int)seconds + 20);
    static Card[] PinCards(int n)
    {
        var now = DateTimeOffset.UtcNow;
        Card C(string name, string tool, State state, string left = "", string steps = "") => new(name, state, state switch { State.Waiting => "needs you", State.Error => "stopped with an error", State.Idle => "idle", _ => "working" }, "Opus 5.6", "VS Code", now) { Tool = tool, Left = left, Steps = steps, Going = "3m 12s", Subs = [new(Mark.Now, "Frame the curb in all nine ways of building")] };
        return (n % 6) switch
        {
            0 => [C("Claude", "claude", State.Working, "≈ 14 min left", "2 of 6")],
            1 => [C("Claude", "claude", State.Working, "", "2 of 6"), C("Codex", "codex", State.Working)],
            2 => [C("Codex", "codex", State.Waiting), C("Claude", "claude", State.Working), C("Gemini", "gemini", State.Working)],
            3 => [C("Gemini", "gemini", State.Error)],
            4 => [C("Claude", "claude", State.Idle)],
            _ => [C("Claude", "claude", State.Working)],
        };
    }

    /// <summary>All forms of the pill on a taskbar that is made up, as pictures: light and dark, with much room and with little.</summary>
    public static void Pills(string into)
    {
        Directory.CreateDirectory(into);
        ApplicationConfiguration.Initialize();
        foreach (var look in new[] { "dark", "light" })
            foreach (var dpi in new[] { 96, 144 })
            {
                Look.Use(look);
                int P(int x) => Painter.Px(x, dpi);
                using var image = new Bitmap(P(900), P(6 * 48)); using var g = Graphics.FromImage(image); g.Clear(look == "dark" ? Color.FromArgb(32, 32, 32) : Color.FromArgb(238, 238, 238));
                for (var n = 0; n < 6; n++)
                    for (var (r, x) = (0, P(8)); r < 4; r++)
                    {
                        var apps = P(1000) - new[] { 400, 110, 74, 50 }[r] * dpi / 96;
                        Taskbar.Bar bar = new(new(0, 0, P(1920), P(48)), P(1000), new(0, 0, P(1920), P(1080)), new(0, P(48), P(1920), P(1032))) { Apps = apps };
                        using var island = new Island(new() { Island = true, IslandDocked = true }, null) { Where = () => bar, Parts = new(() => []) };
                        island.Cards(PinCards(n)); using var pill = island.Picture(dpi); g.DrawImageUnscaled(pill, x, P(48) * n + (P(48) - pill.Height) / 2); x += P(220);
                    }
                image.Save(Path.Combine(into, $"pills-{look}-{dpi}.png"), ImageFormat.Png);
            }
    }

    /// <summary>The icon by the clock in all its states, large and as large as Windows shows it, and what drawing it takes.</summary>
    public static void Jars(string into)
    {
        Directory.CreateDirectory(into);
        State[] states = [State.Working, State.Waiting, State.Maybe, State.Error, State.Idle, State.None];
        string[] words = ["working", "needs you", "may need you", "stopped", "idle", "nothing"];
        foreach (var isLight in new[] { false, true })
        {
            using var image = new Bitmap(660, 420);
            using (var g = Graphics.FromImage(image))
            {
                g.Clear(isLight ? Color.FromArgb(226, 230, 236) : Color.FromArgb(44, 44, 48));
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                using var font = new Font("Segoe UI", 13, GraphicsUnit.Pixel); using var ink = new SolidBrush(isLight ? Color.Black : Color.White);
                for (var i = 0; i < 6; i++)
                {
                    g.DrawString(words[i], font, ink, 14 + i * 108, 10);
                    using (var big = Jar.Draw(states[i], 1, 80, isLight)) g.DrawImage(big, 12 + i * 108, 34, 80, 80);
                    // Each pixel of the real one as a square of 5.
                    using (var tiny = Jar.Draw(states[i], 1, 16, isLight)) g.DrawImage(tiny, 12 + i * 108, 130, 80, 80);
                    var x = 12 + i * 108;
                    foreach (var (size, n) in new[] { (16, 0), (20, 1), (24, 2), (32, 3) }) { using var real = Look.Tray(states[i], 1, size, isLight); g.DrawIcon(real, x + (n % 2) * 40, 232 + n / 2 * 44); }
                }
                for (var step = 0; step < 4; step++) { using var move = Jar.Draw(State.Working, step, 64, isLight); g.DrawImage(move, 12 + step * 80, 340, 64, 64); }
            }
            image.Save(Path.Combine(into, $"jar-{(isLight ? "light" : "dark")}.png"), ImageFormat.Png);
        }
        foreach (var size in new[] { 16, 32 })
        {
            double Of(int n, Action act) { act(); var clock = System.Diagnostics.Stopwatch.StartNew(); for (var i = 0; i < n; i++) act(); return clock.Elapsed.TotalMilliseconds / n; }
            var turn = 0;
            Console.WriteLine($"{size} pixels: the jar {Of(4000, () => Look.Tray(State.Working, turn++, size, false).Dispose()):0.000} ms, the old sign {Of(4000, () => { using var b = new Bitmap(size, size); using (var g = Graphics.FromImage(b)) Look.Sign(g, State.Working, turn++, new(0, 0, size, size)); using var i = Icon.FromHandle(b.GetHicon()); ((Icon)i.Clone()).Dispose(); DestroyIcon(i.Handle); }):0.000} ms");
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
    /// <summary>How many pictures (0) or windows, icons and menus (1) of Windows a program holds.</summary>
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern int GetGuiResources(IntPtr process, int kind);

    static Island? _pill;
    public static void Redraw(int times) => OnScreen(() =>
    {
        _pill ??= new Island(new Settings { Island = true, IslandDocked = true }, null);
        for (var i = 0; i < times; i++) { _pill.Tell(PinCards(i % 6)); _pill.Turn(i); Application.DoEvents(); }
    });

    /// <summary>On the real taskbar, with tools that are made up: how it looks, whether it stays where it belongs, and how much of the processor it takes.</summary>
    public static void Pinned(string into, int seconds = 12)
    {
        Directory.CreateDirectory(into);
        ApplicationConfiguration.Initialize();
        OnScreen(() =>
        {
            var settings = new Settings { Island = true, IslandDocked = true };
            using var island = new Island(settings, null);
            var (me, clock, off, gone, moves, last) = (System.Diagnostics.Process.GetCurrentProcess(), System.Diagnostics.Stopwatch.StartNew(), 0, 0, 0, Rectangle.Empty);
            void Shot(string name)
            {
                var area = Rectangle.Intersect(Rectangle.Inflate(island.Bounds, 300, 60), Screen.PrimaryScreen!.Bounds);
                using var image = new Bitmap(area.Width, area.Height);
                using (var g = Graphics.FromImage(image)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);
                image.Save(Path.Combine(into, name + ".png"), ImageFormat.Png);
                Console.WriteLine($"{name} {island.Bounds} visible {island.Visible}, {island.Parts.On(Taskbar.Find()!, DateTimeOffset.UtcNow)}, dpi {island.DeviceDpi}");
            }
            for (var n = 0; n < 6; n++) { island.Tell(PinCards(n)); Wait(n == 0 ? 1500 : 500); Shot($"pin-{n}"); }
            island.Click(5); island.Tell(PinCards(0)); Wait(400); Shot("pin-open"); island.Click(5); island.Tell(PinCards(0));
            double Desk() => System.Diagnostics.Process.GetProcessesByName("explorer").Sum(p => p.TotalProcessorTime.TotalSeconds);
            me.Refresh(); var before = me.TotalProcessorTime; var desk = Desk(); clock.Restart();
            for (var n = 0; clock.Elapsed.TotalSeconds < seconds; n++)
            {
                if (n % 20 == 0) island.Tell(PinCards(n / 20));
                Wait(500);
                // Where it is, beside where it should be.
                if (!island.Visible) { gone++; continue; }
                if (Taskbar.Find() is { } bar && Math.Abs(island.Parts.On(bar, DateTimeOffset.UtcNow).Clock - Painter.Px(8, island.DeviceDpi) - island.Right) > 1) off++;
                if (island.Bounds != last) { moves++; last = island.Bounds; }
            }
            me.Refresh(); Console.WriteLine($"{clock.Elapsed.TotalSeconds:0} s: processor {(me.TotalProcessorTime - before).TotalSeconds:0.00} s, that of Windows' desktop {Desk() - desk:0.00} s, hidden at {gone} looks, off its place at {off}, moved or resized {moves} times, {me.HandleCount} handles, {me.PrivateMemorySize64 / 1048576} MB");
        }, seconds + 40);
    }

    [StructLayout(LayoutKind.Sequential)] struct Input { public int Size, At; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input last);
    [DllImport("user32.dll")] static extern void mouse_event(int what, int x, int y, int data, IntPtr more);
    /// <summary>With the real mouse on the real taskbar: opens the list from the pill and by the icon, drags it, and tells where it went. Only while nobody uses the mouse.</summary>
    public static void Grab(string into)
    {
        Directory.CreateDirectory(into);
        ApplicationConfiguration.Initialize();
        OnScreen(() =>
        {
            int Idle() { var last = new Input { Size = 8 }; GetLastInputInfo(ref last); return Environment.TickCount - last.At; }
            for (var i = 0; i < 80 && Idle() < 5000; i++) Wait(500);
            if (Idle() < 5000) { Console.WriteLine("somebody uses the mouse: not tried"); return; }
            var (home, screen) = (Cursor.Position, Screen.PrimaryScreen!.Bounds);
            void Drag(Point from, Point to)
            {
                Cursor.Position = from; Wait(60); mouse_event(2, 0, 0, 0, 0); Wait(60);
                for (var i = 1; i <= 8; i++) { Cursor.Position = new(from.X + (to.X - from.X) * i / 8, from.Y + (to.Y - from.Y) * i / 8); Wait(25); }
                mouse_event(4, 0, 0, 0, 0); Wait(150);
            }
            void Shot(string name, Rectangle area)
            {
                area = Rectangle.Intersect(Rectangle.Inflate(area, 30, 30), screen);
                using var image = new Bitmap(area.Width, area.Height);
                using (var g = Graphics.FromImage(image)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);
                image.Save(Path.Combine(into, name + ".png"), ImageFormat.Png);
            }
            Pin? Small() => Application.OpenForms.OfType<Pin>().FirstOrDefault(p => p.Visible);
            try
            {
                // Away from the clock, where the pill of the installed app may be.
                var settings = new Settings { Island = true, IslandDocked = true, IslandHides = true, IslandDockX = screen.Left + screen.Width * 7 / 10, Glass = "clear" };
                using (var island = new Island(settings, null))
                {
                    island.Tell([new("Claude", State.Idle, "idle", "", "", DateTimeOffset.UtcNow) { Tool = "claude" }]); Wait(1200);
                    Console.WriteLine($"idle: pill {island.Bounds} visible {island.Visible}, taskbar {Taskbar.Find()?.At}"); Shot("grab-idle", island.Bounds);
                    var pill = island.Bounds; var middle = new Point(pill.X + pill.Width / 2, pill.Y + pill.Height / 2);
                    Drag(middle, middle); Console.WriteLine($"clicked: open {island.IsOpen} at {island.Bounds}, pill {Small()?.Bounds}"); Shot("grab-open", Rectangle.Union(pill, island.Bounds));
                    var from = new Point(island.Left + island.Width / 2, island.Top + 5); Drag(from, new(from.X - 500, from.Y + 260));
                    Console.WriteLine($"dragged: open {island.IsOpen} at {island.Bounds}, pill {Small()?.Bounds}, pinned {settings.IslandDocked}"); Shot("grab-moved", Rectangle.Union(pill, island.Bounds));
                    Wait(1000); Console.WriteLine($"a second later: {island.Bounds}");
                    Drag(middle, middle); Console.WriteLine($"pill clicked: open {island.IsOpen}, {island.Bounds}, second pill {Small() is not null}");
                }
                using var popup = new Popup(new Settings()); popup.Tell(PinCards(0)); popup.ShowAt(new(screen.Left + screen.Width * 7 / 10, screen.Top + 20)); Wait(400);
                var was = popup.Bounds; var hold = new Point(was.X + was.Width / 2, was.Y + 12); Drag(hold, new(hold.X - 400, hold.Y + 200)); Console.WriteLine($"by the icon: {was.Location} to {popup.Location}, open {popup.Visible}");
            }
            finally { Cursor.Position = home; }
        }, 90);
    }

    public static void Desktop(string into)
    {
        Directory.CreateDirectory(into);
        var thread = new Thread(() =>
        {
            ApplicationConfiguration.Initialize();
            var settings = new Settings { Island = true };
            using var island = new Island(settings, null);
            var watcher = new Watcher(Tools.All(), settings);
            var before = GetForegroundWindow();
            island.Tell(watcher.Look(DateTimeOffset.UtcNow));
            void Wait(int ms, Action? each = null) { var w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(15); each?.Invoke(); } }
            void Shot(string name)
            {
                var area = Rectangle.Inflate(island.Bounds, 12, 6);
                using var image = new Bitmap(area.Width, area.Height);
                using (var g = Graphics.FromImage(image)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);
                image.Save(Path.Combine(into, name + ".png"), ImageFormat.Png);
            }
            Wait(500);
            Shot("desktop-pill");
            var middle = new Point(island.Left + island.Width / 2, island.Top + island.Height / 2);
            Console.WriteLine($"bounds {island.Bounds}, topmost {(GetWindowLongW(island.Handle, -20) & 8) != 0}, seen at its middle {WindowFromPoint(middle) == island.Handle}, dpi {island.DeviceDpi}");
            void Click() { SendMessageW(island.Handle, 0x201, 1, 0x00080008); SendMessageW(island.Handle, 0x202, 0, 0x00080008); }
            Click(); Wait(300); Shot("desktop-open");
            Console.WriteLine($"opened {island.Bounds}");
            Click(); Wait(200);
            Console.WriteLine($"closed {island.Bounds}, focus kept {before == GetForegroundWindow()}");
            // As the app does it: a turn four times a second, a look every other second.
            var me = Process.GetCurrentProcess();
            var (cpu, clock, step, look) = (me.TotalProcessorTime, Stopwatch.StartNew(), 0L, 0L);
            Wait(10000, () =>
            {
                if (clock.ElapsedMilliseconds / 250 > step) island.Turn((int)++step);
                if (clock.ElapsedMilliseconds / 2000 > look) { look++; island.Tell(watcher.Look(DateTimeOffset.UtcNow)); }
            });
            me.Refresh();
            Console.WriteLine($"cpu {(me.TotalProcessorTime - cpu).TotalMilliseconds:0} ms in 10 s, memory {me.PrivateMemorySize64 >> 20} MB, handles {me.HandleCount}");
            double Cost(int n, Action act) { act(); var from = me.TotalProcessorTime; for (var i = 0; i < n; i++) act(); me.Refresh(); return Math.Round((me.TotalProcessorTime - from).TotalMilliseconds / n, 2); }
            Console.WriteLine($"cpu for one turn {Cost(100, () => island.Turn(1))} ms, for the icon {Cost(100, () => Look.Tray(State.Working, 1, 16, false).Dispose())} ms, for idling 1 s {Cost(2, () => Wait(1000))} ms");
            foreach (var p in Tools.All().Where(p => p.IsThere())) Console.WriteLine($"  one look at {p.Name}: {Cost(40, () => p.Find(DateTimeOffset.UtcNow))} ms");
            settings.Island = false;
            island.Tell(watcher.Look(DateTimeOffset.UtcNow));
            Console.WriteLine($"switched off, visible {island.Visible}");
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }
}
