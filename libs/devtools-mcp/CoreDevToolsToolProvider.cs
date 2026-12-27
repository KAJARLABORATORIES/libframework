using System.Numerics;
using System.Text.Json;
using kajarlabs.Framework.Input;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.DevTools.Mcp;

internal sealed class CoreDevToolsToolProvider(DevToolsSession session) : IDevToolsMcpToolProvider
{
    private readonly DevToolsSession session = session ?? throw new ArgumentNullException(nameof(session));

    public IReadOnlyList<DevToolsMcpTool> GetTools()
        =>
        [
            new DevToolsMcpTool(
                name: "get_scene_tree",
                description: "Captures an immutable snapshot of the active Drawable scene graph rooted at Game.Root.",
                inputSchemaJson: """
                {
                  "type": "object",
                  "properties": {
                    "maxDepth": { "type": "integer", "minimum": 0, "default": 16, "description": "Maximum tree depth to traverse." },
                    "maxNodes": { "type": "integer", "minimum": 1, "default": 500, "description": "Maximum number of nodes to include." },
                    "includeHidden": { "type": "boolean", "default": true, "description": "Whether to include drawables where isPresent is false." }
                  }
                }
                """,
                handler: handleGetSceneTreeAsync,
                readOnly: true),
            new DevToolsMcpTool(
                name: "find_drawables",
                description: "Searches the active scene graph for drawables matching optional type name, text, and visibility filters.",
                inputSchemaJson: """
                {
                  "type": "object",
                  "properties": {
                    "typeNameContains": { "type": "string", "description": "Case-insensitive substring matched against Drawable type names." },
                    "textContains": { "type": "string", "description": "Case-insensitive substring matched against SpriteText.Text." },
                    "onlyPresent": { "type": "boolean", "default": false, "description": "When true, only returns drawables where isPresent is true." },
                    "maxResults": { "type": "integer", "minimum": 1, "default": 100, "description": "Maximum number of matching drawables to return." }
                  }
                }
                """,
                handler: handleFindDrawablesAsync,
                readOnly: true),
            new DevToolsMcpTool(
                name: "inspect_drawable",
                description: "Returns detailed layout, transform, focus, and child properties for a single Drawable by its runtime ID.",
                inputSchemaJson: """
                {
                  "type": "object",
                  "properties": {
                    "drawableId": { "type": "integer", "minimum": 1, "description": "Runtime Drawable ID from get_scene_tree or find_drawables." }
                  },
                  "required": ["drawableId"]
                }
                """,
                handler: handleInspectDrawableAsync,
                readOnly: true),
            new DevToolsMcpTool(
                name: "capture_screenshot",
                description: "Captures the next rendered frame as a PNG image. Returns an MCP image/png content block when GPU readback is available.",
                inputSchemaJson: """
                {
                  "type": "object",
                  "properties": {}
                }
                """,
                handler: handleCaptureScreenshotAsync,
                readOnly: true),
            new DevToolsMcpTool(
                name: "get_logs",
                description: "Queries recent log entries from the host's RingBufferLogSink with optional level, category, and sequence filters.",
                inputSchemaJson: """
                {
                  "type": "object",
                  "properties": {
                    "minLevel": { "type": "string", "enum": ["Trace", "Debug", "Information", "Warning", "Error", "Critical"], "description": "Minimum log level." },
                    "categoryContains": { "type": "string", "description": "Case-insensitive substring matched against logger category." },
                    "afterSequenceId": { "type": "integer", "minimum": 0, "description": "Only return entries with sequenceId greater than this value." },
                    "maxCount": { "type": "integer", "minimum": 1, "default": 200, "description": "Maximum number of entries to return." }
                  }
                }
                """,
                handler: handleGetLogsAsync,
                readOnly: true),
            new DevToolsMcpTool(
                name: "get_frame_stats",
                description: "Returns current host thread timings (Input, Audio, Update, Draw), renderer draw call/quad counters, and GC memory stats.",
                inputSchemaJson: """
                {
                  "type": "object",
                  "properties": {}
                }
                """,
                handler: handleGetFrameStatsAsync,
                readOnly: true),
            new DevToolsMcpTool(
                name: "get_audio_state",
                description: "Returns AudioManager device info, active track/sample counts, and all AudioMixer buses with effective volume/balance/frequency.",
                inputSchemaJson: """
                {
                  "type": "object",
                  "properties": {}
                }
                """,
                handler: handleGetAudioStateAsync,
                readOnly: true),
            new DevToolsMcpTool(
                name: "send_input",
                description: "Injects a synthetic mouse, keyboard, or text input event into the running GameHost.",
                inputSchemaJson: """
                {
                  "type": "object",
                  "properties": {
                    "action": {
                      "type": "string",
                      "enum": ["mouse_move", "mouse_down", "mouse_up", "mouse_click", "mouse_scroll", "key_down", "key_up", "text_input"],
                      "description": "Type of synthetic input event to dispatch."
                    },
                    "x": { "type": "number", "description": "Viewport X coordinate for pointer actions." },
                    "y": { "type": "number", "description": "Viewport Y coordinate for pointer actions." },
                    "deltaX": { "type": "number", "description": "Scroll or motion X delta." },
                    "deltaY": { "type": "number", "description": "Scroll or motion Y delta." },
                    "button": { "type": "string", "default": "Left", "description": "MouseButton name (Left, Right, Middle, Button1, Button2)." },
                    "key": { "type": "string", "description": "Key enum name for key_down/key_up." },
                    "text": { "type": "string", "description": "UTF-8 text string for text_input." }
                  },
                  "required": ["action"]
                }
                """,
                handler: handleSendInputAsync,
                readOnly: false),
        ];

