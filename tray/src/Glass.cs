using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LiveStatus;

/// <summary>
/// Frosted glass backdrop (Windows 11 Acrylic / Mica / Clear via DWM, with Windows 10 fallback)
/// and per-pixel premultiplied ARGB compositing that keeps GDI/ClearType text crisp over translucent glass.
/// </summary>
public static class Glass
{
    public static bool IsOn(Settings settings) => settings.Glass != "off";

    /// <summary>Base alpha (0..255) for the glass surface tint, or 255 when glass is off.</summary>
    public static byte BaseAlpha(Settings settings) =>
        !IsOn(settings) ? (byte)255 : (byte)Math.Clamp((int)Math.Round(settings.GlassOpacity * 255.0 / 100.0), 80, 245);

    /// <summary>
    /// The same colors, with words that can be read whatever is behind the glass: a white window behind a dark list, or a black one behind a light list.
    /// fill is what the glass is tinted with.
    /// </summary>
    public static Look.Theme Readable(Look.Theme theme, Color fill, Settings settings)
    {
        var isDark = theme.Text.R > 128;
        var under = fill;
        if (IsOn(settings))
        {
            under = Look.Mix(isDark ? Color.White : Color.Black, fill, BaseAlpha(settings) / 255.0);
            // The sheen lies on top of it, and makes a dark one lighter still.
            if (isDark) under = Look.Mix(under, Color.White, 10 / 255.0 * settings.GlassSheen / 100);
        }
        // The cards of the sessions and the line under the pointer come a little closer to the words.
        under = Look.Mix(under, theme.Text, isDark ? .09 : .05);
        var seen = theme with { Under = under };
        var (text, soft) = (seen.Ink(theme.Text), seen.Ink(theme.Soft));
        // Quiet words never louder than the others.
        return seen with { Text = text, Soft = Look.Contrast(soft, under) > Look.Contrast(text, under) ? text : soft };
    }

