using kajarlabs.Framework.Timing;

namespace kajarlabs.Framework.Testing;

/// <summary>
/// Executes the ordered sequence of <see cref="TestStep"/> items registered by a <see cref="TestScene"/>,
/// handling step-by-step control, timeouts, and guaranteed teardown execution.
/// </summary>
public sealed class TestStepRunner
{
    private readonly List<TestStep> steps = [];
    private readonly List<TestStep> tearDownSteps = [];
    private readonly TimeProvider timeProvider;
    private readonly double millisecondsPerTick;

    private int? stopAtStepIndex;
    private long stepStartTimestamp;
    private int stepFrameCount;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestStepRunner"/> class.
    /// </summary>
    public TestStepRunner()
        : this(TimeProvider.System)
    {
    }

    internal TestStepRunner(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        this.timeProvider = timeProvider;
        millisecondsPerTick = 1000.0 / timeProvider.TimestampFrequency;
    }

    /// <summary>
    /// Occurs when an individual step changes <see cref="StepStatus"/>.
    /// </summary>
    public event Action<StepStateChangedEvent>? StepStateChanged;

    /// <summary>
    /// Occurs when <see cref="State"/> transitions.
    /// </summary>
    public event Action<StepRunnerState>? StateChanged;

    /// <summary>
    /// Gets the ordered list of primary test steps.
    /// </summary>
    public IReadOnlyList<TestStep> Steps => steps;

    /// <summary>
    /// Gets the ordered list of teardown steps executed after primary steps finish or fail.
    /// </summary>
    public IReadOnlyList<TestStep> TearDownSteps => tearDownSteps;

    /// <summary>
    /// Gets the zero-based index of the active or next primary step, or <c>-1</c> when idle.
    /// </summary>
    public int CurrentStepIndex { get; private set; } = -1;

    /// <summary>
    /// Gets the current runner state.
    /// </summary>
    public StepRunnerState State { get; private set; } = StepRunnerState.Idle;

    /// <summary>
    /// Gets the primary failure exception if <see cref="State"/> is <see cref="StepRunnerState.Failed"/>.
    /// </summary>
    public Exception? FailureException { get; private set; }

    /// <summary>
    /// Gets the step that failed, or <see langword="null"/> if no step failed.
    /// </summary>
    public TestStep? FailedStep { get; private set; }

    /// <summary>
    /// Gets the zero-based index of <see cref="FailedStep"/>, or <c>-1</c> if no step failed.
    /// </summary>
    public int FailedStepIndex { get; private set; } = -1;

    /// <summary>
    /// Gets any exception thrown while executing <see cref="TearDownSteps"/>.
    /// </summary>
    public Exception? TearDownException { get; private set; }

    /// <summary>
    /// Gets the number of <see cref="Update"/> frames processed while <see cref="State"/> was <see cref="StepRunnerState.Running"/>.
    /// </summary>
    public int ElapsedFrames { get; private set; }

    /// <summary>
    /// Starts or resumes running all remaining steps sequentially until completion or failure.
    /// </summary>
    public void RunAll()
    {
        if (State is StepRunnerState.Completed or StepRunnerState.Failed)
            return;

        stopAtStepIndex = null;
        setState(StepRunnerState.Running);
    }

    /// <summary>
    /// Advances execution through the next pending or currently active step and then pauses.
    /// </summary>
    public void RunNextStep()
    {
        if (State is StepRunnerState.Completed or StepRunnerState.Failed)
            return;

        if (steps.Count == 0)
        {
            RunAll();
            return;
        }

        int targetIndex;

        if (CurrentStepIndex < 0)
        {
            targetIndex = 0;
        }
        else if (CurrentStepIndex < steps.Count && steps[CurrentStepIndex].Status is StepStatus.Pending or StepStatus.Running)
        {
            targetIndex = CurrentStepIndex;
        }
        else
        {
            targetIndex = Math.Min(CurrentStepIndex + 1, steps.Count - 1);
        }

        RunToStep(targetIndex);
    }

    /// <summary>
    /// Runs steps until the step at <paramref name="stepIndex"/> completes, then pauses (or completes if it was the last step).
    /// </summary>
    public void RunToStep(int stepIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(stepIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(stepIndex, steps.Count);

        if (State is StepRunnerState.Completed or StepRunnerState.Failed)
            return;

        stopAtStepIndex = stepIndex;
        setState(StepRunnerState.Running);
    }

    /// <summary>
    /// Pauses continuous step execution if currently running.
    /// </summary>
    public void Pause()
    {
        if (State == StepRunnerState.Running)
            setState(StepRunnerState.Paused);
    }

    /// <summary>
    /// Resets all steps, failure diagnostics, and counters back to <see cref="StepRunnerState.Idle"/>.
    /// </summary>
    public void Reset()
    {
        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            var previous = step.Status;
            step.Reset();

            if (previous != StepStatus.Pending)
                StepStateChanged?.Invoke(new StepStateChangedEvent(i, step, previous, StepStatus.Pending));
        }

        for (var i = 0; i < tearDownSteps.Count; i++)
        {
            var step = tearDownSteps[i];
            var previous = step.Status;
            step.Reset();

            if (previous != StepStatus.Pending)
                StepStateChanged?.Invoke(new StepStateChangedEvent(i, step, previous, StepStatus.Pending));
        }

        CurrentStepIndex = -1;
        stopAtStepIndex = null;
        FailureException = null;
        FailedStep = null;
        FailedStepIndex = -1;
        TearDownException = null;
        ElapsedFrames = 0;
        stepFrameCount = 0;
        stepStartTimestamp = 0;

        setState(StepRunnerState.Idle);
    }

