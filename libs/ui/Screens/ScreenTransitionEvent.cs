namespace kajarlabs.Framework.UI.Screens;

/// <summary>
/// Describes a screen lifecycle transition between <see cref="Source"/> and <see cref="Destination"/>.
/// </summary>
public readonly struct ScreenTransitionEvent : IEquatable<ScreenTransitionEvent>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ScreenTransitionEvent"/> struct.
    /// </summary>
    /// <param name="source">The screen being suspended or exited, or <see langword="null"/> when pushing onto an empty stack.</param>
    /// <param name="destination">The screen being entered or resumed, or <see langword="null"/> when exiting the last screen.</param>
    public ScreenTransitionEvent(IScreen? source, IScreen? destination)
    {
        Source = source;
        Destination = destination;
    }

    /// <summary>
    /// Gets the screen being suspended or exited, or <see langword="null"/> when none.
    /// </summary>
    public IScreen? Source { get; }

    /// <summary>
    /// Gets the screen being entered or resumed, or <see langword="null"/> when exiting to an empty stack.
    /// </summary>
    public IScreen? Destination { get; }

    /// <inheritdoc />
    public bool Equals(ScreenTransitionEvent other)
        => ReferenceEquals(Source, other.Source) && ReferenceEquals(Destination, other.Destination);

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => obj is ScreenTransitionEvent other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(Source, Destination);

    /// <summary>
    /// Compares two <see cref="ScreenTransitionEvent"/> instances for equality.
    /// </summary>
    public static bool operator ==(ScreenTransitionEvent left, ScreenTransitionEvent right)
        => left.Equals(right);

    /// <summary>
    /// Compares two <see cref="ScreenTransitionEvent"/> instances for inequality.
    /// </summary>
    public static bool operator !=(ScreenTransitionEvent left, ScreenTransitionEvent right)
        => !left.Equals(right);
}
