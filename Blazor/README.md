# Christmas 2026 · Blazor WebAssembly

Browser head of [Christmas 2026](../README.md): real-time 3D Christmas card written in C#, all of it .NET 11, drawn on SkiaSharp canvas with DrawnUI.

Open in WebGL2 browser. Music and candles are enabled by default. In countdown view, drag horizontally to orbit tree. Pinch or use mouse wheel to zoom from 0.75× to 1.6×. Scripted close-ups keep their own framing. Tap to start tracker sequence. Tap individual candles to mute or unmute. Tap elsewhere to pause music and return to countdown. Tap again to resume. Countdown uses local device clock and switches to greeting on December 25. Next countdown starts December 26.

## Text and keyboard access

DrawnUI labels use AccessibilityTextSelectable. Drag across text and press Ctrl+C or right-click selection and choose Copy. On touch, long-press and choose Copy. Only primary taps activate controls. Keyboard navigation keeps visible focus. Tab and Enter operate play, pause, credits, transcript and channel buttons. Each mute button reports pressed state. Use About → Read Scroller to select full message without chasing moving letters. Drag outside text to orbit scene.

## Build locally

See [local build instructions](../README.md). Blazor requires wasm-tools.

Release publishes use ahead-of-time (AOT) compilation. This increases build time and download size, but avoids runtime compilation stalls seen during camera moves. For faster local iteration pass -p:RunAOTCompilation=false. Check final motion with AOT enabled. Test at least 35 seconds with audio on, including 15–19 seconds into playback. Compare browser frame intervals separately from average FPS.

## Source guide

