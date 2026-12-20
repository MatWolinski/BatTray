using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Peritray.Core;
using Peritray.Core.Drivers.Hidpp;

namespace Peritray.Windows;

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
    private int? _percent;
    private bool _charging, _available;
    private DeviceKind _kind;
    private int _lowBatteryPercent = PeritraySettings.DefaultLowBatteryPercent;
    private bool _placeholder;   // nothing to show: draw the stand-in dinosaur so the widget stays clickable
    private bool _dirty = true;          // bitmap changed since it was last pushed
    private Point _lastLocation;
    private int _fullScreenTicks;        // consecutive ticks a full-screen app was reported

    /// <summary>Raised on a right click; the owner decides what to open.</summary>
    public event Action? SettingsRequested;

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

    public void SetStatus(int? percent, bool charging, bool available, string tooltip, DeviceKind kind)
    {
        _placeholder = false;
        (_percent, _charging, _available, _kind) = (percent, charging, available, kind);
        _toolTip.SetToolTip(this, tooltip);
        RenderBitmap();
        _dirty = true;
        Apply();
    }

    // Original little long-necked dinosaur, one character per pixel ('#' = filled; the hole is its eye).
    private static readonly string[] Dino =
    {
        "..........###...",
        ".........#####..",
        ".........##.###.",
        ".........#####..",
        "..........###...",
        "..........###...",
        "....#########...",
        "..###########...",
        "############....",
        ".##########.....",
        "..##..##..##....",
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

    private void RenderBitmap()
    {
        if (_placeholder)
        {
            RenderPlaceholder();
            return;
        }

        float s = DeviceDpi / 96f;
        float glyph = _kind is DeviceKind.Unknown or DeviceKind.Other ? 0 : 20 * s;   // room for the device icon
        int w = (int)(44 * s + glyph), h = (int)(24 * s);
        bool lightTaskbar = IsLightTaskbar();
        Color fg = lightTaskbar ? Color.FromArgb(32, 32, 32) : Color.White;
        Color accent = !_available ? Color.Gray
            : _charging ? Color.FromArgb(46, 204, 113)
            : _percent <= _lowBatteryPercent ? Color.FromArgb(255, 82, 82)
            : fg;

        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;   // grayscale AA keeps alpha clean
            // Alpha 0 pixels are click-through, so the whole rectangle gets an (invisible) alpha of 1
            // to make the entire widget hit-testable.
            g.Clear(Color.FromArgb(1, 0, 0, 0));

            // The device icon takes the status colour (green charging, red low, grey unavailable).
            DrawDeviceGlyph(g, _kind, s, h, accent);

            string text = _available && _percent is int pct ? $"{pct}%" : "?";
            using var font = new Font("Segoe UI", 14 * s, FontStyle.Bold, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(accent);
            var format = new StringFormat { LineAlignment = StringAlignment.Center };
            g.DrawString(text, font, brush, new RectangleF(glyph, 0, w - glyph, h), format);
        }

        _bitmap?.Dispose();
        _bitmap = bmp;
    }

    /// <summary>Small outline icon of the device type, drawn in the left 16 px of the widget.</summary>
    private static void DrawDeviceGlyph(Graphics g, DeviceKind kind, float s, int h, Color color)
    {
        using var pen = new Pen(color, Math.Max(1f, 1.3f * s)) { LineJoin = LineJoin.Round };
        float cx = 8 * s, top = (h - 16 * s) / 2f;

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
                g.DrawArc(pen, cx - 7 * s, top, 14 * s, 14 * s, 180, 180);                 // headband
                using var cup = new SolidBrush(color);
                g.FillRectangle(cup, cx - 8 * s, top + 7 * s, 3.5f * s, 7 * s);
                g.FillRectangle(cup, cx + 4.5f * s, top + 7 * s, 3.5f * s, 7 * s);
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
