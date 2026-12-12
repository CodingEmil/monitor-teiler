using System.Drawing.Drawing2D;
using MonitorTeiler.Core;

namespace MonitorTeiler;

internal abstract class AppDialog : Form
{
    protected static readonly Color Ink = Color.FromArgb(21, 38, 58);
    protected static readonly Color Muted = Color.FromArgb(78, 99, 119);
    protected static readonly Color Accent = Color.FromArgb(0, 111, 102);
    protected static readonly Color Line = Color.FromArgb(216, 225, 232);

    protected AppDialog(string title, int width, int height)
    {
        Text = title;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new(width, height);
        Font = new("Segoe UI", 10);
        BackColor = Color.White;
        ForeColor = Ink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = MinimizeBox = false;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    }

    protected T Place<T>(T control, int x, int y, int width, int height) where T : Control
    {
        control.SetBounds(x, y, width, height);
        Controls.Add(control);
        return control;
    }

    protected Label Caption(string text, int x, int y, int width, int height, float size = 10, bool bold = false) =>
        Place(new Label { Text = text, AutoEllipsis = true, ForeColor = bold ? Ink : Muted,
            Font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size),
            TextAlign = ContentAlignment.MiddleLeft }, x, y, width, height);

    protected Button ActionButton(string text, int x, int y, bool primary)
    {
        var b = Place(new Button { Text = text, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            BackColor = primary ? Accent : Color.White, ForeColor = primary ? Color.White : Ink,
            Font = new Font("Segoe UI Semibold", 10) }, x, y, 128, 38);
        b.FlatAppearance.BorderColor = primary ? Accent : Line;
        b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(0, 89, 84) : Color.AliceBlue;
        return b;
    }
}

internal sealed class FormatPreview : Control
{
    private Resolution? _main, _share;
    public FormatPreview()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(16, 34, 54);
        AccessibleName = "Formatvorschau";
    }

    public void ShowFormats(Resolution main, Resolution? share)
    {
        _main = main;
        _share = share;
        AccessibleDescription = $"Hauptauflösung {main}, Freigabe {share}";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.ScaleTransform(Width / 280f, Height / 550f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var title = new Font("Segoe UI Semibold", 19, GraphicsUnit.Pixel);
        using var small = new Font("Segoe UI", 15, GraphicsUnit.Pixel);
        using var ratio = new Font("Segoe UI Semibold", 21, GraphicsUnit.Pixel);
        using var secondary = new SolidBrush(Color.FromArgb(189, 210, 225));
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var divider = new Pen(Color.FromArgb(47, 69, 89));
        g.DrawString("Formatvorschau", title, Brushes.White, 25, 26);
        g.DrawLine(divider, 28, 284, 252, 284);
        DrawScreen(_main, 167, "Hauptauflösung", Color.FromArgb(86, 143, 205));
        DrawScreen(_share, 401, "Bei Freigabe", Color.FromArgb(20, 183, 158));

        void DrawScreen(Resolution? value, int y, string caption, Color tint)
        {
            g.DrawString(caption, small, secondary, new PointF(140, y - 86), center);
            if (value is not Resolution size) { g.DrawString("Nicht verfügbar", small, secondary, new PointF(140,y), center); return; }
            var scale = Math.Min(222f / size.Width, 124f / size.Height);
            float w = size.Width * scale, h = size.Height * scale;
            var rect = new RectangleF(140 - w / 2, y - h / 2, w, h);
            using var outline = new Pen(tint, 2);
            using var fill = new LinearGradientBrush(rect, Color.FromArgb(75, tint), Color.FromArgb(15, tint), 60f);
            using var grid = new Pen(Color.FromArgb(35, tint));
            g.FillRectangle(fill, rect);
            for (float x = 140; x < rect.Right; x += 16)
            {
                g.DrawLine(grid, x, rect.Top, x, rect.Bottom);
                if (x != 140) g.DrawLine(grid, 280-x, rect.Top, 280-x, rect.Bottom);
            }
            for (float row = rect.Top + 16; row < rect.Bottom; row += 16)
                g.DrawLine(grid, rect.Left, row, rect.Right, row);
            g.DrawRectangle(outline, rect.X, rect.Y, w, h);
            g.DrawString(size.AspectRatio(), ratio, Brushes.White, new PointF(140,y), center);
            g.DrawString($"{size.Width} × {size.Height}", title, Brushes.White, new PointF(140,y+87), center);
        }
    }
}

internal sealed class SettingsForm : AppDialog
{
    private readonly ComboBox _monitors, _main, _resolutions;
    private readonly RadioButton _aspect, _fixed;
    private readonly CheckBox _auto, _startup;
    private readonly Button _updates;
    private CancellationTokenSource? _checking;
    public bool UpdateStarted { get; private set; }
    private readonly Label _message;
    private readonly Button _save;
    private readonly FormatPreview _preview;
    private readonly Settings _initial;
    private Resolution _current, _preferred, _fixedSize;
    private Resolution[] _sizes = [];
    public Settings Result { get; private set; }

