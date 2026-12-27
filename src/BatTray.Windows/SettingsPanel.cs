using System.Runtime.InteropServices;
using Microsoft.Win32;
using BatTray.Core;

namespace BatTray.Windows;

/// <summary>
/// Small borderless flyout that opens above the taskbar widget, in the style of G-Helper.
/// It edits <see cref="BatTraySettings"/> in place and calls <c>changed</c> after each edit; it closes
/// as soon as it loses focus.
/// </summary>
internal sealed class SettingsPanel : Form
{
    private static readonly int[] ThresholdOptions = { 10, 15, 20, 30 };
    private static readonly int[] PollOptions = { 30, 60, 300 };
    private static readonly string[] LanguageOptions = { UiLanguage.Polish, UiLanguage.English };
    private const int ContentWidth = 268;   // the 300-wide panel minus 16 of padding on each side

    private readonly BatTraySettings _settings;
    private readonly Action _changed;
    private readonly Color _back, _fg, _muted, _segment, _border;
    private static readonly Color SegmentOn = Color.FromArgb(0, 120, 212);
    private bool _ready;

    public SettingsPanel(BatTraySettings settings, IReadOnlyList<string> deviceNames, Func<string, (string Text, bool Asleep)?> liveText,
        Action changed, Action refresh, Action exit,
        string? newerVersion, bool updating, Action update)
    {
        _settings = settings;
        _changed = changed;

        bool dark = !AppsUseLightTheme();
        (_back, _fg, _muted, _segment, _border) = dark
            ? (Color.FromArgb(32, 32, 32), Color.FromArgb(245, 245, 245), Color.FromArgb(160, 160, 160),
               Color.FromArgb(55, 55, 55), Color.FromArgb(70, 70, 70))
            : (Color.FromArgb(249, 249, 249), Color.FromArgb(24, 24, 24), Color.FromArgb(100, 100, 100),
               Color.FromArgb(228, 228, 228), Color.FromArgb(200, 200, 200));

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        Font = new Font("Segoe UI", 9.5f);
        BackColor = _border;               // the 1 px padding below shows through as the border
        Padding = new Padding(1);

        var root = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Location = new Point(1, 1),
            MinimumSize = new Size(S(300), 0),
            Padding = new Padding(S(16), S(12), S(16), S(12)),
            BackColor = _back,
            ForeColor = _fg,
        };
        Controls.Add(root);

