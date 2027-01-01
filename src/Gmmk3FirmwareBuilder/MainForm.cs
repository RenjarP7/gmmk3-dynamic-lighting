using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace Gmmk3FirmwareBuilder;

public sealed class MainForm : Form
{
    public const string FlashCommand =
        @"powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant custom -Update";
    private const string BuildConfig = "build/custom-firmware.json";          // copy for the build, so that unsaved settings can be built too

    private static readonly Color Own = Color.FromArgb(0, 95, 184), Builtin = Color.FromArgb(214, 230, 245), Locked = Color.FromArgb(225, 225, 225);

    private readonly string _root;
    private readonly ToolTip _tips = new() { AutoPopDelay = 20000 };
    private FirmwareConfig _config = FirmwareConfig.Like(dynamicLighting: true);
    private string _saved;                      // JSON of the last saved or opened state
    private string? _path, _tested;             // _tested: JSON of the last build that passed the test
    private Process? _process;
    private bool _loading, _cancelled;

    private CheckBox _brightness = null!, _light = null!, _lamps = null!, _fullPower = null!, _profileKeys = null!;
    private TextBox _version = null!, _log = null!, _command = null!;
    private NumericUpDown _hold = null!;
    private ComboBox _double = null!;
    private readonly Dictionary<string, Button> _knob = new();
    private Button _build = null!, _copy = null!;
    private ListView _list = null!;
    private Panel _keyboard = null!;
    private ProgressBar _progress = null!;
    private readonly Dictionary<string, Button> _keys = new();

    public MainForm(string root, string? file)
    {
        _root = root;
        _saved = _config.ToJson();
        AutoScaleMode = AutoScaleMode.None;     // sizes are calculated from DeviceDpi
        Font = new Font("Segoe UI", 9F);
        StartPosition = FormStartPosition.CenterScreen;
        BuildUi();
        string standard = Path.Combine(root, "custom-firmware.json");
        if (file != null) Open(file);
        else if (File.Exists(standard)) Open(standard);
        FormClosing += (_, e) =>
        {
            if (!MayDiscard()) { e.Cancel = true; return; }
            Cancel();
        };
    }

    private int Px(double size) => (int)Math.Round(size * DeviceDpi / 96.0);

    protected override void OnDpiChanged(DpiChangedEventArgs e) { base.OnDpiChanged(e); BuildUi(); }

