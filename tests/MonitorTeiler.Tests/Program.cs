using MonitorTeiler.Core;
using static MonitorTeiler.Core.ShareSignal;

var size = new Resolution(1920, 1080);
var native = new DisplayMode(new(5120, 1440), 120, 32, 0, 0);
var sameRate = native with { Size = size };
var fallback = sameRate with { Hertz = 60 };
var wrongFormat = sameRate with { Flags = 2 };
var wrongOrientation = sameRate with { Orientation = 1 };
var modes = new[] { native, wrongFormat, wrongOrientation, fallback, sameRate };
var custom = native with { Size = new(2560, 1440) };
var ultrawide = new Resolution(3440, 1440);
var qhd = new Resolution(2560, 1440);
Check("ultrawide uses highest 16:9 mode", ModePicker.ShareSize(ultrawide, [size, ultrawide, qhd], null) == qhd);
Check("16:9 stays unchanged even if higher modes exist", ModePicker.ShareSize(size, [size, qhd], null) == size);
Check("16:9 desktop stays at native QHD", ModePicker.ShareSize(qhd, [qhd, size], null) == qhd);
Check("fixed mode applies even on 16:9", ModePicker.ShareSize(qhd, [qhd, size], size) == size);
Check("no automatic fallback to wrong aspect", ModePicker.ShareSize(ultrawide, [ultrawide], null) == null);
Check("aspect labels for common modes", qhd.AspectRatio() == "16:9" && ultrawide.AspectRatio() == "≈ 21:9" &&
    new Resolution(1920, 1200).AspectRatio() == "16:10" && new Resolution(1600, 1200).AspectRatio() == "4:3");
Check("native mode even when desktop is smaller", ModePicker.MainMode(modes, sameRate, native.Size, null) == native);
Check("override takes precedence", ModePicker.MainMode([native, custom], sameRate, native.Size, custom.Size) == custom);
Check("unavailable override falls back to native", ModePicker.MainMode(modes, sameRate, native.Size, custom.Size) == native);
Check("missing preferred mode keeps desktop", ModePicker.MainMode(modes, fallback, null, null) == fallback);
Check("unsupported preferred mode keeps desktop", ModePicker.MainMode(modes, fallback, custom.Size, null) == fallback);
Check("keep original refresh rate", ModePicker.MainMode(modes, fallback, size, null) == fallback);
Check("known 16:9 dimensions", size.IsWideScreen && !native.Size.IsWideScreen);
Check("preserve refresh rate when possible", ModePicker.Pick(modes, native, size) == sameRate);
Check("fall back to supported refresh rate", ModePicker.Pick([wrongFormat, wrongOrientation, fallback], native, size) == fallback);
Check("skip unsupported or incompatible modes", ModePicker.Pick([wrongOrientation, wrongFormat], native, size) is null &&
    ModePicker.Pick(modes, native, new(2000, 1000)) is null);
Check("prefer explicit refresh over driver default", ModePicker.Pick([sameRate with { Hertz = 0 }, fallback], native, size) == fallback);
Check("deduplicate resolutions and show 16:9 first", ModePicker.Resolutions(modes, native).SequenceEqual([size, native.Size]));
Check("expected mode checks refresh and size", sameRate.Matches(sameRate) && !sameRate.Matches(fallback) && !sameRate.Matches(native));
Check("driver-default refresh can resolve to a concrete value", (sameRate with { Hertz = 0 }).Matches(fallback));

var desktop = "Sie teilen Ihren Bildschirm.";
var left = new System.Drawing.Rectangle(-2560, 0, 2560, 1440);
var right = new System.Drawing.Rectangle(0, 0, 2560, 1440);
var screens = new[] { ("right", right), ("left", left) };
Check("same size monitors are distinguished by position", SharedScreen.Match(desktop, left, screens) == "left");
Check("English desktop share", SharedScreen.Match("You're sharing your screen", right, screens) == "right");
Check("maximized window does not switch", SharedScreen.Match("Sie teilen ein Fenster", new(-2560, 0, 2560, 1392), screens) == null);
Check("full screen window does not switch", SharedScreen.Match("Sie teilen ein Fenster", right, screens) == null);
Check("stop button alone does not switch", SharedScreen.Match("Teilen beenden", right, screens) == null);
Check("partial border does not switch", SharedScreen.Match(desktop, new(-2560, 0, 2560, 1392), screens) == null);
Check("ambiguous cloned monitors do not switch", SharedScreen.Match(desktop, left, [("a", left), ("b", left)]) == null);

