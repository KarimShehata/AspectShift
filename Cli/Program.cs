namespace AspectShift.Cli;

/// <summary>
/// Usage:
///   aspectshift                 cycle: native -> 2560x1440 -> 1920x1080 -> native
///   aspectshift toggle          same as above
///   aspectshift native          switch to the native (largest) resolution
///   aspectshift set 2560x1440   switch to a specific resolution
///   aspectshift list            show displays, current mode and supported modes
///   --display \\.\DISPLAY2      target a specific display (default: primary)
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            string? display = null;
            var positional = new List<string>();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] is "--display" or "-d" && i + 1 < args.Length) display = args[++i];
                else if (args[i] is "-h" or "--help" or "/?") { PrintHelp(); return 0; }
                else positional.Add(args[i]);
            }

            display ??= Display.GetPrimaryDisplayName();
            string command = positional.Count > 0 ? positional[0].ToLowerInvariant() : "toggle";

            switch (command)
            {
                case "toggle":
                {
                    var cur = Display.GetCurrent(display);
                    var native = Display.GetNativeResolution(display);
                    Console.WriteLine($"Display {display}: current {cur.W}x{cur.H} @ {cur.Hz}Hz, native {native.W}x{native.H}");
                    var next = Display.GetNext(display);
                    return Apply(display, next.W, next.H);
                }
                case "native":
                {
                    var (w, h) = Display.GetNativeResolution(display);
                    return Apply(display, w, h);
                }
                case "set":
                    if (positional.Count < 2 || !TryParseRes(positional[1], out int sw, out int sh))
                    {
                        Console.Error.WriteLine("Usage: aspectshift set <width>x<height>");
                        return 2;
                    }
                    return Apply(display, sw, sh);
                case "list":
                    return List();
                default:
                    Console.Error.WriteLine($"Unknown command '{command}'.");
                    PrintHelp();
                    return 2;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
    }

    private static int Apply(string display, int width, int height)
    {
        var error = Display.Apply(display, width, height);
        if (error != null)
        {
            Console.Error.WriteLine(error);
            return 3;
        }
        var now = Display.GetCurrent(display);
        Console.WriteLine($"Resolution changed to {now.W}x{now.H} @ {now.Hz}Hz");
        return 0;
    }

    private static int List()
    {
        foreach (var (name, monitor, primary) in Display.GetDisplays())
        {
            var cur = Display.GetCurrent(name);
            var native = Display.GetNativeResolution(name);
            Console.WriteLine($"{name}{(primary ? " (primary)" : "")} - {monitor}");
            Console.WriteLine($"  current: {cur.W}x{cur.H} @ {cur.Hz}Hz   native: {native.W}x{native.H}");
            foreach (var g in Display.GetSupportedModes(name).GroupBy(m => (m.W, m.H)).OrderByDescending(g => g.Key.W * g.Key.H))
                Console.WriteLine($"    {g.Key.W}x{g.Key.H}  [{string.Join(", ", g.Select(m => m.Hz).Distinct().OrderByDescending(x => x))} Hz]");
        }
        return 0;
    }

    private static bool TryParseRes(string s, out int w, out int h)
    {
        w = h = 0;
        var parts = s.ToLowerInvariant().Split('x');
        return parts.Length == 2 && int.TryParse(parts[0], out w) && int.TryParse(parts[1], out h);
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            aspectshift - toggle display resolution

              aspectshift                 cycle: native -> 2560x1440 -> 1920x1080 -> native
              aspectshift toggle          same as above
              aspectshift native          switch to the native (largest) resolution
              aspectshift set <W>x<H>     switch to a specific resolution
              aspectshift list            list displays and supported modes

              --display, -d <name>        target display, e.g. \\.\DISPLAY2 (default: primary)
            """);
    }
}