- MainPage.razor uses accelerated DrawnUI canvas with UpdateModeType.Constant for continuous browser animation frames. Shared C# lives in ../Shared.
- ChristmasPage.cs handles game loop and gestures. Scene.cs batches geometry by material and updates camera, glow, snowfall and spark emitters. Tree.cs builds needles, ornaments, parcels and faceted star.
- Snowfield.cs builds continuous terrain with tighter vertex spacing near hoofprints. Each print depresses both toes and pushes up loose powder around its rim. Stance coordinates come from transformed hoof vertices in Deer.cs. Recheck them if reindeer model or placement changes. Contact tint and fine grain share terrain UVs. Scene.cs separates distant snow and nearby flurries into 2 GPU emitters.
- Valley.cs builds ridges, spruce meshes and celestial sphere. Each spruce shares 1 transform across tapered trunk, layered inner foliage, radial boughs and snow caps. Both foliage layers use 1 instanced mesh per distance band. Lodge.cs builds cabins. Deer.cs reads indexed positions, normals, UVs and embedded PBR maps from [Shared/Assets/Reindeer.glb](../Shared/Assets/Reindeer.glb), source [Mint reindeer GLB](https://mint.gg/free-3d-models/reindeer), CC0 1.0. Loader assumes exact stream order of this asset. Ornaments share local cubemap probe for deer and selected branches, ornaments, lights, lodge and gift geometry. Letters.cs uses SkiaRichLabel for countdown, play prompt and 6 channel labels. Title turns around Y and seconds flip around X at full canvas resolution. 3D objects share World3D camera and depth buffer.
- Solstice.ttf derives from Cormorant Garamond with tabular lining numerals. Great Vibes provides script. See included font licenses. Open Sans comes from DrawnUI Blazor samples.
- [WPF and MAUI build instructions](../README.md) cover native hosts and matching World3D bridges.


## Musical sequence

Carol.cs creates original 6-channel arrangement of Jingle Bells with locally synthesized samples. Historical score is [James Pierpont, The One Horse Open Sleigh (1857)](https://www.loc.gov/resource/music.mussm2-sm1857-620520/?st=gallery). No sampled recording or downloaded tracker module.

Show.cs reads order and row from audio clock for camera changes. Bell and drum attacks drive glow. Mixer.cs animates 6 candle flames from last note volume with decay, not measured waveform peaks. Each candle controls IsMuted on matching audio channel. ScrollingBanner.cs uses Sandbox FUN banner with 1 SkiaRichLabel inside SkiaLayout cached using SkiaCacheType.Operations. SkiaValueAnimator scrolls measured content plus viewport width at linear speed. Scroller.cs rounds target speed to whole device pixels per refresh based on font scale and rendering density. Pause holds viewport offset. Music and scene post-processing do not affect lettering.


## Browser playback

Christmas requests 200 ms before opening output. Default for other browser apps stays 80 ms. This gives rendering more headroom at cost of up to about 200 ms response time for instrument changes. Stalls longer than buffer can still interrupt playback. Show.cs delays note and camera cues using silent mono generator and fixed-size queue measured in audio samples. Berkshire Swash provides scrolling type. Open Sans provides candle labels.

Loader separates Blazor download, runtime startup, scene preparation and shader compilation. Shader counts come from WorldShaderWarmup. Splash fades after 2 rendered frames with geometry. On browser startup, Scene.cs runs 600 pose updates behind splash before first draw. This exercises close-up camera, letter transforms and candle animation without advancing music. On local Chrome tests it moved an early playback stall into loading. Recheck this tradeoff after changing .NET runtime or scene complexity. For timing checks compare audio buffer start times against previous buffer end, excluding intentional pause. Browser scheduling measurements cannot verify speaker output.

For visual checks start playback, mute Bell, restore it, then watch through full 30.72 s loop. Check portrait separately. Close-up uses additional fur geometry, animated blink and separate glossy nose and eye details. Ornament reflections use shared local probe, so nearby branches and bulbs can appear offset.


## Graphics settings

Open gear at top right. Display FPS switch at top shows or hides frame rate counter, and browser remembers it under xmas3d.fps. Quality slider and labels select Low, Medium, High or Ultra. Desktop defaults to High. Android and devices with coarse primary pointer and pixel ratio of 2 or higher default to Medium. Preset name persists in browser localStorage under xmas3d.graphics. Add ?graphics=medium to override saved preset on load. Temporary developer controls are visible locally by default. Use ?dev=0 for preset-only view. Settings panel stays outside 3D render target.

| Preset | Maximum | Minimum | LOD | Shadows | Probe | MSAA | Focus blur |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Low | 75% | 40% | 25% | 256 | Off | Off | 70% |
| Medium | 90% | 45% | 50% | 256 | 32 | Off | 70% |
| High | 100% | 65% | 75% | 512 | 64 | Off | 70% |
| Ultra | 100% | 100% | 100% | 1024 | 128 | 4× | 70% |

Phones use 25% as Minimum on Low and Medium. MSAA offers Off, 2× and 4×. SMAA switch smooths edges after rendering.

LOD changes distance thresholds for branch, bulb, ornament and forest meshes. 100% keeps full meshes. Resolution sliders change render size independently.

- Developer sliders change only selected preset for current session. Reset restores its defaults. Reload clears all developer adjustments. Use preset labels to compare without dragging through intermediate levels.
- Maximum and Minimum apply to 3D only. Moving either slider past its partner moves both to the edited value. Matching values below 100% pin a fixed scale. Setting Minimum to 100% or switching Adaptive off selects native 100% for both. Switching Adaptive on restores the last open range for that preset. Ultra unlocks to 65–100% when no range was saved. Lower Minimum or raise Maximum to reopen a range manually. Manual bounds start at configured maximum. HUD stays at canvas resolution.
- Credits.cs draws credits and Back with SkiaRichLabel at full canvas resolution, independent of scene MSAA and render scale. Depth of field adjusts background blur on countdown and credits, and shot-specific blur during playback.
- Shadows and reflections cannot both be disabled in this build. With both off Chrome reported WebGL framebuffer feedback. Both sliders offer Off in all presets. Disabling last active pass enables other at lowest supported setting. Snow opacity defaults to 90% for every preset and affects falling flakes. Powder on reindeer stays independent.
- Profile URLs bypass panel and saved settings. Direct aa and scale options override saved preset.

## Local performance checks

- Use ?fire=0 for unlit candles, ?candles=0 to hide candles or ?sound=0 for silent playback. Silent mode advances score without opening audio output.
- Start query with ?profile=0,0,0 for fixed camera and 3 console samples. Append &candles=0 or &sound=0 independently. Tap to switch from countdown to fixed close-up. First 12 frames per sample are excluded. TEST lines report playback flag, mask, FPS, mean CPU paint and scene update milliseconds, triangles, main batches, probe batches and shadow batches. Paint includes update. Neither measures GPU execution time.
- Combine mask flags by addition. 1 hides tree sprays, 2 hides forest crowns, 4 disables probe, 8 shadows, 16 point lights, 32 post processing. 64 enables MSAA. 128 freezes scene updates after setup, 256 suppresses snow opacity, 512 sets focus blur to zero, 1024 selects 65% resolution. Freezing preserves renderer and interop. Use ?profile=all for sequence.
- High defaults to adaptive resolution without MSAA. Initial target is 1 million pixels clamped between 65% and 100%. Both bounds stay reachable on every display. Scroller, countdown, credits, prompts and channel names stay at canvas resolution. FitDisplay samples paint cadence over 1 second and ignores long pauses. It lowers resolution below 58.5 FPS. Upscaling requires 12 consecutive windows at 59.8 FPS or higher and waits until playback stops to avoid reallocating larger render targets mid-show.
- Use ?scale=100 for fixed native resolution without MSAA, ?aa=1 for fixed native resolution with MSAA or ?digits=1 for fixed 08 18 38 58 glyph check. Profile masks override adaptive scaling and anti-aliasing. Leave diagnostic parameters off shared links.
- Compare at identical canvas dimensions after warm-up, and check countdown and full 30.72 s show separately. Check ornament silhouettes, lettering, powder shake, shadow edges, first tap and music continuity during resizing.
- Tap Credits in lower left of countdown to reveal implementation details. Use Back to dismiss. Choose Read Scroller for stationary, selectable transcript. Moon uses translucent radial mesh and scene bloom. Powder release poses and velocities for both shake directions are computed during scene setup. Deer neck uses overlapping meshes and randomized head movement every 8–18 seconds after first shake. Profile mode disables random shakes.
