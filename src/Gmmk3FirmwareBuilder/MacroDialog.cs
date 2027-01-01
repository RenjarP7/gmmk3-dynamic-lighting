namespace Gmmk3FirmwareBuilder;

/// <summary>List of all macros and editor for their steps. Works on a copy; <see cref="Config"/> is the result after OK.</summary>
public sealed class MacroDialog : Form
{
    public FirmwareConfig Config { get; }

    private readonly ListBox _macros = new() { IntegralHeight = false, Dock = DockStyle.Fill };
    private readonly TextBox _name = new() { MaxLength = Macros.MaxNameLength, Dock = DockStyle.Fill };
    private readonly ListView _steps = new() { View = View.Details, FullRowSelect = true, HideSelection = false, Dock = DockStyle.Fill, HeaderStyle = ColumnHeaderStyle.Nonclickable };
    private readonly Label _summary = new() { AutoSize = true };
    private readonly Button _record, _ok;
    private readonly RadioButton _realPauses = new() { AutoSize = true, Checked = true }, _fixedPauses = new() { AutoSize = true };
    private readonly NumericUpDown _pause = new() { Minimum = 0, Maximum = Macros.MaxWaitMs, Value = 50 };
    private readonly Control[] _editing;            // everything that needs a selected macro
    private KeyRecorder? _recorder;
    private bool _loading;

    public MacroDialog(FirmwareConfig config, string? selected = null)
    {
        Config = config.Clone();
        Text = Texts.Pick("Macros", "Makros");
        AutoScaleMode = AutoScaleMode.None;
        Font = new Font("Segoe UI", 9F);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false; MinimizeBox = false;
        ClientSize = new Size(Px(760), Px(560)); MinimumSize = new Size(Px(680), Px(480));
        Padding = new Padding(Px(10));

        Button MakeButton(string text, Action click)
        {
            var b = new Button { Text = text, AutoSize = true, Padding = new Padding(Px(4), Px(1), Px(4), Px(1)) };
            b.Click += (_, _) => click(); return b;
        }
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = new Padding(0, 0, Px(8), 0) };
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var leftButtons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
        var delete = MakeButton(Texts.Pick("Delete", "Löschen"), DeleteMacro);
        leftButtons.Controls.Add(MakeButton(Texts.Pick("New", "Neu"), NewMacro)); leftButtons.Controls.Add(delete);
        left.Controls.Add(_macros); left.Controls.Add(leftButtons);

        var nameRow = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
        nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        nameRow.Controls.Add(new Label { Text = "Name", AutoSize = true, Margin = new Padding(3, Px(6), Px(8), 3) }); nameRow.Controls.Add(_name);

