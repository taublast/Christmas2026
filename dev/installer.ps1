# Builds the Windows installer of the MAUI card: out/installer/christmas2026-<version>-setup-winx64.exe
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$built = Join-Path $root 'out/win'
[xml]$project = Get-Content (Join-Path $root 'Maui/ChristmasMaui.csproj')
$version = @($project.Project.PropertyGroup | ForEach-Object { $_.ApplicationDisplayVersion } | Where-Object { $_ })[0]
$short = $version -replace '\.', ''

Remove-Item -Recurse -Force $built -ErrorAction SilentlyContinue
dotnet publish (Join-Path $root 'Maui') -c Release -f net11.0-windows10.0.19041.0 -r win-x64 --self-contained `
    -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true -o $built
if ($LASTEXITCODE) { throw "publish failed ($LASTEXITCODE)" }

& "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" "/DVersion=$version" "/DShort=$short" "/DBuilt=$built" (Join-Path $PSScriptRoot 'installer.iss')
if ($LASTEXITCODE) { throw "installer failed ($LASTEXITCODE)" }
"Installer ready: " + (Join-Path $root "out/installer/christmas2026-$short-setup-winx64.exe")
