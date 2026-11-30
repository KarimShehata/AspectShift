using System.Diagnostics;
using System.Windows.Interop;
using System.Windows.Threading;
using AspectShift.Models;
using AspectShift.Native;

namespace AspectShift.Services;

public class HotkeyService : IDisposable
{
    private const int HotkeyId = 9001;
    private readonly HwndSource _hwndSource;
    private readonly DispatcherTimer _modifierPollTimer;
    private HotkeyConfig? _currentConfig;
    private bool _isRegistered;
    private bool _isTrackingModifiers;

    public event Action? HotkeyPressed;
    public event Action? ModifiersReleased;

    public HotkeyService()
    {
        // Create a hidden message window via HwndSource
        var parameters = new HwndSourceParameters("AspectShift_HotkeyListener")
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

        _modifierPollTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(25)
        };
        _modifierPollTimer.Tick += OnModifierPollTick;
    }

    public IntPtr Handle => _hwndSource.Handle;

    public string ActiveHotkeyDisplayText => _currentConfig?.DisplayText ?? "Unregistered";
    public bool IsRegistered => _isRegistered;

    public bool Register(HotkeyConfig config)
    {
        Unregister();
        _currentConfig = config;

        uint modifiers = config.GetWin32Modifiers();
        uint vk = config.GetVirtualKeyCode();

        _isRegistered = User32.RegisterHotKey(_hwndSource.Handle, HotkeyId, modifiers, vk);
        if (!_isRegistered)
        {
            Debug.WriteLine($"Failed to register hotkey {config.DisplayText}. Attempting fallback to Ctrl+Alt+R...");

            // If Win+Alt+R failed (due to Windows Game Bar), fallback to Ctrl+Alt+R
            var fallback = new HotkeyConfig { Modifiers = new List<string> { "Ctrl", "Alt" }, Key = config.Key };
            uint fbMods = fallback.GetWin32Modifiers();
            uint fbVk = fallback.GetVirtualKeyCode();

            _isRegistered = User32.RegisterHotKey(_hwndSource.Handle, HotkeyId, fbMods, fbVk);
            if (_isRegistered)
            {
                _currentConfig = fallback;
                Debug.WriteLine($"Fallback hotkey {_currentConfig.DisplayText} registered successfully.");
            }
            else
            {
                // Try Win+Shift+R
                var fallback2 = new HotkeyConfig { Modifiers = new List<string> { "Win", "Shift" }, Key = config.Key };
                _isRegistered = User32.RegisterHotKey(_hwndSource.Handle, HotkeyId, fallback2.GetWin32Modifiers(), fallback2.GetVirtualKeyCode());
                if (_isRegistered)
                {
                    _currentConfig = fallback2;
                }
            }
        }

        return _isRegistered;
    }

    public void Unregister()
    {
        if (_isRegistered)
        {
            User32.UnregisterHotKey(_hwndSource.Handle, HotkeyId);
            _isRegistered = false;
        }
        StopModifierTracking();
    }

    public void StartModifierTracking()
    {
        _isTrackingModifiers = true;
        _modifierPollTimer.Start();
    }

    public void StopModifierTracking()
    {
        _isTrackingModifiers = false;
        _modifierPollTimer.Stop();
    }

    public bool AreModifiersPressed()
    {
        if (_currentConfig == null) return false;

        foreach (var mod in _currentConfig.Modifiers)
        {
            switch (mod.Trim().ToLowerInvariant())
            {
                case "win":
                case "windows":
                    if (IsKeyDown(User32.VK_LWIN) || IsKeyDown(User32.VK_RWIN))
                        return true;
                    break;
                case "alt":
                    if (IsKeyDown(User32.VK_MENU) || IsKeyDown(User32.VK_LMENU) || IsKeyDown(User32.VK_RMENU))
                        return true;
                    break;
                case "ctrl":
                case "control":
                    if (IsKeyDown(User32.VK_CONTROL))
                        return true;
                    break;
                case "shift":
                    if (IsKeyDown(User32.VK_SHIFT))
                        return true;
                    break;
            }
        }

        return false;
    }

    private static bool IsKeyDown(int vKey)
    {
        return (User32.GetAsyncKeyState(vKey) & 0x8000) != 0;
    }

    private void OnModifierPollTick(object? sender, EventArgs e)
    {
        if (!_isTrackingModifiers) return;

        if (!AreModifiersPressed())
        {
            StopModifierTracking();
            ModifiersReleased?.Invoke();
        }
    }

    private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == User32.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            HotkeyPressed?.Invoke();
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Unregister();
        _modifierPollTimer.Stop();
        _hwndSource.RemoveHook(HwndHook);
        _hwndSource.Dispose();
        GC.SuppressFinalize(this);
    }
}
