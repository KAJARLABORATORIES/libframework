# kajarlabs.Framework.DevTools.Mcp

NativeAOT-compatible Model Context Protocol (MCP) Streamable HTTP server for live agentic inspection and debugging in [`kajarlabs.Framework`](https://www.nuget.org/packages/kajarlabs.Framework).

## Highlights

- **NativeAOT & reflection-free** — built on the official `ModelContextProtocol.Core` SDK with explicit handler registration and source-generated JSON serialization (`DevToolsMcpJsonContext`).
- **Localhost-only by design** — binds strictly to `127.0.0.1` for opt-in local development and tooling.
- **Built-in DevTools tools** — exposes `get_scene_tree`, `find_drawables`, `inspect_drawable`, `capture_screenshot` (MCP native `image/png` block), `get_logs`, `get_frame_stats`, `get_audio_state`, and `send_input`.
- **Extensible** — add host- or game-specific tools via `IDevToolsMcpToolProvider` (such as `TestBrowserGame` scene controls).

## Installation

```bash
dotnet add package kajarlabs.Framework.DevTools.Mcp
```

## Quick Start

```csharp
using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.DevTools.Mcp;
using kajarlabs.Framework.Platform;

using var host = new GameHost(new HostOptions { WindowTitle = "MyGame" });
using var session = new DevToolsSession(host);
await using var mcpServer = new DevToolsMcpServer(
    session,
    new DevToolsMcpServerOptions
    {
        Port = 0, // binds an ephemeral port on 127.0.0.1
        EndpointPath = "/mcp",
    });

mcpServer.Start();
Console.WriteLine($"MCP listening at {mcpServer.EndpointUri}");
```

## Documentation & Links

- [Documentation Portal](https://learn.kajar.dev/framework/)
- [API Reference](https://learn.kajar.dev/framework/api/)
- [Source Repository](https://github.com/KAJARLABORATORIES/libframework)
