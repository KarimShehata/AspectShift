using System.Diagnostics;
using System.IO;
using System.Text.Json;
using AspectShift.Models;
using AspectShift.Native;

namespace AspectShift.Services;

public class ConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    public string ConfigFilePath { get; private set; }

    public ConfigService()
    {
        ConfigFilePath = DetermineConfigPath();
    }

    private static string DetermineConfigPath()
    {
        string localDir = AppDomain.CurrentDomain.BaseDirectory;
        string localPath = Path.Combine(localDir, "config.json");

        // Prefer adjacent file if it already exists or if directory is writable
        if (File.Exists(localPath))
        {
            return localPath;
        }

        try
        {
            string testFile = Path.Combine(localDir, ".write_test");
            File.WriteAllText(testFile, "test");
            File.Delete(testFile);
            return localPath;
        }
        catch
        {
            // Fallback to %AppData%\AspectShift\config.json
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string appDir = Path.Combine(appData, "AspectShift");
            Directory.CreateDirectory(appDir);
            return Path.Combine(appDir, "config.json");
        }
    }

    public AppConfig LoadOrCreate()
    {
        if (File.Exists(ConfigFilePath))
        {
            try
            {
                string json = File.ReadAllText(ConfigFilePath);
                var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
                if (config != null)
                {
                    // Ensure presets list is not empty
                    if (config.Presets == null || config.Presets.Count == 0)
                    {
                        var target = DisplayManager.GetTargetDisplay(config.TargetDisplay);
                        int nw = target?.CurrentWidth ?? 5120;
                        int nh = target?.CurrentHeight ?? 1440;
                        config.Presets = AppConfig.CreateDefaultPresets(nw, nh);
                        Save(config);
                    }
                    return config;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to parse config.json: {ex.Message}");
            }
        }

        // Create default config based on detected display
        var defaultTarget = DisplayManager.GetTargetDisplay("primary");
        int nativeW = defaultTarget?.CurrentWidth ?? 5120;
        int nativeH = defaultTarget?.CurrentHeight ?? 1440;

        var newConfig = new AppConfig
        {
            TargetDisplay = defaultTarget?.DeviceName ?? "primary",
            Hotkey = new HotkeyConfig { Modifiers = new List<string> { "Ctrl", "Alt" }, Key = "R" },
            CommitOnModifierRelease = false,
            InactivityTimeoutMs = 0,
            ForceCenter1to1Scaling = true,
            DynamicChangeOnly = false,
            RevertSafetyTimeoutSeconds = 15,
            EnableRevertSafetyPrompt = true,
            Presets = AppConfig.CreateDefaultPresets(nativeW, nativeH)
        };

        Save(newConfig);
        return newConfig;
    }

    public void Save(AppConfig config)
    {
        try
        {
            string? dir = Path.GetDirectoryName(ConfigFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(config, JsonOptions);
            File.WriteAllText(ConfigFilePath, json);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to save config: {ex.Message}");
        }
    }

    public void OpenInEditor()
    {
        try
        {
            if (!File.Exists(ConfigFilePath))
            {
                LoadOrCreate();
            }

            var psi = new ProcessStartInfo
            {
                FileName = ConfigFilePath,
                UseShellExecute = true
            };
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to open config file: {ex.Message}");
        }
    }
}
