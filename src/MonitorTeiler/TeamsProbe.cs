using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using MonitorTeiler.Core;

namespace MonitorTeiler;

internal sealed class TeamsProbe
{
    private IntPtr _sharingWindow;
    private static readonly string[] ProcessNames = ["ms-teams", "Teams", "MicrosoftTeams"];
    private static readonly Condition StopSharingButton = new AndCondition(
        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
        new PropertyCondition(AutomationElement.IsEnabledProperty, true),
        new OrCondition(new[] { "Stop sharing", "Freigabe beenden", "Teilen beenden", "Präsentation beenden" }
            .Select(name => (Condition)new PropertyCondition(AutomationElement.NameProperty, name,
                PropertyConditionFlags.IgnoreCase)).ToArray()));

    // Run only on a background thread: a busy Teams provider can block a UI Automation call.
    public ShareSignal Read()
    {
        var teams = new HashSet<uint>();
        using var self = Process.GetCurrentProcess();
        var session = self.SessionId;
        foreach (var name in ProcessNames)
        {
            foreach (var process in Process.GetProcessesByName(name))
            {
                using (process)
                {
                    try { if (process.SessionId == session) teams.Add((uint)process.Id); }
                    catch (InvalidOperationException) { }
                }
            }
        }
        if (teams.Count == 0) return ShareSignal.NotSharing;

        var windows = new List<IntPtr>();
        if (!EnumWindows((window, _) =>
            {
                GetWindowThreadProcessId(window, out var owner);
                if (teams.Contains(owner) && IsWindowVisible(window)) windows.Add(window);
                return true;
            }, IntPtr.Zero) || windows.Count == 0)
            return ShareSignal.Unknown;

        var scanned = false;
        var sharingWindowUnavailable = false;
        foreach (var window in windows.OrderByDescending(w => w == _sharingWindow))
        {
            if (IsIconic(window))
            {
                sharingWindowUnavailable |= window == _sharingWindow;
                continue;
            }
            try
            {
                var root = AutomationElement.FromHandle(window);
                if (root.FindFirst(TreeScope.Descendants, StopSharingButton) is not null)
                {
                    _sharingWindow = window;
                    return ShareSignal.Sharing;
                }
                scanned = true;
            }
            catch (Exception ex) when (ex is ElementNotAvailableException or COMException or InvalidOperationException
                or ArgumentException or UnauthorizedAccessException)
            {
                sharingWindowUnavailable |= window == _sharingWindow;
            }
        }
        return scanned && !sharingWindowUnavailable ? ShareSignal.NotSharing : ShareSignal.Unknown;
    }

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
