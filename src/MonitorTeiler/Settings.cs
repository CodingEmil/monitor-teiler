using System.Text.Json;
using MonitorTeiler.Core;

namespace MonitorTeiler;

internal sealed record Settings(string DisplayName, string DisplayId, Resolution Size,
    bool DetectTeams, DisplayMode? VerifiedMode)
{
    public static readonly Settings Default = new("", "", new(1920, 1080), false, null);
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonitorTeiler");
    private static readonly string FilePath = Path.Combine(Folder, "settings.json");

    public static Settings Load()
    {
        try
        {
            var value = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath));
            if (value is not null && value.DisplayName is not null && value.DisplayId is not null &&
                value.Size.Width > 0 && value.Size.Height > 0)
                return value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return Default;
    }

    public void Save()
    {
        Directory.CreateDirectory(Folder);
        var tempPath = FilePath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(this));
        File.Move(tempPath, FilePath, overwrite: true);
    }
}

internal sealed class SettingsForm : Form
{
    private readonly ComboBox _monitors = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 440 };
    private readonly ComboBox _resolutions = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    private readonly Label _message = new() { AutoSize = true, MaximumSize = new(440, 0) };
    private readonly Button _save = new() { Text = "Speichern", AutoSize = true, DialogResult = DialogResult.OK };
    private readonly CheckBox _auto = new() { Text = "Teams-Freigaben automatisch erkennen (experimentell)", AutoSize = true };
    private readonly Settings _initial;

    public Settings Result { get; private set; }

    public SettingsForm(Settings settings)
    {
        Result = _initial = settings;
        Text = "MonitorTeiler – Einstellungen";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = new(15), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        panel.Controls.Add(new Label { Text = "Monitor für die Freigabe", AutoSize = true });
        panel.Controls.Add(_monitors);
        panel.Controls.Add(new Label { Text = "Auflösung zum Teilen (16:9 zuerst)", AutoSize = true, Margin = new(3, 10, 3, 0) });
        panel.Controls.Add(_resolutions);
        panel.Controls.Add(_message);
        _auto.Margin = new(3, 10, 3, 0);
        _auto.Checked = settings.DetectTeams;
        panel.Controls.Add(_auto);
        panel.Controls.Add(new Label { Text = "Nur Teams-Desktop (Deutsch/Englisch). Die gewählte Auflösung zuerst manuell ausprobieren und bestätigen.",
            AutoSize = true, MaximumSize = new(440, 0) });
        var buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        var cancel = new Button { Text = "Abbrechen", AutoSize = true, DialogResult = DialogResult.Cancel };
        buttons.Controls.Add(_save);
        buttons.Controls.Add(cancel);
        panel.Controls.Add(buttons);
        Controls.Add(panel);
        AcceptButton = _save;
        CancelButton = cancel;

        _monitors.SelectedIndexChanged += (_, _) => RefreshModes();
        _resolutions.SelectedIndexChanged += (_, _) => _save.Enabled = _resolutions.SelectedItem is Resolution;
        _save.Click += (_, _) =>
        {
            if (_monitors.SelectedItem is not Display monitor || _resolutions.SelectedItem is not Resolution size)
            { DialogResult = DialogResult.None; return; }
            var sameProfile = monitor.Id == _initial.DisplayId && monitor.Name == _initial.DisplayName && size == _initial.Size;
            Result = new(monitor.Name, monitor.Id, size, _auto.Checked, sameProfile ? _initial.VerifiedMode : null);
        };
        var monitors = Displays.List();
        _monitors.Items.AddRange(monitors);
        _monitors.SelectedItem = Displays.Resolve(settings.DisplayName, settings.DisplayId);
        if (_monitors.SelectedIndex < 0 && monitors.Length > 0) _monitors.SelectedIndex = 0;
        if (_monitors.SelectedIndex < 0) RefreshModes();
    }

    private void RefreshModes()
    {
        _resolutions.Items.Clear();
        _save.Enabled = false;
        if (_monitors.SelectedItem is not Display monitor) { _message.Text = "Kein Monitor gefunden."; return; }
        try
        {
            var current = Displays.Current(monitor);
            foreach (var size in ModePicker.Resolutions(Displays.Modes(monitor), current)) _resolutions.Items.Add(size);
            if (_resolutions.Items.Count == 0) { _message.Text = "Windows meldet keine passenden Auflösungen."; return; }
            _resolutions.SelectedItem = _initial.Size;
            if (_resolutions.SelectedIndex < 0) _resolutions.SelectedItem = new Resolution(1280, 720);
            if (_resolutions.SelectedIndex < 0) _resolutions.SelectedIndex = 0;
            _message.Text = $"Aktuell: {current.Size}" + (current.Hertz > 1 ? $" bei {current.Hertz} Hz." : ".");
        }
        catch (InvalidOperationException ex) { _message.Text = ex.Message; }
    }
}

internal sealed class ConfirmForm : Form
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 200 };
    private readonly long _deadline = Environment.TickCount64 + 15_000;
    private readonly Label _countdown = new() { AutoSize = true };
    public bool Accepted { get; private set; }

    public ConfirmForm(Display monitor, Resolution size)
    {
        Text = "Auflösung behalten?";
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        TopMost = true;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var keep = new Button { Text = "Behalten", AutoSize = true };
        var undo = new Button { Text = "Zurückstellen", AutoSize = true };
        keep.Click += (_, _) => { Accepted = true; Close(); };
        undo.Click += (_, _) => Close();
        CancelButton = undo;
        var buttons = new FlowLayoutPanel { AutoSize = true };
        buttons.Controls.Add(keep);
        buttons.Controls.Add(undo);
        var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new(12) };
        panel.Controls.Add(new Label { Text = $"Ist das Bild bei {size} gut sichtbar?", AutoSize = true });
        panel.Controls.Add(_countdown);
        panel.Controls.Add(buttons);
        Controls.Add(panel);

        _timer.Tick += (_, _) => UpdateCountdown();
        Shown += (_, _) =>
        {
            var screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == monitor.Name) ?? Screen.FromControl(this);
            var area = screen.WorkingArea;
            Location = new(area.Left + Math.Max(0, (area.Width - Width) / 2), area.Top + Math.Max(0, (area.Height - Height) / 2));
            undo.Focus();
            UpdateCountdown();
            if (!IsDisposed) _timer.Start();
        };
    }

    private void UpdateCountdown()
    {
        var remaining = _deadline - Environment.TickCount64;
        if (remaining <= 0) { Close(); return; }
        _countdown.Text = $"Automatisch zurück in {(remaining + 999) / 1000} s.";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
