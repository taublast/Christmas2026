# Christmas 2026

![Christmas 2026 — DrawnUI tree icon and reindeer beside glowing ornaments. .NET MAUI, WPF, OpenTK and Blazor WebAssembly.](christmas-2026.jpg)

Real-time 3D Christmas card written in C#. Lit tree, falling snow, reindeer and multi-channel music: all of it .NET 11, drawn on SkiaSharp canvas with DrawnUI. Same code runs in browser with Blazor WebAssembly and as native app on Windows, Android, iOS and Mac.

Pan around snowy forest and tap candles to mute or restore individual channels in 6-channel tracker music.

Open [Christmas2026.slnx](Christmas2026.slnx) in Visual Studio. [Shared](Shared) holds 1 card implementation for Blazor WebAssembly, WPF, OpenTK and MAUI. Edit running text and speed in [Scroller.cs](Shared/Scroller.cs). Edit presets in [Quality.cs](Shared/Quality.cs). [Blazor notes](Blazor/README.md) cover controls, accessibility and profiling.

Desktop defaults to High. Phones and tablets default to Medium. Browser uses Cars device detection and honors saved presets.

## Features

3D scene, with DrawnUI Add3D:

- Real-time 3D inside SkiaSharp canvas, sharing one graphics context with 2D interface drawn over it
- Tree, valley, cabins, gifts and ornaments built in C# code as instanced meshes
- glTF model with PBR textures (reindeer)
- PBR materials: metallic, roughness, self-lit and double-sided surfaces
- Sun light with shadow map, cast and receive set per surface
- Warm point lights around tree
- Reflection probe: baubles mirror scene around them
- Glow sprites for tree lights, candles and star
- GPU particles: snowfall, flurry and star sparks
- Post-processing: depth of field, bloom, contrast and saturation
- Antialiasing: MSAA x2 / x4 and SMAA
- Level of detail by distance
- Adaptive 3D resolution, interface stays at full resolution
- Orbit and zoom with touch, mouse and wheel

Sound, with DrawnUI Audio:

- 6-channel tracker music mixed in real time
- Tap a candle to mute or restore its channel

Interface, with DrawnUI:

- Live countdown to Christmas with animated digits and scroller text
- Settings in one list: full screen, FPS counter, quality presets and every effect above
- Settings saved between launches
- Keyboard and screen reader support

1 shared C# project, 4 heads: .NET MAUI (Android, iOS, Mac Catalyst, Windows), WPF, OpenTK and Blazor WebAssembly.

## Local builds

Use .NET 11 and workloads for selected targets. [Directory.Build.props](Directory.Build.props) pins DrawnUI packages and adds C:/Nugets when present. Elsewhere, configure NuGet feed containing matching packages. Add3D packages supply native binaries. For iOS and Mac Catalyst use Mac with Xcode and applicable signing credentials.

```powershell
dotnet build Wpf
dotnet run --project OpenTk -c Release -r win-x64
dotnet build Maui -f net11.0-windows10.0.19041.0
dotnet build Maui -f net11.0-android -c Debug
dotnet build Maui -f net11.0-ios
dotnet build Maui -f net11.0-maccatalyst
dotnet publish Blazor -c Release -p:CompressionEnabled=false -o Blazor/bin/card
python -m http.server 47881 --bind 127.0.0.1 --directory Blazor/bin/card/wwwroot
```

Android targets arm64 Vulkan. Android Medium uses 25–90% adaptive resolution, LOD 50% and 2 warm point lights. Low uses 25–75%, LOD 25% and 1 light. Initial budget of 460,000 pixels only sets starting scale. Preset bounds control subsequent changes. Under load, tree close-up can use 25% while other shots run at 30%. UI stays at full canvas resolution. Debug builds log playback row, LOD, resolution scale, triangles, frame rate and muted channel under ChristmasPerf. Windows Debug builds and OpenTK support playback smoke tests via CHRISTMAS_SMOKE set to absolute result file path.

Open top-right gear during countdown or playback. Display FPS switch at top shows or hides frame rate counter. Use Graphics for quality and resolution, Effects for lighting, bloom, snow, MSAA and depth of field. SMAA switch appears on Windows, Linux and browser. LOD controls distance where simplified meshes replace full geometry. 100% keeps full geometry. Lower settings switch earlier. Each preset retains its own slider value for current session.

## Screen sync

DrawnUI has one app-wide switch for this, `Super.ScreenSync`. Default is `true`: each frame waits for screen refresh, right choice for 2D apps. With `false`, a canvas that draws every frame (`UpdateMode = UpdateModeType.Constant`) shows each frame as soon as it is drawn. A 3D frame that takes slightly longer than one refresh then shows at once, so frame rate goes down gradually under load and can go above screen refresh rate. Frames can tear.

This card sets it in one place, [OpenTk/Program.cs](OpenTk/Program.cs), before window opens:

```csharp
Super.ScreenSync=false;
```

It acts on OpenTK head. Browsers, iOS, WPF and MAUI Windows always show frames in step with screen, so setting does nothing there and those heads leave it at default. On OpenTK, environment variable `CHRISTMAS_VSYNC=off` or `CHRISTMAS_VSYNC=adaptive` overrides window sync for test runs.

## Credits

All assets (3D model, fonts and their license texts) live in [Shared/Assets](Shared/Assets) and show under Shared > Assets in Visual Studio. Shared project lists each of them by name in [Christmas.Shared.projitems](Shared/Christmas.Shared.projitems). Everything else on screen (tree, valley, cabins, gifts, snow, music) is made in code.

Built with C#, .NET, DrawnUI Add3D and DrawnUI Audio. [ModPlayer and ModSong](Shared/Tracker) come from TrackerBlazor by Nick Kovalsky aka AppoMobi and contributors, under [MIT license](Shared/Tracker/LICENSE). See [asset notes](Blazor/README.md) and [font licenses](Shared/Assets).


## Christmas preview

Debug builds include Preview Christmas · 0 inside settings. Blazor Release exposes preview only with ?dev=1. Choose Restore live countdown to exit preview. Device clock stays unchanged. Countdown uses local midnight on December 25 and displays Merry Christmas through December 25. On December 26 it targets next December 25.
