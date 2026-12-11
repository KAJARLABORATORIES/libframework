---
title: Shaders & Rendering
description: Work with IRenderer, BlendingParameters, HLSL shader compilation scripts, and low-allocation 2D quad batching.
---

# Shaders & Rendering

`kajarlabs.Framework` renders 2D scenes through `IRenderer`, backed by SDL3's cross-platform `SDL_GPU` API (Vulkan, Direct3D 12, and Metal).

## Using `IRenderer`

Most games render through the scene graph (`Box`, `Sprite`, `SpriteText`), which automatically translates `Drawable` trees into triple-buffered `DrawNode` batches. You can also issue direct draw calls inside `Game.Draw()` or custom `DrawNode.Draw(IRenderer)` overrides:

```csharp
protected override void Draw()
{
    Renderer.Clear(new Color4(0.05f, 0.07f, 0.11f, 1f));
    Renderer.SetBlending(BlendingParameters.ALPHA);
    Renderer.SetSampler(TextureSamplerParameters.LINEAR_CLAMP);
    Renderer.DrawQuad(myTexture, new RectangleF(100f, 100f, 64f, 64f), Color4.WHITE);
}
```

### Batching Best Practices
`GpuQuadBatcher` automatically merges consecutive quads into a single GPU draw call as long as the following state stays constant:
- Active `ITexture` handle (use texture atlases to batch many sprites or glyphs together)
- Shader mode (`Sprite2D` vs. `MsdfText2D`) and `MsdfRenderParameters`
- `BlendingParameters`, `TextureSamplerParameters`, scissor rectangle, and projection matrix

## Offline HLSL Shader Workflow

Built-in shaders live under `libs/framework/Graphics/Rendering/Shaders/` and are precompiled offline into SPIR-V, DXIL, and MSL binaries embedded as manifest resources in `kajarlabs.Framework`.

Whenever you modify HLSL shader sources, recompile the embedded bytecode before building or committing:

```powershell
# Windows
./scripts/compile-shaders.ps1
```

```bash
# Linux / macOS
./scripts/compile-shaders.sh
```

See [Graphics & `SDL_GPU` Rendering](../internals/graphics-sdl-gpu.md) for pipeline cache keys, upload staging, and fence-synchronized disposal details.
