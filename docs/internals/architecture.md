---
title: Architecture & Module Map
description: High-level package architecture, dependency graph, NativeAOT guarantees, and native library isolation across kajarlabs.Framework.
---

# Architecture & Module Map

`kajarlabs.Framework` is organized as a modular set of focused `.NET 11` (`net11.0`) libraries under `libs/` designed around three non-negotiable invariants:

1. **NativeAOT & IL trimming compatibility** (`IsAotCompatible=true` on all runtime packages).
2. **Strict native interop isolation** (zero `SDL3-CS` or miniaudio native types in any `public` or `protected` API).
3. **Predictable low-allocation hot paths** (no LINQ, boxing, closures, or interface enumeration in per-frame loops).

## Package Dependency Graph

```mermaid
flowchart TD
    CA["kajarlabs.Framework.CodeAnalysis\n(Roslyn Source Generators & Analyzers)"]
    FW["kajarlabs.Framework\n(Platform, Graphics, Scene, Input, Text, Audio, IO, DI)"]
    TR["kajarlabs.Framework.Scene.Transforms\n(Easing, Interpolation, Timelines)"]
    UI["kajarlabs.Framework.UI\n(ScreenStack, Flow/Scroll, Button, TextBox)"]
    TS["kajarlabs.Framework.Testing\n(TestScene, Step Engine, HeadlessTestSceneRunner)"]
    TB["kajarlabs.Framework.Testing.Browser\n(Interactive TestBrowserGame)"]
    TX["kajarlabs.Framework.Testing.Xunit\n(xUnit v3 Adapter)"]

    FW -.->|bundled analyzer| CA
    TR --> FW
    UI --> FW
    TS --> FW
    TB --> TS
    TB --> UI
    TX --> TS
```

## Module Responsibilities

| Project | Package | Responsibility |
| --- | --- | --- |
| `libs/framework` | `kajarlabs.Framework` | Core runtime: `Game`, `GameHost`, `HeadlessGameHost`, `GameWindow`, `GameThreadRunner`, `Scheduler`, `TripleBuffer<T>`, `Storage`, `IResourceProvider`, `IRenderer` / `SdlGpuRenderer`, `TextureCache`, `FontCache`, `SpriteText`, `AudioManager`, `Drawable`, `CompositeDrawable`, `Container`, `InputManager`, `Bindable<T>`, `DependencyCollection`. |
| `libs/code-analysis` | `kajarlabs.Framework.CodeAnalysis` | Compile-time Roslyn incremental generators (`DependencyInjectionGenerator`, `TestSceneRegistryGenerator`) and diagnostics (`KJDI001`–`KJDI005`, `KJTS001`–`KJTS002`), bundled inside `kajarlabs.Framework`'s `analyzers/dotnet/cs`. |
| `libs/transforms` | `kajarlabs.Framework.Scene.Transforms` | Easing curves, `Interpolation`, `TransformSequence<T>`, and fluent `Drawable` animation extensions attached via `Drawable.GetOrAddExtension<T>()`. |
| `libs/ui` | `kajarlabs.Framework.UI` | Higher-level UI primitives: `Screen`, `ScreenStack`, `FillFlowContainer`, `ClickableContainer`, `Button`, `ScrollContainer`, `Scrollbar`, `TextBox`. |
| `libs/testing` | `kajarlabs.Framework.Testing` | Runner-agnostic visual and headless test framework (`TestScene`, `ManualInputTestScene`, `TestSceneClock`, `TestSceneRegistry`, `HeadlessTestSceneRunner`). |
| `libs/testing-browser` | `kajarlabs.Framework.Testing.Browser` | Interactive `TestBrowserGame` UI for searching, stepping, and inspecting `TestScene` suites live. |
| `libs/testing-xunit` | `kajarlabs.Framework.Testing.Xunit` | Bridges runner-agnostic `TestScene` classes into `dotnet test` via xUnit v3. |

## Core Design Invariants

### NativeAOT Safety
- Runtime libraries avoid `System.Reflection`, `dynamic`, `Expression.Compile`, and `System.Reflection.Emit`.
- Dependency injection (`[Cached]` / `[Resolved]`) and test scene discovery (`[TestScene]` / `[TestSceneRegistry]`) are resolved at compile time by Roslyn generators.
- Logging uses `[LoggerMessage]` source generation; native bindings use `[LibraryImport]` rather than `[DllImport]`.
- Every CI run publishes and executes `samples/aot-smoke` with `PublishAot=true` across Windows, Linux, and macOS.

### Native Boundary Isolation
- All `SDL3-CS` calls stay inside `internal` adapters (`SdlPlatformBackend`, `SdlGpuBackend`, `SdlLogRouter`, `UserDataLocation`).
- All native audio calls stay behind `internal` `IAudioBackend` adapters (`MiniaudioAudioBackend`, `NullAudioBackend`).
- Managed public surfaces expose platform-neutral interfaces (`IRenderer`, `ITexture`, `IClipboard`, `AudioManager`, `GameWindow`) and blittable value types (`Color4`, `Viewport`, `Quad`, `InputState`).

### Testability Without Native Windows
- Internal adapter seams (`IPlatformBackend`, `IGpuBackend`, `IAudioBackend`) allow unit tests and `HeadlessGameHost` to exercise the full host, renderer, scene graph, input, text, and audio stacks deterministically with zero GPU or windowing dependencies.
