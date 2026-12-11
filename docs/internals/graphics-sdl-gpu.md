---
title: Graphics & SDL_GPU Rendering
description: SDL_GPU device and swapchain lifecycle, HLSL shader compilation, pipeline/sampler/texture caching, GpuQuadBatcher, and text rendering architecture.
---

# Graphics & `SDL_GPU` Rendering

The rendering subsystem exposes a managed 2D rendering interface (`IRenderer`) backed by SDL3's cross-platform `SDL_GPU` API (Vulkan, Direct3D 12, and Metal) in windowed mode and `NullRenderer` in headless mode.

## Architectural Boundary

```mermaid
flowchart LR
    Game["Game / DrawNodes"] --> IRenderer["IRenderer (public)"]
    IRenderer --> SdlGpu["SdlGpuRenderer (internal)"]
    IRenderer --> Null["NullRenderer (internal)"]
    SdlGpu --> Device["GpuDeviceContext\n(Device, Swapchain, Offscreen Target)"]
    SdlGpu --> Batcher["GpuQuadBatcher\n(Vertex Staging & Draw Batching)"]
    SdlGpu --> Pipelines["GpuPipelineCache\n(Embedded SPIR-V / DXIL / MSL)"]
    SdlGpu --> Textures["GpuTextureManager\n(ArrayPool Uploads & Fenced Disposal)"]
    SdlGpu --> Samplers["GpuSamplerCache"]
    Device & Batcher & Pipelines & Textures & Samplers --> Backend["IGpuBackend (internal)"]
    Backend --> SdlAdapter["SdlGpuBackend (SDL3-CS)"]
    Backend --> Stub["StubGpuBackend (Tests)"]
```

All `SDL3-CS` calls are confined to `SdlGpuBackend`. Every GPU handle (`device`, `texture`, `sampler`, `buffer`, `pipeline`, `fence`) is passed internally as an opaque `nint`, allowing the full `SdlGpuRenderer` pipeline to be unit- and stress-tested deterministically without a physical GPU.

## Device, Swapchain & Offscreen Frame Lifecycle

`GpuDeviceContext` manages the `SDL_GPU` device and presentation pipeline:
1. **Initialization (on `InputThread`)**: Creates the `SDL_GPU` device supporting the platform's native shader format (SPIR-V, DXIL, or Metal), claims the window swapchain, and configures swapchain composition / present mode.
2. **Offscreen rendering (on `DrawThread`)**: Each frame renders into an offscreen color target sized to the current pixel viewport. When the window resizes (including during OS modal resize/drag loops), `SdlGpuRenderer` recreates the offscreen target cleanly without deadlocking.
3. **Presentation (on `InputThread`)**: Acquires the swapchain texture and blits the completed offscreen color target onto the swapchain.

## Shaders & `GpuPipelineCache`

- HLSL shader sources live under `libs/framework/Graphics/Rendering/Shaders/` and are compiled offline via `./scripts/compile-shaders.ps1` / `./scripts/compile-shaders.sh` into platform bytecode (SPIR-V, DXIL, MSL) embedded directly into `kajarlabs.Framework` as manifest resources.
- `GpuPipelineCache` lazily compiles and caches `SDL_GPU` graphics pipelines keyed by `GpuGraphicsPipelineKey` (shader mode: `Sprite2D` vs. `MsdfText2D`, color target format, and `BlendingParameters`).
- No runtime shader compiler dependency is required in published NativeAOT binaries.

## Texture Upload Staging, `TextureCache` & Fenced Disposal

### `GpuTextureManager`
- Texture pixel uploads (`ITexture.SetData`) stage pixel data into buffers rented from `ArrayPool<byte>.Shared` and enqueue `PendingUpload` entries under a lock, making uploads safe from background threads (such as `TextureCache.GetAsync`).
- At frame start (`FlushPendingUploads`), staged buffers are copied into a dynamically growing `SDL_GPUTransferBuffer` (with `cycle: true` on full-texture uploads), submitted in a single `SDL_GPUCopyPass`, and **unconditionally returned to `ArrayPool<byte>.Shared`** in a `finally` block.
- Texture disposal is **fence-synchronized**: `EnqueueDeferredDisposal` queues handles onto the next submitted command buffer fence (`AttachDisposalsToFence`) and releases them via `CollectCompletedDisposals` once `QueryFence` reports GPU completion (or immediately on `Dispose()`).

### `TextureCache`
- Resolves images through `IResourceProvider` with automatic extension probing (`.png`, `.jpg`, `.jpeg`, `.bmp`, `.tga`), decodes via `StbImageNext` (`StbImageDecoder`), and caches extensionless and explicit-extension aliases under a single entry.
- Coalesces concurrent `GetAsync` requests for the same key so decoding and GPU upload happen once even when multiple callers wait concurrently (with independent caller `CancellationToken` support).
- Wraps underlying `GpuTexture` instances in an `ITextureWrapper` (`CachedTexture`) whose `Dispose()` is a safe no-op and whose `SetData()` throws `NotSupportedException`, preventing callers from mutating or freeing shared textures.

## `GpuQuadBatcher` & Text Rendering

- `GpuQuadBatcher` packs `TexturedVertex2D` (`[StructLayout(LayoutKind.Sequential)]`, unmanaged) into a pre-allocated vertex staging buffer and pairs it with a static pre-uploaded quad index buffer (`0, 1, 2, 2, 3, 0, ...`).
- `DrawQuad` and `DrawMsdfQuad` unwrap `ITextureWrapper` without allocating, and flush a draw call only when texture handle, shader mode, `MsdfRenderParameters`, `BlendingParameters`, `TextureSamplerParameters`, scissor rectangle, projection matrix, or batch capacity changes.
- Text rendering (`FontCache`, `MsdfFontAtlas`, `RasterizedFontAtlas`, `TextBuilder`, `SpriteText`) supports both bundled MSDF Inter fonts (crisp scaling at any zoom via `MsdfText2D` shader parameters) and runtime `StbTrueTypeNext` glyph rasterization into `TextureAtlas` pages.
