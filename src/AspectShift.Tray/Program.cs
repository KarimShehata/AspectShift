using System.Drawing;
using System.Windows.Forms;

namespace AspectShift.Tray;

/// <summary>
/// Minimal tray app:
///   Left-click   -> cycle native -> 2560x1440 -> 1920x1080 -> native
///   Win+Shift+P  -> Win+P style popup (falls back to Ctrl+Alt+P if taken)
///   Right-click  -> menu with each resolution, Start with Windows, Exit
/// </summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, "AspectShiftTray_SingleInstance", out bool isNew);
        if (!isNew) return;

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayContext());
    }
}

internal sealed class TrayContext : ApplicationContext
{
    private readonly NotifyIcon _icon;
    private readonly string _display = Display.GetPrimaryDisplayName();
    private readonly SwitcherPopup _popup = new();
    private readonly GlobalHotkey _hotkey;
    private readonly string _hotkeyText;

    public TrayContext()
    {
        _icon = new NotifyIcon
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application,
            ContextMenuStrip = new ContextMenuStrip(),
            Visible = true
        };
        _icon.ContextMenuStrip.Opening += (_, _) => BuildMenu();
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Toggle(); };

        _popup.ResolutionChosen += SetResolution;
        _popup.CreateControl(); // create handle up front so first show is instant

        _hotkey = new GlobalHotkey(GlobalHotkey.MOD_WIN | GlobalHotkey.MOD_SHIFT, Keys.P);
        _hotkeyText = "Win+Shift+P";
        if (!_hotkey.IsRegistered)
        {
            _hotkey.Dispose();
            _hotkey = new GlobalHotkey(GlobalHotkey.MOD_CONTROL | GlobalHotkey.MOD_ALT, Keys.P);
            _hotkeyText = _hotkey.IsRegistered ? "Ctrl+Alt+P" : "none (hotkey in use)";
        }
        _hotkey.Pressed += ShowPopup;

        BuildMenu();
        UpdateTooltip();
    }

    private void ShowPopup()
    {
        var cur = Display.GetCurrent(_display);
        _popup.ShowOrCycle(Display.GetCycle(_display), (cur.W, cur.H), Display.GetNativeResolution(_display));
    }

    private void BuildMenu()
    {
        var menu = _icon.ContextMenuStrip!;
        menu.Items.Clear();

        var cur = Display.GetCurrent(_display);
        var native = Display.GetNativeResolution(_display);

        foreach (var (w, h) in Display.GetCycle(_display))
        {
            string label = (w, h) == native ? $"{w} x {h} (native)" : $"{w} x {h}";
            var item = new ToolStripMenuItem(label) { Checked = cur.W == w && cur.H == h };
            item.Click += (_, _) => SetResolution(w, h);
            menu.Items.Add(item);
        }

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem($"Hotkey: {_hotkeyText}") { Enabled = false });
        var startup = new ToolStripMenuItem("Start with Windows") { Checked = Startup.IsEnabled };
        startup.Click += (_, _) => Startup.Set(!Startup.IsEnabled);
        menu.Items.Add(startup);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());
    }

    private void Toggle()
    {
        var (w, h) = Display.GetNext(_display);
        SetResolution(w, h);
    }

    private void SetResolution(int w, int h)
    {
        var error = Display.Apply(_display, w, h);
        if (error != null)
            _icon.ShowBalloonTip(3000, "AspectShift", error, ToolTipIcon.Error);
        UpdateTooltip();
    }

    private void UpdateTooltip()
    {
        var cur = Display.GetCurrent(_display);
        string text = $"AspectShift - {cur.W}x{cur.H} @ {cur.Hz}Hz\n{_hotkeyText}";
        _icon.Text = text.Length > 63 ? text[..63] : text;
    }

    protected override void ExitThreadCore()
    {
        _hotkey.Dispose();
        _popup.Dispose();
        _icon.Visible = false;
        _icon.Dispose();
        base.ExitThreadCore();
    }
}
