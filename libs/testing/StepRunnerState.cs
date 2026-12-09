namespace kajarlabs.Framework.Testing;

/// <summary>
/// Overall execution state of a <see cref="TestStepRunner"/>.
/// </summary>
public enum StepRunnerState
{
    /// <summary>
    /// No steps have started executing yet, or the runner was reset.
    /// </summary>
    Idle,

    /// <summary>
    /// The runner is actively executing steps frame by frame.
    /// </summary>
    Running,

    /// <summary>
    /// Execution paused after completing a single step or reaching a target step index.
    /// </summary>
    Paused,

    /// <summary>
    /// All main steps and teardown steps completed without failure.
    /// </summary>
    Completed,

    /// <summary>
    /// A step or teardown step failed or timed out.
    /// </summary>
    Failed,
}
