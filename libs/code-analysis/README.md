# kajarlabs.Framework.CodeAnalysis

Roslyn incremental source generators and diagnostic analyzers bundled inside the `kajarlabs.Framework` NuGet package (`analyzers/dotnet/cs`).

## Generators & Analyzers

- **`DependencyInjectionGenerator`** — generates compile-time, NativeAOT-safe dependency caching and resolution methods for `partial` `Drawable` and `Game` types decorated with `[Cached]` and `[Resolved]`.
- **`TestSceneRegistryGenerator`** — generates compile-time `TestSceneRegistry` catalogs for `[TestScene]` classes when `[TestSceneRegistry]` is applied to a `partial` class.
- **Diagnostics (`KJDI001`–`KJDI005`, `KJTS001`–`KJTS002`)** — reports invalid attribute usage (non-`partial` types, unsupported targets, invalid `[Cached]` registration types, invalid `[TestScene]` definitions) at compile time.

> This project has `<IsPackable>false</IsPackable>` and is automatically included when referencing `kajarlabs.Framework`.
