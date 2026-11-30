using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using AspectShift.Models;
using AspectShift.Native;
using AspectShift.Services;

namespace AspectShift.UI;

public class TrayIconManager : IDisposable
{
    private const uint TrayIconId = 1001;
    private readonly HwndSource _hwndSource;
    private readonly ConfigService _configService;
    private readonly Action _onOpenFlyout;
    private readonly Action<ResolutionPreset, DisplayInfo> _onPresetSelected;
    private readonly Action _onExit;

    private Shell32.NOTIFYICONDATA _nid;
    private IntPtr _hIcon = IntPtr.Zero;
    private ContextMenu? _contextMenu;
    private bool _isDisposed;

    public TrayIconManager(
        ConfigService configService,
        Action onOpenFlyout,
        Action<ResolutionPreset, DisplayInfo> onPresetSelected,
        Action onExit)
    {
        _configService = configService;
        _onOpenFlyout = onOpenFlyout;
        _onPresetSelected = onPresetSelected;
        _onExit = onExit;

        var parameters = new HwndSourceParameters("AspectShift_TrayWindow")
        {
            WindowStyle = 0,
            ExtendedWindowStyle = 0,
            PositionX = 0,
            PositionY = 0,
            Width = 0,
            Height = 0
        };

        _hwndSource = new HwndSource(parameters);
        _hwndSource.AddHook(HwndHook);

        InitTrayIcon();
    }

    private void InitTrayIcon()
    {
        _hIcon = LoadAppIconHandle();

        _nid = new Shell32.NOTIFYICONDATA
        {
            cbSize = (uint)Marshal.SizeOf<Shell32.NOTIFYICONDATA>(),
            hWnd = _hwndSource.Handle,
            uID = TrayIconId,
            uFlags = Shell32.NIF_MESSAGE | Shell32.NIF_ICON | Shell32.NIF_TIP,
            uCallbackMessage = User32.WM_TRAYICON,
            hIcon = _hIcon,
            szTip = "AspectShift - Ultrawide Resolution Switcher"
        };

        Shell32.Shell_NotifyIcon(Shell32.NIM_ADD, ref _nid);
    }

    private IntPtr LoadAppIconHandle()
    {
        try
        {
            string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "app.ico");
            if (File.Exists(iconPath))
            {
                IntPtr hIcon = User32.LoadImage(
                    IntPtr.Zero,
                    iconPath,
                    User32.IMAGE_ICON,
                    32,
                    32,
                    User32.LR_LOADFROMFILE);

                if (hIcon != IntPtr.Zero)
                {
                    return hIcon;
                }
            }

            // Fallback to executable icon
            var currentExe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(currentExe) && File.Exists(currentExe))
            {
                if (User32.ExtractIconEx(currentExe, 0, out IntPtr hLarge, out IntPtr hSmall, 1) > 0)
                {
                    if (hSmall != IntPtr.Zero)
                    {
                        if (hLarge != IntPtr.Zero) User32.DestroyIcon(hLarge);
                        return hSmall;
                    }
                    if (hLarge != IntPtr.Zero) return hLarge;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to load app icon: {ex.Message}");
        }

        return User32.LoadIcon(IntPtr.Zero, User32.IDI_APPLICATION);
    }

    public void UpdateTooltip(string message)
    {
        if (_isDisposed) return;
        _nid.szTip = message.Length > 127 ? message[..127] : message;
        _nid.uFlags = Shell32.NIF_TIP;
        Shell32.Shell_NotifyIcon(Shell32.NIM_MODIFY, ref _nid);
    }

