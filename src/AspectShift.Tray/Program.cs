using System.Drawing;
using System.Windows.Forms;

namespace AspectShift.Tray;

/// <summary>
/// Minimal tray app:
///   First launch -> resolution picker dialog (native is always included as default)
///   Left-click   -> cycle configured resolutions (native -> configured... -> native)
///   Win+Shift+P  -> Win+P style popup (falls back to Ctrl+Alt+P if taken)
///   Right-click  -> menu with each resolution, Add/Delete/Manage resolutions, Start with Windows, Exit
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
    private ResolutionSetupForm? _manageForm;
    private System.Windows.Forms.Timer? _firstRunTimer;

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

        if (!Config.Exists)
        {
            _firstRunTimer = new System.Windows.Forms.Timer { Interval = 50 };
            _firstRunTimer.Tick += (_, _) =>
            {
                _firstRunTimer?.Stop();
                _firstRunTimer?.Dispose();
                _firstRunTimer = null;
                OpenManageDialog(isFirstRun: true);
            };
            _firstRunTimer.Start();
        }
    }

    private void ShowPopup()
    {
        var cur = Display.GetCurrent(_display);
        var cycle = Display.GetCycle(_display, Config.LoadResolutions());
        _popup.ShowOrCycle(cycle, (cur.W, cur.H), Display.GetNativeResolution(_display));
    }

    private void BuildMenu()
    {
        var menu = _icon.ContextMenuStrip!;
        menu.Items.Clear();

        var configured = Config.LoadResolutions();
        var cur = Display.GetCurrent(_display);
        var native = Display.GetNativeResolution(_display);
        var supported = Display.GetDistinctSupportedResolutions(_display);
        var supportedSet = supported.Select(m => (m.W, m.H)).ToHashSet();

        foreach (var (w, h) in Display.GetCycle(_display, configured))
        {
            string label = (w, h) == native ? $"{w} \u00D7 {h} (native)" : $"{w} \u00D7 {h}";
            var item = new ToolStripMenuItem(label) { Checked = cur.W == w && cur.H == h };
            item.Click += (_, _) => SetResolution(w, h);
            menu.Items.Add(item);
        }

        menu.Items.Add(new ToolStripSeparator());

        var addMenu = new ToolStripMenuItem("Add Resolution");
        var configuredSet = configured.ToHashSet();
        var addable = supported
            .Where(m => (m.W, m.H) != native && !configuredSet.Contains((m.W, m.H)))
            .ToList();

        if (addable.Count == 0)
        {
            addMenu.DropDownItems.Add(new ToolStripMenuItem("(All supported resolutions added)") { Enabled = false });
        }
        else
        {
            foreach (var (w, h, hz) in addable)
            {
                string label = $"{w} \u00D7 {h}  ({Display.FormatAspectRatio(w, h)} \u00B7 {hz} Hz)";
                var item = new ToolStripMenuItem(label);
                item.Click += (_, _) =>
                {
                    Config.AddResolution(w, h);
                    UpdateTooltip();
                };
                addMenu.DropDownItems.Add(item);
            }
        }
        menu.Items.Add(addMenu);

        var deleteMenu = new ToolStripMenuItem("Delete Resolution");
        var deletable = configured.Where(r => r != native).ToList();
        if (deletable.Count == 0)
        {
            deleteMenu.DropDownItems.Add(new ToolStripMenuItem("(No custom resolutions)") { Enabled = false });
        }
        else
        {
            foreach (var (w, h) in deletable)
            {
                string label = supportedSet.Contains((w, h))
                    ? $"{w} \u00D7 {h}"
                    : $"{w} \u00D7 {h} (unsupported)";
                var item = new ToolStripMenuItem(label);
                item.Click += (_, _) =>
                {
                    Config.RemoveResolution(w, h);
                    UpdateTooltip();
                };
                deleteMenu.DropDownItems.Add(item);
            }
        }
        menu.Items.Add(deleteMenu);

        var manageItem = new ToolStripMenuItem("Manage Resolutions...");
        manageItem.Click += (_, _) => OpenManageDialog(isFirstRun: false);
        menu.Items.Add(manageItem);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem($"Hotkey: {_hotkeyText}") { Enabled = false });
        var startup = new ToolStripMenuItem("Start with Windows") { Checked = Startup.IsEnabled };
        startup.Click += (_, _) => Startup.Set(!Startup.IsEnabled);
        menu.Items.Add(startup);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());
    }

    private void OpenManageDialog(bool isFirstRun)
    {
        if (_manageForm is { IsDisposed: false })
        {
            _manageForm.Activate();
            _manageForm.BringToFront();
            return;
        }

        _manageForm = new ResolutionSetupForm(_display, isFirstRun, _icon.Icon);
        _manageForm.ResolutionsSaved += UpdateTooltip;
        _manageForm.FormClosed += (_, _) => _manageForm = null;
        _manageForm.Show();
        _manageForm.Activate();
    }

    private void Toggle()
    {
        var cur = Display.GetCurrent(_display);
        var next = Display.GetNext(_display, Config.LoadResolutions());
        if (next == (cur.W, cur.H))
        {
            _icon.ShowBalloonTip(
                3000,
                "AspectShift",
                "Only the native resolution is configured. Right-click the tray icon to add resolutions.",
                ToolTipIcon.Info);
            return;
        }

        SetResolution(next.W, next.H);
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
        _firstRunTimer?.Stop();
        _firstRunTimer?.Dispose();
        if (_manageForm is { IsDisposed: false })
        {
            _manageForm.Close();
            _manageForm.Dispose();
        }
        _hotkey.Dispose();
        _popup.Dispose();
        _icon.Visible = false;
        _icon.Dispose();
        base.ExitThreadCore();
    }
}
