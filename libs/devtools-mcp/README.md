# kajarlabs.Framework.DevTools.Mcp

NativeAOT-compatible Model Context Protocol (MCP) Streamable HTTP server for live agentic inspection and debugging in `kajarlabs.Framework`.

## Features

- Built on the official `ModelContextProtocol.Core` SDK with explicit, reflection-free handler registration and source-generated JSON serialization (`DevToolsMcpJsonContext`).
- Binds strictly to `127.0.0.1` (opt-in for local development).
- Exposes core DevTools tools: `get_scene_tree`, `find_drawables`, `inspect_drawable`, `capture_screenshot` (MCP native `image/png` block), `get_logs`, `get_frame_stats`, `get_audio_state`, and `send_input`.
- Extensible via `IDevToolsMcpToolProvider` for host- or game-specific tools (such as `TestBrowserGame` scene controls).
