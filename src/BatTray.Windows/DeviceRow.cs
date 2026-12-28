using BatTray.Core;

namespace BatTray.Windows;

/// <summary>
/// One device in the settings panel: an on/off box, the live percentage and a pencil. The pencil turns the row into
/// an icon picker and a name editor with arrows to move the device, and buttons to keep the changes, drop them, or go back to the
/// reported name.
/// </summary>
internal sealed class DeviceRow : Panel
{
    private readonly CheckBox _box;
    private readonly Label _value;
    private readonly TextBox _editor;
    private readonly Button _pencil;
    private readonly List<Button> _editButtons = new();
    private readonly ToolTip _tips;
    private readonly Func<string> _name;
    private readonly Action<string> _rename;
    private readonly Button _iconButton;
    private readonly ContextMenuStrip _iconMenu;
    private readonly DeviceKind _kind;
    private readonly Func<DeviceIcon> _icon;
    private readonly Action<DeviceIcon> _setIcon;
    private readonly float _scale;
    private readonly Color _fg;
    private DeviceIcon _picked;   // kept only if the edit is accepted
    private bool _editing;

    /// <summary>Raised by the arrows: -1 up, +1 down.</summary>
    public event Action<int>? MoveRequested;

    /// <param name="name">The name to show now.</param>
    /// <param name="rename">Stores a new name; an empty one restores the reported name.</param>
    public DeviceRow(Size size, float scale, ToolTip tips, Color back, Color fg, Color muted, Color field,
        bool on, Action<bool> toggle, (string Text, bool Asleep)? live, Func<string> name, Action<string> rename,
        DeviceKind kind, Func<DeviceIcon> icon, Action<DeviceIcon> setIcon)
    {
        (_tips, _name, _rename) = (tips, name, rename);
        (_kind, _icon, _setIcon, _scale, _fg) = (kind, icon, setIcon, scale, fg);
        Size = size;
        Margin = new Padding(0);
        BackColor = back;

        int valueWidth = (int)(56 * scale), button = (int)(24 * scale);   // 56 fits "100%"
        _box = new CheckBox
        {
            Text = name(),
            UseMnemonic = false,   // a "&" in a name is just a character
            Checked = on,
            Bounds = new Rectangle(0, 0, size.Width - valueWidth - button, size.Height),
            AutoEllipsis = true,
            FlatStyle = FlatStyle.Flat,
            ForeColor = fg,
        };
        _box.FlatAppearance.MouseOverBackColor = back;   // no highlight on hover or press
        _box.FlatAppearance.MouseDownBackColor = back;
        _box.CheckedChanged += (_, _) => toggle(_box.Checked);

        _value = new Label
        {
            Text = live?.Text ?? "",
            Bounds = new Rectangle(size.Width - valueWidth, 0, valueWidth, size.Height),
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = live?.Asleep == true ? muted : fg,
        };

        // Icons from the Windows icon font: edit, up, down, accept, cancel, delete.
        var icons = new Font("Segoe MDL2 Assets", 9f);
        Disposed += (_, _) => icons.Dispose();
        Button IconButton(string glyph, string tip, Action click)
        {
            var b = new Button
            {
                Text = glyph,
                Font = icons,
                Size = new Size(button, size.Height),
                FlatStyle = FlatStyle.Flat,
                ForeColor = muted,
                Cursor = Cursors.Hand,
                AccessibleName = Strings.Get(tip),
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = field;
            b.Click += (_, _) => click();
            _tips.SetToolTip(b, Strings.Get(tip));
            return b;
        }

        _pencil = IconButton("\uE70F", "PanelRename", BeginEdit);
        _pencil.Location = new Point(size.Width - valueWidth - button, 0);
        _editButtons.Add(IconButton("\uE70E", "PanelMoveUp", () => MoveRequested?.Invoke(-1)));
        _editButtons.Add(IconButton("\uE70D", "PanelMoveDown", () => MoveRequested?.Invoke(+1)));
        _editButtons.Add(IconButton("\uE73E", "PanelSave", () => Finish(_editor!.Text)));
        _editButtons.Add(IconButton("\uE711", "PanelCancel", () => Finish(null)));
        _editButtons.Add(IconButton("\uE74D", "PanelResetName", () => Finish("")));

        int editorWidth = size.Width - button * _editButtons.Count;
        _iconMenu = BuildIconMenu(back, field);
        _iconButton = IconButton("", "PanelIcon", () => _iconMenu.Show(_iconButton!, new Point(0, size.Height)));
        _iconButton.Location = Point.Empty;
        _iconButton.Visible = false;
        Disposed += (_, _) =>
        {
            foreach (ToolStripItem item in _iconMenu.Items) item.Image?.Dispose();
            _iconMenu.Dispose();
            _iconButton.Image?.Dispose();
        };
        _editor = new TextBox
        {
            Width = editorWidth - button - (int)(4 * scale),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = field,
            ForeColor = fg,
            MaxLength = 40,
            Visible = false,
        };
        _editor.Location = new Point(button, Math.Max(0, (size.Height - _editor.Height) / 2));
        _editor.KeyDown += (_, e) =>
        {
            if (e.KeyCode is not (Keys.Enter or Keys.Escape)) return;
            e.SuppressKeyPress = true;   // no beep
            Finish(e.KeyCode == Keys.Enter ? _editor.Text : null);
        };

        Controls.AddRange(new Control[] { _box, _iconButton, _editor, _pencil, _value });
        for (int i = 0; i < _editButtons.Count; i++)
        {
            _editButtons[i].Location = new Point(editorWidth + i * button, 0);
            _editButtons[i].Visible = false;
            Controls.Add(_editButtons[i]);
        }

        // Focus leaving the whole row keeps the name; moving between the editor and its buttons does not.
        Leave += (_, _) => Commit();
    }

    /// <summary>Escape drops the edit wherever the focus is within the row, not only in the name box.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!_editing || keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
        Finish(null);
        return true;
    }

