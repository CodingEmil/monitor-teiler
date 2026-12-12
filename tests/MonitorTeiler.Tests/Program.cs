using MonitorTeiler.Core;
using static MonitorTeiler.Core.ShareSignal;

var size = new Resolution(1920, 1080);
var native = new DisplayMode(new(5120, 1440), 120, 32, 0, 0);
var sameRate = native with { Size = size };
var fallback = sameRate with { Hertz = 60 };
var wrongFormat = sameRate with { Flags = 2 };
var wrongOrientation = sameRate with { Orientation = 1 };
var modes = new[] { native, wrongFormat, wrongOrientation, fallback, sameRate };
Check("known 16:9 dimensions", size.IsWideScreen && !native.Size.IsWideScreen);
Check("preserve refresh rate when possible", ModePicker.Pick(modes, native, size) == sameRate);
Check("fall back to supported refresh rate", ModePicker.Pick([wrongFormat, wrongOrientation, fallback], native, size) == fallback);
Check("skip unsupported or incompatible modes", ModePicker.Pick([wrongOrientation, wrongFormat], native, size) is null &&
    ModePicker.Pick(modes, native, new(2000, 1000)) is null);
Check("prefer explicit refresh over driver default", ModePicker.Pick([sameRate with { Hertz = 0 }, fallback], native, size) == fallback);
Check("deduplicate resolutions and show 16:9 first", ModePicker.Resolutions(modes, native).SequenceEqual([size, native.Size]));
Check("expected mode checks refresh and size", sameRate.Matches(sameRate) && !sameRate.Matches(fallback) && !sameRate.Matches(native));
Check("driver-default refresh can resolve to a concrete value", (sameRate with { Hertz = 0 }).Matches(fallback));

var detector = new ShareDetector();
Check("one positive is not enough", !detector.Observe(Sharing, 0) && !detector.Sharing);
Check("transient positive ignored", !detector.Observe(NotSharing, 2000) && !detector.Observe(Sharing, 4000));
Check("stable start", detector.Observe(Sharing, 6000) && detector.MayStartAutomatically);
for (long now = 8000; now < 20000; now += 2000)
    Check("brief missing UI does not end sharing", !detector.Observe(NotSharing, now) && detector.Sharing, quiet: true);
Check("unknown resets evidence for end", !detector.Observe(Unknown, 20000) && !detector.Observe(NotSharing, 22000) && detector.Sharing);
Check("stale observations cannot end a session", !detector.Observe(NotSharing, 40000) && detector.Sharing);
for (long now = 42000; now < 52000; now += 2000) detector.Observe(NotSharing, now);
Check("stable end restores", detector.Observe(NotSharing, 52000) && !detector.Sharing);

Check("manual toggle while idle allows next automatic start", TestOverride(overrideWhileSharing: false));
Check("manual override suppresses current session only", TestOverride(overrideWhileSharing: true));

static bool TestOverride(bool overrideWhileSharing)
{
    var detector = new ShareDetector();
    if (!overrideWhileSharing) detector.OverrideUntilIdle();
    detector.Observe(Sharing, 0);
    if (overrideWhileSharing) detector.OverrideUntilIdle();
    if (!detector.Observe(Sharing, 2000) || detector.MayStartAutomatically == overrideWhileSharing) return false;
    for (long now = 4000; now <= 16000; now += 2000) detector.Observe(NotSharing, now);
    return !detector.Sharing && !detector.Observe(Sharing, 18000) &&
        detector.Observe(Sharing, 20000) && detector.MayStartAutomatically;
}

static void Check(string name, bool pass, bool quiet = false)
{
    if (!pass) throw new Exception($"FAIL: {name}");
    if (!quiet) Console.WriteLine($"PASS: {name}");
}
