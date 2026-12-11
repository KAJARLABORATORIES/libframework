<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/libframework_lockup_dark.svg">
    <source media="(prefers-color-scheme: light)" srcset="assets/libframework_lockup_light.svg">
    <img alt="libframework by KAJAR LABS" src="assets/libframework_lockup_light.svg" width="480">
  </picture>
</p>

# libframework

[![Build status](https://github.com/KAJARLABORATORIES/libframework/actions/workflows/ci.yml/badge.svg?branch=develop&event=push)](https://github.com/KAJARLABORATORIES/libframework/actions/workflows/ci.yml)
[![GitHub release](https://img.shields.io/github/v/release/KAJARLABORATORIES/libframework)](https://github.com/KAJARLABORATORIES/libframework/releases/latest)

A lean, extensible 2D game framework for .NET.

## Objectives

`libframework` (`kajarlabs.Framework`) is built around predictable low-allocation performance, first-class NativeAOT compatibility, and clean cross-platform abstractions on top of .NET and SDL3.

- **NativeAOT & trimming first** — libraries are `IsAotCompatible` with compile-time source generation (`[Cached]`/`[Resolved]` DI, `[LoggerMessage]`) instead of runtime reflection.
- **Cross-platform SDL3 & GPU rendering** — windowing and hardware-accelerated 2D rendering across Vulkan, Direct3D 12, and Metal behind a managed .NET API, with texture caching (`TextureCache`) and MSDF/raster text (`FontCache`, `SpriteText`).
- **Composable scene, animations & testing** — hierarchical 2D scene graph (`Drawable`, `Container`, `Box`, `Sprite`), transform timelines (`kajarlabs.Framework.Scene.Transforms`), reactive bindables, unified input/key bindings, and deterministic headless testing via `HeadlessGameHost`.

## Documentation

- **Online Portal & API Reference**: [learn.kajar.dev/framework](https://learn.kajar.dev/framework/) · [API Reference](https://learn.kajar.dev/framework/api/)
- **In-Repo Guides**: [Documentation Home](../docs/index.md) — [Getting Started](../docs/fundamentals/getting-started.md), [Scene Graph & Layout](../docs/core/scene-graph-and-layout.md), [Bindables & DI](../docs/bindables/bindables-and-di.md), [Testing Your Game](../docs/testing/testing-your-game.md), [Sample Walkthroughs](../docs/samples/walkthroughs.md), and [Framework Internals](../docs/internals/index.md).

## Requirements

- A desktop platform (Windows, Linux, or macOS) with the [.NET 11 SDK](https://dotnet.microsoft.com/download) (see [`global.json`](../global.json)).
- NativeAOT build prerequisites for your platform when publishing [`samples/aot-smoke`](../samples/aot-smoke).
- An IDE with C# and EditorConfig support, such as [JetBrains Rider](https://www.jetbrains.com/rider/), [Visual Studio](https://visualstudio.microsoft.com/vs/), or [Visual Studio Code](https://code.visualstudio.com/).

### Building

Open `kajar-framework.slnx` in your IDE or build from the command line:

```bash
dotnet build
dotnet test
```

You can also run any sample directly from [`samples/`](../samples/), for example:

```bash
dotnet run --project samples/interactive-input
```

### Verification

The full verification suite (formatting, Release build, xUnit v3 tests, NativeAOT smoke publish/run, and NuGet packing) can be run with `./scripts/check.ps1` or `./scripts/check.sh`.

## Contributing

Contributions can be made via pull requests targeting `develop`. Please read the [Contributing Guide](../CONTRIBUTING.md) for the issue/PR workflow, code style, NativeAOT/SDL3 rules, and testing guidelines.

If you're unsure of what you can help with, check out the [list of open issues](https://github.com/KAJARLABORATORIES/libframework/issues). Please open an issue before starting work on new features or architectural changes, and make sure `./scripts/check.ps1` (or `./scripts/check.sh`) passes before submitting.

## License

This framework is licensed under the [MIT license](https://opensource.org/licenses/MIT). Please see [the license file](../COPYING) and [third-party notices](../THIRD-PARTY-NOTICES.md) for more information.
