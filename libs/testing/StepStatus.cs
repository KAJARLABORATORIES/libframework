namespace kajarlabs.Framework.Testing;

/// <summary>
/// Execution status of an individual step within a <see cref="TestScene"/>.
/// </summary>
public enum StepStatus
{
    /// <summary>
    /// The step has not started executing yet.
    /// </summary>
    Pending,

    /// <summary>
    /// The step is currently executing (for example, polling an until-condition or waiting frames).
    /// </summary>
    Running,

    /// <summary>
    /// The step completed successfully.
    /// </summary>
    Passed,

    /// <summary>
    /// The step failed an assertion, timed out, or threw an unhandled exception.
    /// </summary>
    Failed,

    /// <summary>
    /// The step was skipped because an earlier step failed.
    /// </summary>
    Skipped,
}
