# Removes the AspectShift tray app installed by install.ps1.

$installDir = Join-Path $env:LOCALAPPDATA 'Programs\AspectShift'
$shortcut   = Join-Path ([Environment]::GetFolderPath('Programs')) 'AspectShift.lnk'

Get-Process AspectShiftTray -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'AspectShift' -ErrorAction SilentlyContinue
Remove-Item $shortcut -ErrorAction SilentlyContinue
Remove-Item $installDir -Recurse -Force -ErrorAction SilentlyContinue

Write-Host 'AspectShift uninstalled.'
