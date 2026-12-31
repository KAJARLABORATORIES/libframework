# kajarlabs.Framework.UI

Screen navigation, flow layout containers, and interactive UI controls for [`kajarlabs.Framework`](https://www.nuget.org/packages/kajarlabs.Framework).

## Highlights

- **Screen navigation** — `Screen` and `ScreenStack` with async loading, scoped dependency injection, and push/exit/suspend/resume lifecycle hooks.
- **Layout containers** — `FillFlowContainer` (horizontal/vertical/full fill with spacing) and `ScrollContainer` with `Scrollbar`.
- **Interactive controls** — `ClickableContainer`, `Button`, Unicode/IME/clipboard-aware `TextBox`, `SliderBar`, `Checkbox`, and `ToggleSwitch`.
- **NativeAOT-compatible** — fully `IsAotCompatible` with zero runtime reflection.

## Installation

```bash
dotnet add package kajarlabs.Framework.UI
```

## Quick Start

```csharp
using System.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.UI;

var menu = new FillFlowContainer
{
    Direction = FillDirection.Vertical,
    Spacing = new Vector2(0f, 12f),
    AutoSizeAxes = Axes.Both,
};
```

## Documentation & Links

- [Documentation Portal](https://learn.kajar.dev/framework/)
- [API Reference](https://learn.kajar.dev/framework/api/)
- [Source Repository](https://github.com/KAJARLABORATORIES/libframework)
