---
title: Assets, Resources & Audio
description: Layer embedded and disk IResourceProvider stores, load PNG/JPEG/BMP/TGA textures via TextureCache, and play music/SFX via AudioManager.
---

# Assets, Resources & Audio

`kajarlabs.Framework` separates asset discovery (`IResourceProvider`) from decoding and GPU/audio caching (`TextureCache`, `FontCache`, `TrackStore`, `SampleStore`).

## Layered Resource Providers

Every `Game` exposes a root `CompositeResourceProvider` (`Game.Resources`) with **last-added-wins** precedence. Register embedded assembly resources first and optional disk/mod overrides last:

```csharp
using kajarlabs.Framework.IO;
using kajarlabs.Framework.IO.Resources;

protected override void Load()
{
    Resources.AddProvider(new AssemblyResourceProvider(
        typeof(MyGame).Assembly,
        "MyGame.Assets"));

    var overrideStorage = new FileSystemStorage(Path.Combine(AppContext.BaseDirectory, "DiskAssets"));
    Resources.AddProvider(new StorageResourceProvider(overrideStorage));
}
```

Available providers in `kajarlabs.Framework.IO.Resources`:

- `AssemblyResourceProvider` — Serves embedded manifest resources from an explicit `Assembly` with zero-allocation canonical lookups.
- `StorageResourceProvider` — Serves files from any `Storage` (e.g. `FileSystemStorage`) with strict path containment (`..` escapes are rejected).
- `MemoryResourceProvider` — In-memory dictionary provider ideal for generated assets and tests.
- `NamespacedResourceProvider` — Scopes lookups under a prefix (for example, `Textures/`, `Fonts/`, `Tracks/`, `Samples/`).
- `CompositeResourceProvider` — Aggregates providers with last-added-wins precedence and optional extension fallback.

## Textures & `TextureCache`

`Game.Textures` automatically probes `Textures/` first and falls back to the root of `Game.Resources`. Supported formats via `StbImageNext` are **PNG**, **JPEG**, **BMP**, and **TGA**:

```csharp
// Synchronous lookup (extensionless or explicit extension — both alias the same cached texture)
var heroTexture = Textures.Get("hero");

// Asynchronous lookup (coalesces concurrent requests for the same key)
var badgeTexture = await Textures.GetAsync("async-badge", cancellationToken);
```

- Textures returned by `TextureCache` are cache-owned (`Dispose()` is a safe no-op; `SetData()` throws `NotSupportedException`).
- Control filtering and wrap modes per `Sprite` via `TextureSamplerParameters` (`LINEAR_CLAMP`, `NEAREST_CLAMP`, `LINEAR_REPEAT`, `NEAREST_REPEAT`).

## Audio (`AudioManager`, `TrackStore`, `SampleStore`)

`Game.Audio`, `Game.Tracks`, and `Game.Samples` provide real-time mixing powered by `miniaudio` behind a managed API:

- **`TrackStore` (`Game.Tracks`)**: Streams longer music tracks (WAV / Ogg Vorbis / custom `IPcmAudioSource`), with `AudioClock` synchronization for rhythm- or timeline-driven gameplay.
- **`SampleStore` (`Game.Samples`)**: Loads short sound effects for low-latency polyphonic playback.
- **`AudioMixer`**: Independent volume, balance, frequency/pitch, and mute controls via `BindableNumber<double>` channels (`Master`, `Tracks`, `Samples`, and custom channels).
