using System.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI.Screens;

/// <summary>
/// A navigable <see cref="Container"/> representing a logical application or menu screen inside a <see cref="ScreenStack"/>.
/// </summary>
public class Screen : Container, IScreen
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Screen"/> class sized to fill its parent <see cref="ScreenStack"/>.
    /// </summary>
    public Screen()
    {
        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;
    }

    /// <inheritdoc />
    public virtual bool ValidForPush { get; set; } = true;

    /// <inheritdoc />
    public virtual bool ValidForResume { get; set; } = true;

    internal ScreenStack? OwningStack { get; set; }

    internal bool WasAttachedToStack { get; set; }

    /// <summary>
    /// Determines whether this screen is currently the active top screen of its <see cref="ScreenStack"/>.
    /// </summary>
    public bool IsCurrentScreen()
        => OwningStack is { } stack && ReferenceEquals(stack.CurrentScreen, this);

    /// <summary>
    /// Pushes <paramref name="screen"/> onto the owning <see cref="ScreenStack"/> as a child of this screen.
    /// </summary>
    /// <param name="screen">The screen to push.</param>
    /// <exception cref="InvalidOperationException">Thrown when this screen has not been attached to a <see cref="ScreenStack"/>.</exception>
    public void Push(IScreen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);

        if (OwningStack is not { } stack || !IsCurrentScreen())
        {
            if (!WasAttachedToStack)
                throw new InvalidOperationException("Cannot push a child screen when this screen is not attached to a ScreenStack.");

            // An async LoadComponentAsync callback can arrive after this screen exited or while animating out; discard the ready child cleanly.
            if (screen is Drawable screenDrawable && !screenDrawable.IsDisposed && screenDrawable.Parent is null && screenDrawable.LoadState == LoadState.Ready)
                screenDrawable.Dispose();

            return;
        }

        stack.Push(screen);
    }

    /// <summary>
    /// Asynchronously loads and pushes <paramref name="screen"/> onto the owning <see cref="ScreenStack"/>
    /// using this screen's dependency scope.
    /// </summary>
    /// <param name="screen">The screen to load asynchronously and push.</param>
    /// <param name="cancellationToken">Optional cancellation token to abort loading.</param>
    /// <exception cref="InvalidOperationException">Thrown when this screen has not been attached to a <see cref="ScreenStack"/>.</exception>
    public Task PushAsync(IScreen screen, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(screen);

        if (OwningStack is not { } stack || !IsCurrentScreen())
        {
            if (!WasAttachedToStack)
                throw new InvalidOperationException("Cannot push a child screen when this screen is not attached to a ScreenStack.");

            return Task.CompletedTask;
        }

        return stack.PushAsyncFrom(this, screen, cancellationToken);
    }

    /// <summary>
    /// Requests that this screen exit its owning <see cref="ScreenStack"/>.
    /// </summary>
    /// <returns><see langword="true"/> if this screen exited; <see langword="false"/> if not current or vetoed by <see cref="OnExiting"/>.</returns>
    public bool Exit()
        => OwningStack is { } stack && stack.Exit(this);

    /// <summary>
    /// Unwinds any child screens above this screen so that this screen becomes <see cref="ScreenStack.CurrentScreen"/>.
    /// </summary>
    /// <returns><see langword="true"/> if this screen is now current; <see langword="false"/> if an intermediate exit was vetoed.</returns>
    /// <exception cref="InvalidOperationException">Thrown when this screen is not attached to a <see cref="ScreenStack"/> or is not resumable.</exception>
    public bool MakeCurrent()
    {
        if (OwningStack is not { } stack)
            throw new InvalidOperationException("Cannot make a screen current when it is not attached to a ScreenStack.");

        return stack.MakeCurrent(this);
    }

    /// <inheritdoc />
    public virtual void OnEntering(ScreenTransitionEvent e)
    {
    }

    /// <inheritdoc />
    public virtual void OnSuspending(ScreenTransitionEvent e)
    {
    }

    /// <inheritdoc />
    public virtual void OnResuming(ScreenTransitionEvent e)
    {
    }

    /// <inheritdoc />
    public virtual bool OnExiting(ScreenTransitionEvent e) => false;
}
