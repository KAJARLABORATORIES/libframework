namespace kajarlabs.Framework.UI.Screens;

/// <summary>
/// Contract for a navigable screen managed by a <see cref="ScreenStack"/>.
/// </summary>
public interface IScreen
{
    /// <summary>
    /// Gets or sets a value indicating whether this screen can currently be pushed onto a <see cref="ScreenStack"/>.
    /// </summary>
    bool ValidForPush { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this screen can be resumed when child screens above it exit.
    /// When <see langword="false"/>, the screen is skipped and exited automatically.
    /// </summary>
    bool ValidForResume { get; set; }

    /// <summary>
    /// Invoked when this screen enters as the active screen of a <see cref="ScreenStack"/>.
    /// </summary>
    /// <param name="e">Transition details identifying the source and destination screens.</param>
    void OnEntering(ScreenTransitionEvent e);

    /// <summary>
    /// Invoked when another screen is pushed on top of this screen.
    /// </summary>
    /// <param name="e">Transition details identifying the source and destination screens.</param>
    void OnSuspending(ScreenTransitionEvent e);

    /// <summary>
    /// Invoked when this screen becomes active again after child screens above it exit.
    /// </summary>
    /// <param name="e">Transition details identifying the source and destination screens.</param>
    void OnResuming(ScreenTransitionEvent e);

    /// <summary>
    /// Invoked when this screen is about to exit the <see cref="ScreenStack"/>.
    /// </summary>
    /// <param name="e">Transition details identifying the exiting screen and destination screen.</param>
    /// <returns><see langword="true"/> to veto/cancel the exit; <see langword="false"/> to allow exiting.</returns>
    bool OnExiting(ScreenTransitionEvent e);
}
