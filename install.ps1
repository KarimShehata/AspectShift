# Installs the AspectShift tray app for the current user (no admin needed):
#   - publishes to %LOCALAPPDATA%\Programs\AspectShift
#   - adds a Start Menu shortcut
#   - registers it to start with Windows (HKCU Run key)
#   - launches it
# Requires the .NET 8 SDK. Uninstall with uninstall.ps1.

$ErrorActionPreference = 'Stop'
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\AspectShift'
$exe        = Join-Path $installDir 'AspectShiftTray.exe'
$shortcut   = Join-Path ([Environment]::GetFolderPath('Programs')) 'AspectShift.lnk'

Write-Host 'Stopping running instance (if any)...'
Get-Process AspectShiftTray -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

Write-Host "Publishing to $installDir ..."
dotnet publish (Join-Path $PSScriptRoot 'Tray\AspectShift.Tray.csproj') `
    -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:DebugType=none -o $installDir -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

Write-Host 'Creating Start Menu shortcut...'
$wsh = New-Object -ComObject WScript.Shell
$lnk = $wsh.CreateShortcut($shortcut)
$lnk.TargetPath = $exe
$lnk.WorkingDirectory = $installDir
$lnk.Description = 'AspectShift - display resolution switcher'
$lnk.Save()

Write-Host 'Enabling start with Windows...'
Set-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'AspectShift' -Value "`"$exe`""

Write-Host 'Starting AspectShift...'
Start-Process $exe

Write-Host "Installed. Look for the tray icon; hotkey is Win+Shift+P."
