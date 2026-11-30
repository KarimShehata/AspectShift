# Import the DisplaySettings module
Import-Module DisplaySettings

# Get current display settings
$currentSettings = Get-DisplayResolution

# Define target resolutions
$lowRes = @{ Width = 2560; Height = 1440 }
$highRes = @{ Width = 5120; Height = 1440 }

# Check current resolution and toggle to the other
if ($currentSettings.dmPelsWidth -eq $lowRes.Width -and $currentSettings.dmPelsHeight -eq $lowRes.Height) {
    Set-DisplayResolution -Width $highRes.Width -Height $highRes.Height
    Write-Host "Resolution changed to 5120x1440"
} elseif ($currentSettings.dmPelsWidth -eq $highRes.Width -and $currentSettings.dmPelsHeight -eq $highRes.Height) {
    Set-DisplayResolution -Width $lowRes.Width -Height $lowRes.Height
    Write-Host "Resolution changed to 2560x1440"
} else {
    Write-Host "Current resolution is neither 2560x1440 nor 5120x1440. Setting to 2560x1440."
    Set-DisplayResolution -Width $lowRes.Width -Height $lowRes.Height
}