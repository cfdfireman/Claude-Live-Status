using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LiveStatus;

/// <summary>
/// A small pill that floats above other windows: who is at work, and at what. A click opens it to the full list, dragging
/// moves it, and dropped on the taskbar it stays there. Opened, its edges can be dragged too. It does not take the keyboard from the window a
/// person works in, except where it was asked to be on top only once it is clicked: then a click makes it the window in use, as with any other.
/// </summary>
public sealed class Island : Form
{
    const int High = 36, Narrow = 120, Widest = 380, Lid = 18;
    static readonly Look.Theme Black = new(Color.FromArgb(20, 20, 20), Color.FromArgb(245, 243, 239), Color.FromArgb(168, 164, 156), Color.FromArgb(52, 50, 48));
    // Black on any Windows, as it always was, unless light or Emberjar warm was asked for.
    Look.Theme Theme => _settings.IslandDocked ? Look.OfTaskbar(Black) : Look.Choice == "emberjar" ? Look.WarmPill : Look.Choice == "light" ? Look.Light : Black;
    static readonly Color TaskbarDarkPill = Color.FromArgb(43, 43, 46);
    string _hoverKey = "";
    readonly Settings _settings;
    readonly Hint _hint;
    Card[] _all = [], _cards = [];
    int _scroll;
    bool _isOpen, _isMoved;
    // Whether a tool was at work at the last look, and whether the island opened without being asked by a click.
    bool _wasActive, _opensItself;
    DateTimeOffset? _restsSince;
    /// <summary>It stays open for this long once all rest: another turn may follow at once, and the end can be seen.</summary>
    public static readonly TimeSpan Lingers = TimeSpan.FromSeconds(8);
    public Func<DateTimeOffset> Now = () => DateTimeOffset.UtcNow;
    /// <summary>For a picture without a window.</summary>
    public void Cards(Card[] cards) => _cards = Painter.Shown(_all = cards);
    public Island Opened() { _isOpen = true; return this; }
    public bool IsOpen => _isOpen;
    int _step;
    Point _pressed, _from;
    bool _isPressed, _isFull;
    /// <summary>Where the mouse is, on the screen.</summary>
    public Func<Point> Pointer = () => Cursor.Position;
    /// <summary>The window in use, and which one fills a screen: that one, or the one that did so last.</summary>
    public Func<IntPtr> InUse = Layer.InUse;
    public Func<Rectangle, IntPtr, IntPtr, IntPtr> Filling = Layer.Filling;
    /// <summary>The taskbar, and what lies where on it.</summary>
    public Func<Taskbar.Bar?> Where = Taskbar.Find;
    public Parts Parts = new();
    Taskbar.Bar? Bar => Where() is { } bar ? _settings.IslandDocked ? Parts.On(bar, Now()) : bar : null;
    IntPtr _filling;
    // As Windows has it now.
    bool _isAbove = true;
    Edges _held;
    Rectangle _before;
    // Where it stands while an edge is dragged.
    Rectangle? _sizing;
    // Nobody tells when the taskbar moves, comes to the front or gives way to a film.
    readonly System.Windows.Forms.Timer _watch = new() { Interval = 400 };