    private async Task<DevToolsMcpToolResult> handleGetSceneTreeAsync(JsonElement? args, CancellationToken ct)
    {
        var maxDepth = getOptionalInt(args, "maxDepth", 16);
        var maxNodes = getOptionalInt(args, "maxNodes", 500);
        var includeHidden = getOptionalBool(args, "includeHidden", true);

        if (maxDepth < 0)
            return DevToolsMcpToolResult.Error("maxDepth must be >= 0.");

        if (maxNodes <= 0)
            return DevToolsMcpToolResult.Error("maxNodes must be > 0.");

        var snapshot = await session.GetSceneTreeAsync(maxDepth, maxNodes, includeHidden, ct).ConfigureAwait(false);
        if (snapshot is null)
            return DevToolsMcpToolResult.Error("No active Game is currently running on GameHost.");

        return DevToolsMcpToolResult.FromText(
            JsonSerializer.Serialize(snapshot, DevToolsMcpJsonContext.Default.SceneGraphSnapshot));
    }

    private async Task<DevToolsMcpToolResult> handleFindDrawablesAsync(JsonElement? args, CancellationToken ct)
    {
        var typeNameContains = getOptionalString(args, "typeNameContains");
        var textContains = getOptionalString(args, "textContains");
        var onlyPresent = getOptionalBool(args, "onlyPresent", false);
        var maxResults = getOptionalInt(args, "maxResults", 100);

        if (maxResults <= 0)
            return DevToolsMcpToolResult.Error("maxResults must be > 0.");

        var matches = await session.FindDrawablesAsync(typeNameContains, textContains, onlyPresent, maxResults, ct)
            .ConfigureAwait(false);

        return DevToolsMcpToolResult.FromText(
            JsonSerializer.Serialize(matches, DevToolsMcpJsonContext.Default.IReadOnlyListDrawableMatchSnapshot));
    }

    private async Task<DevToolsMcpToolResult> handleInspectDrawableAsync(JsonElement? args, CancellationToken ct)
    {
        if (!tryGetLong(args, "drawableId", out var drawableId) || drawableId <= 0)
            return DevToolsMcpToolResult.Error("Required parameter 'drawableId' must be a positive integer.");

        var detail = await session.InspectDrawableAsync(drawableId, ct).ConfigureAwait(false);
        if (detail is null)
            return DevToolsMcpToolResult.Error($"Drawable with ID {drawableId} was not found in the active scene graph.");

        return DevToolsMcpToolResult.FromText(
            JsonSerializer.Serialize(detail, DevToolsMcpJsonContext.Default.DrawableDetailSnapshot));
    }

