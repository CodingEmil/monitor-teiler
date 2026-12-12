using System.ComponentModel;
using System.Runtime.InteropServices;
using MonitorTeiler.Core;

namespace MonitorTeiler;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args is ["--apply-update", var parent] && int.TryParse(parent, out var pid))
        {
            Updates.Apply(pid);
            return;
        }
        using var instance = new Mutex(true, @"Local\MonitorTeiler.Tray", out var first);
        if (!first)
        {
            if (args is not ["--autostart"])
                MessageBox.Show("MonitorTeiler läuft bereits neben der Uhr.", "MonitorTeiler");
            return;
        }
        using var app = new TrayApp();
        if (args is ["--updated", var token] && Guid.TryParseExact(token, "N", out var id))
            _ = Updates.CompleteAsync(id);
        Application.Run(app);
    }
}

internal sealed class TrayApp : ApplicationContext
{
    private sealed record SwitchSession(Display Display, DisplayMode ReturnMode, DisplayMode Applied, bool Automatic);

    private Settings _settings = Settings.Load();
    private ShareDetector _detector = new();
    private readonly TeamsProbe _teams = new();
    private SwitchSession? _session;
    private ConfirmForm? _confirmation;
    private SettingsForm? _settingsForm;
    private bool _dialogOpen;
    private bool _quitting;
    private int _scanGeneration;
    private ShareObservation? _lastSignal;
    private bool _scanning;
    private readonly System.Windows.Forms.Timer _poll = new() { Interval = 250 };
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
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Configure(); };
        _hotkey = new HotkeyWindow(Toggle);
        _poll.Tick += async (_, _) => await PollTeamsAsync();
        UpdateTray();
        _icon.Visible = true;
#if PORTABLE_RELEASE
        ApplyStartup();
