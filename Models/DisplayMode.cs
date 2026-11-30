namespace AspectShift.Models;

/// <summary>
/// Represents a unique resolution and its supported refresh rates.
/// </summary>
public class DisplayMode
{
    public int Width { get; set; }
    public int Height { get; set; }
    public List<int> RefreshRates { get; set; } = new();

    public int MaxRefreshRate => RefreshRates.Count > 0 ? RefreshRates.Max() : 60;

    public string ResolutionText => $"{Width} × {Height}";

    public override string ToString() => $"{Width}x{Height} (Max {MaxRefreshRate}Hz)";
}