    /// <summary>
    /// Advances step execution for the current update frame.
    /// </summary>
    /// <param name="sceneClock">The active scene clock observed by timed steps.</param>
    public void Update(IClock sceneClock)
    {
        ArgumentNullException.ThrowIfNull(sceneClock);

        if (State != StepRunnerState.Running)
            return;

        ElapsedFrames++;

        if (CurrentStepIndex < 0)
            CurrentStepIndex = 0;

        if (CurrentStepIndex >= steps.Count)
        {
            completeAfterMainSteps(sceneClock);
            return;
        }

        var step = steps[CurrentStepIndex];

        if (step.Status == StepStatus.Pending)
        {
            setStepStatus(CurrentStepIndex, step, StepStatus.Running);
            stepFrameCount = 0;
            stepStartTimestamp = timeProvider.GetTimestamp();
        }

        stepFrameCount++;
        var elapsedWallMs = (timeProvider.GetTimestamp() - stepStartTimestamp) * millisecondsPerTick;

        bool stepCompleted;

        try
        {
            stepCompleted = step.ExecuteFrame(sceneClock, elapsedWallMs, stepFrameCount);
        }
        catch (Exception ex)
        {
            step.FailureException = ex;
            setStepStatus(CurrentStepIndex, step, StepStatus.Failed);
            FailureException = ex;
            FailedStep = step;
            FailedStepIndex = CurrentStepIndex;

            markRemainingStepsSkipped(CurrentStepIndex + 1);
            runTearDownSteps(sceneClock);
            setState(StepRunnerState.Failed);
            return;
        }

        if (!stepCompleted)
            return;

        setStepStatus(CurrentStepIndex, step, StepStatus.Passed);

        var reachedStopTarget = stopAtStepIndex is { } stopIndex && CurrentStepIndex >= stopIndex;
        CurrentStepIndex++;

        if (CurrentStepIndex >= steps.Count)
        {
            completeAfterMainSteps(sceneClock);
            return;
        }

        if (reachedStopTarget)
        {
            stopAtStepIndex = null;
            setState(StepRunnerState.Paused);
        }
    }

    internal void AddStep(TestStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        step.Index = steps.Count;
        steps.Add(step);
    }

    internal void InsertStep(int index, TestStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        steps.Insert(index, step);

        for (var i = index; i < steps.Count; i++)
            steps[i].Index = i;
    }

    internal void AddTearDownStep(TestStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        step.Index = tearDownSteps.Count;
        tearDownSteps.Add(step);
    }

    private void completeAfterMainSteps(IClock sceneClock)
    {
        stopAtStepIndex = null;
        runTearDownSteps(sceneClock);

        if (TearDownException is not null)
        {
            FailureException ??= TearDownException;
            setState(StepRunnerState.Failed);
        }
        else
        {
            setState(StepRunnerState.Completed);
        }
    }

    private void markRemainingStepsSkipped(int startIndex)
    {
        for (var i = startIndex; i < steps.Count; i++)
            setStepStatus(i, steps[i], StepStatus.Skipped);
    }

    private void runTearDownSteps(IClock sceneClock)
    {
        for (var i = 0; i < tearDownSteps.Count; i++)
        {
            var tearDown = tearDownSteps[i];
            setStepStatus(i, tearDown, StepStatus.Running);

            try
            {
                tearDown.ExecuteFrame(sceneClock, 0.0, 1);
                setStepStatus(i, tearDown, StepStatus.Passed);
            }
            catch (Exception ex)
            {
                tearDown.FailureException = ex;
                setStepStatus(i, tearDown, StepStatus.Failed);
                TearDownException ??= ex;

                if (FailureException is null)
                {
                    FailureException = ex;
                    FailedStep = tearDown;
                    FailedStepIndex = i;
                }

                for (var j = i + 1; j < tearDownSteps.Count; j++)
                    setStepStatus(j, tearDownSteps[j], StepStatus.Skipped);

                break;
            }
        }
    }

    private void setStepStatus(int index, TestStep step, StepStatus status)
    {
        var previous = step.Status;

        if (previous == status)
            return;

        step.Status = status;
        StepStateChanged?.Invoke(new StepStateChangedEvent(index, step, previous, status));
    }

    private void setState(StepRunnerState nextState)
    {
        if (State == nextState)
            return;

        State = nextState;
        StateChanged?.Invoke(nextState);
    }
}
