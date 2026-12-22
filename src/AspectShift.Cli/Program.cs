namespace AspectShift.Cli;

/// <summary>
/// Usage:
///   aspectshift                 cycle native -> configured resolutions -> native
///   aspectshift toggle          same as above
///   aspectshift native          switch to the native (largest) resolution
///   aspectshift set 2560x1440   switch to a specific resolution
///   aspectshift add 2560x1440   add a supported resolution to the cycle
///   aspectshift remove 2560x1440 remove a resolution from the cycle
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
                    var configured = Config.LoadResolutions();
                    var cycle = Display.GetCycle(display, configured);

                    if (cycle.Count == 1 && (cur.W, cur.H) == cycle[0])
                    {
                        Console.WriteLine($"Only {cur.W}x{cur.H} (native) is configured. Add resolutions with 'aspectshift add <W>x<H>' or via the tray app.");
                        return 0;
                    }

                    Console.WriteLine($"Display {display}: current {cur.W}x{cur.H} @ {cur.Hz}Hz, native {native.W}x{native.H}");
                    var next = Display.GetNext(display, configured);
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
                case "add":
                    if (positional.Count < 2 || !TryParseRes(positional[1], out int aw, out int ah))
                    {
                        Console.Error.WriteLine("Usage: aspectshift add <width>x<height>");
                        return 2;
                    }
                    return Add(display, aw, ah);
                case "remove":
                case "delete":
                    if (positional.Count < 2 || !TryParseRes(positional[1], out int rw, out int rh))
                    {
                        Console.Error.WriteLine($"Usage: aspectshift {command} <width>x<height>");
                        return 2;
                    }
                    return Remove(display, rw, rh);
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

    private static int Add(string display, int width, int height)
    {
        var native = Display.GetNativeResolution(display);
        if ((width, height) == native)
        {
            Console.WriteLine($"{width}x{height} is already the native (default) resolution.");
            return 0;
        }

        var supported = Display.GetSupportedModes(display).Select(m => (m.W, m.H)).ToHashSet();
        if (!supported.Contains((width, height)))
        {
            Console.Error.WriteLine($"{width}x{height} is not a supported mode on {display}. Run 'aspectshift list'.");
            return 3;
        }

        if (Config.AddResolution(width, height))
            Console.WriteLine($"Added {width}x{height} to configured resolutions.");
        else
            Console.WriteLine($"{width}x{height} is already configured.");

        return 0;
    }

    private static int Remove(string display, int width, int height)
    {
        var native = Display.GetNativeResolution(display);
        if ((width, height) == native)
        {
            Console.Error.WriteLine("Native resolution is the default and cannot be removed.");
            return 2;
        }

        if (Config.RemoveResolution(width, height))
            Console.WriteLine($"Removed {width}x{height} from configured resolutions.");
        else
            Console.WriteLine($"{width}x{height} was not in configured resolutions.");

        return 0;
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
        var configured = Config.LoadResolutions().ToHashSet();

        foreach (var (name, monitor, primary) in Display.GetDisplays())
        {
            var cur = Display.GetCurrent(name);
            var native = Display.GetNativeResolution(name);
            Console.WriteLine($"{name}{(primary ? " (primary)" : "")} - {monitor}");
            Console.WriteLine($"  current: {cur.W}x{cur.H} @ {cur.Hz}Hz   native: {native.W}x{native.H}");
            foreach (var g in Display.GetSupportedModes(name).GroupBy(m => (m.W, m.H)).OrderByDescending(g => g.Key.W * g.Key.H))
            {
                string tag = g.Key == native ? " [native]"
                    : configured.Contains(g.Key) ? " [configured]"
                    : "";
                Console.WriteLine($"    {g.Key.W}x{g.Key.H}  [{string.Join(", ", g.Select(m => m.Hz).Distinct().OrderByDescending(x => x))} Hz]{tag}");
            }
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

              aspectshift                 cycle: native -> configured resolutions -> native
              aspectshift toggle          same as above
              aspectshift native          switch to the native (largest) resolution
              aspectshift set <W>x<H>     switch to a specific resolution
              aspectshift add <W>x<H>     add a supported resolution to the cycle
              aspectshift remove <W>x<H>  remove a resolution from the cycle
              aspectshift list            list displays and supported modes

              --display, -d <name>        target display, e.g. \\.\DISPLAY2 (default: primary)
            """);
    }
}
