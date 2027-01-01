namespace Gmmk3FirmwareBuilder;

/// <summary>Asks what a key combination or the knob should do. The result is null for "as in the original".</summary>
public sealed class ActionDialog : Form
{
    private const string Unchanged = "original", Macro = "macro";
    private readonly ComboBox _kind = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _name = new() { DropDownStyle = ComboBoxStyle.DropDownList, MaxDropDownItems = 20 };
    private readonly Label _nameLabel = new() { AutoSize = true, Margin = new Padding(3, 8, 12, 3) };
    private readonly Label _modifierLabel = new() { AutoSize = true, Margin = new Padding(3, 8, 12, 3) };
    private readonly CheckBox[] _modifiers;
    private readonly FlowLayoutPanel _modifierRow = new() { AutoSize = true, Margin = new Padding(0) };
    private readonly Button _editMacros = new() { AutoSize = true }, _ok = new() { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };

    public string? Action { get; private set; }
    /// <summary>The configuration, with the macros that were edited from here.</summary>
    public FirmwareConfig Config { get; private set; }

    public ActionDialog(string title, string? original, string? current, FirmwareConfig config)
    {
        Config = config;
        Text = title;
        AutoScaleMode = AutoScaleMode.None;
        Font = new Font("Segoe UI", 9F);
        _kind.Width = _name.Width = LogicalToDeviceUnits(330);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        _kind.Items.Add(new Choice(Unchanged, Texts.Pick("As in the original: ", "Wie im Original: ") + (original == null ? Texts.Pick("Fn changes nothing", "Fn ändert nichts") : FnActions.Describe(original))));
        foreach (string kind in FnActions.Kinds) _kind.Items.Add(new Choice(kind, Texts.Kind(kind)));
        _kind.Items.Add(new Choice(Macro, Texts.Kind(Macro)));
        _kind.Items.Add(new Choice(FnActions.None, Texts.Pick("No function", "Keine Funktion")));

        _modifiers = FnActions.Modifiers.Select(m => new CheckBox { Text = KeyboardLayout.ModifierLabel(m), Tag = m, AutoSize = true }).ToArray();
        _modifierRow.Controls.AddRange(_modifiers);
        _modifierLabel.Text = Texts.Pick("Together with", "Zusammen mit");
        _editMacros.Text = Texts.Pick("Edit macros...", "Makros bearbeiten...");

        var cancel = new Button { Text = Texts.Pick("Cancel", "Abbrechen"), DialogResult = DialogResult.Cancel, AutoSize = true };
        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
        buttons.Controls.Add(cancel); buttons.Controls.Add(_ok);

        var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
        table.Controls.Add(new Label { Text = Texts.Pick("What it does", "Was sie tut"), AutoSize = true, Margin = new Padding(3, 8, 12, 3) }, 0, 0);
        table.Controls.Add(_kind, 1, 0);
        table.Controls.Add(_nameLabel, 0, 1); table.Controls.Add(_name, 1, 1);
        table.Controls.Add(_modifierLabel, 0, 2); table.Controls.Add(_modifierRow, 1, 2);
        table.Controls.Add(_editMacros, 1, 3);
        table.Controls.Add(buttons, 0, 4); table.SetColumnSpan(buttons, 2);
        Controls.Add(table);
        AcceptButton = _ok; CancelButton = cancel;

        _kind.SelectedIndexChanged += (_, _) => FillNames();
        _name.SelectedIndexChanged += (_, _) => UpdateModifiers();
        _editMacros.Click += (_, _) => EditMacros();
        FormClosing += (_, _) => Action = Result();
        Select(current);
    }

    private void Select(string? action)
    {
        if (action == null || action == FnActions.None) { Choice.Select(_kind, action ?? Unchanged); return; }
        FnActions.TryParse(action, out string kind, out var modifiers, out string name);
        Choice.Select(_kind, kind); Choice.Select(_name, name);
        foreach (CheckBox box in _modifiers) box.Checked = modifiers.Contains((string)box.Tag!);
    }

    private void FillNames()
    {
        string kind = Choice.Value(_kind);
        bool list = kind is not (Unchanged or FnActions.None);
        _nameLabel.Visible = _name.Visible = list;
        _modifierLabel.Visible = _modifierRow.Visible = kind == "key";
        _editMacros.Visible = kind == Macro;
        _name.Items.Clear();
        if (list)
        {
            _nameLabel.Text = kind == "key" ? Texts.Pick("Key", "Taste") : Texts.Pick("Action", "Aktion");
            foreach (string name in kind == Macro ? Config.Macros.Keys.ToList() : FnActions.Names(kind))
                _name.Items.Add(new Choice(name, kind switch { "key" => KeyboardLayout.Label(name), Macro => name, _ => Texts.Action(kind, name) }));
            if (_name.Items.Count > 0) _name.SelectedIndex = 0;
        }
        _ok.Enabled = !list || _name.Items.Count > 0;        // no macro yet
    }

    private void EditMacros()
    {
        string before = Choice.Value(_name);
        using var dialog = new MacroDialog(Config, before.Length > 0 ? before : null);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        Config = dialog.Config;
        FillNames();
        Choice.Select(_name, dialog.Selected ?? before);
    }

    private void UpdateModifiers()
    {
        bool possible = Choice.Value(_kind) == "key" && FnActions.CanCombine(Choice.Value(_name));
        foreach (CheckBox box in _modifiers) { box.Enabled = possible; if (!possible) box.Checked = false; }
    }

    private string? Result()
    {
        string kind = Choice.Value(_kind);
        if (kind == Unchanged) return null;
        if (kind == FnActions.None) return FnActions.None;
        return kind + ":" + string.Join("+", _modifiers.Where(b => kind == "key" && b.Checked).Select(b => (string)b.Tag!).Append(Choice.Value(_name)));
    }
}