    public Island(Settings settings, ContextMenuStrip? menu)
    {
        (_settings, _hint) = (settings, new(this));
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        Text = AccessibleName = "Live status island";
        ContextMenuStrip = menu;
        Cursor = Cursors.Hand;
        DpiChanged += (_, _) => Draw();
        // Alt+F4 would end this window for good.
        FormClosing += (_, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; _isOpen = _opensItself = false; if (Visible) Draw(); } };
        VisibleChanged += (_, _) => { if (!Visible) LetGo(); };
        _watch.Tick += (_, _) => Follow();
        _hover.Tick += (_, _) => _hover.Enabled = Hover();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += Screens;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= Screens; _watch.Dispose(); _hover.Dispose(); _hint.Dispose(); }
        base.Dispose(disposing);
    }

    void Screens(object? sender, EventArgs e) { if (Visible) Draw(); }

    public void Tell(Card[] cards)
    {
        _cards = Painter.Shown(_all = cards);
        AccessibleDescription = Painter.InWords(_cards);
        _watch.Enabled = IsWatched;
        if (!_watch.Enabled) _isFull = false;
        // Before it would show itself over a game.
        else if (!_isFull && !Visible && !_settings.IslandDocked) _isFull = IsFilled();
        React(_cards.Any(c => c.State >= State.Working));
        Show(_cards);
    }

    // Whoever closes it has seen enough: it opens again only when the next work begins.
    void React(bool isActive)
    {
        if (isActive && !_wasActive && Opens && !_isOpen && !IsReadElsewhere()) (_isOpen, _opensItself, _scroll) = (true, true, 0);
        _restsSince = isActive ? null : _restsSince ?? Now();
        _wasActive = isActive;
        if (!_opensItself) return;
        // Not from under the mouse of somebody who reads or drags it.
        var isOver = !_isPressed && !(Visible && Bounds.Contains(Pointer())) && Now() - _restsSince >= Lingers;
        if (isOver || !Opens) (_isOpen, _opensItself) = (false, false);
    }

    // Who pins it wants it small: on the taskbar it only opens when it is asked to.
    bool Opens => _settings.IslandOpens && !_settings.IslandDocked;

    void Show(Card[] cards)
    {
        var isWanted = _settings.Island && !_isFull && (!_settings.IslandHides || _isOpen || cards.Any(c => c.State >= State.Working));
        if (isWanted && !Visible) { Draw(); Show(); Draw(); Stack(true); }
        // Not out of the hand of somebody who drags it, unless a game or a film begins.
        else if (!isWanted && Visible && (!_isPressed || _isFull)) { _isOpen = false; Hide(); }
        else if (Visible) { Draw(); Stack(); }
    }

    bool IsWatched => _settings.Island && (_settings.IslandDocked || _settings.IslandYields);
    bool IsFilled() => (_filling = Filling(Home.Bounds, InUse(), _filling)) != IntPtr.Zero;
    Screen Home => Screen.FromPoint(_settings.IslandX is { } x && _settings.IslandY is { } y ? new(x, y) : Screen.PrimaryScreen!.Bounds.Location);

    /// <summary>On the taskbar it has to be above, as the taskbar is. An open list is being read.</summary>
    bool WantsAbove => _settings.IslandDocked || _settings.IslandAbove switch { "click" => false, "busy" => _isOpen || _cards.Any(c => c.State >= State.Working), _ => true };
    void Stack(bool isNew = false)
    {
        if (!Visible || _isPressed) return;
        var isAbove = WantsAbove;
        if (isAbove) { if (!_isAbove || isNew) Layer.Above(Handle); }
        // What just came is seen once. What has nothing more to say goes out of the way.
        else if (isNew) Layer.Front(Handle);
        else if (_isAbove) Layer.Behind(Handle, InUse());
        _isAbove = isAbove;
    }
    /// <summary>The list is open by the icon. It is never there twice, so this one then doesn't open by itself.</summary>
    public Func<bool> IsReadElsewhere = () => false;
    /// <summary>Somebody opened the list here: the one by the icon has to go.</summary>
    public Action ListOpened = () => { };

    /// <summary>A click on the icon: the list opens here, before all other windows, or comes to the front where it was open. False where there is no island to be seen.</summary>
    public bool Present()
    {
        if (!Visible) return false;
        if (_isPressed) return true;
        if (!_isOpen) _scroll = 0;
        // Asked for, so it stays until it is closed.
        (_isOpen, _opensItself, _hovers, _isShut) = (true, false, false, false);
        Draw();
        if (_isAbove = WantsAbove) Layer.Above(Handle); else Layer.Front(Handle);
        return true;
    }

    // On the taskbar: before it, along with it, and out of the way of a full screen.
    void Follow()
    {
        if (_isPressed || _cards.Length == 0) return;
        if (!_settings.IslandDocked)
        {
            var isFilled = _settings.IslandYields && IsFilled();
            if (isFilled != _isFull) { _isFull = isFilled; Show(_cards); }
            return;
        }
        if (Bar is not { } bar) return;
        var isFull = (_filling = Filling(bar.Screen, InUse(), _filling)) != IntPtr.Zero;
        if (isFull != _isFull) { _isFull = isFull; Show(_cards); }
        if (!Visible) return;
        if (Place(Size) != Location || (bar.Clock, bar.Apps) != _drawnFor || _lessSince is not null) Draw();
        Taskbar.Raise(Handle);
    }

    public void Turn(int step) { _step = step; if (Visible) Draw(); }

    // ---- What it says ----

    /// <summary>One tool at work: its step. Several: their names. The most urgent one comes first.</summary>
    public static IReadOnlyList<(State State, string Name, string About)> Says(Card[] cards, string shows = "left")
    {
        var active = cards.Where(c => c.State >= State.Working).OrderByDescending(c => c.State).ToList();
        if (active.Count == 0) return [(cards.Max(c => c.State), cards.Any(c => c.State == State.Idle) ? "All idle" : "Nothing active", "")];
        if (active.Count > 1) return [.. active.Take(4).Select(c => (c.State, c.Name, ""))];
        var one = active[0];
        var at = one.Subs.FirstOrDefault(s => s.Mark == Mark.Now)?.Text;
        var beside = shows switch { "spent" => one.Going, "steps" => one.Steps, "none" => "", _ => one.Left };
        return [(one.State, one.Name, one.State != State.Working || at is null ? one.Word : beside == "" ? at : $"{at} · {beside}")];
    }

    /// <summary>On the taskbar it has little room: the most urgent tool, one short thing about it, and how many others are at work.</summary>
    public static (State State, string Name, string About, int More) Brief(Card[] cards, string shows = "left")
    {
        var active = cards.Where(c => c.State >= State.Working).OrderByDescending(c => c.State).ToList();
        if (active.Count == 0) return (cards.Max(c => c.State), "Idle", "", 0);
        var one = active[0];
        var about = one.State switch
        {
            State.Waiting => "needs you",
            State.Maybe => "may need you",
            State.Error => "stopped",
            _ => shows switch { "spent" => one.Going, "steps" => one.Steps.Replace(" of ", "/"), "none" => "", _ => Short(one.Left) is { Length: > 0 } left ? left : PartOf(one.Steps) },
        };
        return (one.State, one.Name, about, active.Count - 1);
    }
    static string Short(string left)
    {
        var first = left.Split(" · ")[0];
        return first.StartsWith('≈') ? first.Replace(" left", "").Replace("≈ ", "≈") : first == "almost done" ? first : "";
    }
    static string PartOf(string steps) => steps.Split(" of ") is [var done, var all] && int.TryParse(done, out var d) && int.TryParse(all, out var a) && a > 0 ? $"{100 * d / a}%" : "";

    /// <summary>The first of these widths that fits, or else the last, which is the smallest.</summary>
    public static int Fitting(IReadOnlyList<int> widths, int room)
    {
        for (var i = 0; i < widths.Count - 1; i++) if (widths[i] <= room) return i;
        return widths.Count - 1;
    }

    /// <summary>Its words change all the time, and it would twitch: it grows at once, but shrinks only once they stayed short for a while.</summary>
    public static readonly TimeSpan Shrinks = TimeSpan.FromSeconds(6);
    int _stays;
    DateTimeOffset? _lessSince;
    int Steady(int need, int room)
    {
        if (need == _stays) _lessSince = null;
        else if (need > _stays || _stays > room || Now() - (_lessSince ??= Now()) >= Shrinks) (_stays, _lessSince) = (need, null);
        return _stays;
    }
    (int, int?) _drawnFor;
    /// <summary>It has no room of its own and lies over something.</summary>
    bool _covers;

    /// <summary>All that the pill leaves out, for who rests the pointer on it.</summary>
    public string InFull => string.Join("\n", Says(_cards, _settings.IslandShows).Select(s => s.About == "" ? $"{s.Name}{(s.State >= State.Working ? $": {_cards.First(c => c.Name == s.Name).Word}" : "")}" : $"{s.Name}: {s.About}"))
        + "\nClick for the full list." + (_covers ? "\nThe taskbar is full, so this covers a part of it. Drag it to another place." : "");

    Bitmap Compact(int dpi)
    {
        int P(float x) => Painter.Px(x, dpi);
        using var name = new Font("Segoe UI Semibold", P(13), GraphicsUnit.Pixel);
        using var small = new Font("Segoe UI", P(12), GraphicsUnit.Pixel);
        var (state, called, about, more) = Brief(_cards, _settings.IslandShows);
        var card = _cards.FirstOrDefault(c => c.Name == called) ?? _cards.Where(c => c.State == State.Idle).MaxBy(c => c.LastAt);
        var tool = card is { } known && Figures.Has(known.Tool) ? known.Tool : "";
        var (tall, edge, sign) = (Pill(dpi), P(8), P(tool == "" ? 14 : 24));
        var also = more > 0 ? $"+{more}" : "";
        int Wide(params string[] words) => edge * 2 + sign + words.Select((w, i) => w == "" ? 0 : P(6) + Measure(w, i == 0 ? name : small)).Sum();
        string[][] forms = [[called, about, also], ["", about, also], ["", "", also], ["", "", ""]];
        var widths = forms.Select(f => Wide(f)).ToList();
        var bar = Bar;
        // Where the person dragged it to, it stays as it is.
        var room = _settings.IslandDockX is null && bar is not null && bar.HasRoom(tall) ? bar.Room(P(8)) : int.MaxValue;
        var form = Fitting(widths, room);
        (_drawnFor, _covers) = ((bar?.Clock ?? 0, bar?.Apps), widths[form] > room);
        var wide = Steady(widths[form], Math.Max(room, widths[form]));
        var isDark = Theme.Text.R > 128;
        var pillFill = Look.Choice == "emberjar" ? Theme.Back : isDark ? TaskbarDarkPill : Color.FromArgb(255, 255, 255);
        return Drawn(wide, tall, tall / 2f, g =>
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var bg = new SolidBrush(pillFill)) g.FillRectangle(bg, 0, 0, wide, tall);
            var x = edge;
            if (tool == "") Look.Sign(g, state, _step, new(x, (tall - P(14)) / 2, P(14), P(14)));
            else Figure(g, tool, card!, state, x, tall, dpi);
            x += sign;
            foreach (var (word, i) in forms[form].Select((w, i) => (w, i)).Where(w => w.w != ""))
            {
                var font = i == 0 ? name : small;
                x += P(6);
                var w = Measure(word, font);
                if (i == 2)
                {
                    var badgeR = new Rectangle(x - P(3), (tall - P(16)) / 2, w + P(6), P(16));
                    using var bp = Painter.Rounded(badgeR, P(8));
                    using var bb = new SolidBrush(Color.FromArgb(isDark ? 48 : 30, Look.Of(state)));
                    g.FillPath(bb, bp);
                    TextRenderer.DrawText(g, word, font, badgeR, Look.Of(state), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                else TextRenderer.DrawText(g, word, font, new Rectangle(x, 0, w, tall), i == 1 && state <= State.Working ? Theme.Soft : Theme.Text, Painter.Left);
                x += w;
            }
            Rim(g, wide, tall, tall / 2f, state, isDark, dpi);
        });
    }

    // With a figure the sign becomes a small one at its foot.
    void Figure(Graphics g, string tool, Card card, State state, int x, int tall, int dpi)
    {
        int P(float x) => Painter.Px(x, dpi);
        Figures.Small(g, tool, Figures.MoodOf(card, DateTimeOffset.UtcNow), _step, new(x, (tall - P(19)) / 2, P(22), P(19)));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var sign = new Rectangle(x + P(15), (tall + P(19)) / 2 - P(8), P(9), P(9));
        using (var rim = new SolidBrush(Theme.Back)) g.FillEllipse(rim, sign.X - P(1), sign.Y - P(1), sign.Width + P(2), sign.Height + P(2));
        Look.Sign(g, state, _step, sign);
    }
    static int Measure(string text, Font font) => TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 1;

    // ---- How it looks: drawn whole into a picture with soft edges, which Windows then shows ----

    public Bitmap Picture(int dpi)
    {
        if (_settings.IslandDocked && !_isOpen) return Compact(dpi);
        int P(float x) => Painter.Px(x, dpi);
        using var name = new Font("Segoe UI Semibold", P(13), GraphicsUnit.Pixel);
        using var small = new Font("Segoe UI", P(12), GraphicsUnit.Pixel);
        var says = Says(_cards, _settings.IslandShows);
        var parts = says.Select(s => (s, Name: Measure(s.Name, name), About: s.About == "" ? 0 : P(8) + Measure(s.About, small))).ToList();
        // With a figure before its name the sign becomes a small one at the figure's foot.
        // With nobody at work, whoever was the last to work sleeps there.
        Card? CardOf(string called) => _cards.FirstOrDefault(c => c.Name == called) ?? _cards.Where(c => c.State == State.Idle).MaxBy(c => c.LastAt);
        string ToolOf(string called) => CardOf(called) is { } c && Figures.Has(c.Tool) ? c.Tool : "";
        int Before(string called) => P(ToolOf(called) == "" ? 22 : 30);
        var need = P(28) + parts.Sum(p => Before(p.s.Name) + p.Name + p.About) + P(14) * (parts.Count - 1);
        var screen = MostRoom();
        var wide = _isOpen ? _sizing?.Width ?? Sizer.Wide(_settings, screen, dpi) : Math.Clamp(need, P(Narrow), P(Widest));
        // The lid at the top closes it; beneath, the list is as long as the screen allows and can be scrolled.
        var whole = Painter.Tall(_cards, dpi) + P(6);
        var tall = _isOpen ? _sizing?.Height ?? Sizer.High(_settings, P(Lid) + whole, Math.Max(200, screen.Height - P(16)), dpi) : Pill(dpi);
        _scroll = _isOpen ? Math.Clamp(_scroll, 0, Math.Max(0, whole - (tall - P(Lid)))) : 0;
        var topState = _cards.Length == 0 ? State.None : _cards.Max(c => c.State);
        var isDark = Theme.Text.R > 128;
        return Drawn(wide, tall, _isOpen ? P(18) : tall / 2f, g =>
        {
            if (_isOpen)
            {
                Painter.Draw(g, _cards, Theme, wide, P(Lid) - _scroll, dpi, _step, _hoverKey);
                Painter.Bar(g, Theme, new(0, P(Lid), wide - P(2), tall - P(Lid) - P(16)), whole - P(16), _scroll, dpi);
                using (var lid = new SolidBrush(Theme.Back)) g.FillRectangle(lid, 0, 0, wide, P(Lid));
                using var arrow = new Pen(Theme.Soft, 1.8f * dpi / 96f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // It points to where the list goes when it closes.
                var (foot, tip) = GrowsUp ? (P(7), P(12)) : (P(12), P(7));
                g.DrawLines(arrow, [new Point(wide / 2 - P(7), foot), new(wide / 2, tip), new(wide / 2 + P(7), foot)]);
                Painter.DrawQuickBar(g, Theme, new Rectangle(0, 0, wide, P(Lid)), dpi, _settings.HubUrl != "", _settings.IsQuiet(Now()), _settings.IslandDocked, _hoverKey);
                Rim(g, wide, tall, P(18), State.None, isDark, dpi);
            }
            else
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var x = need < wide ? (wide - need) / 2 + P(14) : P(14);
                foreach (var (s, w, _) in parts)
                {
                    if (ToolOf(s.Name) is { Length: > 0 } tool)
                    {
                        Figure(g, tool, CardOf(s.Name)!, s.State, x, tall, dpi);
                    }
                    else Look.Sign(g, s.State, _step, new(x, (tall - P(14)) / 2, P(14), P(14)));
                    x += Before(s.Name);
                    TextRenderer.DrawText(g, s.Name, name, new Rectangle(x, 0, w, tall), Theme.Text, Painter.Left);
                    x += w;
                    if (s.About != "") TextRenderer.DrawText(g, s.About, small, new Rectangle(x + P(8), 0, wide - P(14) - x - P(8), tall), s.State is State.Waiting or State.Maybe ? Look.Of(s.State) : Theme.Soft, Painter.Left);
                    x += P(14);
                }
                if (parts.Count == 1 && parts[0].s.State == State.Working && ProgressOf(CardOf(parts[0].s.Name)) is { } share)
                {
                    var inset = P(16);
                    var bw = Math.Max(P(10), wide - inset * 2);
                    var bh = P(2.5f);
                    var by = tall - P(3.5f);
                    using var railP = Painter.Rounded(new RectangleF(inset, by, bw, bh), bh / 2f);
                    using var rail = new SolidBrush(Color.FromArgb(isDark ? 36 : 26, Theme.Soft));
                    g.FillPath(rail, railP);
                    using var fillP = Painter.Rounded(new RectangleF(inset, by, Math.Max(P(5), (float)(bw * Math.Clamp(share, 0.04, 1))), bh), bh / 2f);
                    using var fill = new SolidBrush(Look.Of(State.Working));
                    g.FillPath(fill, fillP);
                }
                Rim(g, wide, tall, tall / 2f, topState, isDark, dpi);
            }
        });
    }

    static double? ProgressOf(Card? card)
    {
        if (card is null) return null;
        if (card.Subs.FirstOrDefault(s => s.Mark == Mark.Head && s.Bar != "") is { Bar: { Length: > 0 } bar })
            return bar.Count(ch => ch is 'd' or 'x') / (double)bar.Length;
        return card.Subs.FirstOrDefault(s => s.Share is not null)?.Share;
    }

    static void Rim(Graphics g, int wide, int tall, float radius, State state, bool isDark, int dpi)
    {
        var isUrgent = state is State.Waiting or State.Maybe or State.Error;
        var stroke = (isUrgent ? 1.5f : 1f) * dpi / 96f;
        var inset = stroke / 2f + 0.25f;
        var color = isUrgent ? Look.Of(state) : isDark ? Color.FromArgb(38, 255, 255, 255) : Color.FromArgb(32, 0, 0, 0);
        using var path = Painter.Rounded(new RectangleF(inset, inset, wide - inset * 2, tall - inset * 2), Math.Max(1f, radius - inset));
        using var pen = new Pen(color, stroke);
        g.DrawPath(pen, path);
    }

    // Drawn as on a screen and then copied: right into a picture Windows draws text as if on black, which looks torn on a light island.
    Bitmap Drawn(int wide, int tall, float radius, Action<Graphics> draw)
    {
        using var flat = new Bitmap(wide, tall, PixelFormat.Format32bppRgb);
        using (var onto = Graphics.FromImage(flat))
        using (var buffer = BufferedGraphicsManager.Current.Allocate(onto, new(0, 0, wide, tall)))
        {
            buffer.Graphics.Clear(Theme.Back);
            draw(buffer.Graphics);
            buffer.Render(onto);
        }
        var image = flat.Clone(new Rectangle(Point.Empty, flat.Size), PixelFormat.Format32bppPArgb);
        Round(image, radius);
        return image;
    }

    // Text drawn by Windows leaves no word on how solid it is, so the whole picture gets it from the shape.
    static void Round(Bitmap image, float radius)
    {
        using var mask = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(mask))
        using (var path = new GraphicsPath())
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var (w, h, d) = (image.Width, image.Height, Math.Min(radius * 2, image.Height));
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(w - d, 0, d, d, 270, 90);
            path.AddArc(w - d, h - d, d, d, 0, 90);
            path.AddArc(0, h - d, d, d, 90, 90);
            path.CloseFigure();
            g.FillPath(Brushes.White, path);
        }
        var all = new Rectangle(Point.Empty, image.Size);
        var from = mask.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var to = image.LockBits(all, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
        var (m, c) = (new byte[from.Stride * image.Height], new byte[to.Stride * image.Height]);
        Marshal.Copy(from.Scan0, m, 0, m.Length);
        Marshal.Copy(to.Scan0, c, 0, c.Length);
        for (var i = 3; i < c.Length; i += 4)
        {
            var a = m[i];
            if (a < 255) for (var k = i - 3; k < i; k++) c[k] = (byte)(c[k] * a / 255);
            c[i] = a;
        }
        Marshal.Copy(c, 0, to.Scan0, c.Length);
        image.UnlockBits(to);
        mask.UnlockBits(from);
    }

    void Draw()
    {
        if (_cards.Length == 0) return;
        _ = Handle;
        using var image = Picture(DeviceDpi);
        var at = _sizing?.Location ?? (_isPressed && _isMoved ? Location : Place(image.Size));
        if (Bounds != new Rectangle(at, image.Size)) Bounds = new(at, image.Size);
        var screen = GetDC(IntPtr.Zero);
        var memory = CreateCompatibleDC(screen);
        var bits = image.GetHbitmap(Color.FromArgb(0));
        var old = SelectObject(memory, bits);
        try
        {
            var (size, zero) = (image.Size, Point.Empty);
            var blend = new Blend { Alpha = 255, Format = 1 };
            UpdateLayeredWindow(Handle, screen, ref at, ref size, memory, ref zero, 0, ref blend, 2);
        }
        finally { SelectObject(memory, old); DeleteObject(bits); DeleteDC(memory); ReleaseDC(IntPtr.Zero, screen); }
    }

    Rectangle MostRoom() => (_settings.IslandDocked ? Screen.PrimaryScreen! : Screen.FromPoint(new(_settings.IslandX ?? 0, _settings.IslandY ?? 0))).WorkingArea;
    // A small taskbar gets a smaller pill.
    int Pill(int dpi) => _settings.IslandDocked && Where() is { } bar && bar.At.Width > bar.At.Height ? Math.Clamp(bar.At.Height - Painter.Px(4, dpi), Painter.Px(26, dpi), Painter.Px(High, dpi)) : Painter.Px(High, dpi);

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!_isOpen) return;
        _scroll -= e.Delta * Painter.Px(60, DeviceDpi) / 120;
        Draw();
    }

    /// <summary>What a click there does: a line that opens does so, the lid and the row of a tool close the island, all else is only read.</summary>
    public new void Click(int y, int x = -1)
    {
        var wasOpen = _isOpen;
        var (isTop, key, hit) = At(y, x);
        // It opened under the pointer just as the person was about to click it: they want it open, not shut.
        if (_isOpen && isTop && _hovers && Now() - _openedAt < Hesitates) _hovers = false;
        else if (!_isOpen || isTop) (_isOpen, _opensItself, _hovers, _scroll, _isShut) = (!_isOpen, false, false, 0, _isOpen);
        // What lies over the window one goes to would only be in the way.
        else if (key != "") { if (Painter.Leads(key)) (_isOpen, _opensItself, _hovers, _scroll, _isShut) = (false, false, false, 0, true); Painter.Press(key, hit); _cards = Painter.Shown(_all); }
        if (_isOpen && !wasOpen) ListOpened();
    }
    (bool IsTop, string Key, Sub? Hit) At(int y, int x)
    {
        var lid = Painter.Px(Lid, DeviceDpi);
        if (y < lid)
        {
            if (x >= 0 && Painter.QuickAt(new Rectangle(0, 0, Width, lid), new Point(x, y), DeviceDpi) is { Length: > 0 } q) return (false, q, null);
            return (true, "", null);
        }
        return Painter.At(_cards, y - lid + _scroll, DeviceDpi, x, Width);
    }

    // Kept by the middle of its upper edge, so that it grows to both sides, and always on a screen that is there.
    Point Place(Size size)
    {
        if (_settings.IslandDocked && Bar is { } bar) return Taskbar.Place(bar, size, _settings.IslandDockX, _isOpen, Painter.Px(8, DeviceDpi));
        var first = Screen.PrimaryScreen!.WorkingArea;
        var middle = new Point(_settings.IslandX ?? first.Left + first.Width / 2, _settings.IslandY ?? first.Top + Painter.Px(8, DeviceDpi));
        return AtEdge(Within(middle, size, Screen.FromPoint(middle).WorkingArea), size, Screen.FromPoint(middle).WorkingArea, _settings.IslandEdge, Painter.Px(8, DeviceDpi));
    }

    /// <summary>The edges of a screen that something let go there is close to: "", "left", "right bottom" and so on.</summary>
    public static string EdgeOf(Rectangle at, Rectangle screen, int near) => string.Join(" ", new[]
    {
        Math.Abs(at.Left - screen.Left) <= near ? "left" : Math.Abs(screen.Right - at.Right) <= near ? "right" : "",
        Math.Abs(at.Top - screen.Top) <= near ? "top" : Math.Abs(screen.Bottom - at.Bottom) <= near ? "bottom" : "",
    }.Where(e => e != ""));

    public static Point AtEdge(Point at, Size size, Rectangle screen, string edge, int gap) => new(
        edge.Contains("left") ? screen.Left + gap : edge.Contains("right") ? Math.Max(screen.Left, screen.Right - gap - size.Width) : at.X,
        edge.Contains("top") ? screen.Top + gap : edge.Contains("bottom") ? Math.Max(screen.Top, screen.Bottom - gap - size.Height) : at.Y);

    // ---- Opened by the pointer resting on it ----

    /// <summary>So long it has to rest there, so long it may be away, and so long after it opened a click still means the small one.</summary>
    public static readonly TimeSpan Rests = TimeSpan.FromMilliseconds(250), Leaves = TimeSpan.FromMilliseconds(500), Hesitates = TimeSpan.FromMilliseconds(700);
    readonly System.Windows.Forms.Timer _hover = new() { Interval = 100 };
    // Opened that way; or shut by hand, and then not opened that way before the pointer has left.
    bool _hovers, _isShut;
    DateTimeOffset? _inSince, _outSince;
    DateTimeOffset _openedAt;
    Rectangle _pill;

    /// <summary>Looks where the pointer is. False once there is nothing left to wait for.</summary>
    public bool Hover()
    {
        if (!_settings.IslandHovers || !Visible) { (_hovers, _isShut, _inSince, _outSince) = (false, false, null, null); return false; }
        if (_isPressed) return true;
        // On the taskbar the list opens beside the pill, so the way from one to the other counts as well.
        var isIn = Bounds.Contains(Pointer()) || _hovers && _pill.Contains(Pointer());
        if (isIn)
        {
            (_outSince, _inSince) = (null, _inSince ?? Now());
            if (_isOpen || _isShut || Now() - _inSince < Rests || IsReadElsewhere()) return true;
            (_pill, _isOpen, _hovers, _openedAt, _scroll) = (Bounds, true, true, Now(), 0);
            Draw(); Stack();
            return true;
        }
        (_inSince, _isShut, _outSince) = (null, false, _outSince ?? Now());
        if (!_hovers) { _outSince = null; return false; }
        if (Now() - _outSince < Leaves) return true;
        (_isOpen, _hovers, _outSince) = (false, false, null);
        Show(_cards);
        return false;
    }

    public static Point Within(Point middle, Size size, Rectangle screen) => new(
        Math.Clamp(middle.X - size.Width / 2, screen.Left, Math.Max(screen.Left, screen.Right - size.Width)),
        Math.Clamp(middle.Y, screen.Top, Math.Max(screen.Top, screen.Bottom - size.Height)));

    // ---- Moved and opened ----

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (Visible && !WantsAbove) Layer.Front(Handle);
        if (_settings is { IslandAbove: "click", IslandDocked: false }) Activate();
        if (e.Button != MouseButtons.Left) return;
        (_isPressed, _isMoved, _pressed, _from, _before) = (true, false, Pointer(), Location, Bounds);
        _held = EdgesAt(e.Location);
    }

    // On the taskbar the open list stands on it, so its foot stays.
    // The same goes for the edges of the screen it was put to.
    Edges EdgesAt(Point p) => !_isOpen ? Edges.None : Sizer.At(p, Size, (Edge.Contains("left") ? Edges.Right : Edge.Contains("right") ? Edges.Left : Edges.Left | Edges.Right) | (GrowsUp ? Edges.Top : Edges.Bottom), DeviceDpi);
    string Edge => _settings.IslandDocked ? "" : _settings.IslandEdge;
    bool GrowsUp => _settings.IslandDocked ? !IsHung : Edge.Contains("bottom");
    bool IsHung => Where() is { } bar && bar.At.Width > bar.At.Height && bar.At.Top + bar.At.Height / 2 < bar.Screen.Top + bar.Screen.Height / 2;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_settings.IslandHovers) _hover.Enabled = true;
        if (!_isPressed)
        {
            var nextHover = _isOpen ? At(e.Y, e.X).Key : "";
            if (_isOpen && nextHover != _hoverKey) { _hoverKey = nextHover; Draw(); }
            if (_isOpen || !_settings.IslandDocked) _hint.Of(nextHover); else _hint.Say(InFull);
            Cursor = Sizer.CursorFor(EdgesAt(e.Location)) ?? Cursors.Hand;
            return;
        }
        var (dx, dy) = (Pointer().X - _pressed.X, Pointer().Y - _pressed.Y);
        if (!_isMoved && Math.Abs(dx) < SystemInformation.DragSize.Width && Math.Abs(dy) < SystemInformation.DragSize.Height) return;
        _isMoved = true;
        if (_held != Edges.None) { _sizing = Sizer.Drag(_before, _held, dx, dy, MostRoom(), DeviceDpi); Draw(); return; }
        Location = new(_from.X + dx, _from.Y + dy);
    }

    void LetGo() => (_isPressed, _isMoved, _held, _sizing) = (false, false, Edges.None, null);
    // The mouse was taken away in the middle of it, as by a window that came up: no button will be let go here any more.
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && _isPressed && IsHandleCreated) BeginInvoke(() => { if (Capture || !_isPressed) return; LetGo(); if (Visible) Draw(); });
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left || !_isPressed) return;
        _isPressed = false;
        if (_sizing is { } sized)
        {
            _sizing = null;
            Sizer.Keep(_settings, _held, sized.Size, DeviceDpi);
            Drop(sized);
        }
        else if (_isMoved) Drop(Bounds);
        else if (_held == Edges.None) Click(e.Y, e.X);
        _held = Edges.None;
        Draw();
        Stack();
    }

    /// <summary>Where it was let go: on the taskbar it stays on it, pulled off it floats again.</summary>
    public void Drop(Rectangle at)
    {
        var bar = Where() is { } found ? Parts.On(found, Now()) : null;
        // The open list only stands by the taskbar: to widen it is not to pull it off.
        var isOn = bar is not null && (_held != Edges.None ? _settings.IslandDocked : Taskbar.Holds(bar, at, _settings.IslandDocked, Painter.Px(40, DeviceDpi)));
        // Let go close to the arrow it holds on to it from then on, as it does when it is newly pinned.
        if (isOn) (_settings.IslandDocked, _settings.IslandDockX) = (true, Math.Abs(bar!.Clock - Painter.Px(8, DeviceDpi) - at.Right) <= Painter.Px(24, DeviceDpi) ? null : at.X + at.Width / 2);
        else
        {
            var middle = new Point(at.X + at.Width / 2, at.Y);
            // Widened, it stays at its edge; moved, it goes to the edge it is close to by now.
            if (_held == Edges.None) _settings.IslandEdge = EdgeOf(at, Screen.FromPoint(middle).WorkingArea, Painter.Px(20, DeviceDpi));
            (_settings.IslandDocked, _settings.IslandX, _settings.IslandY) = (false, middle.X, middle.Y);
        }
        _watch.Enabled = IsWatched;
        Saving.Try(_settings.Save);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        var at = EdgesAt(e.Location);
        if (at == Edges.None) return;
        Sizer.Forget(_settings, at);
        Saving.Try(_settings.Save);
        Draw();
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); _isAbove = true; }
    // Layered, above all at first, not in Alt+Tab, not active by itself.
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x8 | 0x80 | 0x8000000; return p; } }
    protected override bool ShowWithoutActivation => true;
    protected override void WndProc(ref Message m)
    {
        // A click on it leaves the keyboard where it is.
        if (m.Msg == 0x21) { m.Result = 3; return; }
        base.WndProc(ref m);
    }

    [StructLayout(LayoutKind.Sequential)] struct Blend { public byte Op, Flags, Alpha, Format; }
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, ref Point at, ref Size size, IntPtr from, ref Point fromAt, int key, ref Blend blend, int flags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr what);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr what);
}
