using System.ComponentModel;
using System.Runtime.InteropServices;
using MonitorTeiler.Core;

namespace MonitorTeiler;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var instance = new Mutex(true, @"Local\MonitorTeiler.Tray", out var first);
        if (!first)
        {
            MessageBox.Show("MonitorTeiler läuft bereits neben der Uhr.", "MonitorTeiler");
            return;
        }
        using var app = new TrayApp();
        Application.Run(app);
    }
}

internal sealed class TrayApp : ApplicationContext
{
    private sealed record SwitchSession(Display Display, DisplayMode Before, DisplayMode Applied, bool Automatic);

    private Settings _settings = Settings.Load();
    private ShareDetector _detector = new();
    private readonly TeamsProbe _teams = new();
    private SwitchSession? _session;
    private ConfirmForm? _confirmation;
    private bool _dialogOpen;
    private bool _quitting;
    private int _scanGeneration;
    private ShareSignal? _lastSignal;
    private Task<(ShareSignal Signal, int Generation, long Started)>? _scan;
    private readonly System.Windows.Forms.Timer _poll = new() { Interval = 2_000 };
    private readonly NotifyIcon _icon;
    private readonly Icon _trayImage;
    private readonly ContextMenuStrip _menu = new();
    private readonly ToolStripMenuItem _toggle, _configure, _status, _exit;
    private readonly HotkeyWindow _hotkey;

    public TrayApp()
    {
        _toggle = new ToolStripMenuItem();
        _configure = new ToolStripMenuItem("Einstellungen …", null, (_, _) => Configure());
        _status = new ToolStripMenuItem { Enabled = false };
        _exit = new ToolStripMenuItem("Beenden", null, (_, _) => Quit());
        _toggle.Click += (_, _) => Toggle();
        _menu.Items.AddRange([_toggle, _configure, _status, new ToolStripSeparator(), _exit]);
        using var iconStream = typeof(TrayApp).Assembly.GetManifestResourceStream("MonitorTeiler.ico")!;
        _trayImage = new Icon(iconStream, SystemInformation.SmallIconSize);
        _icon = new NotifyIcon { Icon = _trayImage, ContextMenuStrip = _menu };
        _icon.MouseDoubleClick += (_, e) => { if (e.Button == MouseButtons.Left) Toggle(); };
        _hotkey = new HotkeyWindow(Toggle);
        _poll.Tick += (_, _) => PollTeams();
        UpdateTray();
        _icon.Visible = true;
        _poll.Start();
        if (!_hotkey.Registered) Notify("Strg+Alt+F9 konnte nicht registriert werden. Das Symbol funktioniert weiterhin.", ToolTipIcon.Warning);
        else if (_settings.DisplayName.Length == 0)
            Notify("Doppelklick oder Strg+Alt+F9 startet den Präsentationsmodus. Rechtsklick öffnet die Einstellungen.");
    }

    private void UpdateTray()
    {
        _icon.Text = _session is null ? "MonitorTeiler" : $"MonitorTeiler · {_session.Applied.Size}";
        _toggle.Text = _session is null ? $"Präsentationsmodus ({_settings.Size})" : "Vorherige Auflösung wiederherstellen";
        if (_hotkey.Registered) _toggle.ShortcutKeyDisplayString = "Strg+Alt+F9";
        _configure.Enabled = _session is null;
        _status.Text = !_settings.DetectTeams ? "Teams-Automatik: aus" : _settings.VerifiedMode is null
            ? "Teams-Automatik: bitte zuerst manuell bestätigen"
            : _lastSignal == ShareSignal.Unknown ? "Teams-Automatik: kein klares Signal"
            : _detector.Sharing ? "Teams-Automatik: Freigabe erkannt" : "Teams-Automatik: wartet (experimentell)";
    }

    private void Notify(string message, ToolTipIcon icon = ToolTipIcon.Info) =>
        _icon.ShowBalloonTip(5_000, "MonitorTeiler", message, icon);

    private void Configure()
    {
        if (_session is not null || _dialogOpen || _quitting) return;
        _dialogOpen = true;
        _scanGeneration++;
        try
        {
            using var form = new SettingsForm(_settings);
            if (form.ShowDialog() != DialogResult.OK) return;
            _settings = form.Result;
            _detector = new ShareDetector();
            _lastSignal = null;
            SaveSettings();
        }
        finally { _dialogOpen = false; UpdateTray(); }
    }

    private void SaveSettings()
    {
        try { _settings.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Notify("Die Einstellungen konnten nicht dauerhaft gespeichert werden.", ToolTipIcon.Warning); }
    }

    private void Toggle()
    {
        if (_dialogOpen || _quitting) return;
        _detector.OverrideUntilIdle();
        if (_session is null) Start(automatic: false);
        else RestoreWithNotice();
    }