        _steps.Columns.Add("", Px(40)); _steps.Columns.Add(Texts.Pick("Step", "Schritt"), Px(330));
        var stepButtons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, Margin = new Padding(0) };
        foreach (var b in new[] { MakeButton(Texts.Pick("Add...", "Hinzufügen..."), AddStep), MakeButton(Texts.Pick("Change...", "Ändern..."), ChangeStep), MakeButton(Texts.Pick("Remove", "Entfernen"), RemoveSteps),
                                  MakeButton(Texts.Pick("Up", "Nach oben"), () => MoveStep(-1)), MakeButton(Texts.Pick("Down", "Nach unten"), () => MoveStep(1)) })
        {
            b.Anchor = AnchorStyles.Left | AnchorStyles.Right; stepButtons.Controls.Add(b);
        }
        var stepRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
        stepRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); stepRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        stepRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        stepRow.Controls.Add(_steps); stepRow.Controls.Add(stepButtons);

        _record = MakeButton("", ToggleRecording);
        _realPauses.Text = Texts.Pick("pauses as typed", "Pausen wie getippt");
        _fixedPauses.Text = Texts.Pick("fixed pause between the keys (ms):", "feste Pause zwischen den Tasten (ms):");
        _pause.Width = Px(70);
        var recordRow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
        recordRow.Controls.Add(_record); recordRow.Controls.Add(_realPauses); recordRow.Controls.Add(_fixedPauses); recordRow.Controls.Add(_pause);
        foreach (Control c in new Control[] { _realPauses, _fixedPauses, _pause }) c.Margin = new Padding(Px(6), Px(6), 0, 0);
        var setAll = MakeButton(Texts.Pick("Set all pauses of this macro to this value", "Alle Pausen dieses Makros auf diesen Wert setzen"), SetAllPauses);
        var record = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
        record.Controls.Add(recordRow); record.Controls.Add(setAll);
        record.Controls.Add(new Label
        {
            AutoSize = true, MaximumSize = new Size(Px(480), 0), ForeColor = SystemColors.GrayText,
            Text = Texts.Pick("Stop with the mouse. Do not record passwords: macros can be read in the file and in the firmware.",
                "Stoppe mit der Maus. Nimm keine Passwörter auf: Makros stehen lesbar in der Datei und in der Firmware."),
        });
        var recordGroup = new GroupBox { Text = Texts.Pick("Record", "Aufnahme"), AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(Px(6)) };
        recordGroup.Controls.Add(record);

        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = new Padding(0) };
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize)); right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++) right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = Texts.Pick("Cancel", "Abbrechen"), DialogResult = DialogResult.Cancel, AutoSize = true };
        var closing = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, Px(6), 0, 0) };
        closing.Controls.Add(cancel); closing.Controls.Add(_ok);
        right.Controls.Add(nameRow); right.Controls.Add(stepRow); right.Controls.Add(_summary); right.Controls.Add(recordGroup); right.Controls.Add(closing);

        var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(190))); page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.Controls.Add(left); page.Controls.Add(right);
        Controls.Add(page);
        _editing = new Control[] { delete, _name, _steps, stepButtons, recordGroup };

        _macros.SelectedIndexChanged += (_, _) => { if (!_loading) { StopRecording(); ShowMacro(); } };
        _name.Leave += (_, _) => Rename();
        _steps.DoubleClick += (_, _) => ChangeStep();
        _steps.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSteps(); };
        Deactivate += (_, _) => StopRecording();
        FormClosing += (_, e) =>
        {
            StopRecording();
            if (DialogResult != DialogResult.OK) return;
            Rename();
            foreach (var (name, steps) in Config.Macros)
                if (Macros.Check(steps) is { } error)
                {
                    MessageBox.Show(this, $"{name}: {error}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _macros.SelectedItem = name; e.Cancel = true; return;
                }
        };
        ShowMacros(selected ?? Config.Macros.Keys.FirstOrDefault());
    }

    private int Px(double size) => (int)Math.Round(size * DeviceDpi / 96.0);
    public string? Selected => Current;
    private string? Current => _macros.SelectedItem as string;
    private List<string>? Steps => Current is { } name ? Config.Macros[name] : null;

    // ---------------------------------------------------------------- list of macros
    private void ShowMacros(string? select)
    {
        _loading = true;
        _macros.Items.Clear();
        foreach (string name in Config.Macros.Keys) _macros.Items.Add(name);
        _macros.SelectedItem = select;
        _loading = false;
        ShowMacro();
    }

    private void NewMacro()
    {
        if (Config.Macros.Count >= Macros.MaxCount) return;
        int n = 1;
        while (Config.Macros.ContainsKey($"{Texts.Pick("Macro", "Makro")} {n}")) n++;
        string name = $"{Texts.Pick("Macro", "Makro")} {n}";
        Config.Macros[name] = new List<string>();
        ShowMacros(name);
        _name.Focus(); _name.SelectAll();
    }

    private void DeleteMacro()
    {
        if (Current is not { } name) return;
        int uses = Config.ReplaceMacro(name, null, count: true);
        string question = uses == 0 ? Texts.Pick($"Delete \"{name}\"?", $"\"{name}\" löschen?")
            : Texts.Pick($"\"{name}\" is used {uses} time(s). Delete it and use the original function there?", $"\"{name}\" wird {uses}-mal benutzt. Löschen und dort die Originalfunktion nehmen?");
        if (MessageBox.Show(this, question, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        Config.ReplaceMacro(name, null);
        Config.Macros.Remove(name);
        ShowMacros(Config.Macros.Keys.FirstOrDefault());
    }

    private void Rename()
    {
        string name = _name.Text.Trim();
        if (_loading || Current is not { } old || name == old) return;
        if (name.Length == 0 || name.Any(char.IsControl) || Config.Macros.ContainsKey(name)) { _name.Text = old; return; }
        Config.Macros[name] = Config.Macros[old];
        Config.Macros.Remove(old);
        Config.ReplaceMacro(old, name);
        ShowMacros(name);
    }

    // ---------------------------------------------------------------- steps
    private void ShowMacro(int select = -1)
    {
        foreach (Control c in _editing) c.Enabled = Steps != null;
        _name.Text = Current ?? "";
        _steps.BeginUpdate();
        _steps.Items.Clear();
        if (Steps is { } steps)
        {
            for (int i = 0; i < steps.Count; i++) _steps.Items.Add(new ListViewItem(new[] { (i + 1).ToString(), Macros.Describe(steps[i]) }));
            if (select >= 0 && select < steps.Count) { _steps.Items[select].Selected = _steps.Items[select].Focused = true; _steps.EnsureVisible(select); }
        }
        _steps.EndUpdate();
        ShowState();
    }

    private void ShowState()
    {
        _record.Text = _recorder == null ? Texts.Pick("● Record", "● Aufnehmen") : Texts.Pick("■ Stop", "■ Stopp");
        _record.BackColor = _recorder == null ? SystemColors.Control : Color.MistyRose;
        string? error = Steps is { Count: > 0 } s ? Macros.Check(s) : null;
        _summary.ForeColor = error == null ? SystemColors.ControlText : Color.Firebrick;
        _summary.Text = _recorder != null ? Texts.Pick($"Recording: type now. {_recorder.Recording.Count} events", $"Aufnahme läuft: jetzt tippen. {_recorder.Recording.Count} Ereignisse")
            : error ?? (Steps == null ? Texts.Pick("Press \"New\" to create a macro.", "Mit \"Neu\" legst du ein Makro an.")
            : Texts.Pick($"{Steps.Count} steps, about {Macros.DurationMs(Steps) / 1000.0:0.0} s", $"{Steps.Count} Schritte, etwa {Macros.DurationMs(Steps) / 1000.0:0.0} s"));
    }

    private int SelectedStep => _steps.SelectedIndices.Count > 0 ? _steps.SelectedIndices[0] : -1;

    private void AddStep()
    {
        using var dialog = new StepDialog(null);
        if (Steps == null || dialog.ShowDialog(this) != DialogResult.OK) return;
        int at = SelectedStep >= 0 ? _steps.SelectedIndices[_steps.SelectedIndices.Count - 1] + 1 : Steps.Count;
        Steps.Insert(at, dialog.Step);
        ShowMacro(at);
    }

    private void ChangeStep()
    {
        int at = SelectedStep;
        if (Steps == null || at < 0) return;
        using var dialog = new StepDialog(Steps[at]);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        Steps[at] = dialog.Step;
        ShowMacro(at);
    }

    private void RemoveSteps()
    {
        int first = SelectedStep;
        if (Steps == null || first < 0) return;
        foreach (int i in _steps.SelectedIndices.Cast<int>().OrderByDescending(i => i)) Steps.RemoveAt(i);
        ShowMacro(Math.Min(first, Steps.Count - 1));
    }

    private void MoveStep(int by)
    {
        int at = SelectedStep;
        if (Steps == null || at < 0 || at + by < 0 || at + by >= Steps.Count) return;
        (Steps[at], Steps[at + by]) = (Steps[at + by], Steps[at]);
        ShowMacro(at + by);
    }

    private void SetAllPauses()
    {
        if (Steps == null) return;
        int ms = (int)_pause.Value;
        for (int i = Steps.Count - 1; i >= 0; i--)
            if (Steps[i].StartsWith("wait:", StringComparison.Ordinal)) { if (ms > 0) Steps[i] = $"wait:{ms}"; else Steps.RemoveAt(i); }
        ShowMacro(SelectedStep);
    }

    // ---------------------------------------------------------------- recording
    private void ToggleRecording()
    {
        if (_recorder != null) { StopRecording(); return; }
        if (Steps == null) return;
        try { _recorder = new KeyRecorder(Handle); }
        catch (System.ComponentModel.Win32Exception e) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        _recorder.Changed += ShowState;
        ShowState();
    }

    /// <summary>Adds what was recorded to the end of the macro.</summary>
    private void StopRecording()
    {
        if (_recorder == null) return;
        var recorder = _recorder; _recorder = null;
        recorder.Dispose();
        if (Steps != null) Steps.AddRange(recorder.Recording.Finish(_fixedPauses.Checked ? (int)_pause.Value : null));
        ShowMacro(Steps == null ? -1 : Steps.Count - 1);
    }
}
