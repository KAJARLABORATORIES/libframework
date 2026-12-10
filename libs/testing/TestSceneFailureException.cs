namespace kajarlabs.Framework.Testing;

/// <summary>
/// Exception thrown by <see cref="HeadlessTestSceneRunner"/> and <see cref="HeadlessTestHost"/>
/// when a <see cref="TestScene"/> fails an assertion, times out, or throws an unhandled exception.
/// </summary>
public sealed class TestSceneFailureException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TestSceneFailureException"/> class from <paramref name="result"/>.
    /// </summary>
    /// <param name="result">The run result describing the failure.</param>
    public TestSceneFailureException(TestSceneRunResult result)
        : base(
            (result ?? throw new ArgumentNullException(nameof(result))).FormatDiagnosticMessage(),
            result.FailureException)
    {
        Result = result;
    }

    /// <summary>
    /// Gets the structured run result for the failed <see cref="TestScene"/> execution.
    /// </summary>
    public TestSceneRunResult Result { get; }
}
