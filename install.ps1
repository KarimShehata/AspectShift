# Installs the AspectShift tray app for the current user (no admin needed):
#   - copies AspectShiftTray.exe to %LOCALAPPDATA%\Programs\AspectShift
#     (uses the exe next to this script if present - e.g. from a release zip -
#      otherwise builds it from source, which requires the .NET 8 SDK)
#   - adds a Start Menu shortcut
#   - registers it to start with Windows (HKCU Run key)
#   - launches it
# Uninstall with uninstall.ps1.

$ErrorActionPreference = 'Stop'
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\AspectShift'
$exe        = Join-Path $installDir 'AspectShiftTray.exe'
$shortcut   = Join-Path ([Environment]::GetFolderPath('Programs')) 'AspectShift.lnk'
$localExe   = Join-Path $PSScriptRoot 'AspectShiftTray.exe'
$project    = Join-Path $PSScriptRoot 'src\AspectShift.Tray\AspectShift.Tray.csproj'

Write-Host 'Stopping running instance (if any)...'
Get-Process AspectShiftTray -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500
New-Item -ItemType Directory -Path $installDir -Force | Out-Null

if (Test-Path $localExe) {
    Write-Host "Copying AspectShiftTray.exe to $installDir ..."
    Copy-Item $localExe $exe -Force
}
elseif (Test-Path $project) {
    Write-Host "Building and publishing to $installDir ..."
    dotnet publish $project -c Release -r win-x64 --self-contained false `
        -p:PublishSingleFile=true -p:DebugType=none -o $installDir -nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }
}
else {
    throw 'AspectShiftTray.exe not found next to this script, and no source project to build.'
}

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

Write-Host 'Installed. Look for the tray icon; hotkey is Win+Shift+P.'
