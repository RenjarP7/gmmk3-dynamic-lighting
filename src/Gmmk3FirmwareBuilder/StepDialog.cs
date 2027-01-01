namespace Gmmk3FirmwareBuilder;

/// <summary>Asks for one step of a macro.</summary>
public sealed class StepDialog : Form
{
    private readonly ComboBox _kind = new() { DropDownStyle = ComboBoxStyle.DropDownList }, _name = new() { DropDownStyle = ComboBoxStyle.DropDownList, MaxDropDownItems = 20 };
    private readonly NumericUpDown _wait = new() { Minimum = 1, Maximum = Macros.MaxWaitMs, Value = 50 };
    private readonly Label _nameLabel = new() { AutoSize = true }, _waitLabel = new() { AutoSize = true }, _modifierLabel = new() { AutoSize = true };
    private readonly FlowLayoutPanel _modifierRow = new() { AutoSize = true, Margin = new Padding(0) };
    private readonly CheckBox[] _modifiers;

    public string Step { get; private set; } = "";

    public StepDialog(string? current)
    {
        Text = Texts.Pick("Step of the macro", "Schritt des Makros");
        AutoScaleMode = AutoScaleMode.None;
        Font = new Font("Segoe UI", 9F);
        FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(12);
        _kind.Width = _name.Width = LogicalToDeviceUnits(300); _wait.Width = LogicalToDeviceUnits(90);

        foreach (var (id, text) in new[]
                 {
                     ("key", Texts.Pick("Tap a key or shortcut", "Taste oder Kombination tippen")), ("down", Texts.Pick("Press a key and hold it", "Taste drücken und halten")),
                     ("up", Texts.Pick("Release a key", "Taste loslassen")), ("wait", "Pause"), ("media", Texts.Kind("media")), ("mouse", Texts.Kind("mouse")),
                 }) _kind.Items.Add(new Choice(id, text));
        _modifiers = FnActions.Modifiers.Select(m => new CheckBox { Text = KeyboardLayout.ModifierLabel(m), Tag = m, AutoSize = true }).ToArray();
        _modifierRow.Controls.AddRange(_modifiers);
        _waitLabel.Text = Texts.Pick("Milliseconds", "Millisekunden"); _modifierLabel.Text = Texts.Pick("Together with", "Zusammen mit");

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = Texts.Pick("Cancel", "Abbrechen"), DialogResult = DialogResult.Cancel, AutoSize = true };
        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
        buttons.Controls.Add(cancel); buttons.Controls.Add(ok);
        var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
        void Row(int row, Label label, Control c) { label.Margin = new Padding(3, 8, 12, 3); table.Controls.Add(label, 0, row); table.Controls.Add(c, 1, row); }
        Row(0, new Label { Text = Texts.Pick("What happens", "Was passiert"), AutoSize = true }, _kind);
        Row(1, _nameLabel, _name); Row(2, _modifierLabel, _modifierRow); Row(3, _waitLabel, _wait);
        table.Controls.Add(buttons, 0, 4); table.SetColumnSpan(buttons, 2);
        Controls.Add(table);
        AcceptButton = ok; CancelButton = cancel;

        _kind.SelectedIndexChanged += (_, _) => FillNames();
        FormClosing += (_, _) => Step = Result();
        var (kind, value) = Macros.Split(current ?? "key:KeyA");
        Choice.Select(_kind, kind);
        if (kind == "wait") _wait.Value = Math.Clamp(int.Parse(value), 1, Macros.MaxWaitMs);
        else
        {
            string[] keys = kind == "key" ? value.Split('+') : new[] { value };
            Choice.Select(_name, keys[^1]);
            foreach (CheckBox box in _modifiers) box.Checked = keys[..^1].Contains((string)box.Tag!);
        }
    }

    private void FillNames()
    {
        string kind = Choice.Value(_kind);
        _wait.Visible = _waitLabel.Visible = kind == "wait";
        _name.Visible = _nameLabel.Visible = kind != "wait";
        _modifierRow.Visible = _modifierLabel.Visible = kind == "key";
        if (kind == "wait") return;
        string list = kind is "down" or "up" ? "key" : kind, before = Choice.Value(_name);
        _nameLabel.Text = list == "key" ? Texts.Pick("Key", "Taste") : Texts.Pick("Action", "Aktion");
        _name.Items.Clear();
        foreach (string name in FnActions.Names(list)) _name.Items.Add(new Choice(name, list == "key" ? KeyboardLayout.Label(name) : Texts.Action(list, name)));
        Choice.Select(_name, before);
    }

    private string Result()
    {
        string kind = Choice.Value(_kind);
        if (kind == "wait") return $"wait:{_wait.Value:0}";
        return kind + ":" + string.Join("+", _modifiers.Where(b => kind == "key" && b.Checked).Select(b => (string)b.Tag!).Append(Choice.Value(_name)));
    }
}

/// <summary>Entry of a combo box: internal value and visible text.</summary>
internal sealed record Choice(string Key, string Text)
{
    public override string ToString() => Text;
    public static string Value(ComboBox box) => ((Choice?)box.SelectedItem)?.Key ?? "";
    /// <summary>Selects the entry with this value, or the first one.</summary>
    public static void Select(ComboBox box, string value)
    {
        if (box.Items.Count > 0) box.SelectedItem = box.Items.Cast<Choice>().FirstOrDefault(c => c.Key == value) ?? box.Items[0];
    }
}
