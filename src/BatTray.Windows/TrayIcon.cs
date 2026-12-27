namespace BatTray.Windows;

/// <summary>The optional notification-area icon: another way into the settings, e.g. when the widget is hidden
/// because the taskbar is vertical.</summary>
internal sealed class TrayIcon : IDisposable
{
    private const int MaxTooltip = 127;   // NotifyIcon throws above this

    private readonly NotifyIcon _icon = new() { Icon = LoadIcon(), Text = "BatTray" };

    private readonly System.Windows.Forms.Timer _hideAfterNotice = new() { Interval = 10_000 };
    private bool _visible;

    /// <summary>Raised on a left or right click.</summary>
    public event Action? Clicked;

    public TrayIcon()
    {
        _icon.MouseUp += (_, _) => Clicked?.Invoke();
        _icon.BalloonTipClosed += (_, _) => EndNotice();
        _icon.BalloonTipClicked += (_, _) => EndNotice();
        _hideAfterNotice.Tick += (_, _) => EndNotice();
    }

    public bool Visible
    {
        set => _icon.Visible = _visible = value;
    }

    /// <summary>A Windows notification. It needs an icon, so a switched-off one is shown for as long as it lasts.</summary>
    public void Notify(string text)
    {
        _icon.Visible = true;
        _icon.ShowBalloonTip(10_000, "BatTray", text, ToolTipIcon.Warning);
        _hideAfterNotice.Stop();
        _hideAfterNotice.Start();
    }

    private void EndNotice()
    {
        _hideAfterNotice.Stop();
        _icon.Visible = _visible;
    }

    public string Tooltip
    {
        set => _icon.Text = value.Length <= MaxTooltip ? value : value[..(MaxTooltip - 1)] + "…";
    }

    private static Icon LoadIcon()
    {
        using var stream = typeof(TrayIcon).Assembly.GetManifestResourceStream("logo.png")!;
        using var bitmap = new Bitmap(stream);
        return Icon.FromHandle(bitmap.GetHicon());   // one icon for the life of the process
    }

    public void Dispose()
    {
        _hideAfterNotice.Dispose();
        _icon.Dispose();   // also removes it from the notification area
    }
}