    private void Start(bool automatic)
    {
        try
        {
            var display = Displays.Resolve(_settings.DisplayName, _settings.DisplayId)
                ?? throw new InvalidOperationException("Der gewählte Monitor ist nicht verfügbar.");
            var before = Displays.Current(display);
            if (before.Size == _settings.Size)
            {
                if (!automatic) Notify("Der Monitor nutzt diese Auflösung bereits. Unter Einstellungen kannst du eine andere wählen.");
                return;
            }
            var target = ModePicker.Pick(Displays.Modes(display), before, _settings.Size)
                ?? throw new InvalidOperationException("Der Monitor bietet diese Auflösung nicht an. Bitte in den Einstellungen eine andere wählen.");
            var verified = _settings.DisplayId == display.Id &&
                (_settings.DisplayId.Length != 0 || _settings.DisplayName == display.Name) && _settings.VerifiedMode == target;
            if (automatic && !verified)
            {
                Notify("Vor dem automatischen Wechsel bitte diese Auflösung einmal manuell ausprobieren und bestätigen.", ToolTipIcon.Warning);
                return;
            }
            Displays.Set(display, target);
            _session = new(display, before, target, automatic);
            var actual = Displays.Current(display);
            _session = _session with { Applied = actual };
            if (!target.Matches(actual))
                throw new InvalidOperationException("Windows hat einen anderen Anzeigemodus als erwartet aktiviert.");
            if (!verified) Confirm(display, target);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            var restoreError = Restore();
            Notify(restoreError is null ? ex.Message : $"{ex.Message} {restoreError}", ToolTipIcon.Warning);
        }
        finally { UpdateTray(); }
    }

    private void Confirm(Display display, DisplayMode mode)
    {
        var form = _confirmation = new ConfirmForm(display, mode.Size);
        form.FormClosed += (_, _) =>
        {
            if (_confirmation != form) return;
            _confirmation = null;
            if (form.Accepted)
            {
                _settings = _settings with { DisplayName = display.Name, DisplayId = display.Id, VerifiedMode = mode };
                SaveSettings();
                UpdateTray();
            }
            else RestoreWithNotice();
        };
        form.Show();
    }

    private void CloseConfirmation()
    {
        var form = _confirmation;
        _confirmation = null;
        form?.Close();
    }

    private string? Restore()
    {
        CloseConfirmation();
        if (_session is not { } session) return null;
        try
        {
            var display = Displays.Resolve(session.Display.Name, session.Display.Id)
                ?? throw new InvalidOperationException("Der ursprüngliche Monitor ist nicht angeschlossen.");
            // Do not undo a change the user (or a new display configuration) has already made.
            if (session.Applied.Matches(Displays.Current(display)))
            {
                Displays.Set(display, session.Before);
                var actual = Displays.Current(display);
                if (!session.Before.Matches(actual))
                {
                    _session = session with { Applied = actual };
                    throw new InvalidOperationException("Windows hat die vorherige Auflösung nicht vollständig wiederhergestellt.");
                }
            }
            _session = null;
            return null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        { return $"Zurückstellen fehlgeschlagen: {ex.Message}"; }
    }

    private void RestoreWithNotice()
    {
        if (Restore() is { } error) Notify(error, ToolTipIcon.Warning);
        UpdateTray();
    }

    private void PollTeams()
    {
        if (_scan is { IsCompleted: true } finished)
        {
            _scan = null;
            var (signal, generation, started) = finished.GetAwaiter().GetResult();
            if (_settings.DetectTeams && !_dialogOpen && !_quitting && generation == _scanGeneration)
            {
                var now = Environment.TickCount64;
                _lastSignal = now - started < 5_000 ? signal : ShareSignal.Unknown;
                if (_detector.Observe(_lastSignal.Value, now))
                {
                    if (_detector.MayStartAutomatically && _session is null) Start(automatic: true);
                    else if (!_detector.Sharing && _session is { Automatic: true }) RestoreWithNotice();
                }
                UpdateTray();
            }
        }
        if (_scan is not null || !_settings.DetectTeams || _settings.VerifiedMode is null || _dialogOpen || _quitting) return;
        var current = _scanGeneration;
        var start = Environment.TickCount64;
        _scan = Task.Run(() =>
        {
            try { return (_teams.Read(), current, start); }
            catch (Exception ex)
            {
                // Optional integration must not crash the tray app if the UIA provider fails.
                System.Diagnostics.Trace.TraceWarning("Teams UIA: {0}", ex.Message);
                return (ShareSignal.Unknown, current, start);
            }
        });
    }

    private void Quit()
    {
        if (_quitting || _dialogOpen) return;
        _quitting = true;
        if (Restore() is { } error && MessageBox.Show($"{error}\n\nTrotzdem beenden?", "MonitorTeiler",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            _quitting = false;
            UpdateTray();
            return;
        }
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _poll.Dispose();
            if (!_quitting) Restore();
            _icon.Visible = false;
            _icon.Dispose();
            _trayImage.Dispose();
            _menu.Dispose();
            _hotkey.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal sealed class HotkeyWindow : NativeWindow, IDisposable
{
    private const int Id = 1;
    private readonly Action _toggle;
    public bool Registered { get; }

    public HotkeyWindow(Action toggle)
    {
        _toggle = toggle;
        CreateHandle(new CreateParams { Caption = "MonitorTeiler.Hotkey", Parent = new IntPtr(-3) });
        const uint Alt = 1, Control = 2, NoRepeat = 0x4000;
        Registered = RegisterHotKey(Handle, Id, Alt | Control | NoRepeat, (uint)Keys.F9);
    }

    protected override void WndProc(ref Message message)
    {
        const int WmHotkey = 0x0312;
        if (message.Msg == WmHotkey && message.WParam == Id) _toggle();
        else base.WndProc(ref message);
    }

    public void Dispose()
    {
        if (Registered) UnregisterHotKey(Handle, Id);
        DestroyHandle();
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
