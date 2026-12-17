using kajarlabs.Framework.DevTools.Snapshots;
using kajarlabs.Framework.Input;

namespace kajarlabs.Framework.DevTools.UI;

/// <summary>
/// Screen edge or corner anchor position for the collapsed DevTools floating pill.
/// </summary>
public enum DevToolsPillPosition
{
    /// <summary>Anchored to the bottom center of the viewport.</summary>
    BottomCenter = 0,

    /// <summary>Anchored to the bottom-left corner of the viewport.</summary>
    BottomLeft = 1,

    /// <summary>Anchored to the bottom-right corner of the viewport.</summary>
    BottomRight = 2,

    /// <summary>Anchored to the top-left corner of the viewport.</summary>
    TopLeft = 3,

    /// <summary>Anchored to the top center of the viewport.</summary>
    TopCenter = 4,

    /// <summary>Anchored to the top-right corner of the viewport.</summary>
    TopRight = 5,
}

/// <summary>
/// Built-in tabs hosted inside the unified <see cref="DevToolsOverlay"/> drawer.
/// </summary>
public enum DevToolsTab
{
    /// <summary>Host thread timings, renderer draw calls/quads, memory/GC, and 60-frame history.</summary>
    Stats = 0,

    /// <summary>Live circular log viewer with level and text filtering.</summary>
    Logs = 1,

    /// <summary>Scene graph tree, Drawable property inspector, highlight, and Pick mode.</summary>
    Scene = 2,

    /// <summary>AudioManager device telemetry and live AudioMixer bus volume/mute controls.</summary>
    Audio = 3,

    /// <summary>Live MCP server status and tool invocation history.</summary>
    Mcp = 4,
}

/// <summary>
/// Configuration options for <see cref="DevToolsOverlay"/>.
/// </summary>
public sealed class DevToolsOverlayOptions
{
    /// <summary>
    /// Default idle opacity applied to the floating pill when not hovered and <see cref="EnablePillAutoFade"/> is enabled.
    /// </summary>
    public const float DEFAULT_IDLE_PILL_OPACITY = 0.4f;

    /// <summary>
    /// Default refresh interval in milliseconds for telemetry text updates.
    /// </summary>
    public const double DEFAULT_REFRESH_INTERVAL_MS = 250.0;

    /// <summary>
    /// Gets the initial screen anchor position of the floating pill.
    /// </summary>
    public DevToolsPillPosition PillPosition { get; init; } = DevToolsPillPosition.BottomCenter;

    /// <summary>
    /// Gets a value indicating whether the floating pill lowers its opacity when not hovered.
    /// </summary>
    public bool EnablePillAutoFade { get; init; } = true;

    /// <summary>
    /// Gets the opacity applied to the floating pill while idle (clamped to <c>[0.1, 1.0]</c>).
    /// </summary>
    public float IdlePillOpacity { get; init; } = DEFAULT_IDLE_PILL_OPACITY;

    /// <summary>
    /// Gets the hotkey used to expand or collapse the unified DevTools drawer.
    /// </summary>
    public Key ToggleDrawerKey { get; init; } = Key.F12;

    /// <summary>
    /// Gets the hotkey used with <see cref="KeyModifiers.Shift"/> to hide or show the floating pill completely.
    /// </summary>
    public Key TogglePillKey { get; init; } = Key.F12;

    /// <summary>
    /// Gets a value indicating whether the unified drawer starts expanded.
    /// </summary>
    public bool StartOpen { get; init; }

    /// <summary>
    /// Gets a value indicating whether the floating pill starts hidden.
    /// </summary>
    public bool StartPillHidden { get; init; }

    /// <summary>
    /// Gets the initial active tab when the drawer opens.
    /// </summary>
    public DevToolsTab InitialTab { get; init; } = DevToolsTab.Stats;

    /// <summary>
    /// Gets the telemetry refresh interval in milliseconds.
    /// </summary>
    public double RefreshIntervalMs { get; init; } = DEFAULT_REFRESH_INTERVAL_MS;

    /// <summary>
    /// Gets an optional live <see cref="IDevToolsMcpActivityFeed"/> to display MCP connection status and tool history.
    /// </summary>
    public IDevToolsMcpActivityFeed? McpActivityFeed { get; init; }

    internal void Validate()
    {
        if (!float.IsFinite(IdlePillOpacity) || IdlePillOpacity < 0.05f || IdlePillOpacity > 1.0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(IdlePillOpacity),
                IdlePillOpacity,
                "IdlePillOpacity must be a finite value in [0.05, 1.0].");
        }

        if (!double.IsFinite(RefreshIntervalMs) || RefreshIntervalMs <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RefreshIntervalMs),
                RefreshIntervalMs,
                "RefreshIntervalMs must be a positive finite number.");
        }
    }
}
