namespace MonitorTeiler.Core;

public readonly record struct Resolution(int Width, int Height)
{
    public bool IsWideScreen => (long)Width * 9 == (long)Height * 16;
    public string AspectRatio()
    {
        if (Width <= 0 || Height <= 0) return "–";
        int a = Width, b = Height;
        while (b != 0) (a, b) = (b, a % b);
        var reduced = (Width / a, Height / a);
        return reduced switch
        {
            (8, 5) => "16:10",
            (7, 3) => "21:9",
            (43, 18) or (64, 27) => "≈ 21:9",
            _ when Math.Abs((double)Width / Height - 16d / 9) is > 0 and < 0.003 => "≈ 16:9",
            _ => $"{reduced.Item1}:{reduced.Item2}"
        };
    }

    public override string ToString() => $"{Width} × {Height}  ({AspectRatio()})";
}

public readonly record struct DisplayMode(Resolution Size, int Hertz, int Bits, int Flags, int Orientation)
{
    public bool Matches(DisplayMode current) => Size == current.Size &&
        (Hertz <= 1 || Hertz == current.Hertz) && Bits == current.Bits &&
        Flags == current.Flags && Orientation == current.Orientation;
}

public static class ModePicker
{
    public static Resolution? ShareSize(Resolution current, IEnumerable<Resolution> sizes, Resolution? fixedSize)
    {
        if (fixedSize is Resolution requested) return requested;
        if (current.IsWideScreen) return current;
        return sizes.Where(s => s.IsWideScreen).OrderByDescending(s => s.Width)
            .Select(s => (Resolution?)s).FirstOrDefault();
    }

    public static DisplayMode MainMode(IEnumerable<DisplayMode> modes, DisplayMode current,
        Resolution? preferred, Resolution? mainOverride)
    {
        foreach (var size in new[] { mainOverride, preferred })
        {
            if (size is not Resolution requested) continue;
            if (requested == current.Size) return current;
            if (Pick(modes, current, requested) is { } mode) return mode;
        }
        return current;
    }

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

public sealed class ShareDetector
{
    private bool _manualOverride;

    public bool Sharing { get; private set; }
    public bool MayStartAutomatically => Sharing && !_manualOverride;

    public void OverrideUntilIdle() => _manualOverride |= Sharing;

    public bool Observe(ShareSignal signal)
    {
        if (signal == ShareSignal.Unknown) return false;
        var wasSharing = Sharing;
        Sharing = signal == ShareSignal.Sharing;
        if (!Sharing)
            _manualOverride = false;
        return Sharing != wasSharing;
    }
}
