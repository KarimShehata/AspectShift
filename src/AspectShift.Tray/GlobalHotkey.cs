using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AspectShift.Tray;

/// <summary>Registers a single global hotkey and raises <see cref="Pressed"/> when it fires.</summary>
internal sealed class GlobalHotkey : NativeWindow, IDisposable
{
    public const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_WIN = 0x8, MOD_NOREPEAT = 0x4000;
    private const int WM_HOTKEY = 0x0312;
    private const int Id = 0xA5;

    public event Action? Pressed;
    public bool IsRegistered { get; }

    public GlobalHotkey(uint modifiers, Keys key)
    {
        CreateHandle(new CreateParams());
        IsRegistered = RegisterHotKey(Handle, Id, modifiers | MOD_NOREPEAT, (uint)key);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY && m.WParam == Id) Pressed?.Invoke();
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        if (IsRegistered) UnregisterHotKey(Handle, Id);
        DestroyHandle();
    }

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