    /// <summary>Applies or removes native DWM backdrop blur and frame extension on a non-layered window (Popup).</summary>
    public static void ApplyBackdrop(IntPtr handle, Settings settings, bool isDark)
    {
        if (!OperatingSystem.IsWindows() || handle == IntPtr.Zero) return;
        var dark = isDark ? 1 : 0;
        DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int));
        var round = CornersOf(settings.Corners);
        DwmSetWindowAttribute(handle, DwmwaWindowCornerPreference, ref round, sizeof(int));

        var isWin11Backdrop = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621);
        if (!IsOn(settings))
        {
            if (isWin11Backdrop)
            {
                var none = 1; // DWMSBT_NONE
                DwmSetWindowAttribute(handle, DwmwaSystemBackdropType, ref none, sizeof(int));
            }
            SetAccent(handle, AccentDisabled, 0);
            var zero = new Margins(0, 0, 0, 0);
            DwmExtendFrameIntoClientArea(handle, ref zero);
            var def = unchecked((int)0xFFFFFFFF); // DWMWA_COLOR_DEFAULT
            DwmSetWindowAttribute(handle, DwmwaBorderColor, ref def, sizeof(int));
            return;
        }

        var full = new Margins(-1, -1, -1, -1);
        DwmExtendFrameIntoClientArea(handle, ref full);
        if (isWin11Backdrop)
        {
            // DWMSBT_TRANSIENTWINDOW = 3 (Acrylic), DWMSBT_MAINWINDOW = 2 (Mica), DWMSBT_NONE = 1 (Clear)
            var type = settings.Glass switch { "acrylic" => 3, "mica" => 2, _ => 1 };
            DwmSetWindowAttribute(handle, DwmwaSystemBackdropType, ref type, sizeof(int));
        }
        else
        {
            var (state, tint) = settings.Glass switch
            {
                "acrylic" => (AccentAcrylicBlurBehind, 0x01000000),
                "mica" => (AccentBlurBehind, 0),
                _ => (AccentDisabled, 0),
            };
            SetAccent(handle, state, tint);
        }

        var border = BorderColorRef(settings, isDark);
        DwmSetWindowAttribute(handle, DwmwaBorderColor, ref border, sizeof(int));
    }

    /// <summary>Windows knows three kinds of corners for a window with its own glass: square (1), slightly round (3) and round (2).</summary>
    public static int CornersOf(int radius) => radius switch { 0 => 1, < 8 => 3, _ => 2 };

    static int BorderColorRef(Settings settings, bool isDark)
    {
        if (settings.GlassBorder <= 0) return unchecked((int)0xFFFFFFFE); // DWMWA_COLOR_NONE
        var t = settings.GlassBorder / 100.0;
        var v = isDark ? (int)Math.Round(72 + 120 * t) : (int)Math.Round(215 - 65 * t);
        v = Math.Clamp(v, 0, 255);
        return v | (v << 8) | (v << 16); // COLORREF 0x00BBGGRR
    }

    /// <summary>
    /// Renders GDI/GDI+ content onto a 32-bit premultiplied ARGB glass bitmap.
    /// Pixels matching <paramref name="baseColor"/> receive the glass tint opacity; foreground text, icons
    /// and cards ramp smoothly up to full opacity, so that text stays sharp and has no holes.
    /// </summary>
    public static Bitmap Render(int wide, int tall, Color baseColor, Settings settings, bool isDark, int dpi, Action<Graphics> draw, float radius = 0, State rimState = State.None, bool clipRounded = false)
    {
        wide = Math.Max(1, wide);
        tall = Math.Max(1, tall);
        using var flat = new Bitmap(wide, tall, PixelFormat.Format32bppRgb);
        using (var onto = Graphics.FromImage(flat))
        using (var buffer = BufferedGraphicsManager.Current.Allocate(onto, new(0, 0, wide, tall)))
        {
            buffer.Graphics.Clear(baseColor);
            draw(buffer.Graphics);
            buffer.Render(onto);
        }

        var image = flat.Clone(new Rectangle(Point.Empty, flat.Size), PixelFormat.Format32bppPArgb);
        var isGlass = IsOn(settings);
        if (isGlass) ApplyTintAlpha(image, baseColor, BaseAlpha(settings));
        else EnsureOpaque(image);

        if (isGlass && (settings.GlassSheen > 0 || settings.GlassBorder > 0 || rimState is State.Waiting or State.Maybe or State.Error))
        {
            using var g = Graphics.FromImage(image);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (settings.GlassSheen > 0) DrawSheen(g, wide, tall, radius, isDark, settings.GlassSheen, dpi);
            if (radius > 0 || rimState is State.Waiting or State.Maybe or State.Error || settings.GlassBorder > 0)
                DrawRim(g, wide, tall, radius, rimState, isDark, settings.GlassBorder, dpi, isGlass: true);
        }
        else if (radius > 0 || clipRounded)
        {
            using var g = Graphics.FromImage(image);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawRim(g, wide, tall, radius, rimState, isDark, 50, dpi, isGlass: false);
        }

        if (clipRounded && radius > 0) ClipRounded(image, radius);
        return image;
    }

    /// <summary>Draws a soft liquid-glass top specular reflection and subtle edge catchlight.</summary>
    public static void DrawSheen(Graphics g, int wide, int tall, float radius, bool isDark, int sheenPct, int dpi)
    {
        if (sheenPct <= 0 || wide < 2 || tall < 2) return;
        var s = sheenPct / 100f;
        var sheenHigh = Math.Max(8f, Math.Min(tall * 0.48f, Painter.Px(72, dpi)));
        var topAlpha = (int)Math.Round((isDark ? 36 : 70) * s);
        var midAlpha = (int)Math.Round((isDark ? 10 : 22) * s);
        var bounds = new RectangleF(0, 0, wide, sheenHigh);
        using var grad = new LinearGradientBrush(bounds, Color.FromArgb(topAlpha, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical);
        grad.InterpolationColors = new ColorBlend
        {
            Colors = [Color.FromArgb(topAlpha, 255, 255, 255), Color.FromArgb(midAlpha, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)],
            Positions = [0f, 0.35f, 1f],
        };
        if (radius > 0.5f)
        {
            var saved = g.Save();
            using var clip = Painter.Rounded(new RectangleF(0, 0, wide, tall), radius);
            g.SetClip(clip, CombineMode.Intersect);
            g.FillRectangle(grad, bounds);
            // Crisp 1px top inner specular lip.
            var lipAlpha = (int)Math.Round((isDark ? 72 : 130) * s);
            using var lip = new Pen(Color.FromArgb(lipAlpha, 255, 255, 255), Math.Max(1f, dpi / 96f));
            var inset = Math.Min(radius, wide / 3f);
            g.DrawLine(lip, inset, 1f, wide - inset, 1f);
            g.Restore(saved);
        }
        else
        {
            g.FillRectangle(grad, bounds);
            var lipAlpha = (int)Math.Round((isDark ? 64 : 115) * s);
            using var lip = new Pen(Color.FromArgb(lipAlpha, 255, 255, 255), Math.Max(1f, dpi / 96f));
            g.DrawLine(lip, 1f, 0.5f, wide - 1f, 0.5f);
        }
    }

    /// <summary>Draws the outer glass rim (or amber/coral urgency glow when a tool needs attention).</summary>
    public static void DrawRim(Graphics g, int wide, int tall, float radius, State state, bool isDark, int borderPct, int dpi, bool isGlass)
    {
        var isUrgent = state is State.Waiting or State.Maybe or State.Error;
        if (!isUrgent && borderPct <= 0) return;
        var stroke = (isUrgent ? 1.5f : 1f) * dpi / 96f;
        var inset = stroke / 2f + 0.25f;
        Color color;
        if (isUrgent) color = Look.Of(state);
        else
        {
            var b = borderPct / 100f;
            var alpha = isGlass
                ? (int)Math.Round((isDark ? 105 : 140) * b)
                : (isDark ? 38 : 32);
            color = isDark || isGlass ? Color.FromArgb(Math.Clamp(alpha, 0, 255), 255, 255, 255) : Color.FromArgb(Math.Clamp(alpha, 0, 255), 0, 0, 0);
        }
        var rect = new RectangleF(inset, inset, Math.Max(1f, wide - inset * 2), Math.Max(1f, tall - inset * 2));
        using var pen = new Pen(color, stroke);
        if (radius > 0.5f)
        {
            using var path = Painter.Rounded(rect, Math.Max(1f, radius - inset));
            g.DrawPath(pen, path);
        }
        else g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
    }

    /// <summary>Copies a 32-bit premultiplied ARGB bitmap verbatim (preserving alpha for DWM) onto a GDI HDC.</summary>
    public static void Blit(Graphics target, Bitmap pargb)
    {
        var dest = target.GetHdc();
        var mem = CreateCompatibleDC(dest);
        var hbmp = pargb.GetHbitmap(Color.FromArgb(0));
        var old = SelectObject(mem, hbmp);
        try { BitBlt(dest, 0, 0, pargb.Width, pargb.Height, mem, 0, 0, SrcCopy); }
        finally
        {
            SelectObject(mem, old);
            DeleteObject(hbmp);
            DeleteDC(mem);
            target.ReleaseHdc(dest);
        }
    }

    static void EnsureOpaque(Bitmap image)
    {
        var all = new Rectangle(Point.Empty, image.Size);
        var data = image.LockBits(all, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
        try
        {
            var bytes = new byte[data.Stride * image.Height];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            for (var i = 3; i < bytes.Length; i += 4) bytes[i] = 255;
            Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
        }
        finally { image.UnlockBits(data); }
    }

    // How far a letter is from the tint, about. A pixel that is halfway there is the soft edge of one: half letter, half glass.
    const int Solid = 180;
    static void ApplyTintAlpha(Bitmap image, Color baseColor, byte baseAlpha)
    {
        var all = new Rectangle(Point.Empty, image.Size);
        var data = image.LockBits(all, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
        try
        {
            var bytes = new byte[data.Stride * image.Height];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            var (br, bg, bb) = (baseColor.R, baseColor.G, baseColor.B);
            for (var i = 0; i < bytes.Length; i += 4)
            {
                int b = bytes[i], g = bytes[i + 1], r = bytes[i + 2];
                var diff = Math.Max(Math.Abs(r - br), Math.Max(Math.Abs(g - bg), Math.Abs(b - bb)));
                var part = Math.Min(Solid, diff);
                // What of this pixel is glass lets the background through, and takes as much of the tint away.
                var gone = (255 - baseAlpha) * (Solid - part) / Solid;
                var a = 255 - gone;
                if (gone > 0)
                {
                    bytes[i] = (byte)Math.Clamp(b - bb * gone / 255, 0, a);
                    bytes[i + 1] = (byte)Math.Clamp(g - bg * gone / 255, 0, a);
                    bytes[i + 2] = (byte)Math.Clamp(r - br * gone / 255, 0, a);
                }
                bytes[i + 3] = (byte)a;
            }
            Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
        }
        finally { image.UnlockBits(data); }
    }

    /// <summary>Applies an anti-aliased rounded-rectangle alpha mask to a premultiplied ARGB bitmap.</summary>
    public static void ClipRounded(Bitmap image, float radius)
    {
        using var mask = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(mask))
        using (var path = new GraphicsPath())
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var (w, h, d) = (image.Width, image.Height, Math.Min(radius * 2, Math.Min(image.Width, image.Height)));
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
        try
        {
            var (m, c) = (new byte[from.Stride * image.Height], new byte[to.Stride * image.Height]);
            Marshal.Copy(from.Scan0, m, 0, m.Length);
            Marshal.Copy(to.Scan0, c, 0, c.Length);
            for (var i = 3; i < c.Length; i += 4)
            {
                var ma = m[i];
                if (ma == 255) continue;
                for (var k = i - 3; k <= i; k++) c[k] = (byte)(c[k] * ma / 255);
            }
            Marshal.Copy(c, 0, to.Scan0, c.Length);
        }
        finally
        {
            image.UnlockBits(to);
            mask.UnlockBits(from);
        }
    }

    const int DwmwaUseImmersiveDarkMode = 20, DwmwaWindowCornerPreference = 33, DwmwaBorderColor = 34, DwmwaSystemBackdropType = 38;
    const int WcaAccentPolicy = 19, AccentDisabled = 0, AccentBlurBehind = 3, AccentAcrylicBlurBehind = 4, SrcCopy = 0x00CC0020;

    static void SetAccent(IntPtr handle, int state, int gradientColor)
    {
        var policy = new AccentPolicy { AccentState = state, AccentFlags = state == AccentDisabled ? 0 : 2, GradientColor = gradientColor };
        var size = Marshal.SizeOf<AccentPolicy>();
        var ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(policy, ptr, false);
            var data = new WindowCompositionAttributeData { Attribute = WcaAccentPolicy, Data = ptr, SizeOfData = size };
            SetWindowCompositionAttribute(handle, ref data);
        }
        catch (EntryPointNotFoundException) { }
        finally { Marshal.FreeHGlobal(ptr); }
    }

    [StructLayout(LayoutKind.Sequential)] struct Margins(int left, int right, int top, int bottom) { public int Left = left, Right = right, Top = top, Bottom = bottom; }
    [StructLayout(LayoutKind.Sequential)] struct AccentPolicy { public int AccentState, AccentFlags, GradientColor, AnimationId; }
    [StructLayout(LayoutKind.Sequential)] struct WindowCompositionAttributeData { public int Attribute; public IntPtr Data; public int SizeOfData; }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr window, ref Margins margins);
    [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr window, ref WindowCompositionAttributeData data);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr what);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr what);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height, IntPtr src, int srcX, int srcY, int rop);
}