        // Devices
        root.Controls.Add(Heading(Strings.Get("PanelDevices")));
        if (deviceNames.Count == 0)
            root.Controls.Add(new Label { Text = Strings.Get("PanelNoDevices"), AutoSize = true, ForeColor = _muted,
                Margin = new Padding(0, 2, 0, S(10)) });
        // A plain panel with explicit bounds: name on the left, live percentage right-aligned in its own column.
        int rowHeight = S(26), valueWidth = S(56), contentWidth = S(ContentWidth);   // 56 fits "100%"
        var names = deviceNames.OrderBy(_settings.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
        var devices = new Panel
        {
            Size = new Size(contentWidth, rowHeight * names.Count),
            Margin = new Padding(0, 0, 0, S(2)),
            BackColor = _back,
        };
        var tips = new ToolTip();
        Disposed += (_, _) => tips.Dispose();
        int editWidth = S(26);
        for (int row = 0; row < names.Count; row++)
        {
            string device = names[row];
            var box = new CheckBox
            {
                Text = _settings.DisplayName(device),
                UseMnemonic = false,   // a "&" in a name is just a character
                Checked = !_settings.Devices.TryGetValue(device, out bool on) || on,
                Bounds = new Rectangle(0, row * rowHeight, contentWidth - valueWidth - editWidth, rowHeight),
                AutoEllipsis = true,
                FlatStyle = FlatStyle.Flat,
                ForeColor = _fg,
            };
            box.FlatAppearance.MouseOverBackColor = _back;      // no highlight on hover or press
            box.FlatAppearance.MouseDownBackColor = _back;
            box.CheckedChanged += (_, _) => { _settings.Devices[device] = box.Checked; _changed(); };

            var live = liveText(device);
            var value = new Label
            {
                Text = live?.Text ?? "",
                Bounds = new Rectangle(contentWidth - valueWidth, row * rowHeight, valueWidth, rowHeight),
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = live?.Asleep == true ? _muted : _fg,
            };
            var editor = new TextBox
            {
                Bounds = new Rectangle(0, row * rowHeight + S(1), contentWidth - valueWidth - editWidth, rowHeight),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = _segment,
                ForeColor = _fg,
                MaxLength = 40,
                Visible = false,
            };
            var edit = new Button
            {
                Text = "\u270E",   // pencil
                Bounds = new Rectangle(contentWidth - valueWidth - editWidth, row * rowHeight, editWidth, rowHeight),
                FlatStyle = FlatStyle.Flat,
                ForeColor = _muted,
                Cursor = Cursors.Hand,
                AccessibleName = Strings.Get("PanelRename"),
            };
            edit.FlatAppearance.BorderSize = 0;
            tips.SetToolTip(edit, Strings.Get("PanelRename"));

            // Enter, clicking elsewhere and closing the panel keep the new name; Escape drops it.
            void Finish(bool keep)
            {
                if (!editor.Visible) return;
                editor.Visible = false;
                box.Visible = true;
                if (!keep) return;
                _settings.Rename(device, editor.Text);
                box.Text = _settings.DisplayName(device);
                _changed();
            }
            edit.Click += (_, _) =>
            {
                editor.Text = _settings.DisplayName(device);
                box.Visible = false;
                editor.Visible = true;
                editor.Focus();
                editor.SelectAll();
            };
            editor.KeyDown += (_, e) =>
            {
                if (e.KeyCode is not (Keys.Enter or Keys.Escape)) return;
                e.SuppressKeyPress = true;   // no beep
                Finish(keep: e.KeyCode == Keys.Enter);
            };
            editor.Leave += (_, _) => Finish(keep: true);
            FormClosing += (_, _) => Finish(keep: true);

            devices.Controls.Add(box);
            devices.Controls.Add(editor);
            devices.Controls.Add(edit);
            devices.Controls.Add(value);
        }
        if (names.Count > 0) root.Controls.Add(devices);

        // Low battery threshold
        root.Controls.Add(Heading(Strings.Get("PanelLowBattery"), topGap: true));
        root.Controls.Add(Segments(ThresholdOptions, _settings.LowBatteryPercent, v => $"{v}%",
            v => { _settings.LowBatteryPercent = v; _changed(); }));

        // Refresh interval
        root.Controls.Add(Heading(Strings.Get("PanelRefresh")));
        root.Controls.Add(Segments(PollOptions, _settings.PollSeconds,
            v => v < 60 ? string.Format(Strings.Get("UnitSeconds"), v) : string.Format(Strings.Get("UnitMinutes"), v / 60),
            v => { _settings.PollSeconds = v; _changed(); }));

        // Autostart: read from and written to the registry, not the settings file.
        var autostart = new CheckBox
        {
            Text = Strings.Get("PanelAutostart"),
            Checked = Autostart.IsEnabled(),
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            ForeColor = _fg,
            Margin = new Padding(0, S(4), 0, S(10)),
        };
        autostart.CheckedChanged += (_, _) => Autostart.Set(autostart.Checked);
        autostart.Margin = new Padding(0, S(4), 0, 0);
        root.Controls.Add(autostart);

        var trayIcon = new CheckBox
        {
            Text = Strings.Get("PanelTrayIcon"),
            Checked = _settings.ShowTrayIcon,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            ForeColor = _fg,
            Margin = new Padding(0, 0, 0, S(10)),
        };
        trayIcon.CheckedChanged += (_, _) => { _settings.ShowTrayIcon = trayIcon.Checked; _changed(); };
        root.Controls.Add(trayIcon);

        // Actions
        var actions = new Panel { Size = new Size(S(ContentWidth), S(32)), Margin = new Padding(0), BackColor = _back };
        Button refreshButton = null!;
        refreshButton = ActionButton(Strings.Get("MenuRefresh"), () =>
        {
            refreshButton.Text = Strings.Get("PanelRefreshing");
            refreshButton.Enabled = false;
            refresh();
        });
        var exitButton = ActionButton(Strings.Get("MenuExit"), () => { Close(); exit(); });
        SplitEvenly(actions, new Control[] { refreshButton, exitButton });
        root.Controls.Add(actions);

        // The release workflow stamps the version from the tag; a local build shows the default from Directory.Build.props.
        var about = new LinkLabel
        {
            Text = $"BatTray {Application.ProductVersion}",
            Size = new Size(S(ContentWidth), S(18)),
            TextAlign = ContentAlignment.BottomRight,
            LinkColor = _muted,   // looks like plain text until hovered
            LinkBehavior = LinkBehavior.HoverUnderline,
            Margin = new Padding(0),
        };
        about.LinkClicked += (_, _) => { Close(); LatestRelease.OpenProjectPage(); };
        root.Controls.Add(about);
        if (newerVersion is not null)
        {
            var link = new LinkLabel
            {
                Text = updating ? Strings.Get("PanelUpdating") : string.Format(Strings.Get("PanelUpdate"), newerVersion),
                Enabled = !updating,
                Size = new Size(S(ContentWidth), S(20)),
                TextAlign = ContentAlignment.BottomRight,
                LinkColor = SegmentOn,
                Margin = new Padding(0),
            };
            link.LinkClicked += (_, _) =>
            {
                link.Text = Strings.Get("PanelUpdating");
                link.Enabled = false;
                update();
            };
            root.Controls.Add(link);
        }

        root.PerformLayout();
        ClientSize = root.PreferredSize + new Size(2, 2);

        AddLanguageDropdown(root);
    }

