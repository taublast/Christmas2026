# Builds the Blazor card into out/site for Cloudflare Pages (project xmas2026-drawnui, domain xmas2026.drawnui.net).
# Deploys only with -Deploy:  pwsh dev/publish.ps1 -Deploy
param([switch]$Deploy)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'out'
$site = Join-Path $out 'site'

Remove-Item -Recurse -Force $out, (Join-Path $root 'Blazor/bin'), (Join-Path $root 'Blazor/obj') -ErrorAction SilentlyContinue
$commit = git -C $root rev-parse --short HEAD
$stamp = Get-Date -Format 'yyyyMMdd.HHmm'
dotnet publish (Join-Path $root 'Blazor') -c Release -p:CompressionEnabled=false -p:InformationalVersion="$stamp+$commit" -p:IncludeSourceRevisionInInformationalVersion=false -o (Join-Path $out 'publish')
if ($LASTEXITCODE) { throw "publish failed ($LASTEXITCODE)" }
Move-Item (Join-Path $out 'publish/wwwroot') $site

# Stamp ?v=<content hash> on files index.html links without a fingerprint.
$index = Join-Path $site 'index.html'
$html = Get-Content $index -Raw
foreach ($f in 'favicon.ico', 'graphics.css', 'og.jpg') {
    $path = Join-Path $site $f
    if (-not (Test-Path $path)) { continue }
    $v = (Get-FileHash $path -Algorithm SHA256).Hash.Substring(0, 10).ToLower()
    $html = [regex]::Replace($html, [regex]::Escape($f) + '(\?v=[0-9a-f]+)?(?=")', "${f}?v=$v")
}
# Cloudflare Pages refuses files over 25 MiB: ship the AOT runtime gzipped as .gzbin and inflate it in the browser.
Get-ChildItem (Join-Path $site '_framework') -Filter 'dotnet.native.*.wasm' | ForEach-Object {
    $src = [IO.File]::OpenRead($_.FullName); $dst = [IO.File]::Create($_.FullName + '.gzbin')
    $gz = [IO.Compression.GZipStream]::new($dst, [IO.Compression.CompressionLevel]::SmallestSize)
    $src.CopyTo($gz); $gz.Dispose(); $dst.Dispose(); $src.Dispose()
    Remove-Item $_.FullName
}
$boot = @'
    <script src="_framework/blazor.webassembly.js" autostart="false"></script>
    <script>
        Blazor.start({ webAssembly: { loadBootResource(type, name, uri) {
            if (type === 'dotnetwasm') return fetch(uri + '.gzbin').then(r => new Response(
                r.body.pipeThrough(new DecompressionStream('gzip')), { headers: { 'content-type': 'application/wasm' } }));
        } } });
    </script>
'@
$html = [regex]::Replace($html, '\s*<script src="_framework/blazor\.webassembly[^"]*\.js"></script>', "`n" + $boot.TrimEnd())
# New deploy reaches open tabs: page checks version.txt every 5 minutes and reloads when it changed.
$build = "$stamp+$commit"
Set-Content (Join-Path $site 'version.txt') $build -NoNewline
$watch = @"
    <script>
        setInterval(() => fetch('version.txt', { cache: 'no-store' }).then(r => r.ok ? r.text() : '')
            .then(v => { if (v && v.trim() !== '$build') location.reload(); }).catch(() => {}), 300000);
    </script>
"@
$html = $html.Replace('</body>', $watch + '</body>')

Set-Content $index $html -NoNewline

# index.html must never be cached at the edge or in the browser.
# No long cache rule for _framework: blazor.webassembly.js has no fingerprint.
@'
/
  Cache-Control: no-cache
/index.html
  Cache-Control: no-cache
/version.txt
  Cache-Control: no-cache
'@ | Set-Content (Join-Path $site '_headers') -NoNewline

"Site ready: $site"
if ($Deploy) {
    npx wrangler pages deploy $site --project-name xmas2026-drawnui --branch master
    if ($LASTEXITCODE) { throw "deploy failed ($LASTEXITCODE)" }
}
