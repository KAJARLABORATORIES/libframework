---
title: Sample Walkthroughs
description: Guided overview of every runnable sample application in samples/.
---

# Sample Walkthroughs

Every sample under `samples/` is a standalone runnable project with a minimal `Program.cs` entry point and modular game/component files. Run any sample from the repository root with:

```bash
dotnet run --project samples/<sample-name>
```

Most interactive samples also accept `--duration <seconds>` for timed runs.

## Core & Rendering Samples

### `samples/empty-window`
Minimal `GameHost` + `Game` bootstrap demonstrating window creation, `HostOptions`, `Storage` log directory inspection, and `[LoggerMessage]` logging.

### `samples/nested-containers`
Demonstrates hierarchical 2D scene layout: responsive `RelativeSizeAxes`, nested rotating/counter-rotating `Container`s, `AutoSizeAxes` wrapping dynamic child bounds, `Margin`/`Padding`, scissor `Masking`, and procedural `Sprite` textures with `NEAREST_CLAMP` sampling.

### `samples/sprite-batch-benchmark`
High-throughput rendering benchmark rendering 10,000+ moving quads via `IRenderer` / `GpuQuadBatcher` using lock-free triple-buffered update/draw arrays. Supports `--count <N>` and `--duration <seconds>` and logs live FPS, quad count, and draw-call telemetry.

## Reactive State, Input & Animations

### `samples/reactive-components`
Showcases `Bindable<T>`, `BindableBool`, `BindableNumber<T>`, compile-time `[Cached]`/`[Resolved]` dependency injection, and background `LoadComponentAsync` / `LoadComponentsAsync` loading.

### `samples/interactive-input`
Full input showcase covering hover, click, double-click, drag-and-drop cards, scroll panning, focus cycling, `RequestsTextInput` capture, masked hit-testing, and `KeyBindingContainer<TAction>` global/chord shortcuts.

### `samples/transforms-animations`
Demonstrates `kajarlabs.Framework.Scene.Transforms`: easing curve lanes, interactive animated cards, chained sequences (`Then`, `Loop`), and auto-expiring transient burst particles.

## Assets, Text, Audio & UI

### `samples/texture-loading`
Demonstrates layered `AssemblyResourceProvider` + disk `StorageResourceProvider` overrides, PNG/JPEG/TGA decoding, async `TextureCache.GetAsync` cards, and sampler modes. Also includes a headless `--benchmark` mode (`--iterations <N>`) reporting ops/s, latency, and allocated bytes/op:

```bash
dotnet run --project samples/texture-loading -c Release -- --benchmark
```

### `samples/text-rendering`
Compares bundled Inter MSDF rendering against runtime `StbTrueTypeNext` rasterized fonts across animated zoom levels, font sizes, multiline wrapping, alignment, truncation, and auto-sized badges.

### `samples/audio-playback`
Demonstrates `AudioManager`, `TrackStore`, `SampleStore`, `AudioClock`, procedural `IPcmAudioSource` synthesis, and mixer channel controls.

### `samples/ui-menu`
Complete multi-screen menu built with `kajarlabs.Framework.UI` (`ScreenStack`, `FillFlowContainer`, `Button`, `ScrollContainer`, `TextBox` with clipboard & IME support).

## Testing & NativeAOT Verification

### `samples/visual-tests`
Minimal getting-started example demonstrating how to wire up `TestBrowserGame` (`kajarlabs.Framework.Testing.Browser`), `[TestSceneRegistry]`, a basic `TestScene`, and a `ManualInputTestScene`. The full framework visual test suite lives in `tests/visual-tests` (run interactively with `dotnet run --project tests/visual-tests`) and executes headlessly under `dotnet test` via `tests/visual-tests-xunit`.

### `samples/aot-smoke`
Published with `PublishAot=true` and executed on every CI run across Windows, Linux, and macOS. Organized under `Checks/` into 9 per-subsystem modules verifying SDL3 initialization, `GameHost`, `HeadlessGameHost`, scene graph, DI/bindables, input, transforms, resources/`TextureCache`, MSDF/raster text, audio, UI, and the testing framework under NativeAOT.
