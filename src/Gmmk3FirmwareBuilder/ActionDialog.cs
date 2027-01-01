namespace Gmmk3FirmwareBuilder;

/// <summary>Asks what Fn + one key should do. Result is null for "as in the original".</summary>
public sealed class ActionDialog : Form
{
    private sealed record Choice(string Value, string Text) { public override string ToString() => Text; }

    private const string Unchanged = "original";
    private readonly ComboBox _kind = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _name = new() { DropDownStyle = ComboBoxStyle.DropDownList, MaxDropDownItems = 20 };
    private readonly Label _nameLabel = new() { AutoSize = true, Margin = new Padding(3, 8, 12, 3) };
    private readonly Label _modifierLabel = new() { AutoSize = true, Margin = new Padding(3, 8, 12, 3) };
    private readonly CheckBox[] _modifiers;
    private readonly FlowLayoutPanel _modifierRow = new() { AutoSize = true, Margin = new Padding(0) };

    public string? Action { get; private set; }

    public ActionDialog(string key, string? current)
    {
        Text = $"Fn + {KeyboardLayout.Label(key)}";
        AutoScaleMode = AutoScaleMode.None;
        Font = new Font("Segoe UI", 9F);
        _kind.Width = _name.Width = LogicalToDeviceUnits(330);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        string? original = FnActions.Original(key);
        _kind.Items.Add(new Choice(Unchanged, Texts.Pick("As in the original: ", "Wie im Original: ") + (original == null ? Texts.Pick("Fn changes nothing", "Fn ändert nichts") : FnActions.Describe(original))));
        foreach (string kind in FnActions.Kinds) _kind.Items.Add(new Choice(kind, Texts.Kind(kind)));
        _kind.Items.Add(new Choice(FnActions.None, Texts.Pick("No function", "Keine Funktion")));

        _modifiers = FnActions.Modifiers.Select(m => new CheckBox { Text = KeyboardLayout.ModifierLabel(m), Tag = m, AutoSize = true }).ToArray();
        _modifierRow.Controls.AddRange(_modifiers);
        _modifierLabel.Text = Texts.Pick("Together with", "Zusammen mit");

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = Texts.Pick("Cancel", "Abbrechen"), DialogResult = DialogResult.Cancel, AutoSize = true };
        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
        buttons.Controls.Add(cancel); buttons.Controls.Add(ok);

        var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
        table.Controls.Add(new Label { Text = Texts.Pick("What it does", "Was sie tut"), AutoSize = true, Margin = new Padding(3, 8, 12, 3) }, 0, 0);
        table.Controls.Add(_kind, 1, 0);
        table.Controls.Add(_nameLabel, 0, 1); table.Controls.Add(_name, 1, 1);
        table.Controls.Add(_modifierLabel, 0, 2); table.Controls.Add(_modifierRow, 1, 2);
        table.Controls.Add(buttons, 0, 3); table.SetColumnSpan(buttons, 2);
        Controls.Add(table);
        AcceptButton = ok; CancelButton = cancel;

        _kind.SelectedIndexChanged += (_, _) => FillNames();
        _name.SelectedIndexChanged += (_, _) => UpdateModifiers();
        FormClosing += (_, _) => Action = Result();
        Select(current);
    }

    private static string Value(ComboBox box) => ((Choice?)box.SelectedItem)?.Value ?? "";

    private static void SelectValue(ComboBox box, string value)
    {
        box.SelectedItem = box.Items.Cast<Choice>().FirstOrDefault(c => c.Value == value) ?? box.Items[0];
    }

    private void Select(string? action)
    {
        if (action == null || action == FnActions.None) { SelectValue(_kind, action ?? Unchanged); return; }
        FnActions.TryParse(action, out string kind, out var modifiers, out string name);
        SelectValue(_kind, kind); SelectValue(_name, name);
        foreach (CheckBox box in _modifiers) box.Checked = modifiers.Contains((string)box.Tag!);
    }

    private void FillNames()
    {
        string kind = Value(_kind);
        bool list = FnActions.Kinds.Contains(kind);
        _nameLabel.Visible = _name.Visible = list;
        _modifierLabel.Visible = _modifierRow.Visible = kind == "key";
        _name.Items.Clear();
        if (!list) return;
        _nameLabel.Text = kind == "key" ? Texts.Pick("Key", "Taste") : Texts.Pick("Action", "Aktion");
        foreach (string name in FnActions.Names(kind)) _name.Items.Add(new Choice(name, kind == "key" ? KeyboardLayout.Label(name) : Texts.Action(kind, name)));
        _name.SelectedIndex = 0;
    }

    private void UpdateModifiers()
    {
        bool possible = Value(_kind) == "key" && FnActions.CanCombine(Value(_name));
        foreach (CheckBox box in _modifiers) { box.Enabled = possible; if (!possible) box.Checked = false; }
    }

    private string? Result()
    {
        string kind = Value(_kind);
        if (kind == Unchanged) return null;
        if (kind == FnActions.None) return FnActions.None;
        return kind + ":" + string.Join("+", _modifiers.Where(b => kind == "key" && b.Checked).Select(b => (string)b.Tag!).Append(Value(_name)));
    }
}
