# kajarlabs.Framework.DevTools.UI

NativeAOT-compatible in-game DevTools overlay built on `kajarlabs.Framework.UI` and `kajarlabs.Framework.DevTools`, inspired by Next.js DevIndicators and Nuxt DevTools.

## Features

- **Customizable Floating Status Pill**: 6 screen anchor positions, hover auto-fade (`IdlePillOpacity`), hide/show hotkey (`Shift+F12`), live FPS/frame-time status dot, warning/error badges, and live MCP connection/call counter.
- **Unified Multi-Tab Drawer (`F12`)**: Left navigation rail, compact/tall height toggle, live pill position and auto-fade controls.
- **Stats Tab**: Live `Input`, `Audio`, `Update`, and `Draw` thread timings, renderer draw call/quad counters, GC/heap memory telemetry, and a fixed-pool 60-frame bar chart.
