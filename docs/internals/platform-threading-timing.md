---
title: Platform, Threading & Timing
description: GameHost lifecycle, multi-threaded GameThreadRunner architecture, thread-affine Scheduler, TripleBuffer synchronization, clocks, Storage, and logging.
---

# Platform, Threading & Timing

`kajarlabs.Framework` separates OS event pumping, simulation updates, GPU command recording, and audio mixing onto dedicated threads coordinated by `GameHost` and `GameThreadRunner`.

## `GameHost` Startup & Shutdown Lifecycle

```mermaid
sequenceDiagram
    participant Main as Caller / InputThread
    participant Host as GameHost
    participant Platform as IPlatformBackend (SDL3)
    participant GPU as SdlGpuRenderer
    participant Audio as AudioManager
    participant Update as UpdateThread
    participant Draw as DrawThread

    Main->>Host: Run(game)
    Host->>Platform: InstallLogRouter()
    Host->>Platform: InitializeVideo()
    Host->>Platform: CreateWindow() (windowed only)
    Host->>GPU: Initialize(windowHandle)
    Host->>Platform: AddEventWatch(modal live-resize hook)
    Host->>Audio: Initialize()
    Host->>Update: Start() & Game.Load()
    Host->>Draw: Start()
    loop Until Exit Requested
        Main->>Platform: PollEvent() & PresentFrame()
        Update->>Update: Drain Input -> UpdateSubTree() -> Publish DrawNode
        Draw->>Draw: Consume DrawNode -> Record GPU Commands
    end
    Host->>Update: Stop & Join
    Host->>Draw: Stop & Join
    Host->>Audio: Shutdown()
    Host->>Platform: RemoveEventWatch()
    Host->>GPU: Shutdown() (WaitForIdle -> ReleaseWindow -> DestroyDevice)
    Host->>Platform: DestroyWindow() -> ShutdownVideo() -> DisposeLogRouter()
```

Shutdown strictly mirrors startup in reverse order: GPU resources and event watches are torn down before the native window is destroyed, and SDL video/logging remain valid until all subsystems finish cleaning up.

## Thread Model (`GameThreadRunner`)

`GameThreadRunner` manages four specialized `GameThread` instances:

| Thread | Execution Context | Responsibilities |
| --- | --- | --- |
| **`InputThread`** | Caller's main thread | Creates/destroys the native window, pumps `SDL_PollEvent`, marshals `GameWindow` mutations, runs live-resize event watch callbacks, and presents completed GPU frames onto the swapchain. |
| **`UpdateThread`** | Dedicated background thread | Drains queued platform input events into `Game.InputManager`, advances clocks, executes `Scheduler` tasks, runs `Game.Update()` and `Drawable.UpdateSubTree()`, and writes `DrawNode` trees into the `TripleBuffer<DrawNode?>`. |
| **`DrawThread`** | Dedicated background thread | Consumes the latest published `DrawNode` snapshot from `TripleBuffer<DrawNode?>`, flushes staged GPU uploads, records render passes through `IRenderer`, and submits offscreen frames for presentation. |
| **`AudioThread`** | Dedicated background thread | Runs periodic audio control updates, track/sample lifetime management, and mixer synchronization. |

In `HeadlessGameHost`, `ShouldCreateWindow` returns `false`, the SDL `dummy` video driver is configured, real-time frequency throttling is disabled by default, and `RunFrames(game, count)` executes a deterministic bounded number of update frames.

## Synchronization Primitives

### Thread-Affine `Scheduler`
Every `GameThread` and `Drawable` owns a thread-affine `Scheduler`:
- Callers on any thread may enqueue work via `Schedule(Action)` or `ScheduleDelayed(Action, double, bool)`.
- Queued `ScheduledDelegate` items execute exclusively when `Scheduler.Update()` drains on the owning thread (for `Drawable`, during `UpdateSubTree()`).
- Pending delegates can be cancelled cleanly before execution (used heavily by `CompositeDrawable.LoadComponentAsync`).

### Lock-Free `TripleBuffer<T>`
`TripleBuffer<T>` passes per-frame snapshots (such as the root `DrawNode` tree) between `UpdateThread` (single producer) and `DrawThread` (single consumer) without blocking either thread:
- Three slots: one owned by the producer, one owned by the consumer, and one shared "latest ready" slot swapped atomically.
- If `UpdateThread` produces faster than `DrawThread` renders, intermediate frames are safely overwritten without allocating or stalling simulation.

## Clocks & Time Sources

- **`StopwatchClock`**: High-resolution monotonic clock backed by `Stopwatch.GetTimestamp()`, supporting start/stop, reset, and playback rate scaling.
- **`FramedClock`**: Wraps an underlying `IClock` and latches `CurrentTime` and `ElapsedFrameTime` once per `ProcessFrame()` call so every drawable updated in the same frame observes consistent frame timestamps.
- **`IAdjustableClock` / `ManualClock`**: Deterministic clocks used by tests and `TestSceneClock` to step time forward explicitly without wall-clock flakiness.

## Storage & Logging

- **`Storage` / `FileSystemStorage`**: Enforces strict path containment relative to a root directory (rejecting rooted paths, `:` drive/ADS specifiers, and `..` escapes). `UserDataLocation` resolves OS-conventional per-user data directories unless overridden via `HostOptions.UserDataPath`.
- **Logging pipeline**: Built on `Microsoft.Extensions.Logging` with asynchronous background log draining (console and rotating file sinks under `logs/`). `SdlLogRouter` installs a pinned native callback before `SDL_Init` so native SDL diagnostic messages flow into the same `ILoggerFactory`.
