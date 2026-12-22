using System.Runtime.InteropServices;

namespace AspectShift;

/// <summary>
/// Resolution switching via EnumDisplaySettings / ChangeDisplaySettingsEx - the same
/// mechanism as the PowerShell DisplaySettings module (Set-DisplayResolution).
/// Shared by the CLI and the tray app.
/// </summary>
public static class Display
{
    /// <summary>Cycle order: native first, then each supported configured resolution.</summary>
    public static List<(int W, int H)> GetCycle(string display, IEnumerable<(int W, int H)> configured)
    {
        var native = GetNativeResolution(display);
        var supported = GetSupportedModes(display).Select(m => (m.W, m.H)).ToHashSet();
        var cycle = new List<(int W, int H)> { native };

        var extras = configured
            .Where(t => t != native && supported.Contains(t))
            .Distinct()
            .OrderByDescending(t => (long)t.W * t.H)
            .ThenByDescending(t => t.W);

        cycle.AddRange(extras);
        return cycle;
    }

    /// <summary>Next resolution in the cycle (native if current isn't in the cycle).</summary>
    public static (int W, int H) GetNext(string display, IEnumerable<(int W, int H)> configured)
    {
        var cur = GetCurrent(display);
        var cycle = GetCycle(display, configured);
        int idx = cycle.IndexOf((cur.W, cur.H));
        return idx < 0 ? cycle[0] : cycle[(idx + 1) % cycle.Count];
    }

    public static List<(int W, int H, int MaxHz)> GetDistinctSupportedResolutions(string display) =>
        GetSupportedModes(display)
            .GroupBy(m => (m.W, m.H))
            .Select(g => (g.Key.W, g.Key.H, MaxHz: g.Max(m => m.Hz)))
            .OrderByDescending(m => (long)m.W * m.H)
            .ThenByDescending(m => m.W)
            .ToList();

    public static string FormatAspectRatio(int w, int h)
    {
        int a = w, b = h;
        while (b != 0) (a, b) = (b, a % b);
        return a > 0 ? $"{w / a}:{h / a}" : "";
    }

    /// <summary>Applies a resolution. Returns null on success, otherwise an error message.</summary>
    public static string? Apply(string display, int width, int height)
    {
        var dm = NewDevMode();
        if (!EnumDisplaySettings(display, ENUM_CURRENT_SETTINGS, ref dm))
            return $"Could not read current settings for {display}.";

        int hz = GetSupportedModes(display)
            .Where(m => m.W == width && m.H == height)
            .Select(m => m.Hz)
            .DefaultIfEmpty(0)
            .Max();
        if (hz == 0)
            return $"{width}x{height} is not a supported mode on {display}.";

        dm.dmPelsWidth = (uint)width;
        dm.dmPelsHeight = (uint)height;
        dm.dmDisplayFrequency = (uint)hz;
        dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY;

        int test = ChangeDisplaySettingsEx(display, ref dm, IntPtr.Zero, CDS_TEST, IntPtr.Zero);
        if (test != DISP_CHANGE_SUCCESSFUL)
        {
            // Retry without forcing a refresh rate; let the driver pick its default timing.
            dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT;
            test = ChangeDisplaySettingsEx(display, ref dm, IntPtr.Zero, CDS_TEST, IntPtr.Zero);
            if (test != DISP_CHANGE_SUCCESSFUL)
                return $"Mode test failed for {width}x{height}: {Describe(test)}";
        }

        int result = ChangeDisplaySettingsEx(display, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero);
        return result == DISP_CHANGE_SUCCESSFUL ? null : $"Failed to apply {width}x{height}: {Describe(result)}";
    }

    public static (int W, int H, int Hz) GetCurrent(string display)
    {
        var dm = NewDevMode();
        if (!EnumDisplaySettings(display, ENUM_CURRENT_SETTINGS, ref dm))
            throw new InvalidOperationException($"Could not read current settings for {display}.");
        return ((int)dm.dmPelsWidth, (int)dm.dmPelsHeight, (int)dm.dmDisplayFrequency);
    }