var replay = new ShareDetector();
var nativeBounds = new System.Drawing.Rectangle(0, 0, 3440, 1440);
var tracker = new BorderTracker();
var transitions = 0;
var tick = 0;
foreach (var bounds in new[] { nativeBounds, right, right, nativeBounds, right })
{
    var sample = tracker.Observe(123, bounds, [("primary", transitions == 0 ? nativeBounds : right)], "", false, tick += 250);
    if (replay.Observe(sample.Signal)) transitions++;
}
Check("resizing Teams border must not toggle the display repeatedly", transitions == 1 && replay.Sharing);
Check("one missing border does not end sharing", tracker.Observe(0, default, [], "", false, 1500).Signal == Unknown);
Check("replacement border continues sharing", tracker.Observe(456, right, screens, "", false, 1750).Signal == Sharing);
Check("temporary size mismatch is inconclusive", tracker.Observe(456, new(0,0,500,700), screens, "", true, 2000).Signal == Unknown);
Check("confirmed end restores", tracker.Observe(0, default, [], "", false, 2250).Signal == Unknown &&
    tracker.Observe(0, default, [], "", false, 2500).Signal == NotSharing);
Check("unambiguous border starts before toolbar collapses", SharedScreen.Match("", left, screens, false) == "left");
Check("possible fullscreen window waits for label", SharedScreen.Match("", left, screens, true) == null);
Check("explicit window never switches", SharedScreen.Match("Sie teilen ein Fenster", left, screens, false) == null);
Check("window replaces desktop", tracker.Observe(55, right, screens, desktop, true, 3000).Signal == Sharing &&
    tracker.Observe(56, right, screens, "Sie teilen ein Fenster", true, 3250).Signal == NotSharing);
var detector = new ShareDetector();
Check("unknown cannot start sharing", !detector.Observe(Unknown) && !detector.Sharing);
Check("first positive starts immediately", detector.Observe(Sharing) && detector.MayStartAutomatically);
Check("repeated positive does not restart", !detector.Observe(Sharing) && detector.Sharing);
Check("unknown keeps sharing active", !detector.Observe(Unknown) && detector.Sharing);
Check("first negative restores immediately", detector.Observe(NotSharing) && !detector.Sharing);
Check("idle does not restore twice", !detector.Observe(NotSharing));
detector.OverrideUntilIdle();
Check("manual toggle while idle allows next automatic start", detector.Observe(Sharing) && detector.MayStartAutomatically);
detector.OverrideUntilIdle();
Check("manual override survives unclear signal", !detector.Observe(Unknown) && !detector.MayStartAutomatically);
Check("manual override suppresses current session only", !detector.Observe(Sharing) && !detector.MayStartAutomatically &&
    detector.Observe(NotSharing) && detector.Observe(Sharing) && detector.MayStartAutomatically);
var payload = "release"u8.ToArray();
var digest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(payload));
var manifest = $$"""
    {"tag_name":"v0.2.0","draft":false,"prerelease":false,"assets":[
        {"name":"MonitorTeiler.exe","size":7,"digest":"sha256:{{digest}}",
         "browser_download_url":"https://github.com/CodingEmil/monitor-teiler/releases/download/v0.2.0/MonitorTeiler.exe"}
    ]}
    """;
var previous = new Version(0, 1, 0);
var release = Release.Parse(manifest, previous)!;
Check("update recognizes newer stable release", release.Version == new Version(0, 2, 0));
Check("same release skipped", Release.Parse(manifest, release.Version) == null);
Check("no downgrade", Release.Parse(manifest, new Version(1, 0, 0)) == null);
Check("prerelease ignored", Release.Parse(manifest.Replace("false", "true"), previous) == null);
Check("numeric version comparison", Release.Parse(manifest.Replace("v0.2.0", "v0.10.0"), release.Version) != null);
foreach (var value in new[] { "github.com", "sha256:", "v0.2.0", "MonitorTeiler.exe" })
{
    try { Release.Parse(manifest.Replace(value, "bad"), previous); throw new Exception($"Accepted invalid {value}"); }
    catch (InvalidDataException) { Check($"reject invalid {value}", true); }
}
await release.VerifyAsync(new MemoryStream(payload), default);
Check("correct download accepted", true);
foreach (var bytes in new[] { "changed"u8.ToArray(), "short"u8.ToArray() })
{
    try { await release.VerifyAsync(new MemoryStream(bytes), default); throw new Exception("Invalid download accepted"); }
    catch (InvalidDataException) { Check($"reject corrupted download of length {bytes.Length}", true); }
}

static void Check(string name, bool pass)
{
    if (!pass) throw new Exception($"FAIL: {name}");
    Console.WriteLine($"PASS: {name}");
}
