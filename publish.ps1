# Builds release zips into .\artifacts:
#   AspectShift-<version>-win-x64.zip                (small; needs .NET 8 Desktop Runtime)
#   AspectShift-<version>-win-x64-self-contained.zip (larger; no runtime needed)
# Each zip contains AspectShiftTray.exe, aspectshift.exe (CLI), install/uninstall scripts, README and LICENSE.

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
$version = ($props.Project.PropertyGroup.Version | Where-Object { $_ }) | Select-Object -First 1
$artifacts = Join-Path $root 'artifacts'

Remove-Item $artifacts -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $artifacts | Out-Null

$variants = @(
    @{ Suffix = '';                SelfContained = 'false'; Extra = @() },
    @{ Suffix = '-self-contained'; SelfContained = 'true';  Extra = @('-p:EnableCompressionInSingleFile=true') }
)

foreach ($v in $variants) {
    $name  = "AspectShift-$version-win-x64$($v.Suffix)"
    $stage = Join-Path $artifacts $name

    foreach ($proj in 'AspectShift.Tray', 'AspectShift.Cli') {
        dotnet publish (Join-Path $root "src\$proj\$proj.csproj") -c Release -r win-x64 `
            --self-contained $v.SelfContained -p:PublishSingleFile=true -p:DebugType=none `
            @($v.Extra) -o $stage -nologo -v q
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $proj" }
    }

    Copy-Item (Join-Path $root 'install.ps1'), (Join-Path $root 'uninstall.ps1'), `
              (Join-Path $root 'README.md'), (Join-Path $root 'LICENSE') $stage

    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath "$stage.zip" -Force
    Remove-Item $stage -Recurse -Force
    Write-Host "Created $stage.zip"
}