    /// <summary>Native = largest supported resolution (what Windows marks "Recommended").</summary>
    public static (int W, int H) GetNativeResolution(string display)
    {
        var best = GetSupportedModes(display)
            .OrderByDescending(m => (long)m.W * m.H)
            .ThenByDescending(m => m.W)
            .FirstOrDefault();
        if (best.W == 0) throw new InvalidOperationException($"No modes reported for {display}.");
        return (best.W, best.H);
    }

    public static List<(int W, int H, int Hz)> GetSupportedModes(string display)
    {
        var modes = new List<(int, int, int)>();
        var dm = NewDevMode();
        for (int i = 0; EnumDisplaySettings(display, i, ref dm); i++)
        {
            if (dm.dmPelsWidth > 0 && dm.dmPelsHeight > 0 && dm.dmBitsPerPel >= 24)
                modes.Add(((int)dm.dmPelsWidth, (int)dm.dmPelsHeight, (int)dm.dmDisplayFrequency));
            dm = NewDevMode();
        }
        return modes;
    }

    public static string GetPrimaryDisplayName()
    {
        var primary = GetDisplays().FirstOrDefault(d => d.Primary);
        if (primary.Name is null) throw new InvalidOperationException("No primary display found.");
        return primary.Name;
    }

    public static List<(string Name, string Monitor, bool Primary)> GetDisplays()
    {
        var list = new List<(string, string, bool)>();
        var dd = NewDisplayDevice();
        for (uint i = 0; EnumDisplayDevices(null, i, ref dd, 0); i++)
        {
            if ((dd.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0)
            {
                var mon = NewDisplayDevice();
                string monitor = EnumDisplayDevices(dd.DeviceName, 0, ref mon, 0) ? mon.DeviceString : "";
                list.Add((dd.DeviceName, monitor, (dd.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0));
            }
            dd = NewDisplayDevice();
        }
        return list;
    }

    private static string Describe(int code) => code switch
    {
        DISP_CHANGE_RESTART => "restart required",
        DISP_CHANGE_FAILED => "driver failed the change",
        DISP_CHANGE_BADMODE => "mode not supported",
        DISP_CHANGE_NOTUPDATED => "could not write to registry",
        DISP_CHANGE_BADFLAGS => "bad flags",
        DISP_CHANGE_BADPARAM => "bad parameter",
        _ => $"error code {code}"
    };

    private static DEVMODE NewDevMode() => new() { dmSize = (ushort)Marshal.SizeOf<DEVMODE>() };
    private static DISPLAY_DEVICE NewDisplayDevice() => new() { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };

    // ---------- Win32 ----------

    private const int ENUM_CURRENT_SETTINGS = -1;
    private const uint DM_PELSWIDTH = 0x00080000;
    private const uint DM_PELSHEIGHT = 0x00100000;
    private const uint DM_DISPLAYFREQUENCY = 0x00400000;
    private const uint CDS_UPDATEREGISTRY = 0x00000001;
    private const uint CDS_TEST = 0x00000002;
    private const int DISP_CHANGE_SUCCESSFUL = 0;
    private const int DISP_CHANGE_RESTART = 1;
    private const int DISP_CHANGE_FAILED = -1;
    private const int DISP_CHANGE_BADMODE = -2;
    private const int DISP_CHANGE_NOTUPDATED = -3;
    private const int DISP_CHANGE_BADFLAGS = -4;
    private const int DISP_CHANGE_BADPARAM = -5;
    private const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x1;
    private const int DISPLAY_DEVICE_PRIMARY_DEVICE = 0x4;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public ushort dmSpecVersion;
        public ushort dmDriverVersion;
        public ushort dmSize;
        public ushort dmDriverExtra;
        public uint dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public uint dmDisplayOrientation;
        public uint dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public ushort dmLogPixels;
        public uint dmBitsPerPel;
        public uint dmPelsWidth;
        public uint dmPelsHeight;
        public uint dmDisplayFlags;
        public uint dmDisplayFrequency;
        public uint dmICMMethod;
        public uint dmICMIntent;
        public uint dmMediaType;
        public uint dmDitherType;
        public uint dmReserved1;
        public uint dmReserved2;
        public uint dmPanningWidth;
        public uint dmPanningHeight;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string? deviceName, int modeNum, ref DEVMODE devMode);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsEx(string? deviceName, ref DEVMODE devMode, IntPtr hwnd, uint flags, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string? device, uint devNum, ref DISPLAY_DEVICE displayDevice, uint flags);
}
