---
title: Testing Your Game
description: Write isolated xUnit v3 tests using HeadlessGameHost, ManualClock, TestScene, ManualInputTestScene, and TestBrowserGame.
---

# Testing Your Game

`kajarlabs.Framework` is built so that host lifecycle, rendering, scene layout, input, text, audio, and UI can all be verified deterministically without opening a native window.

## 1. Host Integration Tests with `HeadlessGameHost`

Use `HeadlessGameHost` in xUnit v3 tests whenever you need a running `Game`, `InputManager`, `IRenderer`, `TextureCache`, `FontCache`, or `AudioManager`:

```csharp
using System.Numerics;
using kajarlabs.Framework;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

public sealed class MenuInteractionTests
{
    [Fact]
    public void ClickingButtonIncrementsCounter()
    {
        using var host = new HeadlessGameHost();
        using var game = new CounterGame();

        host.InjectWindowFocus(true);
        host.InjectMouseMove(new Vector2(50f, 50f));
        host.InjectMouseDown(MouseButton.Left, new Vector2(50f, 50f));
        host.InjectMouseUp(MouseButton.Left, new Vector2(50f, 50f));

        host.RunFrames(game, 3);

        Assert.Equal(1, game.Clicks);
    }
}
```

### Isolation Rules
- Never share mutable static/global state between tests.
- `HeadlessGameHost()` automatically allocates and cleans up a unique temporary user-data folder when `HostOptions` is omitted.
- Use `ManualClock` + `FramedClock` when testing time-dependent animations or schedulers so tests never depend on wall-clock speed.

## 2. Runner-Agnostic Visual & Headless Tests (`kajarlabs.Framework.Testing`)

For richer interactive and visual scenarios, subclass `TestScene` or `ManualInputTestScene` and declare steps in the constructor:

```csharp
using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;

[TestScene(Name = "Color Box", Group = "Scene")]
public sealed partial class ColorBoxTestScene : TestScene
{
    private Box? box;

    public ColorBoxTestScene()
    {
        AddStep("create box", () =>
        {
            Clear();
            box = new Box
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(120f, 120f),
                Color = Color4.CYAN,
            };
            Add(box);
        });

        AddStep("tint magenta", () => box!.Color = Color4.MAGENTA);
        AddAssert("box is magenta", () => TestAssert.Equal(Color4.MAGENTA, box!.Color));
    }
}
```

Register a compile-time NativeAOT-safe catalog with `[TestSceneRegistry]`:

```csharp
using kajarlabs.Framework.Testing;

[TestSceneRegistry]
public static partial class MyTestSceneRegistry
{
}
```

### Running the Same Scenes Headlessly and Visually

- **Under `dotnet test` (`kajarlabs.Framework.Testing.Xunit`)**: Execute any `TestScene` via `HeadlessTestSceneRunner.Run<ColorBoxTestScene>()` or the xUnit v3 adapter so visual tests run in CI on Windows, Linux, and macOS.
- **Interactively (`kajarlabs.Framework.Testing.Browser`)**: Pass `MyTestSceneRegistry.CreateRegistry()` to `new TestBrowserGame(registry)` to browse, search, adjust clock speed, toggle interactive controls, and step through every scene live.

See [`samples/visual-tests`](../../samples/visual-tests) for a minimal getting-started example, and [`tests/visual-tests`](../../tests/visual-tests) + [`tests/visual-tests-xunit`](../../tests/visual-tests-xunit) for the full framework visual test suite and headless xUnit v3 setup.
