namespace kajarlabs.Framework.Testing.Browser;

/// <summary>
/// Keyboard shortcut actions supported by <see cref="TestBrowserGame"/>.
/// </summary>
public enum TestBrowserAction
{
    /// <summary>
    /// Focuses the sidebar scene search <see cref="UI.TextBox"/>.
    /// </summary>
    FocusSearch,

    /// <summary>
    /// Runs all remaining steps in the active <see cref="TestScene"/>.
    /// </summary>
    RunAll,

    /// <summary>
    /// Advances execution through the next pending step in the active <see cref="TestScene"/>.
    /// </summary>
    StepNext,

    /// <summary>
    /// Recreates and resets the active <see cref="TestScene"/>.
    /// </summary>
    ResetScene,

    /// <summary>
    /// Toggles pause/resume state on the active <see cref="TestScene.SceneClock"/>.
    /// </summary>
    ToggleClockPlayPause,
}
