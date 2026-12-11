---
title: Getting Started
description: Create your first kajarlabs.Framework Game, configure HostOptions, and run on desktop or headless hosts.
---

# Getting Started

This tutorial walks through creating a minimal `kajarlabs.Framework` application, configuring `HostOptions`, and running your `Game` with both `GameHost` (windowed desktop) and `HeadlessGameHost` (automated tests and CI).

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download) (matching the repository's `global.json`)
- Desktop OS: Windows, Linux, or macOS

## 1. Create a Minimal `Game`

Every application subclasses `kajarlabs.Framework.Game`. Override `Load()` to build your initial scene graph inside `Root`, `Update()` for per-frame simulation logic, and `Draw()` if you need custom `IRenderer` commands such as clearing the background color.

```csharp
using System.Numerics;
using kajarlabs.Framework;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace MyGame;

internal sealed class HelloGame : Game
{
    private Box? spinner;

    protected override void Load()
    {
        spinner = new Box
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = new Vector2(160f, 160f),
            Color = Color4.CYAN,
        };

        Root.Add(spinner);
    }

    protected override void Update()
    {
        if (spinner is not null)
            spinner.Rotation = (spinner.Rotation + (float)(Root.ElapsedFrameTime * 0.06)) % 360f;
    }

    protected override void Draw()
    {
        Renderer.Clear(new Color4(0.06f, 0.08f, 0.13f, 1f));
    }
}
```

## 2. Configure `HostOptions` and Run via `GameHost`

`GameHost` owns the platform window, `SDL_GPU` renderer, audio manager, user-data `Storage`, logging pipeline, and multi-threaded `GameThreadRunner` (`Input`, `Update`, `Draw`, and `Audio` threads).

```csharp
using kajarlabs.Framework.Platform;
using MyGame;

using var host = new GameHost(new HostOptions
{
    Organization = "MyStudio",
    Application = "HelloGame",
    WindowTitle = "kajarlabs.Framework - Hello World",
    Width = 1280,
    Height = 720,
    Resizable = true,
});

ConsoleCancelEventHandler onCancel = (_, e) =>
{
    e.Cancel = true;
    host.Exit();
};

Console.CancelKeyPress += onCancel;

try
{
    using var game = new HelloGame();
    host.Run(game);
}
finally
{
    Console.CancelKeyPress -= onCancel;
}
```

### Key `HostOptions` Properties

| Property | Purpose |
| --- | --- |
| `Organization` / `Application` | Determines the per-user data directory resolved by `host.Storage` (logs, saves, config). |
| `UserDataPath` | Optional explicit directory override for `Storage` (useful for portable builds and tests). |
| `WindowTitle`, `Width`, `Height`, `Resizable` | Initial native window configuration. |
| `EnableConsoleLogging` / `EnableFileLogging` | Controls console and rotating file sinks under `logs/`. |

## 3. Running Headless with `HeadlessGameHost`

For CI pipelines, headless simulations, and xUnit v3 tests, swap `GameHost` for `HeadlessGameHost`. It creates no native window, uses an isolated temporary user-data directory by default, replaces the GPU renderer with `NullRenderer`, and executes an exact number of update frames via `RunFrames`:

```csharp
using kajarlabs.Framework.Platform;
using MyGame;

using var host = new HeadlessGameHost();
using var game = new HelloGame();

host.RunFrames(game, 10);
```

## Next Steps

- [Scene Graph & Layout](../core/scene-graph-and-layout.md)
- [Bindables & Dependency Injection](../bindables/bindables-and-di.md)
- [Testing Your Game](../testing/testing-your-game.md)
