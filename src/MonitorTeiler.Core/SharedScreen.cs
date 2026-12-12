using System.Drawing;

namespace MonitorTeiler.Core;

public static class SharedScreen
{
    public static bool IsDesktopLabel(string text) => text.Trim().TrimEnd('.').ToLowerInvariant() is
        "sie teilen ihren bildschirm" or "you are sharing your screen" or "you're sharing your screen";

    public static string? Match(string label, Rectangle border, IEnumerable<(string Name, Rectangle Bounds)> screens,
        bool windowCouldMatch = true)
    {
        if (border.Width <= 0 || border.Height <= 0) return null;
        if (!IsDesktopLabel(label) && (windowCouldMatch || label.Length != 0)) return null;
        var matches = screens.Where(s => s.Bounds == border).Take(2).ToArray();
        return matches.Length == 1 ? matches[0].Name : null;
    }
}

public readonly record struct ShareObservation(ShareSignal Signal, string? Monitor = null);

public sealed class BorderTracker
{
    private nint _handle;
    private Rectangle _initialBounds;
    private string? _monitor;
    private long? _missingSince;

    public bool Active => _monitor != null;

    public ShareObservation Observe(nint handle, Rectangle bounds, (string Name, Rectangle Bounds)[] screens,
        string label, bool windowCouldMatch, long now)
    {
        if (handle == 0)
        {
            // A display change may briefly hide or replace the border.
            if (Active && now - (_missingSince ??= now) < 200) return new(ShareSignal.Unknown);
            return End();
        }
        _missingSince = null;
        if (label.Length != 0 && !SharedScreen.IsDesktopLabel(label)) return End();
        if (Active && handle == _handle && screens.Any(s => s.Name == _monitor &&
            (s.Bounds == bounds || _initialBounds == bounds)))
            return new(ShareSignal.Sharing, _monitor);

        var match = SharedScreen.Match(label, bounds, screens, windowCouldMatch);
        if (match == null)
        {
            // Neither intermediate geometry nor an unavailable toolbar proves the share ended.
            return new(ShareSignal.Unknown);
        }
        _handle = handle;
        _monitor = match;
        _initialBounds = bounds;
        return new(ShareSignal.Sharing, match);
    }

    private ShareObservation End()
    {
        _monitor = null;
        _handle = 0;
        _missingSince = null;
        return new(ShareSignal.NotSharing);
    }
}
