# kajarlabs.Framework.DevTools

UI-agnostic, NativeAOT-compatible runtime introspection, telemetry snapshots, circular log sink, synthetic input control, and PNG screenshot encoding for `kajarlabs.Framework`.

## Features

- **`DevToolsSession`**: Thread-safe runtime bridge scheduling scene graph reads and commands onto `UpdateThread`.
- **`RingBufferLogSink`**: Pre-allocated circular `ILogSink` with filtering by level, category, and monotonic sequence ID.
- **Immutable Snapshots**: Scene graph (`Drawable` tree, bounds, search, detailed inspection), frame/thread statistics, and `AudioMixer` / `AudioBus` state.
- **`PngEncoder`**: Zero-dependency NativeAOT RGBA8-to-PNG encoder built on `ZLibStream`.
