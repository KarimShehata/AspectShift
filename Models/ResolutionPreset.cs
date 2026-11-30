using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace AspectShift.Models;

/// <summary>
/// Represents a user-configured or auto-detected resolution preset.
/// </summary>
public class ResolutionPreset : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private int _width;
    private int _height;
    private int _refreshRate;
    private string? _aspectRatio;
    private string? _description;
    private bool _isActive;

    [JsonPropertyName("name")]
    public string Name
    {
        get => _name;
        set => SetField(ref _name, value);
    }

    [JsonPropertyName("width")]
    public int Width
    {
        get => _width;
        set
        {
            if (SetField(ref _width, value))
            {
                OnPropertyChanged(nameof(ResolutionText));
                OnPropertyChanged(nameof(ComputedAspectRatio));
            }
        }
    }

    [JsonPropertyName("height")]
    public int Height
    {
        get => _height;
        set
        {
            if (SetField(ref _height, value))
            {
                OnPropertyChanged(nameof(ResolutionText));
                OnPropertyChanged(nameof(ComputedAspectRatio));
            }
        }
    }

    /// <summary>
    /// Desired refresh rate in Hz. If 0, AspectShift automatically queries and uses
    /// the maximum refresh rate supported by the monitor at this resolution.
    /// </summary>
    [JsonPropertyName("refreshRate")]
    public int RefreshRate
    {
        get => _refreshRate;
        set
        {
            if (SetField(ref _refreshRate, value))
            {
                OnPropertyChanged(nameof(RefreshRateText));
            }
        }
    }

    [JsonPropertyName("aspectRatio")]
    public string? AspectRatio
    {
        get => _aspectRatio;
        set => SetField(ref _aspectRatio, value);
    }

    [JsonPropertyName("description")]
    public string? Description
    {
        get => _description;
        set => SetField(ref _description, value);
    }

    [JsonIgnore]
    public bool IsActive
    {
        get => _isActive;
        set => SetField(ref _isActive, value);
    }

    [JsonIgnore]
    public string ResolutionText => $"{Width} × {Height}";

    [JsonIgnore]
    public string RefreshRateText => RefreshRate > 0 ? $"{RefreshRate} Hz" : "Auto Max Hz";

    [JsonIgnore]
    public string ComputedAspectRatio
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(AspectRatio))
                return AspectRatio;

            if (Width <= 0 || Height <= 0)
                return "Custom";

            int gcd = GreatestCommonDivisor(Width, Height);
            int rw = Width / gcd;
            int rh = Height / gcd;

            // Normalize common ultrawide approximations (e.g. 32:9 vs 64:27)
            if (rw == 32 && rh == 9) return "32:9";
            if (rw == 21 && rh == 9) return "21:9";
            if (rw == 43 && rh == 18) return "21:9";
            if (rw == 64 && rh == 27) return "21:9";
            if (rw == 16 && rh == 9) return "16:9";
            if (rw == 16 && rh == 10) return "16:10";
            if (rw == 4 && rh == 3) return "4:3";

            return $"{rw}:{rh}";
        }
    }

    private static int GreatestCommonDivisor(int a, int b)
    {
        while (b != 0)
        {
            int t = b;
            b = a % b;
            a = t;
        }
        return a;
    }

    public override string ToString() => $"{Name} ({Width}x{Height} @ {(RefreshRate > 0 ? RefreshRate + "Hz" : "MaxHz")})";

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
