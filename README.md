# AspectShift

A tiny Windows tray app that cycles your display between its **native resolution**, **2560×1440** and **1920×1080**. You can switch with a click, from a menu, or with a **Win+P style popup** opened by a hotkey.

It was made for super-ultrawide (32:9, 5120×1440) monitors, where you often want to drop to a 16:9 mode for a game or a screen share. It works on any monitor.

It uses the same mechanism as **Settings → System → Display → Display resolution**: the Win32 `ChangeDisplaySettingsEx` API. It doesn't use drivers, services or admin rights.

## Features

- **Tray icon**
  - Left-click cycles native → 2560×1440 → 1920×1080 → native.
  - Right-click opens a menu with each resolution (the current one is ticked), *Start with Windows* and *Exit*.
- **Hotkey popup (`Win+Shift+P`)**, styled like the Windows `Win+P` flyout:
  - Hold `Win+Shift` and tap `P` to move the highlight. Release the keys to apply it.
  - Or press the hotkey once and let go, then use the arrow keys and `Enter`, or click an entry. `Esc` closes the popup.
  - If `Win+Shift+P` is already taken, the app uses `Ctrl+Alt+P`. The tray menu shows which one is active.
- Always uses the **highest refresh rate** available for the chosen resolution.
- Resolutions the monitor doesn't support are skipped automatically.
- The change is saved, just like changing it in Windows Settings.
- **CLI** (`aspectshift.exe`) for scripts and shortcuts.

## Install

1. Download the latest zip from [Releases](https://github.com/KarimShehata/AspectShift/releases):
   - `AspectShift-x.y.z-win-x64.zip` is small but needs the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0).
   - `AspectShift-x.y.z-win-x64-self-contained.zip` is larger and needs nothing else.
2. Extract it and run:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\install.ps1
   ```
   This installs the app to `%LOCALAPPDATA%\Programs\AspectShift`, adds a Start Menu shortcut, sets it to start with Windows and launches it. It doesn't need admin rights.

To remove it, run `uninstall.ps1`.

You can also skip installing and just run `AspectShiftTray.exe` directly. Use *Start with Windows* in the tray menu if you want it to start automatically.

## CLI

```
aspectshift                 cycle: native -> 2560x1440 -> 1920x1080 -> native
aspectshift native          switch to the native (largest) resolution
aspectshift set 2560x1440   switch to a specific resolution
aspectshift list            list displays, current and supported modes
aspectshift -d \\.\DISPLAY2 target a specific display (default: primary)
```

## Tips for ultrawide monitors

When dropping from 5120×1440 to 2560×1440, set GPU scaling to **No scaling** (NVIDIA: *Adjust desktop size and position*; AMD: *GPU Scaling → Center*). That gives you a sharp, centered 16:9 picture with black bars instead of a stretched image.

## Build from source

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet build -c Release     # build both projects
.\install.ps1               # build + install the tray app from source
.\publish.ps1               # create release zips in .\artifacts
```

### Project layout

```
src/
  Shared/Display.cs        resolution enumeration + switching (Win32 P/Invoke)
  AspectShift.Tray/        WinForms tray app, hotkey, popup, startup registration
  AspectShift.Cli/         command-line tool
install.ps1 / uninstall.ps1
publish.ps1                builds release zips
```

The target resolutions are defined in `Display.CycleTargets` in [src/Shared/Display.cs](src/Shared/Display.cs).

## License

[MIT](LICENSE)
