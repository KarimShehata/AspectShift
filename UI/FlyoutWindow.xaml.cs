using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using AspectShift.Models;
using AspectShift.Native;
using AspectShift.Services;

namespace AspectShift.UI;

public partial class FlyoutWindow : Window
{
    private readonly ConfigService _configService;
    private readonly HotkeyService _hotkeyService;
    private AppConfig _config;
    private DisplayInfo? _targetDisplay;
    private ObservableCollection<ResolutionPreset> _presets = new();
    private readonly DispatcherTimer _inactivityTimer;
    private bool _isClosingOrApplying;

    public event Action<ResolutionPreset, DisplayInfo>? ResolutionChangeRequested;

    public FlyoutWindow(ConfigService configService, HotkeyService hotkeyService, AppConfig config)
    {
        InitializeComponent();
        _configService = configService;
        _hotkeyService = hotkeyService;
        _config = config;

        _inactivityTimer = new DispatcherTimer();
        _inactivityTimer.Tick += OnInactivityTimeout;

        _hotkeyService.ModifiersReleased += OnModifiersReleased;

        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        DwmApi.ApplyModernWindowStyles(hwnd, darkMode: true, acrylicBackdrop: true);
    }

    public void UpdateConfig(AppConfig config)
    {
        _config = config;
        HotkeyHintText.Text = _hotkeyService.ActiveHotkeyDisplayText;
    }

    /// <summary>
    /// Opens the flyout or cycles to the next preset (identical to Win+P behavior).
    /// </summary>
    public void ShowAndCycle()
    {
        RefreshDisplayState();

        if (!IsVisible)
        {
            _isClosingOrApplying = false;

            // Position at bottom-right corner of target monitor (Win+P position)
            PositionAtBottomRight();

            Show();
            Activate();
            Focus();

            var fadeIn = (Storyboard)Resources["FadeInStory"];
            fadeIn.Begin();

            // Select next preset relative to currently active one
            int activeIndex = -1;
            for (int i = 0; i < _presets.Count; i++)
            {
                if (_presets[i].IsActive)
                {
                    activeIndex = i;
                    break;
                }
            }

            int nextIndex = (activeIndex + 1) % Math.Max(1, _presets.Count);
            PresetsListBox.SelectedIndex = nextIndex;
            PresetsListBox.ScrollIntoView(PresetsListBox.SelectedItem);
        }
        else
        {
            // Already visible: cycle to next preset
            int next = (PresetsListBox.SelectedIndex + 1) % Math.Max(1, _presets.Count);
            PresetsListBox.SelectedIndex = next;
            PresetsListBox.ScrollIntoView(PresetsListBox.SelectedItem);
        }

        if (_config.InactivityTimeoutMs > 0)
        {
            ResetInactivityTimer();
        }

        if (_config.CommitOnModifierRelease)
        {
            _hotkeyService.StartModifierTracking();
        }
    }

    public void RefreshDisplayState()
    {
        _targetDisplay = DisplayManager.GetTargetDisplay(_config.TargetDisplay);
        if (_targetDisplay == null) return;

        TargetDisplayLabel.Text = _targetDisplay.FriendlyTitle;
        CurrentResolutionLabel.Text = $"{_targetDisplay.CurrentWidth}×{_targetDisplay.CurrentHeight} @ {_targetDisplay.CurrentRefreshRate}Hz";
        HotkeyHintText.Text = _hotkeyService.ActiveHotkeyDisplayText;

        _presets.Clear();
        foreach (var p in _config.Presets)
        {
            // Mark active if width and height match current mode
            p.IsActive = (p.Width == _targetDisplay.CurrentWidth && p.Height == _targetDisplay.CurrentHeight);
            _presets.Add(p);
        }

        PresetsListBox.ItemsSource = _presets;
    }

    /// <summary>
    /// Position the flyout in the bottom-right corner of the target monitor, matching the Windows 11 Win+P flyout.
    /// </summary>
    private void PositionAtBottomRight()
    {
        if (_targetDisplay == null) return;

        var workArea = DisplayManager.GetDisplayWorkArea(_targetDisplay.DeviceName);

        // Calculate DPI scaling factor
        double dpiScaleX = 1.0;
        double dpiScaleY = 1.0;
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget != null)
        {
            dpiScaleX = source.CompositionTarget.TransformToDevice.M11;
            dpiScaleY = source.CompositionTarget.TransformToDevice.M22;
        }

