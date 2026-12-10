using System.Globalization;
using System.Text;

namespace kajarlabs.Framework.Testing;

/// <summary>
/// Captures the outcome, step progress, timing metrics, and failure diagnostics of a headless <see cref="TestScene"/> run.
/// </summary>
public sealed class TestSceneRunResult
{
    /// <summary>
    /// Gets the display name or type name of the executed scene.
    /// </summary>
    public required string SceneName { get; init; }

    /// <summary>
    /// Gets a value indicating whether all steps and teardown steps succeeded without timeout or unhandled exceptions.
    /// </summary>
    public required bool Succeeded { get; init; }

    /// <summary>
    /// Gets the final <see cref="StepRunnerState"/> observed when execution finished.
    /// </summary>
    public required StepRunnerState FinalState { get; init; }

    /// <summary>
    /// Gets the total number of primary steps registered by the scene.
    /// </summary>
    public required int TotalSteps { get; init; }

    /// <summary>
    /// Gets the number of primary steps that completed with <see cref="StepStatus.Passed"/>.
    /// </summary>
    public required int PassedSteps { get; init; }

    /// <summary>
    /// Gets the total number of teardown steps registered by the scene.
    /// </summary>
    public required int TearDownStepsTotal { get; init; }

    /// <summary>
    /// Gets the number of teardown steps that completed with <see cref="StepStatus.Passed"/>.
    /// </summary>
    public required int TearDownStepsPassed { get; init; }

    /// <summary>
    /// Gets the zero-based index of the failed step, or <c>-1</c> if failure occurred outside a step.
    /// </summary>
    public int FailedStepIndex { get; init; } = -1;

    /// <summary>
    /// Gets the description of the failed step, if any.
    /// </summary>
    public string? FailedStepDescription { get; init; }

    /// <summary>
    /// Gets the number of update frames executed during the scene run.
    /// </summary>
    public required int ElapsedFrames { get; init; }

    /// <summary>
    /// Gets the final <see cref="TestSceneClock.CurrentTime"/> in milliseconds.
    /// </summary>
    public required double SceneClockTimeMs { get; init; }

    /// <summary>
    /// Gets the elapsed wall-clock duration of the run.
    /// </summary>
    public required TimeSpan WallTime { get; init; }

    /// <summary>
    /// Gets the primary exception responsible for a failed run, if any.
    /// </summary>
    public Exception? FailureException { get; init; }

    /// <summary>
    /// Gets any secondary exception thrown during teardown execution.
    /// </summary>
    public Exception? TearDownException { get; init; }