    private async Task<DevToolsMcpToolResult> handleCaptureScreenshotAsync(JsonElement? _, CancellationToken ct)
    {
        var pngBytes = await session.CaptureScreenshotPngAsync(ct).ConfigureAwait(false);
        if (pngBytes is null)
        {
            return DevToolsMcpToolResult.Error(
                "Frame capture is unavailable (the host is not running, the window is minimized, or the active renderer is headless/NullRenderer).");
        }

        return DevToolsMcpToolResult.FromImage(pngBytes, "image/png");
    }

    private Task<DevToolsMcpToolResult> handleGetLogsAsync(JsonElement? args, CancellationToken _)
    {
        LogLevel? minLevel = null;
        var minLevelStr = getOptionalString(args, "minLevel");

        if (!string.IsNullOrWhiteSpace(minLevelStr))
        {
            if (!Enum.TryParse<LogLevel>(minLevelStr, ignoreCase: true, out var parsedLevel))
                return Task.FromResult(DevToolsMcpToolResult.Error($"Invalid minLevel '{minLevelStr}'."));

            minLevel = parsedLevel;
        }

        var categoryContains = getOptionalString(args, "categoryContains");
        long? afterSequenceId = tryGetLong(args, "afterSequenceId", out var seq) ? seq : null;
        var maxCount = getOptionalInt(args, "maxCount", 200);

        if (maxCount <= 0)
            return Task.FromResult(DevToolsMcpToolResult.Error("maxCount must be > 0."));

        var snapshot = session.GetLogs(minLevel, categoryContains, afterSequenceId, maxCount);
        return Task.FromResult(DevToolsMcpToolResult.FromText(
            JsonSerializer.Serialize(snapshot, DevToolsMcpJsonContext.Default.LogSnapshot)));
    }

    private Task<DevToolsMcpToolResult> handleGetFrameStatsAsync(JsonElement? _, CancellationToken __)
    {
        var stats = session.GetFrameStats();
        return Task.FromResult(DevToolsMcpToolResult.FromText(
            JsonSerializer.Serialize(stats, DevToolsMcpJsonContext.Default.FrameStatsSnapshot)));
    }

    private Task<DevToolsMcpToolResult> handleGetAudioStateAsync(JsonElement? _, CancellationToken __)
    {
        var audio = session.GetAudioState();
        return Task.FromResult(DevToolsMcpToolResult.FromText(
            JsonSerializer.Serialize(audio, DevToolsMcpJsonContext.Default.AudioStateSnapshot)));
    }

