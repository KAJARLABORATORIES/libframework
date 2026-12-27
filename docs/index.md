---
title: kajarlabs.Framework Documentation
description: Tutorials, conceptual guides, sample walkthroughs, and internals for kajarlabs.Framework — a lean, NativeAOT-first 2D game framework for .NET.
---

# kajarlabs.Framework Documentation

Welcome to the documentation for **`kajarlabs.Framework`**, a lean, extensible, NativeAOT-first 2D game framework for .NET built on SDL3 (`SDL_GPU`) and miniaudio.

> Online portal: **[learn.kajar.dev/framework](https://learn.kajar.dev/framework/)** · **[.NET API Reference](https://learn.kajar.dev/framework/api/)**

## Getting-Started Tutorials

1. [Getting Started](./fundamentals/getting-started.md) — Create a minimal `Game`, configure `HostOptions`, and run under `GameHost` or `HeadlessGameHost`.
2. [Scene Graph & Layout](./core/scene-graph-and-layout.md) — Compose `Drawable`, `Container`, `Box`, and `Sprite` trees with anchoring, auto-sizing, transforms, masking, and input.
3. [Bindables & Dependency Injection](./bindables/bindables-and-di.md) — Share reactive state with `Bindable<T>` and wire services at compile time with `[Cached]` / `[Resolved]`.
4. [Testing Your Game](./testing/testing-your-game.md) — Write isolated xUnit v3 tests with `HeadlessGameHost`, `ManualClock`, `TestScene`, and `TestBrowserGame`.

## Topic Guides

- [Assets, Resources & Audio](./assets/resources-and-textures.md) — Layered `IResourceProvider` chains, `TextureCache`, `AudioManager`, `TrackStore`, and `SampleStore`.
- [Shaders & Rendering](./shaders/shaders-and-rendering.md) — `IRenderer`, blending modes, HLSL shader compilation, and batching best practices.
- [Fonts & Text Rendering](./text/fonts-and-text.md) — Built-in Inter MSDF font, `FontCache`, `RasterizedFontAtlas`, and `SpriteText`.
- [Screens & UI Controls](./ui/screens-and-controls.md) — `ScreenStack`, `FillFlowContainer`, `Button`, `ScrollContainer`, and Unicode/IME `TextBox`.
- [Sample Walkthroughs](./samples/walkthroughs.md) — Guided tour of every runnable sample in `samples/`.

## Internals & Contributing

- [Framework Internals](./internals/index.md) — Deep dives into module architecture, multi-threading, `SDL_GPU` rendering, `DrawNode` synchronization, and Roslyn source generators.
- [Contributing Guide](../CONTRIBUTING.md) — Issue/PR workflow, code style, NativeAOT and SDL3 rules, and local verification.
