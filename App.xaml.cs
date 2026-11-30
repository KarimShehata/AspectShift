using System.Diagnostics;
using System.Threading;
using System.Windows;
using AspectShift.Models;
using AspectShift.Native;
using AspectShift.Services;
using AspectShift.UI;

namespace AspectShift;

public partial class App : Application
{
    private const string MutexName = "AspectShift_SingleInstance_Mutex_9F2A7B";
    private Mutex? _singleInstanceMutex;

    private ConfigService? _configService;
    private HotkeyService? _hotkeyService;
    private TrayIconManager? _trayIconManager;
    private FlyoutWindow? _flyoutWindow;
    private ConfirmationWindow? _activeConfirmationWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Ensure single instance
        _singleInstanceMutex = new Mutex(true, MutexName, out bool isNewInstance);
        if (!isNewInstance)
        {
            MessageBox.Show(
                "AspectShift is already running in your system tray.\nPress Win+Alt+R to cycle resolutions or check the notification area.",
                "AspectShift",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        try
        {
            InitializeApplication();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"AspectShift encountered a fatal startup error:\n\n{ex.Message}\n\n{ex.StackTrace}",
                "AspectShift - Startup Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown();
        }
    }

    private void InitializeApplication()
    {
        _configService = new ConfigService();
        var config = _configService.LoadOrCreate();

        _hotkeyService = new HotkeyService();
        bool hotkeyOk = _hotkeyService.Register(config.Hotkey);
        if (!hotkeyOk)
        {
            Debug.WriteLine($"Failed to register global hotkey: {config.Hotkey.DisplayText}");
        }

        _flyoutWindow = new FlyoutWindow(_configService, _hotkeyService, config);
        _flyoutWindow.ResolutionChangeRequested += OnResolutionChangeRequested;

        _hotkeyService.HotkeyPressed += () =>
        {
            Dispatcher.Invoke(() => _flyoutWindow.ShowAndCycle());
        };

        _trayIconManager = new TrayIconManager(
            _configService,
            onOpenFlyout: () => Dispatcher.Invoke(() => _flyoutWindow.ShowAndCycle()),
            onPresetSelected: (preset, display) => Dispatcher.Invoke(() => OnResolutionChangeRequested(preset, display)),
            onExit: () => Dispatcher.Invoke(ExitApplication));

        UpdateTrayStatus(config);
    }

    private void UpdateTrayStatus(AppConfig config)
    {
        if (_trayIconManager == null) return;

        var target = DisplayManager.GetTargetDisplay(config.TargetDisplay);
        if (target != null)
        {
            _trayIconManager.UpdateTooltip($"AspectShift - {target.FriendlyTitle} [{target.CurrentWidth}×{target.CurrentHeight} @ {target.CurrentRefreshRate}Hz]");
        }
        else
        {
            _trayIconManager.UpdateTooltip("AspectShift - Ultrawide Resolution Switcher");
        }
    }

    private void OnResolutionChangeRequested(ResolutionPreset preset, DisplayInfo targetDisplay)
    {
        if (_configService == null) return;
        var config = _configService.LoadOrCreate();

        // Check if already on this resolution and refresh rate
        int targetHz = preset.RefreshRate > 0 ? preset.RefreshRate : DisplayManager.GetMaxRefreshRate(targetDisplay.DeviceName, preset.Width, preset.Height);

        if (targetDisplay.CurrentWidth == preset.Width &&
            targetDisplay.CurrentHeight == preset.Height &&
            (preset.RefreshRate <= 0 || targetDisplay.CurrentRefreshRate == preset.RefreshRate))
        {
            Debug.WriteLine("Already active on requested resolution and refresh rate.");
            return;
        }

        // Remember previous settings for safety revert mechanism
        int prevWidth = targetDisplay.CurrentWidth;
        int prevHeight = targetDisplay.CurrentHeight;
        int prevRefreshRate = targetDisplay.CurrentRefreshRate;
        string deviceName = targetDisplay.DeviceName;
        string displayTitle = targetDisplay.FriendlyTitle;

        // Perform display change
        var result = DisplayManager.ChangeResolution(
            deviceName,
            preset.Width,
            preset.Height,
            preset.RefreshRate,
            config.ForceCenter1to1Scaling,
            config.DynamicChangeOnly);

        if (result.Success)
        {
            UpdateTrayStatus(config);
            _flyoutWindow?.RefreshDisplayState();

            // Show 15-second safety revert prompt if enabled
            if (config.EnableRevertSafetyPrompt)
            {
                _activeConfirmationWindow?.Close();

                _activeConfirmationWindow = new ConfirmationWindow(
                    deviceName: deviceName,
                    displayTitle: displayTitle,
                    newWidth: result.AppliedWidth,
                    newHeight: result.AppliedHeight,
                    newRefreshRate: result.AppliedRefreshRate,
                    prevWidth: prevWidth,
                    prevHeight: prevHeight,
                    prevRefreshRate: prevRefreshRate,
                    timeoutSeconds: config.RevertSafetyTimeoutSeconds);

                _activeConfirmationWindow.RevertConfirmed += () =>
                {
                    UpdateTrayStatus(config);
                    _flyoutWindow?.RefreshDisplayState();
                };

                _activeConfirmationWindow.KeepConfirmed += () =>
                {
                    UpdateTrayStatus(config);
                    _flyoutWindow?.RefreshDisplayState();
                };

                _activeConfirmationWindow.Show();
                _activeConfirmationWindow.Activate();
            }
        }
        else
        {
            MessageBox.Show(
                $"Failed to switch to {preset.ResolutionText} @ {(preset.RefreshRate > 0 ? preset.RefreshRate + "Hz" : "MaxHz")}:\n\n{result.ErrorMessage}",
                "AspectShift - Display Change Failed",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ExitApplication()
    {
        _activeConfirmationWindow?.Close();
        _flyoutWindow?.Close();
        _trayIconManager?.Dispose();
        _hotkeyService?.Dispose();
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIconManager?.Dispose();
        _hotkeyService?.Dispose();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