    private Task<DevToolsMcpToolResult> handleSendInputAsync(JsonElement? args, CancellationToken _)
    {
        var action = getOptionalString(args, "action");
        if (string.IsNullOrWhiteSpace(action))
            return Task.FromResult(DevToolsMcpToolResult.Error("Required parameter 'action' is missing."));

        switch (action.ToLowerInvariant())
        {
            case "mouse_move":
            {
                if (!tryGetPosition(args, out var pos))
                    return Task.FromResult(DevToolsMcpToolResult.Error("mouse_move requires numeric 'x' and 'y'."));

                var delta = new Vector2(getOptionalFloat(args, "deltaX", 0f), getOptionalFloat(args, "deltaY", 0f));
                session.SendMouseMove(pos, delta);
                break;
            }

            case "mouse_down":
            case "mouse_up":
            {
                if (!tryGetMouseButton(args, out var button))
                    return Task.FromResult(DevToolsMcpToolResult.Error("Invalid 'button' value."));

                Vector2? pos = tryGetPosition(args, out var p) ? p : null;
                session.SendMouseButton(button, isDown: action.Equals("mouse_down", StringComparison.OrdinalIgnoreCase), pos);
                break;
            }

            case "mouse_click":
            {
                if (!tryGetPosition(args, out var pos))
                    return Task.FromResult(DevToolsMcpToolResult.Error("mouse_click requires numeric 'x' and 'y'."));

                if (!tryGetMouseButton(args, out var button))
                    return Task.FromResult(DevToolsMcpToolResult.Error("Invalid 'button' value."));

                session.SendMouseClick(pos, button);
                break;
            }

            case "mouse_scroll":
            {
                var scrollDelta = new Vector2(getOptionalFloat(args, "deltaX", 0f), getOptionalFloat(args, "deltaY", 0f));
                Vector2? pos = tryGetPosition(args, out var p) ? p : null;
                session.SendMouseScroll(scrollDelta, pos);
                break;
            }

            case "key_down":
            case "key_up":
            {
                var keyStr = getOptionalString(args, "key");
                if (string.IsNullOrWhiteSpace(keyStr) || !Enum.TryParse<Key>(keyStr, ignoreCase: true, out var key))
                    return Task.FromResult(DevToolsMcpToolResult.Error($"Invalid or missing 'key' value '{keyStr}'."));

                session.SendKey(key, isDown: action.Equals("key_down", StringComparison.OrdinalIgnoreCase));
                break;
            }

            case "text_input":
            {
                var text = getOptionalString(args, "text");
                if (string.IsNullOrEmpty(text))
                    return Task.FromResult(DevToolsMcpToolResult.Error("text_input requires non-empty 'text'."));

                session.SendTextInput(text);
                break;
            }

            default:
                return Task.FromResult(DevToolsMcpToolResult.Error($"Unsupported input action '{action}'."));
        }

        var result = new InputDispatchResult(action, Accepted: true);
        return Task.FromResult(DevToolsMcpToolResult.FromText(
            JsonSerializer.Serialize(result, DevToolsMcpJsonContext.Default.InputDispatchResult)));
    }

    private static int getOptionalInt(JsonElement? args, string propertyName, int defaultValue)
        => args is { ValueKind: JsonValueKind.Object } obj
            && obj.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind == JsonValueKind.Number
            && prop.TryGetInt32(out var value)
                ? value
                : defaultValue;

    private static bool tryGetLong(JsonElement? args, string propertyName, out long value)
    {
        if (args is { ValueKind: JsonValueKind.Object } obj
            && obj.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind == JsonValueKind.Number
            && prop.TryGetInt64(out value))
        {
            return true;
        }

        value = 0;
        return false;
    }

    private static float getOptionalFloat(JsonElement? args, string propertyName, float defaultValue)
        => args is { ValueKind: JsonValueKind.Object } obj
            && obj.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind == JsonValueKind.Number
            && prop.TryGetSingle(out var value)
                ? value
                : defaultValue;

    private static bool getOptionalBool(JsonElement? args, string propertyName, bool defaultValue)
        => args is { ValueKind: JsonValueKind.Object } obj
            && obj.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? prop.GetBoolean()
                : defaultValue;

    private static string? getOptionalString(JsonElement? args, string propertyName)
        => args is { ValueKind: JsonValueKind.Object } obj
            && obj.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind == JsonValueKind.String
                ? prop.GetString()
                : null;

    private static bool tryGetPosition(JsonElement? args, out Vector2 position)
    {
        if (args is { ValueKind: JsonValueKind.Object } obj
            && obj.TryGetProperty("x", out var xProp)
            && obj.TryGetProperty("y", out var yProp)
            && xProp.ValueKind == JsonValueKind.Number
            && yProp.ValueKind == JsonValueKind.Number
            && xProp.TryGetSingle(out var x)
            && yProp.TryGetSingle(out var y))
        {
            position = new Vector2(x, y);
            return true;
        }

        position = Vector2.Zero;
        return false;
    }

    private static bool tryGetMouseButton(JsonElement? args, out MouseButton button)
    {
        var buttonStr = getOptionalString(args, "button");
        if (string.IsNullOrWhiteSpace(buttonStr))
        {
            button = MouseButton.Left;
            return true;
        }

        return Enum.TryParse(buttonStr, ignoreCase: true, out button);
    }
}
