using System.Runtime.InteropServices;
using MonitorTeiler.Core;

namespace MonitorTeiler;

internal static class DisplayConfig
{
    // Match the GDI source to its physical target. Cloned displays may disagree.
    public static Resolution? Preferred(Display display, int orientation)
    {
        const uint ActivePaths = 2;
        if (GetDisplayConfigBufferSizes(ActivePaths, out var count, out var modeCount) != 0) return null;
        var paths = new PathInfo[count];
        if (QueryDisplayConfig(ActivePaths, ref count, paths, ref modeCount, new ModeInfo[modeCount], IntPtr.Zero) != 0)
            return null;

        Resolution? result = null;
        for (int i = 0; i < count; i++)
        {
            var path = paths[i];
            var source = new SourceName { Header = new(1, Marshal.SizeOf<SourceName>(), path.Source) };
            if (DisplayConfigGetDeviceInfo(ref source) != 0 ||
                !string.Equals(source.Name, display.Name, StringComparison.OrdinalIgnoreCase)) continue;
            var target = new PreferredMode { Header = new(3, Marshal.SizeOf<PreferredMode>(), path.Target) };
            if (DisplayConfigGetDeviceInfo(ref target) != 0 || target.Width <= 0 || target.Height <= 0) return null;
            var size = orientation is 1 or 3 ? new Resolution(target.Height, target.Width) : new Resolution(target.Width, target.Height);
            if (result != null && result != size) return null;
            result = size;
        }
        return result;
    }

    // Only the identifiers and dimensions of the Win32 DISPLAYCONFIG structures are needed.
    [StructLayout(LayoutKind.Sequential)]
    private struct Endpoint { public uint AdapterLow, AdapterHigh, Id; }

    [StructLayout(LayoutKind.Explicit, Size = 72)]
    private struct PathInfo
    {
        [FieldOffset(0)] public Endpoint Source;
        [FieldOffset(20)] public Endpoint Target;
    }

    [StructLayout(LayoutKind.Sequential, Size = 64)]
    private struct ModeInfo { }

    [StructLayout(LayoutKind.Sequential)]
    private struct Header(int type, int size, Endpoint endpoint)
    {
        public int Type = type, Size = size;
        public Endpoint Endpoint = endpoint;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SourceName
    {
        public Header Header;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
    }

    [StructLayout(LayoutKind.Sequential, Size = 80)]
    private struct PreferredMode
    {
        public Header Header;
        public int Width, Height;
    }

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(uint flags, ref uint count, [Out] PathInfo[] paths,
        ref uint modeCount, [Out] ModeInfo[] modes, IntPtr topology);
    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref SourceName source);
    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref PreferredMode target);
}