    // ---------------------------------------------------------------- window
    private void BuildUi()
    {
        string log = _log?.Text ?? "";
        SuspendLayout();
        foreach (Control c in Controls.Cast<Control>().ToArray()) c.Dispose();
        Controls.Clear(); _keys.Clear(); _knob.Clear();

        var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(Px(10)) };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++) page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.Controls.Add(Toolbar());
        page.Controls.Add(Settings());
        page.Controls.Add(Keys());
        page.Controls.Add(ListAndLog());
        page.Controls.Add(Actions());
        Controls.Add(page);

        int width = Px(KeyboardLayout.Width * 44 + 60);
        MinimumSize = new Size(Math.Min(width, Screen.FromControl(this).WorkingArea.Width), Px(640));
        if (ClientSize.Width < width) ClientSize = new Size(width, Px(790));
        _log!.Text = log;
        ResumeLayout();
        ShowConfig();
    }

    private Button MakeButton(string text, Action click)
    {
        var b = new Button { Text = text, AutoSize = true, Padding = new Padding(Px(6), Px(2), Px(6), Px(2)) };
        b.Click += (_, _) => click();
        return b;
    }

    private Control Toolbar()
    {
        var row = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        row.Controls.Add(MakeButton(Texts.Pick("Open...", "Öffnen..."), OpenDialog));
        row.Controls.Add(MakeButton(Texts.Pick("Save", "Speichern"), () => Save(ask: false)));
        row.Controls.Add(MakeButton(Texts.Pick("Save as...", "Speichern unter..."), () => Save(ask: true)));
        row.Controls.Add(MakeButton(Texts.Pick("Patches like 0003", "Patches wie 0003"), () => Template(false)));
        row.Controls.Add(MakeButton(Texts.Pick("Patches like 0004", "Patches wie 0004"), () => Template(true)));
        row.Controls.Add(MakeButton(Texts.Pick("Macros...", "Makros..."), EditMacros));
        row.Controls.Add(new Label { Text = Texts.Pick("Version number", "Versionsnummer"), AutoSize = true, Margin = new Padding(Px(16), Px(9), Px(4), 0) });
        _version = new TextBox { Width = Px(60), MaxLength = 4, CharacterCasing = CharacterCasing.Upper, Margin = new Padding(3, Px(6), Px(16), 0) };
        _version.TextChanged += (_, _) => { if (!_loading) { _config.Version = _version.Text.Trim(); ShowState(); } };
        _tips.SetToolTip(_version, Texts.Pick("4 digits, 0-9 and A-F. 0000 to 0002 belong to the original firmware.", "4 Stellen, 0-9 und A-F. 0000 bis 0002 gehören zur Originalfirmware."));
        row.Controls.Add(_version);
        row.Controls.Add(MakeButton(Texts.Pick("Deutsch", "English"), () => { Texts.German = !Texts.German; BuildUi(); }));
        return row;
    }

    private CheckBox Check(Control parent, string text, string tip, Action<bool> set)
    {
        var box = new CheckBox { Text = text, AutoSize = true };
        box.CheckedChanged += (_, _) => { if (!_loading) { set(box.Checked); ShowConfig(); } };
        _tips.SetToolTip(box, tip);
        parent.Controls.Add(box);
        return box;
    }

    private Control Settings()
    {
        var columns = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35)); columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));

        var patches = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        _brightness = Check(patches, Texts.Pick("Fix the brightness", "Helligkeit korrigieren"),
            Texts.Pick("After sleep, a restart of the PC or switching the light on, the LEDs keep your brightness instead of jumping to 100%.",
                "Nach Ruhezustand, PC-Neustart oder Licht einschalten behalten die LEDs deine Helligkeit, statt auf 100 % zu springen."), v => _config.BrightnessFix = v);
        _light = Check(patches, Texts.Pick("Fix the light switch", "Lichtschalter korrigieren"),
            Texts.Pick("If the light comes on again after sleep, the next hold of the knob switches it off at once.",
                "Geht das Licht nach dem Ruhezustand wieder an, schaltet das nächste Halten des Reglers es sofort aus."), v => _config.LightSwitchFix = v);
        _lamps = Check(patches, Texts.Pick("Windows Dynamic Lighting without a driver", "Windows Dynamic Lighting ohne Treiber"),
            Texts.Pick("Windows finds the keyboard under Settings > Personalisation > Dynamic Lighting. Remove the driver of this project first.",
                "Windows findet die Tastatur unter Einstellungen > Personalisierung > Dynamische Beleuchtung. Entferne vorher den Treiber dieses Projekts."),
            v => { _config.DynamicLighting = v; _config.FullBrightnessForWindows = v; });
        _fullPower = Check(patches, Texts.Pick("Full brightness range for Windows", "Voller Helligkeitsbereich für Windows"),
            Texts.Pick("Windows can use 100%, whatever level the keyboard itself is set to.", "Windows kann 100 % nutzen, egal welche Stufe an der Tastatur eingestellt ist."),
            v => _config.FullBrightnessForWindows = v);
        _fullPower.Margin = new Padding(Px(22), 3, 3, 3);
        _profileKeys = Check(patches, Texts.Pick("Fn + Alt + arrow keys switch profile and layer", "Fn + Alt + Pfeiltasten wechseln Profil und Ebene"),
            Texts.Pick("Untick it to switch these four combinations off.", "Ohne Haken sind diese vier Kombinationen ausgeschaltet."), v => _config.ProfileKeys = v);

        var knob = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 4 };
        void Cell(int column, int row, string text, Control c)
        {
            knob.Controls.Add(new Label { Text = text, AutoSize = true, Margin = new Padding(column > 0 ? Px(14) : 3, Px(7), Px(6), 3) }, column, row);
            knob.Controls.Add(c, column + 1, row);
        }
        void Knob(int column, int row, string setting, string text)
        {
            var b = new Button { Width = Px(185), Height = Px(27), AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, Margin = new Padding(3, 2, 3, 2) };
            b.FlatAppearance.BorderColor = Color.Silver;
            b.Click += (_, _) => EditKnob(setting, text);
            _knob[setting] = b;
            Cell(column, row, text, b);
        }
        Knob(0, 0, "left", Texts.Pick("Turn left", "Nach links drehen"));
        Knob(0, 1, "right", Texts.Pick("Turn right", "Nach rechts drehen"));
        Knob(0, 2, "press", Texts.Pick("Press shortly", "Kurz drücken"));
        Knob(2, 0, "fnLeft", Texts.Pick("Fn + turn left", "Fn + links"));
        Knob(2, 1, "fnRight", Texts.Pick("Fn + turn right", "Fn + rechts"));
        _hold = new NumericUpDown
        {
            DecimalPlaces = 1, Increment = 0.1M, Minimum = FirmwareConfig.MinHoldMs / 1000M, Maximum = FirmwareConfig.MaxHoldMs / 1000M, Width = Px(70), Margin = new Padding(3, Px(4), 3, 3),
        };
        _hold.ValueChanged += (_, _) => { if (!_loading) { _config.KnobHoldMs = (int)Math.Round(_hold.Value * 1000); ShowState(); } };
        _tips.SetToolTip(_hold, Texts.Pick("Hold the knob this long to switch the light off or on.", "So lange hältst du den Regler, um das Licht aus- oder einzuschalten."));
        Cell(2, 2, Texts.Pick("Hold: light (sec.)", "Halten: Licht (Sek.)"), _hold);
        _double = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Px(310), Margin = new Padding(3, Px(4), 3, 3) };
        _double.Items.Add(Texts.Pick("switches the profile (original)", "wechselt das Profil (Original)"));
        _double.Items.Add(Texts.Pick("is two single presses, without delay", "zählt als zwei einzelne, ohne Verzögerung"));
        _double.SelectedIndexChanged += (_, _) => { if (!_loading) { _config.KnobDoublePress = _double.SelectedIndex == 0; ShowState(); } };
        _tips.SetToolTip(_double, Texts.Pick("The original waits half a second after every press for a second one.", "Das Original wartet nach jedem Drücken eine halbe Sekunde auf ein zweites."));
        Cell(0, 3, Texts.Pick("Double press", "Doppelt drücken"), _double);
        knob.SetColumnSpan(_double, 3);

        GroupBox Group(string title, Control content)
        {
            var g = new GroupBox { Text = title, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(Px(8)) };
            g.Controls.Add(content); return g;
        }
        columns.Controls.Add(Group("Patches", patches));
        columns.Controls.Add(Group(Texts.Pick("Knob", "Drehregler"), knob));
        return columns;
    }

    private Control Keys()
    {
        int unit = Px(44);
        var box = new GroupBox
        {
            Text = Texts.Pick("Fn combinations: click a key to change what Fn + this key does", "Fn-Kombinationen: Klicke auf eine Taste, um Fn + diese Taste zu ändern"),
            Dock = DockStyle.Fill, Height = Px(28) + (int)(KeyboardLayout.Height * unit) + Px(12),
        };
        _keyboard = new Panel { Location = new Point(Px(10), Px(24)), Size = new Size((int)(KeyboardLayout.Width * unit), (int)(KeyboardLayout.Height * unit) + 2) };
        var small = new Font(Font.FontFamily, 7.5F);
        foreach (var key in KeyboardLayout.Keys.OrderBy(k => Math.Round(k.Y)).ThenBy(k => k.X))
        {
            string name = key.Name;
            var b = new Button
            {
                FlatStyle = FlatStyle.Flat, Font = small, Text = KeyboardLayout.Label(name).Replace(" (rechts)", "").Replace(" (right)", "").Replace("&", "&&"),
                Location = new Point((int)(key.X * unit), (int)(key.Y * unit)), Size = new Size((int)(key.Width * unit) - 2, (int)(key.Height * unit) - 2),
                Padding = Padding.Empty, Margin = Padding.Empty, Enabled = FnActions.CanChange(name),
            };
            if (name.StartsWith("Numpad", StringComparison.Ordinal)) b.Text = b.Text.Replace("Num ", "");
            b.FlatAppearance.BorderColor = Color.Silver;
            b.Click += (_, _) => Edit(name);
            _keys[name] = b; _keyboard.Controls.Add(b);
        }
        box.Controls.Add(_keyboard);
        return box;
    }

    private Control ListAndLog()
    {
        var columns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40)); columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, MultiSelect = true };
        _list.Columns.Add(Texts.Pick("Own combination", "Eigene Kombination"), Px(140));
        _list.Columns.Add(Texts.Pick("Action", "Aktion"), Px(230));
        _list.DoubleClick += (_, _) => { if (_list.SelectedItems.Count == 1) Edit((string)_list.SelectedItems[0].Tag!); };
        _list.KeyDown += (_, e) =>
        {
            if (e.KeyCode == System.Windows.Forms.Keys.Delete) { foreach (ListViewItem i in _list.SelectedItems) _config.FnKeys.Remove((string)i.Tag!); ShowConfig(); }
            else if (e.KeyCode == System.Windows.Forms.Keys.Enter && _list.SelectedItems.Count == 1) Edit((string)_list.SelectedItems[0].Tag!);
        };
        _tips.SetToolTip(_list, Texts.Pick("Double-click: change, Del: remove", "Doppelklick: ändern, Entf: entfernen"));
        _log = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 9F), BackColor = SystemColors.Window };
        columns.Controls.Add(_list); columns.Controls.Add(_log);
        return columns;
    }

    private Control Actions()
    {
        var row = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 4, Margin = new Padding(0) };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _build = MakeButton(Texts.Pick("Build and test", "Bauen und testen"), BuildOrCancel);
        _tips.SetToolTip(_build, Texts.Pick("Builds the firmware in WSL and tests it in the emulator, usually in less than a minute. The keyboard is not touched.",
            "Baut die Firmware in WSL und testet sie im Emulator, meist in weniger als einer Minute. Die Tastatur wird nicht angefasst."));
        _progress = new ProgressBar { Style = ProgressBarStyle.Marquee, Width = Px(90), Visible = _process != null, Anchor = AnchorStyles.Left };
        _command = new TextBox { ReadOnly = true, Anchor = AnchorStyles.Left | AnchorStyles.Right };
        _copy = MakeButton(Texts.Pick("Copy flash command", "Flash-Befehl kopieren"), () => Clipboard.SetText(FlashCommand));
        row.Controls.Add(_build, 0, 0); row.Controls.Add(_progress, 1, 0); row.Controls.Add(_command, 2, 0); row.Controls.Add(_copy, 3, 0);
        return row;
    }

    // ---------------------------------------------------------------- settings
    private void ShowConfig()
    {
        _loading = true;
        _brightness.Checked = _config.BrightnessFix; _light.Checked = _config.LightSwitchFix; _lamps.Checked = _config.DynamicLighting;
        _fullPower.Checked = _config.FullBrightnessForWindows; _fullPower.Enabled = _config.DynamicLighting; _profileKeys.Checked = _config.ProfileKeys;
        _version.Text = _config.Version; _hold.Value = _config.KnobHoldMs / 1000M; _double.SelectedIndex = _config.KnobDoublePress ? 0 : 1;
        _list.Items.Clear();
        foreach (var (key, action) in _config.FnKeys)
            _list.Items.Add(new ListViewItem(new[] { $"Fn + {KeyboardLayout.Label(key)}", FnActions.Describe(action) }) { Tag = key });
        foreach (var (key, button) in _keys)
        {
            string? own = _config.FnKeys.GetValueOrDefault(key), original = FnActions.Original(key);
            button.BackColor = own != null ? Own : !button.Enabled ? Locked : original != null ? Builtin : Color.White;
            button.ForeColor = own != null ? Color.White : Color.Black;
            string text = own != null ? FnActions.Describe(own) : original != null ? FnActions.Describe(original) : Texts.Pick("Fn changes nothing", "Fn ändert nichts");
            _tips.SetToolTip(button, $"Fn + {KeyboardLayout.Label(key)}: {text}");
            button.AccessibleName = $"Fn + {KeyboardLayout.Label(key)}: {text}";
        }
        foreach (var (setting, button) in _knob)
        {
            string? own = KnobAction(setting);
            button.Text = own != null ? FnActions.Describe(own) : FnActions.Describe(KnobOriginal(setting)) + " (Original)";
            button.BackColor = own != null ? Own : Builtin; button.ForeColor = own != null ? Color.White : Color.Black;
            _tips.SetToolTip(button, button.Text);
        }
        _loading = false;
        ShowState();
    }

    private string? KnobAction(string setting) => setting switch
    {
        "left" => _config.KnobLeft, "right" => _config.KnobRight, "fnLeft" => _config.KnobFnLeft, "fnRight" => _config.KnobFnRight, _ => _config.KnobPress,
    };

    private void SetKnobAction(string setting, string? action)
    {
        switch (setting)
        {
            case "left": _config.KnobLeft = action; break;
            case "right": _config.KnobRight = action; break;
            case "fnLeft": _config.KnobFnLeft = action; break;
            case "fnRight": _config.KnobFnRight = action; break;
            default: _config.KnobPress = action; break;
        }
    }

    private bool Dirty => _config.ToJson() != _saved;

    private void ShowState()
    {
        Text = $"GMMK 3 Firmware Builder - {(_path == null ? Texts.Pick("not saved yet", "noch nicht gespeichert") : Path.GetFileName(_path))}{(Dirty ? " *" : "")}";
        bool valid = FirmwareConfig.IsValidVersion(_config.Version);
        _version.BackColor = valid ? SystemColors.Window : Color.MistyRose;
        _build.Enabled = valid || _process != null;
        _build.Text = _process != null ? Texts.Pick("Cancel", "Abbrechen") : Texts.Pick("Build and test", "Bauen und testen");
        _progress.Visible = _process != null;
        _copy.Enabled = _tested != null && _tested == _config.ToJson();         // only for exactly these settings
        _command.Text = _copy.Enabled ? FlashCommand : Texts.Pick("The command for flashing appears here after a successful test.", "Der Befehl zum Flashen erscheint hier nach erfolgreichem Test.");
    }

    private void Edit(string key)
    {
        using var dialog = new ActionDialog($"Fn + {KeyboardLayout.Label(key)}", FnActions.Original(key), _config.FnKeys.GetValueOrDefault(key), _config);
        bool ok = dialog.ShowDialog(this) == DialogResult.OK;
        _config = dialog.Config;                // macros may have been edited
        if (ok && dialog.Action == null) _config.FnKeys.Remove(key);
        else if (ok) _config.FnKeys[key] = dialog.Action!;
        ShowConfig();
    }

    private static string KnobOriginal(string setting) => setting switch { "left" or "fnLeft" => "media:VolumeDown", "right" or "fnRight" => "media:VolumeUp", _ => "media:Mute" };

    private void EditKnob(string setting, string title)
    {
        using var dialog = new ActionDialog(title, KnobOriginal(setting), KnobAction(setting), _config);
        bool ok = dialog.ShowDialog(this) == DialogResult.OK;
        _config = dialog.Config;
        if (ok) SetKnobAction(setting, dialog.Action);
        ShowConfig();
    }

    private void EditMacros()
    {
        using var dialog = new MacroDialog(_config);
        if (dialog.ShowDialog(this) == DialogResult.OK) _config = dialog.Config;
        ShowConfig();
    }

    /// <summary>Takes over the patches and the knob of 0003 or 0004. Version number, Fn combinations and macros stay.</summary>
    private void Template(bool dynamicLighting)
    {
        var template = FirmwareConfig.Like(dynamicLighting);
        template.Version = _config.Version; template.FnKeys = _config.FnKeys; template.Macros = _config.Macros;
        _config = template;
        ShowConfig();
    }

    // ---------------------------------------------------------------- files
    private const string Filter = "JSON|*.json";

    private bool MayDiscard()
    {
        if (!Dirty || _path == null && _config.FnKeys.Count == 0 && _config.Macros.Count == 0) return true;
        return MessageBox.Show(this, Texts.Pick("Save your changes?", "Änderungen speichern?"), Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question) switch
        {
            DialogResult.Yes => Save(ask: false),
            DialogResult.No => true,
            _ => false,
        };
    }

    private void OpenDialog()
    {
        if (!MayDiscard()) return;
        using var dialog = new OpenFileDialog { Filter = Filter, InitialDirectory = _root };
        if (dialog.ShowDialog(this) == DialogResult.OK) Open(dialog.FileName);
    }

    private void Open(string path)
    {
        try
        {
            var config = FirmwareConfig.Load(path);
            config.KnobHoldMs = Math.Clamp(config.KnobHoldMs, FirmwareConfig.MinHoldMs, FirmwareConfig.MaxHoldMs);
            (_config, _path, _saved) = (config, path, config.ToJson());
            ShowConfig();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"{path}\n\n{e.Message}", Texts.Pick("This file cannot be used", "Diese Datei ist nicht verwendbar"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private bool Save(bool ask)
    {
        string? path = _path;
        if (ask || path == null)
        {
            using var dialog = new SaveFileDialog { Filter = Filter, InitialDirectory = _root, FileName = Path.GetFileName(path) ?? "custom-firmware.json" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return false;
            path = dialog.FileName;
        }
        try { _config.Save(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
        _path = path; _saved = _config.ToJson();
        ShowState();
        return true;
    }

    // ---------------------------------------------------------------- build and test
    private void Log(string line)
    {
        if (IsDisposed) return;
        _log.AppendText(line + Environment.NewLine);
    }

    private void Cancel()
    {
        _cancelled = true;
        try { _process?.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
    }

    private async void BuildOrCancel()
    {
        if (_process != null) { Cancel(); return; }
        _log.Clear(); _tested = null; _cancelled = false;
        try
        {
            string version = _config.Version, settings = _config.ToJson();
            Directory.CreateDirectory(Path.Combine(_root, "build"));
            _config.Save(Path.Combine(_root, BuildConfig));
            Log(Texts.Pick($"Building version {version} ...", $"Version {version} wird gebaut ..."));
            int built = await RunInWsl(Repository.BuildScript, "--config", BuildConfig);
            if (_cancelled) { Log(Texts.Pick("Cancelled.", "Abgebrochen.")); return; }
            if (built != 0)
            {
                Log(Texts.Pick("Not built. What you need to install: docs/building.md", "Nicht gebaut. Was du installieren musst: docs/building_de.md"));
                return;
            }
            Log(Texts.Pick("Testing in the emulator ...", "Test im Emulator ..."));
            int result = await RunInWsl(Repository.TestScript, "custom");
            Log("");
            if (_cancelled) { Log(Texts.Pick("Cancelled, this version is not tested.", "Abgebrochen, diese Version ist nicht getestet.")); return; }
            if (result != 0) { Log(Texts.Pick("TEST NOT PASSED - do not flash this version.", "TEST NICHT BESTANDEN - diese Version nicht flashen.")); return; }
            Log(Texts.Pick($"Version {version} is ready. Nothing was flashed. Run the command below in the main folder of the repository if you want to flash it.",
                $"Version {version} ist fertig. Es wurde nichts geflasht. Zum Flashen den Befehl unten im Hauptordner des Repositorys ausführen."));
            _tested = settings;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Log(e.Message);
        }
        finally { if (!IsDisposed) ShowState(); }
    }

    private async Task<int> RunInWsl(params string[] arguments)
    {
        var start = new ProcessStartInfo("wsl.exe")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8,
        };
        start.Environment["WSL_UTF8"] = "1";            // messages of wsl.exe itself
        foreach (string a in new[] { "--cd", _root, "-e", "python3", "-u" }.Concat(arguments)) start.ArgumentList.Add(a);
        using var process = new Process { StartInfo = start };
        void Received(object _, DataReceivedEventArgs e)
        {
            if (e.Data == null || IsDisposed) return;
            try { BeginInvoke(() => Log(e.Data)); } catch (InvalidOperationException) { }      // window closed meanwhile
        }
        process.OutputDataReceived += Received; process.ErrorDataReceived += Received;
        process.Start();
        _process = process; ShowState();
        process.BeginOutputReadLine(); process.BeginErrorReadLine();
        try { await process.WaitForExitAsync(); return process.ExitCode; }
        finally { _process = null; }
    }
}
