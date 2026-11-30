using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using AspectShift.Models;
using AspectShift.Native;

namespace AspectShift.UI;

public partial class ConfirmationWindow : Window
{
    private readonly DispatcherTimer _timer;
    private readonly string _deviceName;
    private readonly int _prevWidth;
    private readonly int _prevHeight;
    private readonly int _prevRefreshRate;
    private readonly int _totalSeconds;
    private double _remainingSeconds;
    private bool _hasDecided;

    public event Action? RevertConfirmed;
    public event Action? KeepConfirmed;

    public ConfirmationWindow(
        string deviceName,
        string displayTitle,
        int newWidth,
        int newHeight,
        int newRefreshRate,
        int prevWidth,
        int prevHeight,
        int prevRefreshRate,
        int timeoutSeconds = 15)
    {
        InitializeComponent();

        _deviceName = deviceName;
        _prevWidth = prevWidth;
        _prevHeight = prevHeight;
        _prevRefreshRate = prevRefreshRate;
        _totalSeconds = Math.Max(5, timeoutSeconds);
        _remainingSeconds = _totalSeconds;

        TargetDeviceLabel.Text = $"Display: {displayTitle}";
        NewModeLabel.Text = $"Switched to: {newWidth} × {newHeight} @ {newRefreshRate} Hz";
        CountdownLabel.Text = $"Reverting back to {_prevWidth}×{_prevHeight} in {_totalSeconds}s if unconfirmed...";

        TimeoutProgressBar.Maximum = _totalSeconds * 10;
        TimeoutProgressBar.Value = _remainingSeconds * 10;

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };
        _timer.Tick += OnTimerTick;

        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        DwmApi.ApplyModernWindowStyles(hwnd, darkMode: true, acrylicBackdrop: true);

        PositionOnTargetDisplay();
        _timer.Start();
        KeepButton.Focus();
    }

    private void PositionOnTargetDisplay()
    {
        var dm = new User32.DEVMODE();
        dm.dmSize = (ushort)System.Runtime.InteropServices.Marshal.SizeOf<User32.DEVMODE>();

        if (User32.EnumDisplaySettingsEx(_deviceName, User32.ENUM_CURRENT_SETTINGS, ref dm, 0))
        {
            double screenLeft = dm.dmPosition.x;
            double screenTop = dm.dmPosition.y;
            double screenWidth = dm.dmPelsWidth;
            double screenHeight = dm.dmPelsHeight;

            Left = screenLeft + (screenWidth - Width) / 2.0;
            Top = screenTop + (screenHeight - Height) / 2.0;
        }
        else
        {
            Left = (SystemParameters.PrimaryScreenWidth - Width) / 2.0;
            Top = (SystemParameters.PrimaryScreenHeight - Height) / 2.0;
        }
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (_hasDecided) return;

        _remainingSeconds -= 0.1;
        TimeoutProgressBar.Value = Math.Max(0, _remainingSeconds * 10);

        int displaySec = (int)Math.Ceiling(Math.Max(0, _remainingSeconds));
        CountdownLabel.Text = $"Reverting back to {_prevWidth}×{_prevHeight} in {displaySec}s if unconfirmed...";

        if (_remainingSeconds <= 0)
        {
            _timer.Stop();
            ExecuteRevert();
        }
    }

    private void KeepButton_Click(object sender, RoutedEventArgs e)
    {
        ExecuteKeep();
    }

    private void RevertButton_Click(object sender, RoutedEventArgs e)
    {
        ExecuteRevert();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            ExecuteRevert();
        }
        else if (e.Key == Key.Enter || e.Key == Key.Space)
        {
            e.Handled = true;
            ExecuteKeep();
        }
    }

    private void ExecuteKeep()
    {
        if (_hasDecided) return;
        _hasDecided = true;
        _timer.Stop();
        KeepConfirmed?.Invoke();
        Close();
    }

    private void ExecuteRevert()
    {
        if (_hasDecided) return;
        _hasDecided = true;
        _timer.Stop();

        // Perform revert
        DisplayManager.ChangeResolution(_deviceName, _prevWidth, _prevHeight, _prevRefreshRate, forceCenter: true, dynamicOnly: false);
        RevertConfirmed?.Invoke();
        Close();
    }
}
