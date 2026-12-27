# kajarlabs.Framework.Testing

Runner-agnostic `TestScene`, `ManualInputTestScene`, `TestSceneClock`, step engine, and deterministic headless visual test primitives for [`kajarlabs.Framework`](https://www.nuget.org/packages/kajarlabs.Framework).

## Highlights

- **Declarative step engine** — `AddStep`, `AddAssert`, `AddUntilStep`, `AddWaitStep`, `AddWaitTimeStep`, `AddRepeatStep`, `AddToggleStep`, `AddSliderStep`, and `AddTearDownStep`.
- **Deterministic input & timing** — `ManualInputTestScene` (`InputManager` helpers) and adjustable `TestSceneClock`.
- **NativeAOT compile-time discovery** — `[TestScene]` and `[TestSceneRegistry]` source generation with `HeadlessTestSceneRunner` for zero-reflection execution.

## Installation

```bash
dotnet add package kajarlabs.Framework.Testing
```

## Quick Start

```csharp
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;

[TestScene(Name = "Box Smoke", Group = "Scene")]
public sealed partial class BoxSmokeTestScene : TestScene
{
    public BoxSmokeTestScene()
    {
        Box? box = null;
        AddStep("add box", () => Add(box = new Box { Size = new(64f, 64f) }));
        AddAssert("box is alive", () => TestAssert.NotNull(box));
    }
}
```

## Documentation & Links

- [Documentation Portal](https://learn.kajar.dev/framework/)
- [API Reference](https://learn.kajar.dev/framework/api/)
- [Source Repository](https://github.com/KAJARLABORATORIES/libframework)
