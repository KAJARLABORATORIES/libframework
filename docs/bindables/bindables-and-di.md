---
title: Bindables & Dependency Injection
description: Share reactive state with Bindable<T> and resolve services at compile time with [Cached] and [Resolved] source generation.
---

# Bindables & Dependency Injection

`kajarlabs.Framework` combines two complementary patterns for decoupled, NativeAOT-safe components:

1. **Reactive `Bindable<T>` primitives** for propagating state changes without tight coupling.
2. **Source-generated `[Cached]` / `[Resolved]` dependency injection** (`kajarlabs.Framework.CodeAnalysis`) for hierarchical service sharing with zero runtime reflection.

## Reactive Bindables

The `kajarlabs.Framework.Bindables` namespace provides three primary types:

- `Bindable<T>` — Observable value with bidirectional `BindTo(...)` and `GetBoundCopy()` leases, `Disabled` propagation, and `ValueChanged` callbacks.
- `BindableBool` — Convenience subclass adding `Toggle()`.
- `BindableNumber<T>` — Numeric bindable supporting `MinValue`, `MaxValue`, and `Precision` clamping/snapping.

```csharp
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.Numerics;

var masterAccent = new Bindable<Color4>(Color4.CYAN);
var masterVolume = new BindableNumber<float>(0.8f)
{
    MinValue = 0f,
    MaxValue = 1f,
    Precision = 0.05f,
};

// Lease a local copy so this component can UnbindAll() cleanly on Dispose().
var localAccent = masterAccent.GetBoundCopy();
localAccent.BindValueChanged(e =>
{
    Console.WriteLine($"Accent changed: {e.OldValue} -> {e.NewValue}");
}, runOnceImmediately: true);

masterAccent.Value = Color4.MAGENTA;
localAccent.UnbindAll();
```

> **Best practice:** Always bind a component-owned copy (`new Bindable<T>()` + `BindTo(...)` or `GetBoundCopy()`) and call `UnbindAll()` in `Dispose(bool)` so removed drawables never leak references to long-lived `Game`-level bindables.

## Compile-Time Dependency Injection (`[Cached]` & `[Resolved]`)

Declare your `Game` or `Drawable` subclass **`partial`** and annotate members with `[Cached]` and `[Resolved]`. `kajarlabs.Framework.CodeAnalysis` generates typed dependency wiring at compile time (100% NativeAOT-safe).

```csharp
using kajarlabs.Framework;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

internal sealed partial class ThemeGame : Game
{
    [Cached]
    public Bindable<Color4> AccentColor { get; } = new(Color4.CYAN);

    protected override void Load()
    {
        Root.Add(new ThemedPanel());
    }
}

internal sealed partial class ThemedPanel : Container
{
    [Resolved]
    private Bindable<Color4> accentColor = null!;

    [Resolved(CanBeNull = true)]
    private GameWindow? window;

    private readonly Bindable<Color4> boundAccent = new();
    private Box background = null!;

    protected override void Load()
    {
        background = new Box { RelativeSizeAxes = Axes.Both, Size = System.Numerics.Vector2.One };
        Add(background);
        boundAccent.BindTo(accentColor);
    }

    protected override void LoadComplete()
    {
        boundAccent.BindValueChanged(e => background.Color = e.NewValue, runOnceImmediately: true);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            boundAccent.UnbindAll();

        base.Dispose(disposing);
    }
}
```

### Built-In Services Cached by `Game`

Every `Game` automatically registers these services in its root `DependencyCollection`:

- `Game`, `GameHost`, `GameWindow?`
- `IRenderer`, `Storage`, `ILoggerFactory`
- `InputManager`, `IClipboard`
- `CompositeResourceProvider`, `IResourceProvider`, `TextureCache`, `FontCache`
- `AudioManager`, `TrackStore`, `SampleStore`

### Async Component Loading

Heavy drawables can be loaded off the update thread using `CompositeDrawable.LoadComponentAsync` or `LoadComponentsAsync`:

```csharp
_ = Root.LoadComponentAsync(new HeavyLevelPanel(), loaded => Root.Add(loaded));
```

`Load()` runs on a background worker with the parent's resolved `DependencyCollection` and `LoadCancellationToken`, while `onLoaded` and `LoadComplete()` execute safely back on the `UpdateThread`.
