using kajarlabs.Framework.Timing;

namespace kajarlabs.Framework.Testing;

/// <summary>
/// Base class for an individual step in a <see cref="TestScene"/>.
/// </summary>
public abstract class TestStep
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TestStep"/> class.
    /// </summary>
    /// <param name="description">A human-readable label describing the step.</param>
    /// <param name="kind">The step category.</param>
    protected internal TestStep(string description, TestStepKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        Description = description;
        Kind = kind;
    }

    /// <summary>
    /// Gets the human-readable description of this step.
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// Gets the category of this step.
    /// </summary>
    public TestStepKind Kind { get; }

    /// <summary>
    /// Gets the zero-based index of this step within its owning list.
    /// </summary>
    public int Index { get; internal set; }

    /// <summary>
    /// Gets the current execution status of this step.
    /// </summary>
    public StepStatus Status { get; internal set; } = StepStatus.Pending;

    /// <summary>
    /// Gets the exception recorded when this step failed, or <see langword="null"/> otherwise.
    /// </summary>
    public Exception? FailureException { get; internal set; }

    internal abstract bool ExecuteFrame(IClock sceneClock, double elapsedStepWallMs, int stepFrameCount);

    internal virtual void Reset()
    {
        Status = StepStatus.Pending;
        FailureException = null;
    }
}

internal sealed class ActionTestStep : TestStep
{
    private readonly Action action;

    public ActionTestStep(string description, Action action, TestStepKind kind = TestStepKind.Action)
        : base(description, kind)
    {
        ArgumentNullException.ThrowIfNull(action);
        this.action = action;
    }

    internal override bool ExecuteFrame(IClock sceneClock, double elapsedStepWallMs, int stepFrameCount)
    {
        action();
        return true;
    }
}

internal sealed class AssertTestStep : TestStep
{
    private readonly Func<bool>? condition;
    private readonly string? failureMessage;
    private readonly Action? assertion;

    public AssertTestStep(string description, Func<bool> condition, string? failureMessage)
        : base(description, TestStepKind.Assert)
    {
        ArgumentNullException.ThrowIfNull(condition);
        this.condition = condition;
        this.failureMessage = failureMessage;
    }

    public AssertTestStep(string description, Action assertion)
        : base(description, TestStepKind.Assert)
    {
        ArgumentNullException.ThrowIfNull(assertion);
        this.assertion = assertion;
    }

    internal override bool ExecuteFrame(IClock sceneClock, double elapsedStepWallMs, int stepFrameCount)
    {
        if (assertion is not null)
        {
            assertion();
            return true;
        }

        if (!condition!())
            throw new TestAssertionException(failureMessage ?? $"Assertion failed: {Description}");

        return true;
    }
}

internal sealed class UntilTestStep : TestStep
{
    public const double DEFAULT_TIMEOUT_MS = 10_000.0;

    private readonly Func<bool> condition;
    private readonly double? timeoutMs;
    private readonly int? maxFrames;

    public UntilTestStep(string description, Func<bool> condition, double? timeoutMs, int? maxFrames)
        : base(description, TestStepKind.Until)
    {
        ArgumentNullException.ThrowIfNull(condition);

        if (timeoutMs is { } tm && (!double.IsFinite(tm) || tm <= 0))
            throw new ArgumentOutOfRangeException(nameof(timeoutMs), tm, "Timeout must be a finite positive duration in milliseconds.");

        if (maxFrames is { } mf && mf < 1)
            throw new ArgumentOutOfRangeException(nameof(maxFrames), mf, "Max frames must be at least 1.");

        this.condition = condition;
        this.timeoutMs = timeoutMs is null && maxFrames is null ? DEFAULT_TIMEOUT_MS : timeoutMs;
        this.maxFrames = maxFrames;
    }

    internal override bool ExecuteFrame(IClock sceneClock, double elapsedStepWallMs, int stepFrameCount)
    {
        if (condition())
            return true;

        if (maxFrames is { } mf && stepFrameCount >= mf)
            throw new TestAssertionException($"Timed out waiting for '{Description}' after {stepFrameCount} frames.");

        if (timeoutMs is { } tm && elapsedStepWallMs >= tm)
            throw new TestAssertionException($"Timed out waiting for '{Description}' after {elapsedStepWallMs:F1}ms ({stepFrameCount} frames).");

        return false;
    }
}

internal sealed class WaitFramesTestStep : TestStep
{
    private readonly int frames;

    public WaitFramesTestStep(string description, int frames)
        : base(description, TestStepKind.WaitFrames)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(frames, 1);
        this.frames = frames;
    }

    internal override bool ExecuteFrame(IClock sceneClock, double elapsedStepWallMs, int stepFrameCount)
        => stepFrameCount >= frames;
}

internal sealed class WaitTimeTestStep : TestStep
{
    private readonly double durationMs;
    private double startTime;
    private bool started;

    public WaitTimeTestStep(string description, double durationMs)
        : base(description, TestStepKind.WaitTime)
    {
        if (!double.IsFinite(durationMs) || durationMs < 0)
            throw new ArgumentOutOfRangeException(nameof(durationMs), durationMs, "Wait duration must be a finite non-negative number.");

        this.durationMs = durationMs;
    }

    internal override bool ExecuteFrame(IClock sceneClock, double elapsedStepWallMs, int stepFrameCount)
    {
        if (!started)
        {
            startTime = sceneClock.CurrentTime;
            started = true;
        }

        return sceneClock.CurrentTime - startTime >= durationMs;
    }

    internal override void Reset()
    {
        base.Reset();
        startTime = 0;
        started = false;
    }
}

internal sealed class RepeatTestStep : TestStep
{
    private readonly Action action;
    private readonly int count;
    private int completedIterations;

    public RepeatTestStep(string description, Action action, int count)
        : base(description, TestStepKind.Repeat)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

        this.action = action;
        this.count = count;
    }

    internal override bool ExecuteFrame(IClock sceneClock, double elapsedStepWallMs, int stepFrameCount)
    {
        action();
        completedIterations++;
        return completedIterations >= count;
    }

    internal override void Reset()
    {
        base.Reset();
        completedIterations = 0;
    }
}