    /// <summary>
    /// Formats a detailed, runner-agnostic diagnostic summary suitable for test failure output.
    /// </summary>
    public string FormatDiagnosticMessage()
    {
        if (Succeeded)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"TestScene '{SceneName}' passed ({PassedSteps}/{TotalSteps} steps in {ElapsedFrames} frames, {SceneClockTimeMs:F1}ms scene time, {WallTime.TotalMilliseconds:F1}ms wall time).");
        }

        var builder = new StringBuilder();
        builder.Append(CultureInfo.InvariantCulture, $"TestScene '{SceneName}' failed.");

        if (FailedStepDescription is not null)
        {
            builder.AppendLine();
            builder.Append(CultureInfo.InvariantCulture, $"Failed step #{FailedStepIndex + 1}: \"{FailedStepDescription}\"");
        }

        if (FailureException is not null)
        {
            builder.AppendLine();
            builder.Append(CultureInfo.InvariantCulture, $"Cause: {FailureException.GetType().Name}: {FailureException.Message}");
        }

        builder.AppendLine();
        builder.Append(
            CultureInfo.InvariantCulture,
            $"Progress: {PassedSteps}/{TotalSteps} main steps passed | Teardown: {TearDownStepsPassed}/{TearDownStepsTotal} | Frames: {ElapsedFrames} | SceneClock: {SceneClockTimeMs:F1}ms | WallTime: {WallTime.TotalMilliseconds:F1}ms");

        if (TearDownException is not null && !ReferenceEquals(TearDownException, FailureException))
        {
            builder.AppendLine();
            builder.Append(CultureInfo.InvariantCulture, $"Secondary teardown error: {TearDownException.GetType().Name}: {TearDownException.Message}");
        }

        return builder.ToString();
    }

    internal static TestSceneRunResult FromScene(
        TestScene scene,
        string sceneName,
        TimeSpan wallTime,
        Exception? overrideFailure = null,
        int? overrideFailedStepIndex = null,
        string? overrideFailedStepDescription = null)
    {
        var steps = scene.Steps;
        var mainSteps = steps.Steps;
        var tearDownSteps = steps.TearDownSteps;

        var passedMain = 0;

        for (var i = 0; i < mainSteps.Count; i++)
        {
            if (mainSteps[i].Status == StepStatus.Passed)
                passedMain++;
        }

        var passedTearDown = 0;

        for (var i = 0; i < tearDownSteps.Count; i++)
        {
            if (tearDownSteps[i].Status == StepStatus.Passed)
                passedTearDown++;
        }

        var failure = overrideFailure ?? steps.FailureException;
        var succeeded = failure is null && steps.State == StepRunnerState.Completed && steps.TearDownException is null;

        return new TestSceneRunResult
        {
            SceneName = sceneName,
            Succeeded = succeeded,
            FinalState = steps.State,
            TotalSteps = mainSteps.Count,
            PassedSteps = passedMain,
            TearDownStepsTotal = tearDownSteps.Count,
            TearDownStepsPassed = passedTearDown,
            FailedStepIndex = overrideFailedStepIndex ?? steps.FailedStepIndex,
            FailedStepDescription = overrideFailedStepDescription ?? steps.FailedStep?.Description,
            ElapsedFrames = steps.ElapsedFrames,
            SceneClockTimeMs = scene.SceneClock.CurrentTime,
            WallTime = wallTime,
            FailureException = failure,
            TearDownException = steps.TearDownException,
        };
    }

    internal static TestSceneRunResult CreateTimeout(
        TestScene scene,
        string sceneName,
        double timeoutMs,
        TimeSpan wallTime)
    {
        var runner = scene.Steps;
        var targetIndex = runner.CurrentStepIndex < 0 && runner.Steps.Count > 0
            ? 0
            : runner.CurrentStepIndex;
        var hasStep = targetIndex >= 0 && targetIndex < runner.Steps.Count;
        var currentStepDescription = hasStep ? runner.Steps[targetIndex].Description : null;
        var failedStepIndex = hasStep ? targetIndex : -1;

        var timeoutMessage = string.Create(
            CultureInfo.InvariantCulture,
            $"TestScene '{sceneName}' exceeded global scene timeout of {timeoutMs:F0}ms.");

        return FromScene(
            scene,
            sceneName,
            wallTime,
            overrideFailure: new TestAssertionException(timeoutMessage),
            overrideFailedStepIndex: failedStepIndex,
            overrideFailedStepDescription: currentStepDescription);
    }

    internal static TestSceneRunResult CreateHostFailure(
        TestScene? activeScene,
        string sceneName,
        TimeSpan wallTime,
        Exception exception)
    {
        if (activeScene is not null)
            return FromScene(activeScene, sceneName, wallTime, overrideFailure: exception);

        return new TestSceneRunResult
        {
            SceneName = sceneName,
            Succeeded = false,
            FinalState = StepRunnerState.Failed,
            TotalSteps = 0,
            PassedSteps = 0,
            TearDownStepsTotal = 0,
            TearDownStepsPassed = 0,
            ElapsedFrames = 0,
            SceneClockTimeMs = 0,
            WallTime = wallTime,
            FailureException = exception,
        };
    }
}
