namespace kajarlabs.Framework.Testing.Browser;

/// <summary>
/// Configuration options for <see cref="TestBrowserGame"/>.
/// </summary>
public sealed class TestBrowserOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether selecting a scene automatically starts running its steps.
    /// Defaults to <see langword="true"/>.
    /// </summary>
    public bool AutoRunOnSelect { get; set; } = true;

    /// <summary>
    /// Gets or sets an optional scene name or <c>Group/Name</c> to select automatically when the browser loads.
    /// When <see langword="null"/>, the first registered scene (if any) is selected.
    /// </summary>
    public string? InitialSceneName { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the viewport starts with the higher-contrast backdrop enabled.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool UseContrastBackdrop { get; set; }

    /// <summary>
    /// Gets or sets an optional elapsed duration after which <see cref="TestBrowserGame"/> requests host exit
    /// (useful for automated verification runs).
    /// </summary>
    public TimeSpan? AutoExitAfter { get; set; }
}
