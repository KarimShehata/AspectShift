namespace AspectShift.Models;

/// <summary>
/// Details about a connected display adapter and monitor.
/// </summary>
public class DisplayInfo
{
    /// <summary>
    /// System device name, e.g. \\.\DISPLAY1
    /// </summary>
    public string DeviceName { get; set; } = string.Empty;

    /// <summary>
    /// User-friendly monitor name from EDID or Windows, e.g. "Samsung Odyssey G9"
    /// </summary>
    public string MonitorName { get; set; } = string.Empty;

    /// <summary>
    /// Graphics card adapter name, e.g. "NVIDIA GeForce RTX 4090"
    /// </summary>
    public string AdapterName { get; set; } = string.Empty;

    /// <summary>
    /// Whether this is the primary desktop display.
    /// </summary>
    public bool IsPrimary { get; set; }

    /// <summary>
    /// Current horizontal resolution in pixels.
    /// </summary>
    public int CurrentWidth { get; set; }

    /// <summary>
    /// Current vertical resolution in pixels.
    /// </summary>
    public int CurrentHeight { get; set; }

    /// <summary>
    /// Current display refresh rate in Hz.
    /// </summary>
    public int CurrentRefreshRate { get; set; }

    /// <summary>
    /// Current aspect ratio string, e.g. "32:9" or "16:9"
    /// </summary>
    public string CurrentAspectRatio
    {
        get
        {
            if (CurrentWidth <= 0 || CurrentHeight <= 0) return "Unknown";
            double ratio = (double)CurrentWidth / CurrentHeight;
            if (Math.Abs(ratio - (32.0 / 9.0)) < 0.05) return "32:9";
            if (Math.Abs(ratio - (21.0 / 9.0)) < 0.1) return "21:9";
            if (Math.Abs(ratio - (16.0 / 9.0)) < 0.05) return "16:9";
            if (Math.Abs(ratio - (16.0 / 10.0)) < 0.05) return "16:10";
            if (Math.Abs(ratio - (4.0 / 3.0)) < 0.05) return "4:3";
            return $"{CurrentWidth}:{CurrentHeight}";
        }
    }

    /// <summary>
    /// Supported resolution modes and their refresh rates.
    /// </summary>
    public List<DisplayMode> SupportedModes { get; set; } = new();

    public string FriendlyTitle => string.IsNullOrWhiteSpace(MonitorName)
        ? (IsPrimary ? $"{DeviceName} (Primary Display)" : DeviceName)
        : (IsPrimary ? $"{MonitorName} (Primary - {DeviceName})" : $"{MonitorName} ({DeviceName})");

    public override string ToString() => $"{FriendlyTitle} [{CurrentWidth}x{CurrentHeight} @ {CurrentRefreshRate}Hz]";
}
