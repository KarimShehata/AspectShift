using System.Text.Json;

namespace AspectShift;

public sealed record ResolutionEntry(int Width, int Height);

public sealed class AppConfig
{
    public List<ResolutionEntry> Resolutions { get; set; } = new();
}

/// <summary>
/// Persists user-configured extra resolutions in %APPDATA%\AspectShift\config.json
/// (or the path in ASPECTSHIFT_CONFIG if set). Native resolution is always included
/// as the default and is not stored here.
/// </summary>
public static class Config
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string FilePath
    {
        get
        {
            var overridePath = Environment.GetEnvironmentVariable("ASPECTSHIFT_CONFIG");
            if (!string.IsNullOrWhiteSpace(overridePath))
                return overridePath;

            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "AspectShift",
                "config.json");
        }
    }

    public static bool Exists => File.Exists(FilePath);

    public static List<(int W, int H)> LoadResolutions()
    {
        try
        {
            if (!File.Exists(FilePath))
                return new List<(int W, int H)>();

            var json = File.ReadAllText(FilePath);
            var cfg = JsonSerializer.Deserialize<AppConfig>(json);
            if (cfg?.Resolutions is null)
                return new List<(int W, int H)>();

            return Normalize(cfg.Resolutions.Select(r => (r.Width, r.Height)));
        }
        catch
        {
            return new List<(int W, int H)>();
        }
    }

    public static void SaveResolutions(IEnumerable<(int W, int H)> resolutions)
    {
        var normalized = Normalize(resolutions);
        var cfg = new AppConfig
        {
            Resolutions = normalized.Select(r => new ResolutionEntry(r.W, r.H)).ToList()
        };

        var dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        File.WriteAllText(FilePath, JsonSerializer.Serialize(cfg, JsonOptions));
    }

    public static bool AddResolution(int w, int h)
    {
        if (w <= 0 || h <= 0)
            return false;

        var list = LoadResolutions();
        if (list.Contains((w, h)))
            return false;

        list.Add((w, h));
        SaveResolutions(list);
        return true;
    }

    public static bool RemoveResolution(int w, int h)
    {
        var list = LoadResolutions();
        if (list.RemoveAll(r => r == (w, h)) == 0)
            return false;

        SaveResolutions(list);
        return true;
    }

    private static List<(int W, int H)> Normalize(IEnumerable<(int W, int H)> resolutions) =>
        resolutions
            .Where(r => r.W > 0 && r.H > 0)
            .Distinct()
            .OrderByDescending(r => (long)r.W * r.H)
            .ThenByDescending(r => r.W)
            .ToList();
}
