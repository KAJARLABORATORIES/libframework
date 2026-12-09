using System.Diagnostics.CodeAnalysis;

namespace kajarlabs.Framework.Testing;

/// <summary>
/// Runner-agnostic assertion helpers for use inside <see cref="TestScene"/> steps without coupling to xUnit.
/// </summary>
public static class TestAssert
{
    /// <summary>
    /// Verifies that <paramref name="condition"/> is <see langword="true"/>.
    /// </summary>
    public static void True([DoesNotReturnIf(false)] bool condition, string? message = null)
    {
        if (!condition)
            throw new TestAssertionException(message ?? "Expected condition to be true, but was false.");
    }

    /// <summary>
    /// Verifies that <paramref name="condition"/> is <see langword="false"/>.
    /// </summary>
    public static void False([DoesNotReturnIf(true)] bool condition, string? message = null)
    {
        if (condition)
            throw new TestAssertionException(message ?? "Expected condition to be false, but was true.");
    }

    /// <summary>
    /// Verifies that <paramref name="expected"/> and <paramref name="actual"/> are equal using
    /// <see cref="EqualityComparer{T}.Default"/>.
    /// </summary>
    public static void Equal<T>(T expected, T actual, string? message = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new TestAssertionException(message ?? $"Expected '{expected}', but got '{actual}'.");
    }

    /// <summary>
    /// Verifies that <paramref name="notExpected"/> and <paramref name="actual"/> are not equal using
    /// <see cref="EqualityComparer{T}.Default"/>.
    /// </summary>
    public static void NotEqual<T>(T notExpected, T actual, string? message = null)
    {
        if (EqualityComparer<T>.Default.Equals(notExpected, actual))
            throw new TestAssertionException(message ?? $"Expected value not equal to '{notExpected}'.");
    }

    /// <summary>
    /// Verifies that <paramref name="value"/> is <see langword="null"/>.
    /// </summary>
    public static void Null(object? value, string? message = null)
    {
        if (value is not null)
            throw new TestAssertionException(message ?? $"Expected null, but got '{value}'.");
    }

    /// <summary>
    /// Verifies that <paramref name="value"/> is not <see langword="null"/>.
    /// </summary>
    public static void NotNull([NotNull] object? value, string? message = null)
    {
        if (value is null)
            throw new TestAssertionException(message ?? "Expected a non-null value, but got null.");
    }

    /// <summary>
    /// Verifies that <paramref name="expected"/> and <paramref name="actual"/> refer to the exact same object instance.
    /// </summary>
    public static void Same(object? expected, object? actual, string? message = null)
    {
        if (!ReferenceEquals(expected, actual))
            throw new TestAssertionException(message ?? "Expected both references to point to the same object instance.");
    }

    /// <summary>
    /// Verifies that <paramref name="notExpected"/> and <paramref name="actual"/> do not refer to the same object instance.
    /// </summary>
    public static void NotSame(object? notExpected, object? actual, string? message = null)
    {
        if (ReferenceEquals(notExpected, actual))
            throw new TestAssertionException(message ?? "Expected references not to point to the same object instance.");
    }

    /// <summary>
    /// Verifies that <paramref name="action"/> throws an exception of type <typeparamref name="TException"/>
    /// (or a derived type) and returns the thrown exception.
    /// </summary>
    public static TException Throws<TException>(Action action, string? message = null)
        where TException : Exception
    {
        ArgumentNullException.ThrowIfNull(action);

        try
        {
            action();
        }
        catch (TException expected)
        {
            return expected;
        }
        catch (Exception ex)
        {
            throw new TestAssertionException(
                message ?? $"Expected exception of type '{typeof(TException).Name}', but '{ex.GetType().Name}' was thrown.",
                ex);
        }

        throw new TestAssertionException(
            message ?? $"Expected exception of type '{typeof(TException).Name}', but no exception was thrown.");
    }

    /// <summary>
    /// Unconditionally fails with the specified <paramref name="message"/>.
    /// </summary>
    [DoesNotReturn]
    public static void Fail(string message)
        => throw new TestAssertionException(string.IsNullOrWhiteSpace(message) ? "Assertion failed." : message);
}
