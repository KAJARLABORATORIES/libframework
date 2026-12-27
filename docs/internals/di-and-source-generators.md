---
title: Dependency Injection & Source Generators
description: Runtime DependencyCollection lookup and compile-time Roslyn source generators in kajarlabs.Framework.CodeAnalysis.
---

# Dependency Injection & Source Generators

To maintain full **NativeAOT compatibility** and zero reflection overhead, `kajarlabs.Framework` combines a lightweight runtime `DependencyCollection` with Roslyn incremental source generators in `kajarlabs.Framework.CodeAnalysis`.

## Runtime `DependencyCollection`

`DependencyCollection` (implementing `IReadOnlyDependencyCollection`) is a hierarchical type-keyed service container:

- Each `Game` creates a root `DependencyCollection` seeded automatically with core services: `Game`, `GameHost`, `IRenderer`, `Storage`, `ILoggerFactory`, `GameWindow?`, `InputManager`, `IClipboard`, `CompositeResourceProvider`, `IResourceProvider`, `TextureCache`, `FontCache`, `AudioManager`, `TrackStore`, and `SampleStore`.
- When a `CompositeDrawable` caches additional services, it creates a child `DependencyCollection(parent)` that delegates misses upward along the parent chain.
- Lookups (`Get<T>()`, `TryGet<T>(out T?)`) use `typeof(T)` dictionary keys — no reflection scanning, no `Activator.CreateInstance`, and no dynamic proxy emission.

## Compile-Time Wiring (`DependencyInjectionGenerator`)

When a `partial` `Drawable` or `Game` declares `[Cached]` or `[Resolved]` members, `DependencyInjectionGenerator` emits compile-time overrides of `CacheDependencies` and `InjectDependencies`:

```csharp
internal sealed partial class ScoreOverlay : Container
{
    [Cached]
    private readonly BindableInt score = new();

    [Resolved]
    private FontCache fonts { get; set; } = null!;

    [Resolved(CanBeNull = true)]
    private GameWindow? window;
}
```

### Generation Pipeline

```mermaid
flowchart LR
    Src["User partial Drawable / Game\n([Cached] / [Resolved])"] --> Syntax["Incremental Syntax Provider"]
    Syntax --> Model["Semantic Validation\n(KJDI001–KJDI005)"]
    Model --> Emit["Generated *.Dependencies.g.cs"]
    Emit --> Base["Calls base.CacheDependencies / base.InjectDependencies\n+ Direct typed Get<T>() / Cache<T>()"]
```

- **Inheritance-aware**: Derived `partial` types chain directly to `base.CacheDependencies(...)` and `base.InjectDependencies(...)` so base and derived attributes compose cleanly.
- **Explicit registration types**: `[Cached(typeof(IMyService))]` registers a concrete property/field under an interface or base type, validated at compile time for assignability.
- **Nullability-aware**: `[Resolved(CanBeNull = true)]` (or nullable annotations with `CanBeNull = true`) emits `TryGet<T>` instead of throwing when an optional service is absent.

## Compile-Time Test Scene Discovery (`TestSceneRegistryGenerator`)

`TestSceneRegistryGenerator` scans the compilation for classes marked `[TestScene]` and generates the `CreateRegistry()` factory on any `partial` class marked `[TestSceneRegistry]`:

```csharp
[TestSceneRegistry]
internal static partial class MyTestRegistry
{
}
```

This allows `HeadlessTestSceneRunner` and `TestBrowserGame` to enumerate, filter, and instantiate all `TestScene` types under `PublishAot=true` without assembly scanning or `Activator.CreateInstance`.

## Analyzer Diagnostics

`kajarlabs.Framework.CodeAnalysis` reports misuse as compile-time errors:

| ID | Category | Trigger |
| --- | --- | --- |
| `KJDI001` | DependencyInjection | Type (or enclosing type) using `[Cached]` or `[Resolved]` is not declared `partial`. |
| `KJDI002` | DependencyInjection | `[Resolved]` applied to an unsupported target (e.g. `static`, `readonly` field, read-only property, invalid type). |
| `KJDI003` | DependencyInjection | `[Cached]` applied to an unsupported target (e.g. `static`, write-only property, invalid member). |
| `KJDI004` | DependencyInjection | `[Cached(typeof(T))]` registration type `T` is not assignable from the member or containing type. |
| `KJDI005` | DependencyInjection | Type using `[Cached]` or `[Resolved]` does not derive from `Drawable` or `Game`. |
| `KJTS001` | Testing | `[TestSceneRegistry]` target is generic or not declared `partial` (including enclosing types). |
| `KJTS002` | Testing | `[TestScene]` applied to a type that is abstract, generic, lacks a parameterless constructor, or does not derive from `TestScene`. |
