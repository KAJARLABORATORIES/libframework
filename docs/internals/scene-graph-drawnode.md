---
title: Scene Graph & DrawNode Pipeline
description: Drawable lifecycle, async component loading, bitmask invalidation caching, 2D coordinate transforms, and triple-buffered DrawNode synchronization.
---

# Scene Graph & `DrawNode` Pipeline

The scene graph models UI and 2D game elements as a tree of `Drawable` and `CompositeDrawable` / `Container` objects updated on `UpdateThread` and rendered asynchronously on `DrawThread` via immutable-per-frame `DrawNode` snapshots.

## `Drawable` Lifecycle

```mermaid
stateDiagram-v2
    [*] --> NotLoaded
    NotLoaded --> Loading: Load() / LoadComponentAsync()
    Loading --> Ready: Dependencies resolved & Load() finished
    Ready --> Loaded: First UpdateSubTree() -> LoadComplete()
    Loaded --> Disposed: Dispose() / Lifetime expiry
    Loading --> Disposed: Cancelled or Parent Disposed
    Ready --> Disposed: Cancelled or Parent Disposed
```

1. **Synchronous load (`Add` / `AddInternal`)**: Resolves `[Resolved]` dependencies and caches `[Cached]` members into a child `DependencyCollection`, executes `Load()`, transitions to `Ready`, and runs `LoadComplete()` on the next `UpdateSubTree()` on `UpdateThread`.
2. **Asynchronous load (`CompositeDrawable.LoadComponentAsync` / `LoadComponentsAsync`)**:
   - Executes `Load()` on a background thread pool worker using a snapshot of the parent's `DependencyCollection` and a `LoadCancellationToken`.
   - Schedules completion back onto the parent's thread-affine `Scheduler` so `onLoaded` callbacks and tree insertion run safely on `UpdateThread`.
   - Cancels and disposes pending components deterministically if the parent is disposed, a pending component is disposed, or the caller's `CancellationToken` fires — using reference-counted `linkedCts` acquisition so concurrent completion and disposal never race.

## 2D Coordinate System & Transforms

- Screen coordinates originate at the **top-left `(0, 0)`** with `+X` right and `+Y` down; positive `Rotation` is clockwise in degrees.
- Each `Drawable` computes its local-to-parent `Matrix3x2` (`LocalTransform`) from:
  - `Anchor` & `AnchorPosition` (point within the parent's margin-deflated child bounds)
  - `Position` & `RelativePositionAxes` (`DrawPosition`)
  - `Size`, `RelativeSizeAxes`, and `Margin` (`DrawSize`, `LayoutSize`)
  - `Origin` / `OriginPosition`, `Scale`, `Shear`, and `Rotation`
- World/screen-space transforms (`DrawInfo`, containing `Matrix` and `MatrixInverse`) and color/alpha inheritance (`DrawColorInfo`) propagate lazily down the hierarchy.

## Bitmask Invalidation Caching

`Drawable` maintains a `CacheFlags` bitmask (`DrawSize`, `AnchorPosition`, `DrawPosition`, `OriginPosition`, `LocalTransform`, `DrawInfo`, `ScreenSpaceDrawQuad`, `DrawColorInfo`) and monotonic `InvalidationID` / `SubTreeInvalidationID` counters:

- Mutating a property (e.g., `Position`, `Size`, `Color`, `Alpha`) calls `Invalidate(Invalidation flags, InvalidationSource source)` with only the affected flags.
- `CompositeDrawable` propagates layout/transform/color invalidations downward to children (`InvalidationSource.Parent`) and bubbles child geometry/layout/presence changes upward to update `AutoSizeAxes` cleanly.
- Cached values recompute lazily on read with zero heap allocations.

## Masking & Input Traversal

- `CompositeDrawable.Masking = true` clips both rendering (via stacked scissor rectangles intersected in `CompositeDrawNode`) and positional hit-testing (`BuildPositionalInputQueue`).
- `Drawable.FindClosestParent<T>()` and `Drawable.GetContainingInputManager()` walk `Parent` iteratively with zero reflection and zero allocations.

## `DrawNode` Synchronization (`UpdateThread` → `DrawThread`)

To avoid race conditions between simulation mutations and GPU rendering, `DrawThread` **never reads live `Drawable` properties**:

```mermaid
flowchart LR
    subgraph UpdateThread
        U1["UpdateSubTree()"] --> U2["GenerateDrawNodeSubtree(frameIndex)"]
        U2 --> U3["ApplyState() copies DrawInfo,\nDrawColorInfo, Texture, Masking"]
        U3 --> U4["TripleBuffer.Write()"]
    end
    subgraph DrawThread
        D1["TripleBuffer.Read()"] --> D2["DrawNode.Draw(IRenderer)"]
        D2 --> D3["GpuQuadBatcher / SDL_GPU"]
    end
    U4 -.->|atomic slot swap| D1
```

- Each `Drawable` owns a fixed 3-element `DrawNode?[]` array (one slot per `TripleBuffer` frame index) so `DrawNode` instances are reused across frames with **zero per-frame allocations**.
- During `GenerateDrawNodeSubtree(frameIndex)`, `DrawNode.ApplyState()` snapshots only the values required for rendering (screen-space quad, color/alpha, texture/UVs, blending, sampler, scissor bounds, child `DrawNode` list).
- `DrawThread` consumes the published root `DrawNode` and traverses it exclusively through `IRenderer`.
