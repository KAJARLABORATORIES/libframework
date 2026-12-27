---
title: Scene Graph & Layout
description: Build 2D hierarchies with Drawable, Container, Box, and Sprite using Anchor, Origin, RelativeSizeAxes, AutoSizeAxes, transforms, and scissor masking.
---

# Scene Graph & Layout

`kajarlabs.Framework` uses a hierarchical 2D scene graph rooted at `Game.Root` (which itself lives inside `Game.InputManager`). Every element derives from `Drawable`, while elements that own children derive from `CompositeDrawable` or `Container`.

## Core Scene Types

| Type | Role |
| --- | --- |
| `Drawable` | Base node with transforms (`Position`, `Size`, `Scale`, `Rotation`, `Shear`), color/alpha inheritance, clock, scheduler, lifetime, and input hooks. |
| `CompositeDrawable` | Manages child drawables, `Padding`, `AutoSizeAxes`, `Masking` (scissor clipping), and `LoadComponentAsync`. |
| `Container` / `Container<T>` | Public child-management container exposing `Add`, `AddRange`, `Remove`, and `Clear`. |
| `Box` | Solid-colored quad using `IRenderer.WhitePixel`. |
| `Sprite` | Textured quad rendering an `ITexture` with optional `TextureCoords` and `Sampler`. |

## Coordinate System, `Anchor`, and `Origin`

- Coordinates start at **`(0, 0)` in the top-left** with `+X` right and `+Y` down.
- **`Anchor`** picks a reference point inside the **parent's** padding-deflated child area (for example, `Anchor.Centre`, `Anchor.TopRight`, `Anchor.BottomLeft`).
- **`Origin`** picks the local pivot point on **this drawable** aligned to `Anchor + Position` (and used as the pivot for `Rotation`, `Scale`, and `Shear`).

```csharp
var centeredBadge = new Box
{
    Anchor = Anchor.Centre,
    Origin = Anchor.Centre,
    Size = new Vector2(180f, 64f),
    Position = new Vector2(0f, -20f), // 20px above parent center
    Color = Color4.CYAN,
};
```

## Relative Sizing & Auto-Sizing

- **`RelativeSizeAxes`** (`Axes.None`, `Axes.X`, `Axes.Y`, `Axes.Both`): Treats `Size` as a multiplier (`0..1+`) of the parent's available child area.
- **`RelativePositionAxes`**: Treats `Position` as a multiplier of the parent's available child area.
- **`AutoSizeAxes`** (on `CompositeDrawable` / `Container`): Automatically shrinks or expands a container to wrap its children plus `Padding` and each child's `Margin`.

```csharp
var panel = new Container
{
    Anchor = Anchor.Centre,
    Origin = Anchor.Centre,
    AutoSizeAxes = Axes.Both,
    Padding = MarginPadding.All(16f),
};

panel.AddRange([
    new Box { Size = new Vector2(120f, 48f), Color = new Color4(0.2f, 0.5f, 0.8f, 1f) },
    new Box { Position = new Vector2(132f, 0f), Size = new Vector2(80f, 48f), Color = Color4.YELLOW },
]);
```

## Scissor Masking

Setting `Masking = true` on a `Container` clips both rendering (via nested GPU scissor rectangles) and positional pointer hit-testing to the container's bounds:

```csharp
var clippedViewport = new Container
{
    Size = new Vector2(300f, 200f),
    Masking = true,
};
```

## Animations with `kajarlabs.Framework.Scene.Transforms`

Add the `kajarlabs.Framework.Scene.Transforms` package to animate `Drawable` properties with fluent timelines and easing curves:

```csharp
using kajarlabs.Framework.Scene.Transforms;

badge.MoveTo(new Vector2(0f, 0f), 350, Easing.OutQuint)
     .FadeInFromZero(250, Easing.OutCubic)
     .Then()
     .RotateTo(360f, 800, Easing.InOutSine)
     .Loop(200);
```

## Ancestor & Input Lookup

Any `Drawable` can inspect enclosing ancestors without reflection or allocations:

- `drawable.FindClosestParent<T>()` walks `Parent` upward and returns the nearest ancestor of type `T` (never `this`).
- `drawable.GetContainingInputManager()` resolves the nearest enclosing `InputManager` (including nested `PassThroughInputManager` or `ManualInputManager` scopes).
