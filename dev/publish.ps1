# Builds the Blazor card into out/site for Cloudflare Pages (project xmas2026-drawnui, domain xmas2026.drawnui.net).
# Deploys only with -Deploy:  pwsh dev/publish.ps1 -Deploy
param([switch]$Deploy)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'out'
$site = Join-Path $out 'site'

Remove-Item -Recurse -Force $out, (Join-Path $root 'Blazor/bin'), (Join-Path $root 'Blazor/obj') -ErrorAction SilentlyContinue
dotnet publish (Join-Path $root 'Blazor') -c Release -p:CompressionEnabled=false -o (Join-Path $out 'publish')
if ($LASTEXITCODE) { throw "publish failed ($LASTEXITCODE)" }
Move-Item (Join-Path $out 'publish/wwwroot') $site

# Stamp ?v=<content hash> on files index.html links without a fingerprint.
$index = Join-Path $site 'index.html'
$html = Get-Content $index -Raw
foreach ($f in 'favicon.ico', 'graphics.css', 'og.jpg') {
    $path = Join-Path $site $f
    if (-not (Test-Path $path)) { continue }
    $v = (Get-FileHash $path -Algorithm SHA256).Hash.Substring(0, 10).ToLower()
    $html = [regex]::Replace($html, [regex]::Escape($f) + '(\?v=[0-9a-f]+)?(?=")', "$f?v=$v")
}
Set-Content $index $html -NoNewline

# index.html must never be cached at the edge or in the browser.
# ponytail: no immutable rule for _framework, blazor.webassembly.js has no fingerprint.
@'
/
  Cache-Control: no-cache
/index.html
  Cache-Control: no-cache
'@ | Set-Content (Join-Path $site '_headers') -NoNewline

"Site ready: $site"
if ($Deploy) {
    npx wrangler pages deploy $site --project-name xmas2026-drawnui --branch master
    if ($LASTEXITCODE) { throw "deploy failed ($LASTEXITCODE)" }
}
