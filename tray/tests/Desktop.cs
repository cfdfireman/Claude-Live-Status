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
            Console.WriteLine($"cpu for one turn {Cost(100, () => island.Turn(1))} ms, for the icon {Cost(100, () => Look.Tray(State.Working, 1, 16).Dispose())} ms, for idling 1 s {Cost(2, () => Wait(1000))} ms");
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
