using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using BatTray.Core;
using BatTray.Core.Drivers.Hidpp;

namespace BatTray.Windows;

/// <summary>One device on the widget: its icon kind and charge (null = unavailable). An asleep one carries the
/// reading from <c>SeenAt</c> (UTC).</summary>
internal sealed record WidgetItem(string Name, DeviceKind Kind, int? Percent, bool Charging, bool Asleep, DateTime SeenAt);

/// <summary>
/// A small always-on-top overlay placed on the taskbar, just left of the notification area.
/// Windows 11 has no API for custom taskbar items, so this is a borderless layered window that
/// follows the taskbar. Right-click opens the context menu; the widget never takes focus.
/// </summary>
internal sealed class TaskbarWidget : Form
{
    private const int WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000,
        WS_EX_NOACTIVATE = 0x08000000;
    private const int GapToTray = 6;   // device-independent pixels between the widget and the tray

    private readonly System.Windows.Forms.Timer _follow = new() { Interval = 2000 };
    private readonly System.Windows.Forms.Timer _keepOnTop = new() { Interval = 250 };
    private readonly System.Windows.Forms.Timer _settle = new() { Interval = 60 };
    private readonly WinEventProc _foregroundProc;     // kept in a field so the GC cannot collect the callback
    private IntPtr _foregroundHook;
    private readonly ToolTip _toolTip = new() { ShowAlways = true };
    private Bitmap? _bitmap;
    private IReadOnlyList<WidgetItem> _items = Array.Empty<WidgetItem>();
    private int _lowBatteryPercent = BatTraySettings.DefaultLowBatteryPercent;
    private bool _placeholder;   // nothing to show: draw the stand-in dinosaur so the widget stays clickable
    private bool _dirty = true;          // bitmap changed since it was last pushed
    private Point _lastLocation;
    private int _fullScreenTicks;        // consecutive ticks a full-screen app was reported

    /// <summary>Raised on a right click; the owner decides what to open.</summary>
    public event Action? SettingsRequested;

    /// <summary>Raised when Windows reports that a device was added or removed, often several times in a row.</summary>
    public event Action? DevicesChanged;

    protected override void WndProc(ref Message m)
    {
        const int WM_DEVICECHANGE = 0x0219, DBT_DEVNODES_CHANGED = 0x0007;   // broadcast to every top-level window
        if (m.Msg == WM_DEVICECHANGE && m.WParam == DBT_DEVNODES_CHANGED) DevicesChanged?.Invoke();
        base.WndProc(ref m);
    }

    public TaskbarWidget()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;

        // The taskbar can move, restart or be covered by a full-screen app: re-place periodically.
        _follow.Tick += (_, _) => Apply();
        _follow.Start();

        // The taskbar can raise itself above us; undo that quickly so the widget does not disappear for long.
        _keepOnTop.Tick += (_, _) => { if (Visible) RaiseToTop(); };
        _keepOnTop.Start();

