using System.ComponentModel;
using System.Runtime.InteropServices;
using MonitorTeiler.Core;

namespace MonitorTeiler;

internal sealed record Display(string Name, string Id, string Label, bool Primary)
{
    public override string ToString() => Primary ? $"{Label} (Hauptbildschirm)" : Label;
}

internal static class Displays
{
    public static Display[] List() => Screen.AllScreens.Select(screen =>
    {
        var name = screen.DeviceName;
        // The interface path is tied to the monitor/connection, unlike the volatile DISPLAY number.
        var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
        var found = EnumDisplayDevices(name, 0, ref device, 1);
        var id = found ? device.Id : "";
        var label = found && !string.IsNullOrWhiteSpace(device.Label) ? device.Label : "Monitor";
        return new Display(name, id, $"{label} · {name.Replace(@"\\.\DISPLAY", "Bildschirm ")}", screen.Primary);
    }).ToArray();

    public static Display? Resolve(string name, string id)
    {
        var displays = List();
        if (string.IsNullOrEmpty(name)) return displays.FirstOrDefault(d => d.Primary) ?? displays.FirstOrDefault();
        if (string.IsNullOrEmpty(id)) return displays.FirstOrDefault(d => d.Name == name && string.IsNullOrEmpty(d.Id));
        var matches = displays.Where(d => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase)).ToArray();
        return matches.Length == 1 ? matches[0] : matches.FirstOrDefault(d => d.Name == name);
    }

    public static DisplayMode Current(Display display) => TryGetMode(display, -1, out var mode)
        ? ReadMode(mode) : throw new InvalidOperationException("Windows konnte die aktuelle Auflösung nicht lesen.");

    public static DisplayMode[] Modes(Display display)
    {
        var modes = new List<DisplayMode>();
        for (int i = 0; TryGetMode(display, i, out var mode); i++) modes.Add(ReadMode(mode));
        return modes.Distinct().ToArray();
    }

    private static DisplayMode ReadMode(DevMode mode) =>
        new(new(mode.Width, mode.Height), mode.Frequency, mode.BitsPerPixel, mode.DisplayFlags, mode.Orientation);

    private static bool TryGetMode(Display display, int index, out DevMode mode)
    {
        mode = new DevMode { Size = (short)Marshal.SizeOf<DevMode>() };
        return EnumDisplaySettings(display.Name, index, ref mode);
    }

    public static void Set(Display display, DisplayMode target)
    {
        const int Bits = 0x00040000, Width = 0x00080000, Height = 0x00100000;
        const int Flags = 0x00200000, Frequency = 0x00400000;
        const int Test = 2;
        if (!TryGetMode(display, -1, out var mode) || mode.Orientation != target.Orientation)
            throw new InvalidOperationException("Der Monitor ist nicht verfügbar oder wurde gedreht.");

        // Deliberately omit position, orientation and scaling and never update the registry.
        mode.Fields = Width | Height | Bits | Flags | (target.Hertz > 1 ? Frequency : 0);
        mode.Width = target.Size.Width;
        mode.Height = target.Size.Height;
        mode.BitsPerPixel = target.Bits;
        mode.DisplayFlags = target.Flags;
        mode.Frequency = target.Hertz;
        Check(ChangeDisplaySettingsEx(display.Name, ref mode, IntPtr.Zero, Test, IntPtr.Zero));
        Check(ChangeDisplaySettingsEx(display.Name, ref mode, IntPtr.Zero, 0, IntPtr.Zero));
    }

    private static void Check(int status)
    {
        if (status != 0)
            throw new Win32Exception($"Windows hat den Auflösungswechsel abgelehnt (Code {status}).");
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        public short SpecVersion, DriverVersion, Size, DriverExtra;
        public int Fields;
        // Display arm of the DEVMODE union, 16 bytes.
        public int PositionX, PositionY, Orientation, FixedOutput;
        public short Color, Duplex, YResolution, TTOption, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
        public short LogPixels;
        public int BitsPerPixel, Width, Height, DisplayFlags, Frequency, ICMMethod, ICMIntent,
            MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Label;
        public uint StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [DllImport("user32.dll", EntryPoint = "EnumDisplayDevicesW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevices(string name, uint index, ref DisplayDevice device, uint flags);

    [DllImport("user32.dll", EntryPoint = "EnumDisplaySettingsW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplaySettings(string name, int index, ref DevMode mode);

    [DllImport("user32.dll", EntryPoint = "ChangeDisplaySettingsExW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int ChangeDisplaySettingsEx(string name, ref DevMode mode, IntPtr hwnd, int flags, IntPtr param);
}