    // Each language is named in itself, so it can be found whatever the current language is.
    private static string LanguageName(string code) => code == UiLanguage.Polish ? "Polski" : "English";

    /// <summary>
    /// A small button in the top-right corner showing the current language; clicking it drops a list of
    /// languages down over the panel. It is a child of the panel (not a separate window), so focus stays put.
    /// </summary>
    private void AddLanguageDropdown(Control root)
    {
        string current = Strings.Language;   // the language in use: the system's unless the user chose another
        const string Arrow = " \u25BE";   // small down-pointing triangle
        // Wide enough for the longest language name plus the arrow, whatever the language or DPI.
        int width = LanguageOptions.Max(code => TextRenderer.MeasureText(LanguageName(code) + Arrow, Font).Width) + S(24);
        int itemHeight = S(26);

        var button = new Button
        {
            Text = LanguageName(current) + Arrow,
            Size = new Size(width, S(20)),
            Location = new Point(ClientSize.Width - 1 - S(16) - width, S(11)),
            FlatStyle = FlatStyle.Flat,
            BackColor = _segment,
            ForeColor = _fg,
            Cursor = Cursors.Hand,
            AccessibleName = Strings.Get("PanelLanguage"),
        };
        button.FlatAppearance.BorderSize = 0;

        var list = new Panel
        {
            Visible = false,
            Size = new Size(width, itemHeight * LanguageOptions.Length + 2),
            Location = new Point(button.Left, button.Bottom + S(2)),
            BackColor = _border,   // 1 px of it around the items acts as the list's border
        };
        for (int i = 0; i < LanguageOptions.Length; i++)
        {
            string code = LanguageOptions[i];
            var item = new Button
            {
                Text = LanguageName(code),
                Bounds = new Rectangle(1, 1 + i * itemHeight, width - 2, itemHeight),
                FlatStyle = FlatStyle.Flat,
                BackColor = code == current ? SegmentOn : _segment,
                ForeColor = code == current ? Color.White : _fg,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(S(8), 0, 0, 0),
                Cursor = Cursors.Hand,
            };
            item.FlatAppearance.BorderSize = 0;
            if (code != current) item.FlatAppearance.MouseOverBackColor = _border;
            item.Click += (_, _) =>
            {
                list.Visible = false;
                if (code == current) return;
                // Choosing the system's own language goes back to following Windows; anything else is an override.
                _settings.Language = code == Strings.SystemLanguage ? null : code;
                _changed();   // the owner rebuilds the panel in the new language
            };
            list.Controls.Add(item);
        }

        button.Click += (_, _) => list.Visible = !list.Visible;

        // A click anywhere else in the panel closes the list.
        void Dismiss(Control control)
        {
            control.MouseDown += (_, _) => list.Visible = false;
            foreach (Control child in control.Controls) Dismiss(child);
        }
        Dismiss(root);

        // In WinForms a control added later sits behind the earlier ones, so both are brought in front of the
        // (opaque) main panel explicitly; the list goes last so it covers the button's neighbours, not the reverse.
        Controls.Add(button);
        Controls.Add(list);
        button.BringToFront();
        list.BringToFront();
    }