        // Clicking the taskbar makes it raise itself over us. React to the foreground change at once, and
        // once more shortly after, because the taskbar finishes re-ordering slightly later than the event.
        _settle.Tick += (_, _) => { _settle.Stop(); if (Visible) RaiseToTop(); };
        _foregroundProc = (_, _, _, _, _, _, _) =>
        {
            if (!Visible) return;
            RaiseToTop();
            _settle.Stop();
            _settle.Start();
        };
    }

    protected override bool ShowWithoutActivation => true;

    /// <summary>
    /// Where the widget really is on screen. The window is moved with UpdateLayeredWindow, which does not keep
    /// <see cref="Control.Bounds"/> up to date, so anything anchored to the widget must use this instead.
    /// </summary>
    public Rectangle ScreenBounds =>
        IsHandleCreated && GetWindowRect(Handle, out var r) ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : Bounds;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // EVENT_SYSTEM_FOREGROUND, out-of-context, ignoring our own process.
        _foregroundHook = SetWinEventHook(0x0003, 0x0003, IntPtr.Zero, _foregroundProc, 0, 0, 0x0000 | 0x0002);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Right) return;

        SettingsRequested?.Invoke();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
            return cp;
        }
    }

    public void SetLowBatteryPercent(int percent)
    {
        _lowBatteryPercent = percent;
        if (_bitmap is null) return;   // nothing shown yet: the first SetItems will use the new value
        RenderBitmap();
        _dirty = true;
        Apply();
    }

    /// <summary>
    /// Shows a small dinosaur instead of a device. Used when every device is switched off or none was found,
    /// so there is always something to right-click to reach the settings.
    /// </summary>
    public void ShowPlaceholder(string tooltip)
    {
        _placeholder = true;
        _toolTip.SetToolTip(this, tooltip);
        RenderBitmap();
        _dirty = true;
        Apply();
    }

    /// <summary>Shows one icon-and-percentage pair per item, side by side. The tooltip lists every device.</summary>
    public void SetItems(IReadOnlyList<WidgetItem> items, string tooltip)
    {
        _placeholder = false;
        _items = items;
        _toolTip.SetToolTip(this, tooltip);
        RenderBitmap();
        _dirty = true;
        Apply();
    }

    // Original little long-necked dinosaur, one character per pixel ('#' = filled; the hole is its eye).
    private static readonly string[] Dino =
    {
        "...###..........",
        "..#####.........",
        ".###.##.........",
        "..#####.........",
        "...###..........",
        "...###..........",
        "...#########....",
        "...###########..",
        "....############",
        ".....##########.",
        "....##..##..##..",
    };

    private void RenderPlaceholder()
    {
        float s = DeviceDpi / 96f;
        int cell = Math.Max(1, (int)Math.Round(2 * s));   // whole pixels per cell keeps the edges crisp
        int cols = Dino[0].Length, rows = Dino.Length;
        int w = cols * cell + (int)(8 * s), h = (int)(24 * s);

        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(Color.FromArgb(1, 0, 0, 0));   // alpha 1: keeps the whole widget hit-testable
            using var brush = new SolidBrush(Color.FromArgb(235, 120, 200, 120));
            int ox = (w - cols * cell) / 2, oy = (h - rows * cell) / 2;
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                    if (Dino[y][x] == '#') g.FillRectangle(brush, ox + x * cell, oy + y * cell, cell, cell);
        }

        _bitmap?.Dispose();
        _bitmap = bmp;
    }

    private static bool HasGlyph(DeviceKind kind) => kind is DeviceKind.Mouse or DeviceKind.Keyboard or DeviceKind.Headset;

    private void RenderBitmap()
    {
        if (_placeholder || _items.Count == 0)
        {
            RenderPlaceholder();
            return;
        }

        float s = DeviceDpi / 96f;
        using var font = new Font("Segoe UI", 14 * s, FontStyle.Bold, GraphicsUnit.Pixel);
        using var format = (StringFormat)StringFormat.GenericTypographic.Clone();   // no hidden left padding
        format.LineAlignment = StringAlignment.Center;
        format.FormatFlags |= StringFormatFlags.NoWrap;

        // Sized from the widest possible text, so the widget does not resize as digits change.
        float textWidth;
        using (var probe = Graphics.FromHwnd(IntPtr.Zero))
            textWidth = MathF.Ceiling(probe.MeasureString("100%", font, PointF.Empty, format).Width) + 1;

        // Whole pixels only: at a fractional DPI scale a later item would start mid-pixel, and the grid-fitted
        // text then renders differently from the first one.
        float iconGap = MathF.Round(6 * s), columnGap = MathF.Round(10 * s);
        // Each icon gets a slot as wide as the icon itself (plus a pixel of margin), so the space between any
        // icon and its number is the same, whatever the kind.
        float SlotWidth(DeviceKind kind) => MathF.Round((kind == DeviceKind.Keyboard ? 18 : 13) * s);
        float ItemWidth(WidgetItem item) => (HasGlyph(item.Kind) ? SlotWidth(item.Kind) + iconGap : 0) + textWidth;

        // One row for one or two devices; from three on, two rows, so the widget stays narrow and does not
        // run over the application icons on the taskbar.
        int rows = _items.Count <= 2 ? 1 : 2;
        int columns = (_items.Count + rows - 1) / rows;
        float rowHeight = MathF.Round((rows == 1 ? 24 : 22) * s);

        var columnWidths = new float[columns];
        for (int i = 0; i < _items.Count; i++)
            columnWidths[i / rows] = Math.Max(columnWidths[i / rows], ItemWidth(_items[i]));

        int w = (int)Math.Ceiling(columnWidths.Sum() + columnGap * (columns - 1)), h = (int)(rowHeight * rows);
        Color fg = IsLightTaskbar() ? Color.FromArgb(32, 32, 32) : Color.White;

        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;   // grayscale AA keeps alpha clean
            // Alpha 0 pixels are click-through, so the whole rectangle gets an (invisible) alpha of 1
            // to make the entire widget hit-testable.
            g.Clear(Color.FromArgb(1, 0, 0, 0));

            float columnX = 0;
            for (int column = 0; column < columns; column++)
            {
                for (int row = 0; row < rows && column * rows + row < _items.Count; row++)
                {
                    var item = _items[column * rows + row];
                    float x = columnX, y = row * rowHeight;

                    // The icon and the number take the status colour (green charging, red low, grey unavailable).
                    Color accent = item.Percent is not int percent || item.Asleep ? Color.Gray
                        : item.Charging ? Color.FromArgb(46, 204, 113)
                        : percent <= _lowBatteryPercent ? Color.FromArgb(255, 82, 82)
                        : fg;

                    float textX = x;
                    if (HasGlyph(item.Kind))
                    {
                        float slot = SlotWidth(item.Kind);
                        g.TranslateTransform(x, y);
                        DrawDeviceGlyph(g, item.Kind, s, (int)rowHeight, accent, slot);
                        g.ResetTransform();
                        textX += slot + iconGap;
                    }

                    using var brush = new SolidBrush(accent);
                    g.DrawString(item.Percent is int p ? $"{p}%" : "?", font, brush,
                        new RectangleF(textX, y, textWidth, rowHeight), format);
                }
                columnX += columnWidths[column] + columnGap;
            }
        }

        _bitmap?.Dispose();
        _bitmap = bmp;
    }

    /// <summary>Small outline icon of the device type, centred in a slot <paramref name="width"/> pixels wide.</summary>
    private static void DrawDeviceGlyph(Graphics g, DeviceKind kind, float s, int h, Color color, float width)
    {
        using var pen = new Pen(color, Math.Max(1f, 1.3f * s)) { LineJoin = LineJoin.Round };
        float cx = width / 2f, top = (h - 16 * s) / 2f;   // centred in the icon's own slot

        switch (kind)
        {
            case DeviceKind.Mouse:
            {
                var body = new RectangleF(cx - 5.5f * s, top, 11 * s, 16 * s);
                using var path = RoundedRect(body, 5 * s);
                g.DrawPath(pen, path);
                g.DrawLine(pen, cx, body.Top, cx, body.Top + 6 * s);                       // button split
                g.DrawLine(pen, body.Left, body.Top + 6 * s, body.Right, body.Top + 6 * s);
                break;
            }
            case DeviceKind.Keyboard:
            {
                var body = new RectangleF(cx - 8 * s, top + 3.5f * s, 16 * s, 9 * s);
                using var path = RoundedRect(body, 1.5f * s);
                g.DrawPath(pen, path);
                g.DrawLine(pen, cx - 5 * s, body.Top + 3 * s, cx + 5 * s, body.Top + 3 * s);
                g.DrawLine(pen, cx - 4 * s, body.Top + 6 * s, cx + 4 * s, body.Top + 6 * s);
                break;
            }
            case DeviceKind.Headset:
            {
                // 13 wide like the mouse, so the icon-to-number gap matches the other kinds.
                g.DrawArc(pen, cx - 5.5f * s, top + 0.5f * s, 11 * s, 12 * s, 180, 180);   // headband
                using var cup = new SolidBrush(color);
                g.FillRectangle(cup, cx - 6.5f * s, top + 6.5f * s, 3 * s, 7 * s);
                g.FillRectangle(cup, cx + 3.5f * s, top + 6.5f * s, 3 * s, 7 * s);
                break;
            }
        }
    }

    private static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Places the overlay next to the tray, shows or hides it, and pushes the bitmap.</summary>
    private void Apply()
    {
        if (_bitmap is null) return;

        var taskbar = FindWindow("Shell_TrayWnd", null);
        RECT bar = default;
        // Only a horizontal (bottom/top) taskbar is supported.
        bool hide = taskbar == IntPtr.Zero
            || !GetWindowRect(taskbar, out bar)
            || bar.Right - bar.Left < bar.Bottom - bar.Top
            || FullScreenDebounced();

        if (hide)
        {
            if (Visible) Hide();
            return;
        }

        var notify = FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
        var area = bar;
        if (notify != IntPtr.Zero) GetWindowRect(notify, out area);

        int x = area.Left - _bitmap.Width - (int)(GapToTray * DeviceDpi / 96f);
        int y = bar.Top + (bar.Bottom - bar.Top - _bitmap.Height) / 2;

        var location = new Point(x, y);
        bool wasHidden = !Visible;
        if (wasHidden) Show();
        // Re-pushing the bitmap every tick made the widget blink; only do it when something changed.
        if (_dirty || wasHidden || location != _lastLocation)
        {
            PushBitmap(location);
            (_dirty, _lastLocation) = (false, location);
        }
        RaiseToTop();
    }

    private void RaiseToTop() =>
        SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);   // HWND_TOPMOST, no move/size/activate

    private void PushBitmap(Point location)
    {
        if (_bitmap is null || !IsHandleCreated) return;
        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr memDc = CreateCompatibleDC(screenDc);
        IntPtr hBitmap = _bitmap.GetHbitmap(Color.FromArgb(0));
        IntPtr old = SelectObject(memDc, hBitmap);
        try
        {
            var size = _bitmap.Size;
            var src = new Point(0, 0);
            var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, screenDc, ref location, ref size, memDc, ref src, 0, ref blend, 2);
        }
        finally
        {
            SelectObject(memDc, old);
            DeleteObject(hBitmap);
            DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private static bool IsLightTaskbar()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("SystemUsesLightTheme") is int v && v == 1;
    }

    // The shell can report "busy" for a moment; hide only if it persists for two consecutive ticks.
    private bool FullScreenDebounced()
    {
        _fullScreenTicks = IsFullScreenAppRunning() ? _fullScreenTicks + 1 : 0;
        return _fullScreenTicks >= 2;
    }

    private static bool IsFullScreenAppRunning() =>
        SHQueryUserNotificationState(out int state) == 0 && state is 2 or 3 or 4;   // busy / D3D full screen / presentation

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _follow.Dispose();
            _keepOnTop.Dispose();
            _settle.Dispose();
            if (_foregroundHook != IntPtr.Zero) UnhookWinEvent(_foregroundHook);
            _toolTip.Dispose();
            _bitmap?.Dispose();
        }
        base.Dispose(disposing);
    }

    private delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string cls, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string? title);
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref Point pptDst, ref Size psize, IntPtr hdcSrc, ref Point pptSrc, int crKey, ref BLENDFUNCTION blend, int flags);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
}
