# kajarlabs.Framework

A lean, extensible, NativeAOT-first 2D game framework for .NET built on top of SDL3 (`SDL_GPU`) and miniaudio.

## Highlights

- **NativeAOT & trimming first** — `IsAotCompatible` with bundled Roslyn source generators (`[Cached]` / `[Resolved]` dependency injection and `[TestSceneRegistry]`) instead of runtime reflection.
- **Cross-platform SDL3 GPU rendering** — hardware-accelerated 2D quad batching (`IRenderer`), texture caching (`TextureCache`), and MSDF/rasterized text rendering (`FontCache`, `SpriteText`) behind a managed .NET API with zero leaked SDL types.
- **Composable scene graph & reactive state** — hierarchical `Drawable`, `Container`, `Box`, and `Sprite` primitives, bitmask invalidation, `Bindable<T>`, unified input/focus/key bindings, audio mixing (`AudioManager`, `TrackStore`, `SampleStore`), and deterministic headless testing (`HeadlessGameHost`).

## Installation

```bash
dotnet add package kajarlabs.Framework
```

## Quick Start

```csharp
using kajarlabs.Framework;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

using var host = new GameHost(new HostOptions
{
    Organization = "MyStudio",
    Application = "MyGame",
    WindowTitle = "Hello kajarlabs.Framework",
});

using var game = new MyGame();
host.Run(game);

internal sealed class MyGame : Game
{
    protected override void Load()
    {
        Root.Add(new Box
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = new System.Numerics.Vector2(240f, 120f),
            Color = Color4.CYAN,
        });
    }
}
```

## Documentation & Links

- [Documentation Portal](https://learn.kajar.dev/framework/)
- [API Reference](https://learn.kajar.dev/framework/api/)
- [Source Repository](https://github.com/KAJARLABORATORIES/libframework)