    /// <summary>Opens the panel above (or below, for a top taskbar) the anchor, aligned to its right edge.</summary>
    public void ShowNear(Rectangle anchor)
    {
        var area = Screen.FromRectangle(anchor).WorkingArea;
        int gap = S(8);
        int x = Math.Clamp(anchor.Right - Width, area.Left + gap, Math.Max(area.Left + gap, area.Right - Width - gap));
        bool taskbarOnTop = anchor.Top < area.Top + area.Height / 2;
        int y = Math.Max(area.Top + gap, taskbarOnTop ? area.Top + gap : area.Bottom - Height - gap);
        Location = new Point(x, y);
        Show();
        Activate();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= 0x00020000;   // CS_DROPSHADOW
            cp.ExStyle |= 0x00000080;      // WS_EX_TOOLWINDOW: keep it out of Alt+Tab
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2;   // DWMWCP_ROUND; silently ignored where unsupported
        DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _ready = true;
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (_ready) Close();
    }

    private int S(int value) => (int)(value * DeviceDpi / 96f);

    private Label Heading(string text, bool topGap = false) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = _muted,
        Margin = new Padding(0, topGap ? S(8) : 0, 0, S(2)),
    };

    /// <summary>Lays controls side by side across the full width of the panel, each the same width.</summary>
    private void SplitEvenly(Panel panel, IReadOnlyList<Control> controls)
    {
        int gap = S(4), count = controls.Count;
        int width = (panel.Width - gap * (count - 1)) / count;
        for (int i = 0; i < count; i++)
        {
            int x = i * (width + gap);
            controls[i].Bounds = new Rectangle(x, 0, i == count - 1 ? panel.Width - x : width, panel.Height);
            panel.Controls.Add(controls[i]);
        }
    }

    private Panel Segments(int[] values, int current, Func<int, string> label, Action<int> pick)
    {
        var row = new Panel
        {
            Size = new Size(S(ContentWidth), S(30)),
            Margin = new Padding(0, S(2), 0, S(10)),
            BackColor = _back,
        };
        var buttons = new List<Control>();
        foreach (int value in values)
        {
            var button = new RadioButton
            {
                Appearance = Appearance.Button,
                Text = label(value),
                Checked = value == current,
                TextAlign = ContentAlignment.MiddleCenter,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
            };
            button.FlatAppearance.BorderSize = 0;
            StyleSegment(button);
            button.CheckedChanged += (_, _) =>
            {
                StyleSegment(button);
                if (button.Checked && _ready) pick(value);
            };
            buttons.Add(button);
        }
        SplitEvenly(row, buttons);
        return row;
    }

    private void StyleSegment(RadioButton button)
    {
        button.BackColor = button.Checked ? SegmentOn : _segment;
        button.ForeColor = button.Checked ? Color.White : _fg;
        button.FlatAppearance.CheckedBackColor = SegmentOn;
    }

    private Button ActionButton(string text, Action click)
    {
        var button = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = _segment,
            ForeColor = _fg,
            Cursor = Cursors.Hand,
        };
        button.FlatAppearance.BorderSize = 0;
        button.Click += (_, _) => click();
        return button;
    }

    private static bool AppsUseLightTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is not int v || v == 1;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
