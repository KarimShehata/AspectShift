using System.Text.Json.Serialization;

namespace AspectShift.Models;

/// <summary>
/// Configuration for the global hotkey.
/// </summary>
public class HotkeyConfig
{
    /// <summary>
    /// Modifiers: "Ctrl", "Alt", "Win", "Shift"
    /// Default is Ctrl+Alt to avoid Xbox Game Bar conflict (Win+Alt+R is reserved by Windows Game Bar).
    /// </summary>
    [JsonPropertyName("modifiers")]
    public List<string> Modifiers { get; set; } = new() { "Ctrl", "Alt" };

    [JsonPropertyName("key")]
    public string Key { get; set; } = "R";

    [JsonIgnore]
    public string DisplayText => $"{string.Join(" + ", Modifiers)} + {Key}";

    public uint GetWin32Modifiers()
    {
        uint mods = 0x4000; // MOD_NOREPEAT to prevent auto-repeating trigger spam
        foreach (var mod in Modifiers)
        {
            switch (mod.Trim().ToLowerInvariant())
            {
                case "alt":
                    mods |= 0x0001; // MOD_ALT
                    break;
                case "ctrl":
                case "control":
                    mods |= 0x0002; // MOD_CONTROL
                    break;
                case "shift":
                    mods |= 0x0004; // MOD_SHIFT
                    break;
                case "win":
                case "windows":
                    mods |= 0x0008; // MOD_WIN
                    break;
            }
        }
        return mods;
    }

    public uint GetVirtualKeyCode()
    {
        string k = Key.Trim().ToUpperInvariant();
        if (k.Length == 1 && k[0] >= 'A' && k[0] <= 'Z')
        {
            return (uint)k[0];
        }
        if (k.Length == 1 && k[0] >= '0' && k[0] <= '9')
        {
            return (uint)k[0];
        }

        return k switch
        {
            "F1" => 0x70,
            "F2" => 0x71,
            "F3" => 0x72,
            "F4" => 0x73,
            "F5" => 0x74,
            "F6" => 0x75,
            "F7" => 0x76,
            "F8" => 0x77,
            "F9" => 0x78,
            "F10" => 0x79,
            "F11" => 0x7A,
            "F12" => 0x7B,
            "SPACE" => 0x20,
            "TAB" => 0x09,
            "INSERT" => 0x2D,
            "DELETE" => 0x2E,
            _ => 0x52 // Default VK_R ('R')
        };
    }
}
