# AspectShift ↔

A modern, ultra-lightweight Windows 11 system tray utility engineered to quickly cycle display resolutions and aspect ratios (e.g., **5120×1440 native 32:9** down to **2560×1440 16:9 centered** or **1920×1080**) using a global hotkey with a native **Win+P style flyout UI** docked in the bottom-right corner.

Built specifically for gamers, streamers, and productivity enthusiasts on super-ultrawide (32:9) and ultrawide (21:9) monitors (such as Samsung Odyssey G9/Neo/OLED, LG UltraGear 45"/49", Philips Evnia, and Alienware OLEDs).

---

## 🌟 Highlights & Features

- **Windows 11 "Win+P" Style Bottom-Right Flyout:**
  - Docks smoothly in the **bottom-right corner** above the taskbar, exactly matching the native Windows 11 `Win+P` project flyout.
  - Acrylic & Mica backdrop blur via Win32 Desktop Window Manager (`DwmSetWindowAttribute`).
  - Dark mode aware, smooth rounded corners, Segoe UI Variable typography, and fluid slide-in animation.
- **Reliable Hotkey & Cycling:**
  - Default hotkey: **`Ctrl+Alt+R`** (avoids the Windows Game Bar conflict where `Win+Alt+R` is hijacked by Xbox Game Bar for video recording).
  - Pressing the hotkey reveals the flyout and keeps it open until you make a selection or dismiss it.
  - Repeatedly pressing the hotkey (or using $\uparrow$/$\downarrow$ arrow keys) cycles through your resolution presets.
  - Press <kbd>Enter</kbd> or click any preset to apply immediately.
  - Press <kbd>Esc</kbd> or click outside the flyout window to dismiss without making changes.
- **1:1 Pixel Mapping & Aspect Ratio Preservation:**
  - Maintains GPU driver scaling properties by building on top of the active `DEVMODE` structure (preserving color bit-depth, orientation, and driver scaling flags) and enforcing `DMDFO_CENTER` (1:1 centered pixel mapping with black pillarboxes).
  - Eliminates unwanted image stretching when downscaling (e.g. 5120×1440 $\to$ 2560×1440 or 1920×1080).
- **Preserve Maximum Refresh Rate:**
  - Queries the monitor driver (`EnumDisplaySettingsEx`) to automatically select and lock the **highest available refresh rate** (e.g., **144Hz / 240Hz / 360Hz**) for the chosen resolution.
- **15-Second Safety Revert Fallback:**
  - Protects against signal dropouts, black screens, or unsupported display timings.
  - If a newly applied mode is not confirmed within 15 seconds (or if you click "Revert Now" / press <kbd>Esc</kbd>), AspectShift instantly restores your previous resolution and refresh rate.
- **Multi-Monitor Aware:**
  - Bind AspectShift to any connected display device (`\\.\DISPLAY1`, `\\.\DISPLAY2`, etc.) or set to `"primary"` for automatic detection.
  - The flyout UI and safety dialog automatically position themselves on the targeted display.
- **System Tray Integration:**
  - Runs quietly in the notification area with a custom high-DPI icon.
  - Right-click context menu features:
    - Direct quick-switch preset list with active checkmark indicators.
    - Connected monitor switcher.
    - Quick shortcut to edit `config.json`.
    - "Run on Windows Startup" toggle (Registry `HKCU\...\Run`).
    - Exit.
- **Pure Win32 Architecture:**
  - Direct P/Invoke to `user32.dll`, `shell32.dll`, and `dwmapi.dll`.
  - Zero heavy third-party framework dependencies.

---

## 🎮 Ultrawide 1:1 Pixel Mapping Explained

When gaming on a 32:9 monitor (5120×1440), some competitive titles (e.g., *Valorant*, *Overwatch 2*, *StarCraft II*) or streaming software require a standard 16:9 aspect ratio.