    private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == User32.WM_TRAYICON)
        {
            int eventId = lParam.ToInt32() & 0xFFFF;
            if (eventId == User32.WM_LBUTTONUP || eventId == User32.WM_LBUTTONDBLCLK)
            {
                handled = true;
                _onOpenFlyout();
            }
            else if (eventId == User32.WM_RBUTTONUP)
            {
                handled = true;
                ShowContextMenu();
            }
        }

        return IntPtr.Zero;
    }

    private void ShowContextMenu()
    {
        var config = _configService.LoadOrCreate();
        var targetDisplay = DisplayManager.GetTargetDisplay(config.TargetDisplay);
        var allDisplays = DisplayManager.GetAllDisplays();

        _contextMenu = BuildModernContextMenu(config, targetDisplay, allDisplays);

        User32.SetForegroundWindow(_hwndSource.Handle);
        _contextMenu.IsOpen = true;
    }

    private ContextMenu BuildModernContextMenu(AppConfig config, DisplayInfo? currentDisplay, List<DisplayInfo> allDisplays)
    {
        var menu = new ContextMenu
        {
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(240, 26, 29, 36)),
            BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(60, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Foreground = System.Windows.Media.Brushes.White,
            FontSize = 12.5,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Display, Segoe UI, sans-serif")
        };

        // Header Item (Current Display info)
        var header = new MenuItem
        {
            Header = currentDisplay != null
                ? $"🖥️ {currentDisplay.FriendlyTitle}\n    {currentDisplay.CurrentWidth}×{currentDisplay.CurrentHeight} @ {currentDisplay.CurrentRefreshRate}Hz ({currentDisplay.CurrentAspectRatio})"
                : "🖥️ AspectShift Display Switcher",
            IsEnabled = false,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 199, 253))
        };
        menu.Items.Add(header);
        menu.Items.Add(new Separator());

        // Quick Switch Presets Menu
        var presetsMenu = new MenuItem { Header = "⚡ Switch Resolution Preset" };
        foreach (var preset in config.Presets)
        {
            bool isActive = currentDisplay != null &&
                            preset.Width == currentDisplay.CurrentWidth &&
                            preset.Height == currentDisplay.CurrentHeight;

            var item = new MenuItem
            {
                Header = $"{(isActive ? "✓ " : "   ")}{preset.Name} ({preset.Width}×{preset.Height})",
                FontWeight = isActive ? FontWeights.Bold : FontWeights.Normal,
                Foreground = isActive ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 230, 118)) : System.Windows.Media.Brushes.White
            };

            var p = preset;
            item.Click += (s, e) =>
            {
                if (currentDisplay != null)
                {
                    _onPresetSelected(p, currentDisplay);
                }
            };
            presetsMenu.Items.Add(item);
        }
        menu.Items.Add(presetsMenu);

        // Target Monitor Selector Submenu
        var monitorsMenu = new MenuItem { Header = "🖥️ Select Target Display" };
        foreach (var disp in allDisplays)
        {
            bool isCurrent = currentDisplay != null &&
                             disp.DeviceName.Equals(currentDisplay.DeviceName, StringComparison.OrdinalIgnoreCase);

            var item = new MenuItem
            {
                Header = $"{(isCurrent ? "✓ " : "   ")}{disp.FriendlyTitle} [{disp.CurrentWidth}×{disp.CurrentHeight}]",
                FontWeight = isCurrent ? FontWeights.Bold : FontWeights.Normal
            };

            var d = disp;
            item.Click += (s, e) =>
            {
                config.TargetDisplay = d.DeviceName;
                _configService.Save(config);
            };
            monitorsMenu.Items.Add(item);
        }
        menu.Items.Add(monitorsMenu);

        // Open Flyout Shortcut
        var flyoutItem = new MenuItem { Header = $"🪟 Open AspectShift Flyout ({config.Hotkey.DisplayText})" };
        flyoutItem.Click += (s, e) => _onOpenFlyout();
        menu.Items.Add(flyoutItem);

        menu.Items.Add(new Separator());

        // Run on Startup Toggle
        var startupItem = new MenuItem
        {
            Header = "🚀 Run on Windows Startup",
            IsCheckable = true,
            IsChecked = StartupService.IsRunOnStartupEnabled()
        };
        startupItem.Click += (s, e) =>
        {
            bool newState = !StartupService.IsRunOnStartupEnabled();
            StartupService.SetRunOnStartup(newState);
            startupItem.IsChecked = newState;
        };
        menu.Items.Add(startupItem);

        // Open config.json
        var configItem = new MenuItem { Header = "⚙️ Edit Configuration (config.json)" };
        configItem.Click += (s, e) => _configService.OpenInEditor();
        menu.Items.Add(configItem);

        // About
        var aboutItem = new MenuItem { Header = "ℹ️ About AspectShift..." };
        aboutItem.Click += (s, e) =>
        {
            MessageBox.Show(
                "AspectShift v1.0.0\n\n" +
                "Lightweight Windows utility to quickly cycle display resolutions & aspect ratios (32:9, 21:9, 16:9 centered with 1:1 pixel mapping).\n\n" +
                $"Global Hotkey: {config.Hotkey.DisplayText}\n" +
                "Config file: " + _configService.ConfigFilePath,
                "About AspectShift",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        };
        menu.Items.Add(aboutItem);

        menu.Items.Add(new Separator());

        // Exit
        var exitItem = new MenuItem { Header = "❌ Exit AspectShift" };
        exitItem.Click += (s, e) => _onExit();
        menu.Items.Add(exitItem);

        return menu;
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        Shell32.Shell_NotifyIcon(Shell32.NIM_DELETE, ref _nid);

        if (_hIcon != IntPtr.Zero)
        {
            User32.DestroyIcon(_hIcon);
            _hIcon = IntPtr.Zero;
        }

        _hwndSource.RemoveHook(HwndHook);
        _hwndSource.Dispose();
        GC.SuppressFinalize(this);
    }
}