        // Convert workArea from physical monitor pixels to WPF device-independent pixels (DIPs)
        double workAreaRightDips = (workArea.Left + workArea.Width) / dpiScaleX;
        double workAreaBottomDips = (workArea.Top + workArea.Height) / dpiScaleY;

        double margin = 16.0;

        Left = workAreaRightDips - Width - margin;
        Top = workAreaBottomDips - Height - margin;
    }

    private void ResetInactivityTimer()
    {
        _inactivityTimer.Stop();
        if (_config.InactivityTimeoutMs > 0)
        {
            _inactivityTimer.Interval = TimeSpan.FromMilliseconds(_config.InactivityTimeoutMs);
            _inactivityTimer.Start();
        }
    }

    private void OnInactivityTimeout(object? sender, EventArgs e)
    {
        _inactivityTimer.Stop();

        if (IsVisible && !_isClosingOrApplying && _config.InactivityTimeoutMs > 0)
        {
            CommitSelectedPreset();
        }
    }

    private void OnModifiersReleased()
    {
        if (!IsVisible || _isClosingOrApplying) return;

        if (_config.CommitOnModifierRelease)
        {
            _inactivityTimer.Stop();
            CommitSelectedPreset();
        }
    }

    private void PresetsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PresetsListBox.SelectedItem is ResolutionPreset selected)
        {
            StatusMessageText.Text = $"{selected.Name} ({selected.Width}×{selected.Height})";
            if (_config.InactivityTimeoutMs > 0)
            {
                ResetInactivityTimer();
            }
        }
    }

    private void PresetsListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        CommitSelectedPreset();
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        CommitSelectedPreset();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DismissWithoutApplying();
            return;
        }

        if (e.Key == Key.Enter || e.Key == Key.Space)
        {
            e.Handled = true;
            CommitSelectedPreset();
            return;
        }

        if (e.Key == Key.Up)
        {
            e.Handled = true;
            int prev = PresetsListBox.SelectedIndex - 1;
            if (prev < 0) prev = _presets.Count - 1;
            PresetsListBox.SelectedIndex = prev;
            PresetsListBox.ScrollIntoView(PresetsListBox.SelectedItem);
            if (_config.InactivityTimeoutMs > 0) ResetInactivityTimer();
            return;
        }

        if (e.Key == Key.Down)
        {
            e.Handled = true;
            int next = (PresetsListBox.SelectedIndex + 1) % Math.Max(1, _presets.Count);
            PresetsListBox.SelectedIndex = next;
            PresetsListBox.ScrollIntoView(PresetsListBox.SelectedItem);
            if (_config.InactivityTimeoutMs > 0) ResetInactivityTimer();
            return;
        }
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        // Close flyout when clicking outside (matching Win+P behavior)
        if (IsVisible && !_isClosingOrApplying)
        {
            DismissWithoutApplying();
        }
    }

    public void CommitSelectedPreset()
    {
        if (_isClosingOrApplying) return;
        _isClosingOrApplying = true;

        _inactivityTimer.Stop();
        _hotkeyService.StopModifierTracking();

        if (PresetsListBox.SelectedItem is ResolutionPreset preset && _targetDisplay != null)
        {
            Hide();
            _isClosingOrApplying = false;

            ResolutionChangeRequested?.Invoke(preset, _targetDisplay);
        }
        else
        {
            DismissWithoutApplying();
        }
    }

    public void DismissWithoutApplying()
    {
        if (_isClosingOrApplying) return;
        _isClosingOrApplying = true;

        _inactivityTimer.Stop();
        _hotkeyService.StopModifierTracking();

        var fadeOut = (Storyboard)Resources["FadeOutStory"];
        fadeOut.Completed += (s, args) =>
        {
            Hide();
            _isClosingOrApplying = false;
        };
        fadeOut.Begin();
    }
}
