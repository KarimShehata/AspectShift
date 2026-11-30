using System.Text.Json.Serialization;

namespace AspectShift.Models;

/// <summary>
/// Root application settings stored in config.json.
/// </summary>
public class AppConfig
{
    /// <summary>
    /// Target display device name (e.g. "primary" or "\\\\.\\DISPLAY1").
    /// </summary>
    [JsonPropertyName("targetDisplay")]
    public string TargetDisplay { get; set; } = "primary";

    /// <summary>
    /// Global hotkey configuration. Default is Ctrl+Alt+R (to prevent conflicts with Windows Game Bar).
    /// </summary>
    [JsonPropertyName("hotkey")]
    public HotkeyConfig Hotkey { get; set; } = new();

    /// <summary>
    /// If true, releasing the hotkey modifier keys automatically applies the selected resolution (Alt+Tab style).
    /// If false (recommended for Win+P style), the flyout stays open until you press Enter or click a preset.
    /// </summary>
    [JsonPropertyName("commitOnModifierRelease")]
    public bool CommitOnModifierRelease { get; set; } = false;

    /// <summary>
    /// Fallback inactivity timeout (ms) before auto-committing. Set to 0 to disable auto-commit on inactivity.
    /// </summary>
    [JsonPropertyName("inactivityTimeoutMs")]
    public int InactivityTimeoutMs { get; set; } = 0;

    /// <summary>
    /// Whether to enforce 1:1 pixel centered scaling with black pillarboxes/letterboxes rather than stretching.
    /// </summary>
    [JsonPropertyName("forceCenter1to1Scaling")]
    public bool ForceCenter1to1Scaling { get; set; } = true;

    /// <summary>
    /// If true, applies changes dynamically in-memory (flag 0) matching PowerShell Set-DisplayResolution.
    /// </summary>
    [JsonPropertyName("dynamicChangeOnly")]
    public bool DynamicChangeOnly { get; set; } = false;

    /// <summary>
    /// Timeout in seconds for the safety prompt to automatically revert if not confirmed by user.
    /// </summary>
    [JsonPropertyName("revertSafetyTimeoutSeconds")]
    public int RevertSafetyTimeoutSeconds { get; set; } = 15;

    /// <summary>
    /// Whether to show the 15-second safety revert countdown dialog when resolution changes.
    /// </summary>
    [JsonPropertyName("enableRevertSafetyPrompt")]
    public bool EnableRevertSafetyPrompt { get; set; } = true;

    /// <summary>
    /// List of user presets to cycle through.
    /// </summary>
    [JsonPropertyName("presets")]
    public List<ResolutionPreset> Presets { get; set; } = new();

    /// <summary>
    /// Helper to get default preset collection tailored for common ultrawide setups.
    /// </summary>
    public static List<ResolutionPreset> CreateDefaultPresets(int nativeWidth = 5120, int nativeHeight = 1440)
    {
        // Ultrawide 32:9 (Dual QHD)
        if (nativeWidth >= 5120 && nativeHeight == 1440)
        {
            return new List<ResolutionPreset>
            {
                new()
                {
                    Name = "Native 32:9",
                    Width = 5120,
                    Height = 1440,
                    RefreshRate = 0,
                    AspectRatio = "32:9",
                    Description = "Full ultrawide dual-QHD desktop canvas"
                },
                new()
                {
                    Name = "21:9 UWQHD Centered",
                    Width = 3840,
                    Height = 1440,
                    RefreshRate = 0,
                    AspectRatio = "21:9",
                    Description = "Cinematic 21:9 ultrawide with side black bars"
                },
                new()
                {
                    Name = "16:9 QHD Centered (1:1)",
                    Width = 2560,
                    Height = 1440,
                    RefreshRate = 0,
                    AspectRatio = "16:9",
                    Description = "Standard 16:9 centered with 1:1 pixel mapping"
                },
                new()
                {
                    Name = "16:9 FHD Centered (1:1)",
                    Width = 1920,
                    Height = 1080,
                    RefreshRate = 0,
                    AspectRatio = "16:9",
                    Description = "Maximum framerate esports performance (1:1 centered)"
                }
            };
        }

        // Ultrawide 21:9 (UWQHD)
        if (nativeWidth >= 3440 && nativeHeight == 1440)
        {
            return new List<ResolutionPreset>
            {
                new()
                {
                    Name = "Native 21:9",
                    Width = 3440,
                    Height = 1440,
                    RefreshRate = 0,
                    AspectRatio = "21:9",
                    Description = "Native ultrawide canvas"
                },
                new()
                {
                    Name = "16:9 QHD Centered (1:1)",
                    Width = 2560,
                    Height = 1440,
                    RefreshRate = 0,
                    AspectRatio = "16:9",
                    Description = "Standard 16:9 centered (1:1 pixel mapping)"
                },
                new()
                {
                    Name = "16:9 FHD Centered (1:1)",
                    Width = 1920,
                    Height = 1080,
                    RefreshRate = 0,
                    AspectRatio = "16:9",
                    Description = "High framerate esports / streaming (1:1 centered)"
                }
            };
        }

        // Standard 4K (3840x2160)
        if (nativeWidth >= 3840 && nativeHeight >= 2160)
        {
            return new List<ResolutionPreset>
            {
                new()
                {
                    Name = "Native 4K UHD",
                    Width = 3840,
                    Height = 2160,
                    RefreshRate = 0,
                    AspectRatio = "16:9",
                    Description = "Full 4K Ultra HD clarity"
                },
                new()
                {
                    Name = "21:9 Ultrawide Mode",
                    Width = 3840,
                    Height = 1600,
                    RefreshRate = 0,
                    AspectRatio = "21:9",
                    Description = "Letterboxed ultrawide field of view"
                },
                new()
                {
                    Name = "1440p QHD Centered (1:1)",
                    Width = 2560,
                    Height = 1440,
                    RefreshRate = 0,
                    AspectRatio = "16:9",
                    Description = "Balanced performance gaming"
                },
                new()
                {
                    Name = "1080p FHD Centered (1:1)",
                    Width = 1920,
                    Height = 1080,
                    RefreshRate = 0,
                    AspectRatio = "16:9",
                    Description = "Esports high refresh rate (1:1 centered)"
                }
            };
        }

        // Standard 1440p (2560x1440) or generic fallback
        return new List<ResolutionPreset>
        {
            new()
            {
                Name = "Native Resolution",
                Width = nativeWidth > 0 ? nativeWidth : 2560,
                Height = nativeHeight > 0 ? nativeHeight : 1440,
                RefreshRate = 0,
                AspectRatio = "16:9",
                Description = "Display native resolution"
            },
            new()
            {
                Name = "1080p Full HD Centered (1:1)",
                Width = 1920,
                Height = 1080,
                RefreshRate = 0,
                AspectRatio = "16:9",
                Description = "High performance / standard 1080p (1:1 centered)"
            },
            new()
            {
                Name = "720p HD Centered (1:1)",
                Width = 1280,
                Height = 720,
                RefreshRate = 0,
                AspectRatio = "16:9",
                Description = "Maximum framerate fallback (1:1 centered)"
            }
        };
    }
}
