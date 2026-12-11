# kajarlabs.Framework.Scene.Transforms

Fluent transform timelines, easing curves, and animation sequences for [`kajarlabs.Framework`](https://www.nuget.org/packages/kajarlabs.Framework).

## Highlights

- **Fluent `Drawable` transform extensions** — `MoveTo`, `ResizeTo`, `ScaleTo`, `RotateTo`, `FadeTo`, `FadeColour`, `Delay`, `Then`, `Loop`, `OnComplete`, `OnAbort`, `Finally`, and `Expire`.
- **Easing & interpolation** — built-in `Easing` presets, custom `CubicBezierEasingFunction`, and extensible `IEasingFunction` support.
- **Low-allocation & NativeAOT-compatible** — built on `Drawable`'s zero-overhead extension slot without runtime reflection.

## Installation

```bash
dotnet add package kajarlabs.Framework.Scene.Transforms
```

## Quick Start

```csharp
using System.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;

var box = new Box { Size = new Vector2(120f, 120f) };

box.MoveTo(new Vector2(200f, 0f), 400, Easing.OutQuint)
   .Then()
   .FadeOut(250, Easing.InCubic)
   .Expire();
```

## Documentation & Links

- [Documentation Portal](https://learn.kajar.dev/framework/)
- [API Reference](https://learn.kajar.dev/framework/api/)
- [Source Repository](https://github.com/KAJARLABORATORIES/libframework)
