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
foreach ($f in 'favicon.ico', 'og.jpg') {
    $path = Join-Path $site $f
    if (-not (Test-Path $path)) { continue }
    $v = (Get-FileHash $path -Algorithm SHA256).Hash.Substring(0, 10).ToLower()
    $html = [regex]::Replace($html, [regex]::Escape($f) + '(\?v=[0-9a-f]+)?(?=")', "${f}?v=$v")
}
# Cloudflare Pages refuses files over 25 MiB, and its own brotli is a fast level.
# Ship the AOT runtime compressed once at brotli's top level; a Pages Function (out/functions)
# serves it as a normal .wasm with Content-Encoding: br, so the browser inflates and compiles it while it downloads.
$native = Get-ChildItem (Join-Path $site '_framework') -Filter 'dotnet.native.*.wasm' | Select-Object -First 1
node (Join-Path $PSScriptRoot 'brotli.js') $native.FullName
if ($LASTEXITCODE) { throw "brotli failed ($LASTEXITCODE)" }
$nativeTag = (Get-FileHash $native.FullName -Algorithm SHA256).Hash.Substring(0, 10).ToLower()
$nativeUrl = "_framework/native.wasm?v=$nativeTag"
Remove-Item $native.FullName
$functions = Join-Path $out 'functions/_framework'
New-Item -ItemType Directory -Force $functions | Out-Null
@"
// Serves the brotli file made at build time as the runtime .wasm.
export async function onRequest({ request, env }) {
    const asset = await env.ASSETS.fetch(new URL('/_framework/$($native.Name).br', request.url));
    if (!asset.ok) return asset;
    return new Response(request.method === 'HEAD' ? null : asset.body, {
        headers: {
            'Content-Type': 'application/wasm',
            'Content-Encoding': 'br',
            'Cache-Control': 'public, max-age=31536000, immutable'
        },
        encodeBody: 'manual'
    });
}
"@ | Set-Content (Join-Path $functions 'native.wasm.js') -NoNewline
$boot = @"
    <script src="_framework/blazor.webassembly.js" autostart="false"></script>
    <script>
        Blazor.start({ webAssembly: { loadBootResource(type, name, uri) {
            if (type === 'dotnetwasm') return fetch('$nativeUrl');
        } } });
    </script>
"@
$html = [regex]::Replace($html, '\s*<script src="_framework/blazor\.webassembly[^"]*\.js"></script>', "`n" + $boot.TrimEnd())
# Runtime download starts with the page, not after the loader scripts.
$html = $html.Replace('</head>', "    <link rel=`"preload`" href=`"$nativeUrl`" as=`"fetch`" crossorigin=`"anonymous`" />`n</head>")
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
    # From out: wrangler picks up out/functions beside the site folder.
    Push-Location $out
    try { npx --yes wrangler@4 pages deploy site --project-name xmas2026-drawnui --branch master --commit-dirty=true }
    finally { Pop-Location }
    if ($LASTEXITCODE) { throw "deploy failed ($LASTEXITCODE)" }
}