    public SettingsForm(Settings settings, bool canUpdate = true) : base($"MonitorTeiler  v{Updates.Current}", 772, 610)
    {
        TopMost = true;
        Shown += (_, _) => { BringToFront(); Activate(); };
        Result = _initial = settings;
        _fixedSize = settings.Size;
        SuspendLayout();
        _preview = Place(new FormatPreview(), 0, 0, 280, 550);
        var footer = Place(new Panel { BackColor = _preview.BackColor }, 0, 550, 280, 60);
        _updates = Place(new Button { Text = canUpdate ? "Nach Updates suchen" : "Update nach Freigabe",
            Enabled = canUpdate, FlatStyle = FlatStyle.Flat, BackColor = _preview.BackColor,
            ForeColor = Color.White, Cursor = Cursors.Hand }, 80, 3, 181, 37);
        _updates.FlatAppearance.BorderColor = Muted;
        footer.Controls.Add(_updates);
        _updates.Click += async (_, _) => await CheckUpdatesAsync();
        var version = Caption($"v{Updates.Current}", 17, 3, 62, 37, 10, true);
        version.BackColor = _preview.BackColor;
        version.ForeColor = Color.White;
        footer.Controls.Add(version);
        Caption("Bildschirmfreigabe", 308, 18, 430, 38, 18, true);
        Caption("Monitor für Vorschau und manuellen Wechsel", 310, 68, 430, 22, 10, true);
        _monitors = Picker(95);
        Caption("Hauptauflösung nach der Freigabe", 310, 137, 430, 22, 10, true);
        _main = Picker(164);
        Place(new Panel { BackColor = Line }, 312, 212, 428, 1);
        _aspect = Choice("Nur Seitenverhältnis anpassen", 227);
        Caption("16:9 bleibt unverändert. Sonst gilt die höchste verfügbare 16:9-Auflösung des geteilten Monitors.", 334, 255, 405, 45, 9.5f);
        _fixed = Choice("Feste Auflösung", 310);
        _resolutions = Picker(342);
        _message = Caption("", 311, 377, 430, 26, 9.5f);
        _message.ForeColor = Accent;
        _auto = Place(new CheckBox { Text = "Teams-Freigaben automatisch erkennen", Checked = settings.DetectTeams,
            Font = new Font("Segoe UI Semibold", 10) }, 312, 415, 430, 26);
        Caption("Nur der vollständig geteilte Bildschirm wird angepasst.", 333, 441, 410, 23, 9.5f);
        _startup = Place(new CheckBox { Text = "Mit Windows starten", Checked = settings.StartWithWindows,
            Font = new Font("Segoe UI Semibold", 10) }, 312, 478, 430, 26);
        Caption("Bei der Anmeldung im Infobereich starten.", 333, 504, 410, 23, 9.5f);
        Place(new Panel { BackColor = Line }, 312, 538, 428, 1);
        var cancel = ActionButton("Abbrechen", 472, 554, false);
        _save = ActionButton("Speichern", 612, 554, true);
        cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = _save;
        CancelButton = cancel;
        _aspect.Checked = settings.AspectOnly;
        _fixed.Checked = !settings.AspectOnly;
        _monitors.SelectedIndexChanged += (_, _) => RefreshModes();
        _main.SelectedIndexChanged += (_, _) => RefreshPreview();
        _resolutions.SelectedIndexChanged += (_, _) => RefreshPreview();
        _resolutions.SelectionChangeCommitted += (_, _) =>
        {
            if (_resolutions.SelectedItem is Resolution size) _fixedSize = size;
        };
        _aspect.CheckedChanged += (_, _) => RefreshPreview();
        _save.Click += (_, _) =>
        {
            if (_monitors.SelectedItem is not Display monitor || !_save.Enabled) return;
            var profile = _initial.Profile(monitor) with { MainOverride = _main.SelectedItem as Resolution? };
            Result = _initial.WithProfile(monitor, profile, select: true) with {
                Size = _aspect.Checked ? _fixedSize : (Resolution)_resolutions.SelectedItem!,
                DetectTeams = _auto.Checked, AspectOnly = _aspect.Checked, StartWithWindows = _startup.Checked };
            DialogResult = DialogResult.OK;
        };
        _monitors.Items.AddRange(Displays.List());
        _monitors.SelectedItem = Displays.Resolve(settings.DisplayName, settings.DisplayId);
        if (_monitors.SelectedIndex < 0 && _monitors.Items.Count > 0) _monitors.SelectedIndex = 0;
        if (_monitors.SelectedIndex < 0) RefreshModes();
        ResumeLayout();

        RadioButton Choice(string text, int y) => Place(new RadioButton { Text = text,
            Font = new Font("Segoe UI Semibold", 11), Cursor = Cursors.Hand }, 312, y, 428, 27);
        ComboBox Picker(int y) => Place(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 11), MaxDropDownItems = 10, IntegralHeight = true,
            DropDownWidth = 460 }, 312, y, 428, 32);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_checking != null && !UpdateStarted && e.CloseReason == CloseReason.UserClosing)
        {
            _checking.Cancel();
            e.Cancel = true;
            DialogResult = DialogResult.None;
        }
        base.OnFormClosing(e);
    }

    private async Task CheckUpdatesAsync()
    {
        if (_checking != null) return;
        using var cancel = _checking = new CancellationTokenSource();
        _updates.Enabled = _save.Enabled = false;
        _updates.Text = "Suche läuft …";
        try
        {
            var release = await Updates.CheckAsync(cancel.Token);
            if (release == null)
            {
                MessageBox.Show(this, $"Version {Updates.Current} ist aktuell.", "MonitorTeiler");
                return;
            }
#if PORTABLE_RELEASE
            if (MessageBox.Show(this, $"Version {release.Version} von GitHub herunterladen und installieren?\n\n" +
                "MonitorTeiler startet danach neu. Ungespeicherte Änderungen gehen verloren.",
                "Update verfügbar", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            _updates.Text = "Update wird geladen …";
            await Updates.InstallAsync(release, cancel.Token);
            UpdateStarted = true;
            Close();
#else
            MessageBox.Show(this, $"Version {release.Version} ist verfügbar. Automatische Installation nur in der Einzeldatei-Version.", "MonitorTeiler");
#endif
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Update nicht möglich.\n{ex.Message}", "MonitorTeiler",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _checking = null;
            if (!IsDisposed && !UpdateStarted)
            {
                _updates.Text = "Nach Updates suchen";
                _updates.Enabled = true;
                RefreshPreview();
            }
        }
    }

    private void RefreshModes()
    {
        _sizes = [];
        _resolutions.Items.Clear();
        _main.Items.Clear();
        _save.Enabled = false;
        if (_monitors.SelectedItem is not Display monitor) { _message.Text = "Kein Monitor gefunden."; return; }
        try
        {
            var current = Displays.Current(monitor);
            _current = current.Size;
            _sizes = ModePicker.Resolutions(Displays.Modes(monitor), current).ToArray();
            if (_sizes.Length == 0) { _message.Text = "Keine passenden Auflösungen verfügbar."; return; }
            var native = DisplayConfig.Preferred(monitor, current.Orientation);
            _preferred = native is Resolution n && _sizes.Contains(n) ? n : _current;
            _main.Items.Add(native == _preferred ? $"Nativ – {_preferred}" : $"Aktuell – {_current}");
            foreach (var size in _sizes)
            {
                _main.Items.Add(size);
                _resolutions.Items.Add(size);
            }
            if (_initial.Profile(monitor).MainOverride is Resolution main) _main.SelectedItem = main;
            if (_main.SelectedIndex < 0) _main.SelectedIndex = 0;
            _resolutions.SelectedItem = _fixedSize;
            if (_resolutions.SelectedIndex < 0) _resolutions.SelectedIndex = 0;
            RefreshPreview();
        }
        catch (InvalidOperationException ex) { _message.Text = ex.Message; }
    }

    private void RefreshPreview()
    {
        _resolutions.Enabled = !_aspect.Checked;
        if (_sizes.Length == 0 || _resolutions.SelectedItem is not Resolution fixedSize) return;
        var size = ModePicker.ShareSize(_current, _sizes, _aspect.Checked ? null : fixedSize);
        _save.Enabled = size.HasValue && _checking == null;
        _preview.ShowFormats(_main.SelectedItem as Resolution? ?? _preferred, size);
        _message.Text = size == null ? "Keine 16:9-Auflösung verfügbar."
            : size == _current ? $"Bleibt unverändert bei {size}" : $"Bei Freigabe   {size}";
    }
}

internal sealed class ConfirmForm : AppDialog
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 100 };
    private readonly long _deadline = Environment.TickCount64 + 15_000;
    private readonly Label _countdown;
    private readonly Panel _progress;
    public bool Accepted { get; private set; }

    public ConfirmForm(Display monitor, Resolution size) : base("MonitorTeiler", 432, 222)
    {
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        Caption("Auflösung behalten?", 24, 16, 380, 36, 16, true);
        var mode = Caption(size.ToString(), 25, 55, 380, 34, 14, true);
        mode.ForeColor = Accent;
        _countdown = Caption("", 26, 93, 380, 25);
        var track = Place(new Panel { BackColor = Line }, 28, 132, 376, 4);
        _progress = new Panel { BackColor = Accent, Dock = DockStyle.Left, Width = track.Width };
        track.Controls.Add(_progress);
        var undo = ActionButton("Zurückstellen", 136, 158, false);
        var keep = ActionButton("Behalten", 276, 158, true);
        keep.Click += (_, _) => { Accepted = true; Close(); };
        undo.Click += (_, _) => Close();
        CancelButton = undo;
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
        _countdown.Text = $"Automatisch zurück in {(remaining + 999) / 1000} s";
        _progress.Width = (int)(_progress.Parent!.Width * remaining / 15_000);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