    /// <summary>Keeps a name still being edited, e.g. when the panel closes.</summary>
    public void Commit()
    {
        if (_editing) Finish(_editor.Text);
    }

    private void BeginEdit()
    {
        _editor.Text = _name();
        Pick(_icon());
        SetEditing(true);
        _editor.Focus();
        _editor.SelectAll();
    }

    /// <param name="newName">Null drops the edit.</param>
    private void Finish(string? newName)
    {
        if (!_editing) return;
        SetEditing(false);
        if (newName is null) return;
        _rename(newName);
        _setIcon(_picked);
        _box.Text = _name();
    }

    private void SetEditing(bool editing)
    {
        _editing = editing;
        _editor.Visible = _iconButton.Visible = editing;
        foreach (var b in _editButtons) b.Visible = editing;
        _box.Visible = _pencil.Visible = _value.Visible = !editing;
    }

    private void Pick(DeviceIcon icon)
    {
        _picked = icon;
        var old = _iconButton.Image;
        _iconButton.Image = DeviceGlyphs.Picture(DeviceIcons.Resolve(icon, _kind), _scale, _fg);
        old?.Dispose();
    }

    private ContextMenuStrip BuildIconMenu(Color back, Color highlight)
    {
        var menu = new ContextMenuStrip
        {
            BackColor = back,
            ForeColor = _fg,
            ImageScalingSize = new Size((int)MathF.Round(18 * _scale), (int)MathF.Round(18 * _scale)),
            Renderer = new ToolStripProfessionalRenderer(new MenuColors(back, highlight)),
        };
        foreach (var icon in Enum.GetValues<DeviceIcon>())
        {
            var item = new ToolStripMenuItem(Strings.Get("Icon" + icon))
            {
                Image = DeviceGlyphs.Picture(DeviceIcons.Resolve(icon, _kind), _scale, _fg),
                ForeColor = _fg,
                Tag = icon,
            };
            item.Click += (_, _) => { Pick(icon); _editor.Focus(); };   // Enter then saves
            menu.Items.Add(item);
        }
        menu.Opening += (_, _) =>
        {
            foreach (ToolStripMenuItem item in menu.Items) item.Checked = (DeviceIcon)item.Tag! == _picked;
        };
        return menu;
    }

    /// <summary>The panel's colours for the menu, so its text stays readable in the dark theme.</summary>
    private sealed class MenuColors(Color back, Color highlight) : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => back;
        public override Color ImageMarginGradientBegin => back;
        public override Color ImageMarginGradientMiddle => back;
        public override Color ImageMarginGradientEnd => back;
        public override Color MenuBorder => highlight;
        public override Color MenuItemBorder => highlight;
        public override Color MenuItemSelected => highlight;
        public override Color CheckBackground => highlight;
        public override Color CheckSelectedBackground => highlight;
        public override Color CheckPressedBackground => highlight;
    }
}