#endif
        _poll.Start();
        if (!_hotkey.Registered) Notify("Strg+Alt+F9 konnte nicht registriert werden. Das Symbol funktioniert weiterhin.", ToolTipIcon.Warning);
        else if (_settings.DisplayName.Length == 0)
            Notify("Linksklick öffnet die Einstellungen. Rechtsklick öffnet das Menü. Strg+Alt+F9 schaltet manuell um.");
    }

    private void UpdateTray()
    {
        _icon.Text = _session is null ? "MonitorTeiler" : $"MonitorTeiler · {_session.Applied.Size}";
        var shareSize = _settings.AspectOnly ? "Nur auf 16:9 anpassen" : _settings.Size.ToString();
        _toggle.Text = _session is null ? $"Präsentationsmodus – {shareSize}" : $"Zurück zu {_session.ReturnMode.Size}";
        if (_hotkey.Registered) _toggle.ShortcutKeyDisplayString = "Strg+Alt+F9";
        _configure.Enabled = _confirmation is null;
        _status.Text = !_settings.DetectTeams ? "Teams-Automatik: aus"
            : _lastSignal?.Signal == ShareSignal.Unknown ? "Teams-Automatik: kein klares Signal"
            : _detector.Sharing ? "Teams-Automatik: Freigabe erkannt" : "Teams-Automatik: wartet (experimentell)";
    }

    private void Notify(string message, ToolTipIcon icon = ToolTipIcon.Info) =>
        _icon.ShowBalloonTip(5_000, "MonitorTeiler", message, icon);

    private void Configure()
    {
        if (_settingsForm is { } open)
        {
            open.BringToFront();
            open.Activate();
            return;
        }
        if (_dialogOpen || _quitting) return;
        if (_confirmation is not null) { _confirmation.Activate(); return; }
        _dialogOpen = true;
        _scanGeneration++;
        try
        {
            using var form = _settingsForm = new SettingsForm(_settings, _session is null);
            var result = form.ShowDialog();
            if (form.UpdateStarted)
            {
                _quitting = true;
                ExitThread();
                return;
            }
            if (result != DialogResult.OK) return;
            _settings = form.Result;
            ApplyStartup();
            _scanGeneration++;
            if (!_settings.DetectTeams && _session is { Automatic: true }) RestoreWithNotice();
            if (_session is null)
            {
                _detector = new ShareDetector();
                _lastSignal = null;
            }
            SaveSettings();
        }
        finally { _settingsForm = null; _dialogOpen = false; if (!_quitting) UpdateTray(); }
    }

    private void ApplyStartup()
    {
        try { Startup.Set(_settings.StartWithWindows); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        { Notify("Der Windows-Autostart konnte nicht geändert werden.", ToolTipIcon.Warning); }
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
        if (_session is null) Start();
        else RestoreWithNotice();
    }

    private void Start(string? sharedMonitor = null)
    {
        try
        {
            var automatic = sharedMonitor != null;
            var display = (automatic ? Displays.List().SingleOrDefault(d => d.Name == sharedMonitor)
                : Displays.Resolve(_settings.DisplayName, _settings.DisplayId))
                ?? throw new InvalidOperationException("Der gewählte Monitor ist nicht verfügbar.");
            var before = Displays.Current(display);
            var modes = Displays.Modes(display);
            var shareSize = ModePicker.ShareSize(before.Size, ModePicker.Resolutions(modes, before),
                _settings.AspectOnly ? null : _settings.Size)
                ?? throw new InvalidOperationException("Dieser Monitor bietet keine passende 16:9-Auflösung an.");
            if (before.Size == shareSize)
            {
                if (!automatic) Notify("Der Monitor entspricht bereits der gewählten Einstellung.");
                return;
            }
            var profile = _settings.Profile(display);
            var main = ModePicker.MainMode(modes, before, DisplayConfig.Preferred(display, before.Orientation), profile.MainOverride);
            var target = ModePicker.Pick(modes, before, shareSize)
                ?? throw new InvalidOperationException("Der Monitor bietet diese Auflösung nicht an. Bitte in den Einstellungen eine andere wählen.");
            var verified = profile.VerifiedMode == target;
            Displays.Set(display, target);
            _session = new(display, before, target, automatic);
            var actual = Displays.Current(display);
            _session = _session with { Applied = actual };
            if (!target.Matches(actual))
                throw new InvalidOperationException("Windows hat einen anderen Anzeigemodus als erwartet aktiviert.");
            if (verified) _session = _session with { ReturnMode = main };
            else Confirm(display, target, main);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            var restoreError = Restore();
            Notify(restoreError is null ? ex.Message : $"{ex.Message} {restoreError}", ToolTipIcon.Warning);
        }
        finally { UpdateTray(); }
    }

    private void Confirm(Display display, DisplayMode mode, DisplayMode main)
    {
        var form = _confirmation = new ConfirmForm(display, mode.Size);
        form.FormClosed += (_, _) =>
        {
            if (_confirmation != form) return;
            _confirmation = null;
            if (form.Accepted && _session is not null)
            {
                _session = _session with { ReturnMode = main };
                _settings = _settings.WithProfile(display, _settings.Profile(display) with { VerifiedMode = mode });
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
                Displays.Set(display, session.ReturnMode);
                var actual = Displays.Current(display);
                if (!session.ReturnMode.Matches(actual))
                {
                    _session = session with { Applied = actual };
                    throw new InvalidOperationException("Windows hat die Hauptauflösung nicht vollständig wiederhergestellt.");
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

    // Keep watching for the end of an active share while settings are open.
    private bool PauseDetection => _dialogOpen && _session is not { Automatic: true };

    private async Task PollTeamsAsync()
    {
        if (_scanning || !_settings.DetectTeams || PauseDetection || _quitting) return;
        _scanning = true;
        var generation = _scanGeneration;
        var started = Environment.TickCount64;
        ShareObservation signal;
        try { signal = await Task.Run(_teams.Read); }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning("Teams UIA: {0}", ex.Message);
            signal = new(ShareSignal.Unknown);
        }
        finally { _scanning = false; }

        if (_quitting || PauseDetection || generation != _scanGeneration) return;
        var now = Environment.TickCount64;
        if (now - started >= 5_000) signal = new(ShareSignal.Unknown);
        if (_lastSignal == signal) return;
        _lastSignal = signal;
        if (signal.Signal == ShareSignal.Sharing && _session is { Automatic: true } active &&
            active.Display.Name != signal.Monitor)
        {
            RestoreWithNotice();
            if (_session != null) return;
            _detector.Observe(ShareSignal.NotSharing);
            _lastSignal = null;
            return; // Recheck the border after Windows rearranges the displays.
        }
        if (_detector.Observe(signal.Signal))
        {
            if (_detector.MayStartAutomatically && _session is null && signal.Monitor != null) Start(signal.Monitor);
            else if (!_detector.Sharing && _session is { Automatic: true }) RestoreWithNotice();
        }
        UpdateTray();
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
