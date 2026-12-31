# kajarlabs.Framework.DevTools

UI-agnostic, NativeAOT-compatible runtime introspection, telemetry snapshots, circular log sink, synthetic input control, and PNG screenshot encoding for [`kajarlabs.Framework`](https://www.nuget.org/packages/kajarlabs.Framework).

## Highlights

- **`DevToolsSession`** — thread-safe runtime bridge scheduling scene graph reads, input injection, and diagnostics safely onto `UpdateThread`.
- **`RingBufferLogSink`** — pre-allocated circular `ILogSink` with filtering by log level, category, and monotonic sequence ID.
- **Immutable snapshots** — scene graph (`Drawable` tree, bounds, search, detailed inspection), frame/thread statistics, and `AudioMixer` / `AudioBus` state.
- **`PngEncoder`** — zero-dependency, NativeAOT-compatible RGBA8-to-PNG encoder built on `ZLibStream`.

## Installation

```bash
dotnet add package kajarlabs.Framework.DevTools
```

## Quick Start

```csharp
using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.Platform;

using var logSink = new RingBufferLogSink(capacity: 1024);
using var host = new GameHost(new HostOptions
{
    WindowTitle = "MyGame",
});
using var session = new DevToolsSession(host, logSink);

// Query immutable snapshots while the host is running:
var sceneTree = await session.GetSceneTreeAsync(maxDepth: 8);
```

## Documentation & Links

- [Documentation Portal](https://learn.kajar.dev/framework/)
- [API Reference](https://learn.kajar.dev/framework/api/)
- [Source Repository](https://github.com/KAJARLABORATORIES/libframework)
