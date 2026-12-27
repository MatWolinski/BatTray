namespace BatTray.Windows;

/// <summary>
/// One device in the settings panel: an on/off box, the live percentage and a pencil. The pencil turns the row into
/// a name editor with arrows to move the device, and buttons to keep the new name, drop it, or go back to the
/// reported one.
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
    private bool _editing;

    /// <summary>Raised by the arrows: -1 up, +1 down.</summary>
    public event Action<int>? MoveRequested;

    /// <param name="name">The name to show now.</param>
    /// <param name="rename">Stores a new name; an empty one restores the reported name.</param>
    public DeviceRow(Size size, float scale, ToolTip tips, Color back, Color fg, Color muted, Color field,
        bool on, Action<bool> toggle, (string Text, bool Asleep)? live, Func<string> name, Action<string> rename)
    {
        (_tips, _name, _rename) = (tips, name, rename);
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
        _editor = new TextBox
        {
            Width = editorWidth - (int)(4 * scale),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = field,
            ForeColor = fg,
            MaxLength = 40,
            Visible = false,
        };
        _editor.Location = new Point(0, Math.Max(0, (size.Height - _editor.Height) / 2));
        _editor.KeyDown += (_, e) =>
        {
            if (e.KeyCode is not (Keys.Enter or Keys.Escape)) return;
            e.SuppressKeyPress = true;   // no beep
            Finish(e.KeyCode == Keys.Enter ? _editor.Text : null);
        };

        Controls.AddRange(new Control[] { _box, _editor, _pencil, _value });
        for (int i = 0; i < _editButtons.Count; i++)
        {
            _editButtons[i].Location = new Point(editorWidth + i * button, 0);
            _editButtons[i].Visible = false;
            Controls.Add(_editButtons[i]);
        }

        // Focus leaving the whole row keeps the name; moving between the editor and its buttons does not.
        Leave += (_, _) => Commit();
    }

    /// <summary>Keeps a name still being edited, e.g. when the panel closes.</summary>
    public void Commit()
    {
        if (_editing) Finish(_editor.Text);
    }

    private void BeginEdit()
    {
        _editor.Text = _name();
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
        _box.Text = _name();
    }

    private void SetEditing(bool editing)
    {
        _editing = editing;
        _editor.Visible = editing;
        foreach (var b in _editButtons) b.Visible = editing;
        _box.Visible = _pencil.Visible = _value.Visible = !editing;
    }
}
