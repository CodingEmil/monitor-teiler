using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using MonitorTeiler.Core;

namespace MonitorTeiler;


internal sealed class TeamsProbe
{
    private static readonly string[] ProcessNames = ["ms-teams", "Teams", "MicrosoftTeams"];
    private static readonly Condition Buttons = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
    private readonly BorderTracker _tracker = new();
    public ShareObservation Read()
    {
        var teams = new HashSet<uint>();
        using var self = Process.GetCurrentProcess();
        var session = self.SessionId;
        foreach (var name in ProcessNames)
        foreach (var process in Process.GetProcessesByName(name))
        {
            using (process)
            {
                try { if (process.SessionId == session) teams.Add((uint)process.Id); }
                catch (InvalidOperationException) { }
            }
        }

        var borders = new List<IntPtr>();
        var views = new List<IntPtr>();
        var windows = new List<IntPtr>();
        var className = new StringBuilder(128);
        if (teams.Count > 0 && !EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out var owner);
            if (!IsWindowVisible(window) || IsIconic(window)) return true;
            windows.Add(window);
            if (!teams.Contains(owner)) return true;
            if (GetClassName(window, className, className.Capacity) == 0) return true;
            switch (className.ToString())
            {
                case "ScreenBorderWindow": borders.Add(window); break;
                case "TeamsWebView": views.Add(window); break;
            }
            return true;
        }, IntPtr.Zero)) return new(ShareSignal.Unknown);

        var now = Environment.TickCount64;
        if (borders.Count == 0) return _tracker.Observe(0, default, [], "", false, now);
        if (borders.Count != 1) return new(ShareSignal.Unknown);

        var border = borders[0];
        if (!GetWindowRect(border, out var rect)) return new(ShareSignal.Unknown);
        var bounds = rect.Bounds;
        var screens = Screen.AllScreens.Select(s => (Name: s.DeviceName, s.Bounds)).ToArray();
        var exact = screens.Count(s => s.Bounds == bounds) == 1;
        var ambiguous = !exact || windows.Any(w => w != border && CouldFillScreen(w, bounds));
        string label = "";
        if (ambiguous && (exact || _tracker.Active))
        {
            foreach (var view in views)
            {
                if (!GetWindowRect(view, out var area) || area.Bounds.Height > 300) continue;
                var buttons = AutomationElement.FromHandle(view).FindAll(TreeScope.Descendants, Buttons);
                foreach (AutomationElement button in buttons)
                {
                    var text = button.Current.Name;
                    if (text.Trim().TrimEnd('.').ToLowerInvariant() is "sie teilen ein fenster" or
                        "you are sharing a window" or "you're sharing a window" || SharedScreen.IsDesktopLabel(text))
                    {
                        label = text;
                        break;
                    }
                }
                if (label.Length != 0) break;
            }
        }
        if (!IsWindowVisible(border)) return new(ShareSignal.Unknown);
        return _tracker.Observe(border, bounds, screens, label, ambiguous, now);
    }

    // A borderless application can cover exactly the same rectangle as a monitor.
    // In that case wait for the explicit share type instead of guessing.
    private static bool CouldFillScreen(IntPtr window, Rectangle screen)
    {
        const int ExtendedFrameBounds = 9, Cloaked = 14;
        if (!GetWindowRect(window, out var rect)) return true;
        if (!rect.Bounds.Contains(screen) && rect.Bounds != screen) return false;
        if (DwmGetWindowAttribute(window, Cloaked, out int hidden, sizeof(int)) == 0 && hidden != 0) return false;
        var name = new StringBuilder(128);
        GetClassName(window, name, name.Capacity);
        if (name.ToString() is "Progman" or "WorkerW") return false;
        return rect.Bounds == screen || DwmGetWindowAttribute(window, ExtendedFrameBounds, out Rect frame, 16) != 0
            || frame.Bounds == screen;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect value, int size);
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
        public readonly Rectangle Bounds => Rectangle.FromLTRB(Left, Top, Right, Bottom);
    }
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
    private delegate bool WindowCallback(IntPtr window, IntPtr param);
    [DllImport("user32.dll")]
    private static extern bool EnumWindows(WindowCallback callback, IntPtr param);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr window);
}
