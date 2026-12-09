namespace kajarlabs.Framework.Testing;

/// <summary>
/// Exception thrown when an assertion or wait condition in a runner-agnostic <see cref="TestScene"/> fails.
/// </summary>
public sealed class TestAssertionException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TestAssertionException"/> class.
    /// </summary>
    public TestAssertionException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TestAssertionException"/> class with a specified error message.
    /// </summary>
    /// <param name="message">The message that describes the assertion failure.</param>
    public TestAssertionException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TestAssertionException"/> class with a specified error message
    /// and a reference to the inner exception that is the cause of this exception.
    /// </summary>
    /// <param name="message">The message that describes the assertion failure.</param>
    /// <param name="innerException">The exception that caused the failure.</param>
    public TestAssertionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
