# Christmas 2026: notes for AI agents

Real-time 3D Christmas card written in C#, all of it .NET 11. One shared implementation runs on every head:
Blazor WebAssembly, WPF, OpenTK, and .NET MAUI for Windows, Android, iOS and Mac.

Everything on screen, the 3D world included, ends up in one SkiaSharp canvas: no native controls, no web view,
no game engine. The app is the same C# on every head; the 3D renderer is a native library inside the NuGet package.

## Layout

- `Shared/`: the whole card, a shared project (`Shared/Christmas.Shared.shproj` + `.projitems`) that every head imports. Each head csproj defines its own symbols: `CHRISTMAS_NATIVE` plus `CHRISTMAS_MAUI`, `CHRISTMAS_OPENTK` or `CHRISTMAS_WPF`; browser head defines `CHRISTMAS_BLAZOR`. New shared file = new `Compile` line in `Christmas.Shared.projitems`.
  - `ChristmasPage.cs`: root page, input, accessibility of the page itself.
  - `Scene.cs`, `Tree.cs`, `Deer.cs`, `Gifts.cs`, `Lodge.cs`, `Valley.cs`, `Snowfield.cs`: 3D world built in code on `World3DGl`.
  - `Show.cs`, `Carol.cs`, `Mixer.cs`, `Tracker/`: music (6-channel tracker song), camera shots, timing.
  - `Letters.cs`, `Scroller.cs`, `ScrollingBanner.cs`, `Credits.cs`: 2D overlay drawn with DrawnUI controls.
  - `Quality.cs`, `Profile.cs`, `Detail.cs`: presets, adaptive resolution, level of detail.
- `Blazor/`, `Wpf/`, `OpenTk/`, `Maui/`: thin heads, startup only.
- `dev/publish.ps1`: web build for hosting.

## Libraries

- [DrawnUI](https://drawnui.net): drawn UI on SkiaSharp, the same controls on every head.
- DrawnUI Add3D (`World3DGl`, `SkiaWorld3D`): 3D world with shadows, glows, particles, probes and post effects.
- DrawnUI Audio: sound and music mixing.

Package versions are pinned in `Directory.Build.props`.

## Skills for agents

DrawnUI publishes skills that teach your agent the engine, the 3D add-on and game patterns:
https://github.com/DrawnUi/DrawnUi.Skills

```
npx skills add DrawnUi/DrawnUi.Skills
```

Load before changing this card:

- `drawnui`: controls, layouts, caching, gestures, accessibility
- `drawnui-fluent`: C# composition style used in `Shared/`
- `drawnui-3d`: Add3D, `World3DGl`, materials, lights, particles, effects
- `drawnui-game`: frame loop, input and timing patterns
- `drawnui-blazor` and `drawnui-web-tweaks`: the web head

DrawnUI MCP server for docs and API lookup: https://mcp.drawnui.org/
Docs and demos: https://drawnui.net

## Build

See [README.md](README.md). Quick checks:

```powershell
dotnet run --project OpenTk -c Release -r win-x64
dotnet publish Blazor -c Release -p:CompressionEnabled=false -o Blazor/bin/card
dotnet build Maui -f net11.0-android -c Debug -t:Install
```