By setting AspectShift to **2560×1440 (16:9 Centered)**:
- Together with your GPU scaling setting (NVIDIA Control Panel $\to$ *Adjust desktop size and position* $\to$ **No Scaling** / **Perform scaling on GPU/Display**), the monitor displays a perfect 27-inch 2560×1440 QHD screen centered directly in front of you with 1:1 pixel mapping (no blurry interpolation) and black side bars.
- When finished gaming, press **Ctrl+Alt+R** to toggle right back to your full **5120×1440 32:9** desktop.

---

## ⚙️ Configuration (`config.json`)

AspectShift looks for `config.json` next to `AspectShift.exe` (portable mode). If that location is read-only, it uses `%AppData%\AspectShift\config.json`.

You can open and edit your configuration anytime by right-clicking the tray icon and selecting **"Edit Configuration (config.json)"**.

### Example `config.json`
```json
{
  "targetDisplay": "primary",
  "hotkey": {
    "modifiers": [
      "Ctrl",
      "Alt"
    ],
    "key": "R"
  },
  "commitOnModifierRelease": false,
  "inactivityTimeoutMs": 0,
  "forceCenter1to1Scaling": true,
  "dynamicChangeOnly": false,
  "revertSafetyTimeoutSeconds": 15,
  "enableRevertSafetyPrompt": true,
  "presets": [
    {
      "name": "Native 32:9",
      "width": 5120,
      "height": 1440,
      "refreshRate": 0,
      "aspectRatio": "32:9",
      "description": "Full ultrawide dual-QHD desktop canvas"
    },
    {
      "name": "21:9 UWQHD Centered",
      "width": 3840,
      "height": 1440,
      "refreshRate": 0,
      "aspectRatio": "21:9",
      "description": "Cinematic 21:9 ultrawide with side black bars"
    },
    {
      "name": "16:9 QHD Centered (1:1)",
      "width": 2560,
      "height": 1440,
      "refreshRate": 0,
      "aspectRatio": "16:9",
      "description": "Standard 16:9 centered (1:1 pixel mapping)"
    },
    {
      "name": "16:9 FHD Centered (1:1)",
      "width": 1920,
      "height": 1080,
      "refreshRate": 0,
      "aspectRatio": "16:9",
      "description": "Maximum framerate esports performance (1:1 centered)"
    }
  ]
}
```

### Config Options Reference

| Key | Type | Default | Description |
|---|---|---|---|
| `targetDisplay` | string | `"primary"` | Display device to control (`"primary"` or e.g. `"\\\\.\\DISPLAY1"`). |
| `hotkey.modifiers` | string[] | `["Ctrl", "Alt"]` | Modifier keys: `"Ctrl"`, `"Alt"`, `"Win"`, `"Shift"`. |
| `hotkey.key` | string | `"R"` | Key: `"R"`, `"P"`, `"F11"`, etc. |
| `commitOnModifierRelease`| bool | `false` | When `false` (Win+P style), flyout stays open until Enter/click. When `true` (Alt+Tab style), releasing hotkey keys applies immediately. |
| `inactivityTimeoutMs` | int | `0` | Delay in ms before auto-committing. Set to `0` to disable inactivity auto-commit. |
| `forceCenter1to1Scaling` | bool | `true` | Enforces 1:1 pixel centered scaling (`DMDFO_CENTER`) with black pillarboxes/letterboxes. |
| `dynamicChangeOnly` | bool | `false` | When `true`, matches PowerShell `Set-DisplayResolution` flag 0 (dynamic without registry lock). |
| `revertSafetyTimeoutSeconds`| int | `15` | Duration of the countdown before reverting unconfirmed changes. |
| `enableRevertSafetyPrompt` | bool | `true` | Whether to display the 15-second safety revert overlay after switching. |
| `presets[].width` | int | - | Target horizontal pixels. |
| `presets[].height` | int | - | Target vertical pixels. |
| `presets[].refreshRate` | int | `0` | Desired refresh rate in Hz. Set to `0` to **auto-detect and lock the maximum Hz supported**. |

---

## 🛠️ Building & Packaging

### Build Release Binaries
```powershell
dotnet build -c Release
```

### Publish as a Self-Contained Single Executable
```powershell
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o .\publish
```

---

## 📄 License
MIT License.
