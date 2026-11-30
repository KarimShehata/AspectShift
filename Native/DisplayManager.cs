using System.Runtime.InteropServices;
using System.Windows;
using AspectShift.Models;

namespace AspectShift.Native;

public class DisplayChangeResult
{
    public bool Success { get; set; }
    public int StatusCode { get; set; }
    public string? ErrorMessage { get; set; }
    public int AppliedWidth { get; set; }
    public int AppliedHeight { get; set; }
    public int AppliedRefreshRate { get; set; }

    public static DisplayChangeResult Succeeded(int width, int height, int refreshRate) => new()
    {
        Success = true,
        StatusCode = User32.DISP_CHANGE_SUCCESSFUL,
        AppliedWidth = width,
        AppliedHeight = height,
        AppliedRefreshRate = refreshRate
    };

    public static DisplayChangeResult Failed(int code, string message) => new()
    {
        Success = false,
        StatusCode = code,
        ErrorMessage = message
    };
}

public static class DisplayManager
{
    /// <summary>
    /// Enumerate all currently attached displays and their active monitors.
    /// </summary>
    public static List<DisplayInfo> GetAllDisplays()
    {
        var displays = new List<DisplayInfo>();
        uint devNum = 0;

        var displayDevice = new User32.DISPLAY_DEVICE();
        displayDevice.cb = (uint)Marshal.SizeOf<User32.DISPLAY_DEVICE>();

        while (User32.EnumDisplayDevices(null, devNum, ref displayDevice, 0))
        {
            // Only care about active adapters attached to desktop
            bool isAttached = (displayDevice.StateFlags & User32.DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0;
            bool isMirroring = (displayDevice.StateFlags & User32.DISPLAY_DEVICE_MIRRORING_DRIVER) != 0;

            if (isAttached && !isMirroring)
            {
                var info = new DisplayInfo
                {
                    DeviceName = displayDevice.DeviceName,
                    AdapterName = displayDevice.DeviceString,
                    IsPrimary = (displayDevice.StateFlags & User32.DISPLAY_DEVICE_PRIMARY_DEVICE) != 0
                };

                // Enumerate monitor device attached to this adapter
                var monitorDevice = new User32.DISPLAY_DEVICE();
                monitorDevice.cb = (uint)Marshal.SizeOf<User32.DISPLAY_DEVICE>();

                if (User32.EnumDisplayDevices(displayDevice.DeviceName, 0, ref monitorDevice, 0))
                {
                    info.MonitorName = monitorDevice.DeviceString;
                }

                // Query current resolution and refresh rate
                var devMode = CreateDevMode();
                if (User32.EnumDisplaySettingsEx(info.DeviceName, User32.ENUM_CURRENT_SETTINGS, ref devMode, 0))
                {
                    info.CurrentWidth = (int)devMode.dmPelsWidth;
                    info.CurrentHeight = (int)devMode.dmPelsHeight;
                    info.CurrentRefreshRate = (int)devMode.dmDisplayFrequency;
                }

                // Query supported modes
                info.SupportedModes = GetSupportedModes(info.DeviceName);

                displays.Add(info);
            }

            devNum++;
            displayDevice = new User32.DISPLAY_DEVICE();
            displayDevice.cb = (uint)Marshal.SizeOf<User32.DISPLAY_DEVICE>();
        }

        return displays;
    }

    /// <summary>
    /// Resolves target display device by name or returns the primary display.
    /// </summary>
    public static DisplayInfo? GetTargetDisplay(string? targetDisplaySetting)
    {
        var all = GetAllDisplays();
        if (all.Count == 0) return null;

        if (string.IsNullOrWhiteSpace(targetDisplaySetting) ||
            targetDisplaySetting.Equals("primary", StringComparison.OrdinalIgnoreCase))
        {
            var primary = all.FirstOrDefault(d => d.IsPrimary);
            return primary ?? all.First();
        }

        var match = all.FirstOrDefault(d => d.DeviceName.Equals(targetDisplaySetting, StringComparison.OrdinalIgnoreCase));
        if (match != null) return match;

        // Fallback to primary if specified device name is detached/disconnected
        return all.FirstOrDefault(d => d.IsPrimary) ?? all.First();
    }

    /// <summary>
    /// Computes the usable work area (excluding taskbar) for the specified display device in physical screen pixels.
    /// </summary>
    public static Rect GetDisplayWorkArea(string deviceName)
    {
        var dm = CreateDevMode();
        if (User32.EnumDisplaySettingsEx(deviceName, User32.ENUM_CURRENT_SETTINGS, ref dm, 0))
        {
            var pt = new User32.POINTL { x = dm.dmPosition.x + 20, y = dm.dmPosition.y + 20 };
            IntPtr hMonitor = User32.MonitorFromPoint(pt, User32.MONITOR_DEFAULTTONEAREST);
            if (hMonitor != IntPtr.Zero)
            {
                var mi = new User32.MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf<User32.MONITORINFOEX>();
                if (User32.GetMonitorInfo(hMonitor, ref mi))
                {
                    return new Rect(
                        mi.rcWork.Left,
                        mi.rcWork.Top,
                        Math.Max(100, mi.rcWork.Right - mi.rcWork.Left),
                        Math.Max(100, mi.rcWork.Bottom - mi.rcWork.Top));
                }
            }

            return new Rect(dm.dmPosition.x, dm.dmPosition.y, dm.dmPelsWidth, dm.dmPelsHeight);
        }

        return new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
    }

    /// <summary>
    /// Enumerate all supported resolution modes and refresh rates for a specific display device.
    /// </summary>
    public static List<DisplayMode> GetSupportedModes(string deviceName)
    {
        var modesDict = new Dictionary<(int width, int height), HashSet<int>>();
        int modeNum = 0;
        var devMode = CreateDevMode();

        while (User32.EnumDisplaySettingsEx(deviceName, modeNum, ref devMode, 0))
        {
            int w = (int)devMode.dmPelsWidth;
            int h = (int)devMode.dmPelsHeight;
            int freq = (int)devMode.dmDisplayFrequency;

            if (w > 0 && h > 0 && freq > 0)
            {
                var key = (w, h);
                if (!modesDict.TryGetValue(key, out var rates))
                {
                    rates = new HashSet<int>();
                    modesDict[key] = rates;
                }
                rates.Add(freq);
            }

            modeNum++;
            devMode = CreateDevMode();
        }

        return modesDict
            .OrderByDescending(kv => kv.Key.width * kv.Key.height)
            .ThenByDescending(kv => kv.Key.width)
            .Select(kv => new DisplayMode
            {
                Width = kv.Key.width,
                Height = kv.Key.height,
                RefreshRates = kv.Value.OrderBy(r => r).ToList()
            })
            .ToList();
    }

    /// <summary>
    /// Finds the maximum supported refresh rate for a given resolution on the target display.
    /// </summary>
    public static int GetMaxRefreshRate(string deviceName, int width, int height)
    {
        var modes = GetSupportedModes(deviceName);
        var match = modes.FirstOrDefault(m => m.Width == width && m.Height == height);
        if (match != null && match.RefreshRates.Count > 0)
        {
            return match.MaxRefreshRate;
        }

        // Query current refresh rate as fallback
        var currentMode = CreateDevMode();
        if (User32.EnumDisplaySettingsEx(deviceName, User32.ENUM_CURRENT_SETTINGS, ref currentMode, 0))
        {
            return (int)currentMode.dmDisplayFrequency;
        }

        return 60;
    }

    /// <summary>
    /// Validates if the target resolution and refresh rate is supported without applying it.
    /// </summary>
    public static bool ValidateMode(string deviceName, int width, int height, int refreshRate)
    {
        var devMode = CreateDevMode();
        if (!User32.EnumDisplaySettingsEx(deviceName, User32.ENUM_CURRENT_SETTINGS, ref devMode, 0))
        {
            devMode.dmFields = 0;
        }

        devMode.dmPelsWidth = (uint)width;
        devMode.dmPelsHeight = (uint)height;
        devMode.dmFields |= User32.DM_PELSWIDTH | User32.DM_PELSHEIGHT;

        if (refreshRate > 0)
        {
            devMode.dmDisplayFrequency = (uint)refreshRate;
            devMode.dmFields |= User32.DM_DISPLAYFREQUENCY;
        }

        int result = User32.ChangeDisplaySettingsEx(deviceName, ref devMode, IntPtr.Zero, User32.CDS_TEST, IntPtr.Zero);
        return result == User32.DISP_CHANGE_SUCCESSFUL;
    }

    /// <summary>
    /// Changes the display resolution and refresh rate, preserving existing color depth, orientation,
    /// and 1:1 pixel centered scaling (matching Set-DisplayResolution / Windows Display Settings behavior).
    /// </summary>
    public static DisplayChangeResult ChangeResolution(
        string deviceName,
        int width,
        int height,
        int targetRefreshRate = 0,
        bool forceCenter = true,
        bool dynamicOnly = false)
    {
        // 1. Base our DEVMODE on the CURRENT active desktop settings (crucial for maintaining 1:1 pixel scaling!)
        var devMode = CreateDevMode();
        bool gotCurrent = User32.EnumDisplaySettingsEx(deviceName, User32.ENUM_CURRENT_SETTINGS, ref devMode, 0);
        if (!gotCurrent)
        {
            gotCurrent = User32.EnumDisplaySettingsEx(null, User32.ENUM_CURRENT_SETTINGS, ref devMode, 0);
        }

        // 2. Set target width & height
        devMode.dmPelsWidth = (uint)width;
        devMode.dmPelsHeight = (uint)height;
        devMode.dmFields = User32.DM_PELSWIDTH | User32.DM_PELSHEIGHT;

        // Preserve 32-bit color depth if present
        if (devMode.dmBitsPerPel > 0)
        {
            devMode.dmFields |= User32.DM_BITSPERPEL;
        }

        // 3. Resolve refresh rate
        int effectiveHz = targetRefreshRate;
        if (effectiveHz <= 0)
        {
            effectiveHz = GetMaxRefreshRate(deviceName, width, height);
        }

        if (effectiveHz > 0)
        {
            devMode.dmDisplayFrequency = (uint)effectiveHz;
            devMode.dmFields |= User32.DM_DISPLAYFREQUENCY;
        }

        // 4. Center 1:1 scaling if requested
        if (forceCenter)
        {
            devMode.dmDisplayFixedOutput = User32.DMDFO_CENTER;
            devMode.dmFields |= User32.DM_DISPLAYFIXEDOUTPUT;
        }

        // Step 1: Pre-validation with CDS_TEST
        string? targetName = deviceName;
        int testResult = User32.ChangeDisplaySettingsEx(targetName, ref devMode, IntPtr.Zero, User32.CDS_TEST, IntPtr.Zero);

        // If driver failed with DM_DISPLAYFIXEDOUTPUT, remove it and let GPU driver panel handle 1:1 scaling
        if (testResult != User32.DISP_CHANGE_SUCCESSFUL && (devMode.dmFields & User32.DM_DISPLAYFIXEDOUTPUT) != 0)
        {
            devMode.dmFields &= ~User32.DM_DISPLAYFIXEDOUTPUT;
            testResult = User32.ChangeDisplaySettingsEx(targetName, ref devMode, IntPtr.Zero, User32.CDS_TEST, IntPtr.Zero);
        }

        // If driver failed with forced frequency, remove DM_DISPLAYFREQUENCY so driver uses its default timing
        if (testResult != User32.DISP_CHANGE_SUCCESSFUL && (devMode.dmFields & User32.DM_DISPLAYFREQUENCY) != 0)
        {
            devMode.dmFields &= ~User32.DM_DISPLAYFREQUENCY;
            testResult = User32.ChangeDisplaySettingsEx(targetName, ref devMode, IntPtr.Zero, User32.CDS_TEST, IntPtr.Zero);
        }

        // If specific deviceName failed test, test with null (primary display)
        if (testResult != User32.DISP_CHANGE_SUCCESSFUL && targetName != null)
        {
            int testPrimary = User32.ChangeDisplaySettingsEx(null, ref devMode, IntPtr.Zero, User32.CDS_TEST, IntPtr.Zero);
            if (testPrimary == User32.DISP_CHANGE_SUCCESSFUL)
            {
                targetName = null;
                testResult = User32.DISP_CHANGE_SUCCESSFUL;
            }
        }

        // Step 2: Apply resolution change
        // In Set-DisplayResolution, flag = 0 (Dynamically) is used to switch without registry disruption.
        // We try updating registry, and fallback to dynamic flag 0.
        uint flags = dynamicOnly ? 0 : User32.CDS_UPDATEREGISTRY;
        int applyResult = User32.ChangeDisplaySettingsEx(targetName, ref devMode, IntPtr.Zero, flags, IntPtr.Zero);

        if (applyResult != User32.DISP_CHANGE_SUCCESSFUL && flags != 0)
        {
            // Fallback to dynamic change (flag 0) exactly as in Set-DisplayResolution
            applyResult = User32.ChangeDisplaySettingsEx(targetName, ref devMode, IntPtr.Zero, 0, IntPtr.Zero);
        }

        if (applyResult != User32.DISP_CHANGE_SUCCESSFUL && targetName != null)
        {
            // Fallback targeting primary without device name
            applyResult = User32.ChangeDisplaySettingsEx(null, ref devMode, IntPtr.Zero, 0, IntPtr.Zero);
        }

        if (applyResult == User32.DISP_CHANGE_SUCCESSFUL)
        {
            // Query actual applied refresh rate
            var currentMode = CreateDevMode();
            if (User32.EnumDisplaySettingsEx(deviceName, User32.ENUM_CURRENT_SETTINGS, ref currentMode, 0))
            {
                effectiveHz = (int)currentMode.dmDisplayFrequency;
            }

            return DisplayChangeResult.Succeeded(width, height, effectiveHz);
        }

        return DisplayChangeResult.Failed(applyResult, GetErrorMessage(applyResult, width, height, effectiveHz));
    }

    private static User32.DEVMODE CreateDevMode()
    {
        var dm = new User32.DEVMODE();
        dm.dmSize = (ushort)Marshal.SizeOf<User32.DEVMODE>();
        return dm;
    }

    private static string GetErrorMessage(int code, int w, int h, int hz) => code switch
    {
        User32.DISP_CHANGE_BADMODE => $"Display mode {w}x{h} @ {hz}Hz is not supported by this monitor or graphics driver.",
        User32.DISP_CHANGE_FAILED => $"The display driver failed the resolution change ({w}x{h}).",
        User32.DISP_CHANGE_RESTART => "A system restart is required for this display mode to take effect.",
        User32.DISP_CHANGE_NOTUPDATED => "Unable to write settings to the system registry.",
        User32.DISP_CHANGE_BADFLAGS => "Invalid flags passed to display settings API.",
        User32.DISP_CHANGE_BADPARAM => "Invalid parameters passed to display settings API.",
        _ => $"Unknown display change error (Code: {code})."
    };
}
