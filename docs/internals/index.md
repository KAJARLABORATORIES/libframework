---
title: Framework Internals
description: Architecture, threading, SDL_GPU rendering, scene graph synchronization, and compile-time source generation in kajarlabs.Framework.
---

# Framework Internals

This section documents the internal architecture and engineering invariants of `kajarlabs.Framework` for contributors and advanced users.

## Guides

- [Architecture & Module Map](./architecture.md) — package boundaries across `libs/`, dependency graph, NativeAOT safety, and native interop isolation.
- [Platform, Threading & Timing](./platform-threading-timing.md) — `GameHost` lifecycle, multi-threaded `GameThread` loop, `Scheduler`, `TripleBuffer<T>`, clocks, `Storage`, and `Logging`.
- [Graphics & `SDL_GPU` Rendering](./graphics-sdl-gpu.md) — `SDL_GPU` device/swapchain, shader compilation, `GpuPipelineCache`, `GpuTextureManager`, `TextureCache`, `IRenderer`/`IGpuBackend`, and `GpuQuadBatcher`.
- [Scene Graph & `DrawNode` Pipeline](./scene-graph-drawnode.md) — `Drawable` lifecycle, bitmask invalidation, 2D coordinate transforms, and lock-free `DrawNode` synchronization.
- [Dependency Injection & Source Generators](./di-and-source-generators.md) — `DependencyCollection` and Roslyn compile-time code generation (`kajarlabs.Framework.CodeAnalysis`).
