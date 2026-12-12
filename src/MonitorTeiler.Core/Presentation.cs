namespace MonitorTeiler.Core;

public readonly record struct Resolution(int Width, int Height)
{
    public bool IsWideScreen => (long)Width * 9 == (long)Height * 16;
    public override string ToString() => $"{Width} × {Height}";
}

public readonly record struct DisplayMode(Resolution Size, int Hertz, int Bits, int Flags, int Orientation)
{
    public bool Matches(DisplayMode current) => Size == current.Size &&
        (Hertz <= 1 || Hertz == current.Hertz) && Bits == current.Bits &&
        Flags == current.Flags && Orientation == current.Orientation;
}

public static class ModePicker
{
    public static IEnumerable<Resolution> Resolutions(IEnumerable<DisplayMode> modes, DisplayMode current) =>
        modes.Where(mode => Compatible(mode, current)).Select(mode => mode.Size).Distinct()
            .OrderByDescending(size => size.IsWideScreen).ThenByDescending(size => size.Width)
            .ThenByDescending(size => size.Height);

    public static DisplayMode? Pick(IEnumerable<DisplayMode> modes, DisplayMode current, Resolution size) =>
        modes.Where(mode => mode.Size == size && Compatible(mode, current))
            .OrderBy(mode => mode.Hertz <= 1 ? int.MaxValue : Math.Abs(mode.Hertz - (current.Hertz <= 1 ? 60 : current.Hertz)))
            .ThenByDescending(mode => mode.Hertz)
            .Select(mode => (DisplayMode?)mode).FirstOrDefault();

    private static bool Compatible(DisplayMode mode, DisplayMode current) => mode.Orientation == current.Orientation &&
        mode.Size.Width >= 640 && mode.Size.Height >= 480 && mode.Bits == current.Bits && mode.Flags == current.Flags;
}

public enum ShareSignal { Unknown, NotSharing, Sharing }

// Debounce noisy UI observations. Unknown or stale observations never count towards either edge.
public sealed class ShareDetector
{
    private const long StartDelay = 1_500;
    private const long EndDelay = 12_000;
    private const long MaxGap = 6_000;
    private ShareSignal _candidate;
    private long _since;
    private long? _last;
    private bool _manualOverride;

    public bool Sharing { get; private set; }
    public bool MayStartAutomatically => Sharing && !_manualOverride;

    public void OverrideUntilIdle() => _manualOverride |= Sharing || _candidate == ShareSignal.Sharing;

    public bool Observe(ShareSignal signal, long now)
    {
        if (_last is not long last || now - last > MaxGap || now < last || signal != _candidate)
        {
            _candidate = signal;
            _since = now;
        }
        _last = now;

        if (signal == ShareSignal.Unknown || now - _since < (signal == ShareSignal.Sharing ? StartDelay : EndDelay))
            return false;

        var wasSharing = Sharing;
        Sharing = signal == ShareSignal.Sharing;
        if (!Sharing)
            _manualOverride = false;
        return Sharing != wasSharing;
    }
}
