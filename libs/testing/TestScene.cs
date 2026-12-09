using System.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Testing;

/// <summary>
/// Base class for runner-agnostic visual and headless test scenes.
/// Hosts test drawables inside a clock-isolated <see cref="Container{T}.Content"/> subtree driven by
/// <see cref="SceneClock"/> and executes registered steps sequentially via <see cref="Steps"/>.
/// </summary>
public abstract partial class TestScene : Container
{
    private readonly Container content;

    private bool isExecutingSetUpSteps;
    private int setUpInsertIndex;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestScene"/> class.
    /// </summary>
    protected TestScene()
    {
        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;

        SceneClock = new TestSceneClock();
        Clock = SceneClock;
        ProcessCustomClock = true;

        content = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };
        AddInternal(content);
    }

    /// <summary>
    /// Gets the adjustable clock driving this <see cref="TestScene"/> and all descendant drawables.
    /// </summary>
    public TestSceneClock SceneClock { get; }

    /// <summary>
    /// Gets the runner-agnostic step engine managing this scene's steps.
    /// </summary>
    public TestStepRunner Steps { get; } = new();

    /// <inheritdoc />
    protected override Container<Drawable> Content => content;

    /// <summary>
    /// Registers an imperative single-frame action step.
    /// </summary>
    public void AddStep(string description, Action action)
        => registerStep(new ActionTestStep(description, action));

    /// <summary>
    /// Registers a single-frame boolean assertion step.
    /// </summary>
    public void AddAssert(string description, Func<bool> condition, string? failureMessage = null)
        => registerStep(new AssertTestStep(description, condition, failureMessage));

    /// <summary>
    /// Registers a single-frame assertion callback step (for example invoking <see cref="TestAssert"/>).
    /// </summary>
    public void AddAssert(string description, Action assertion)
        => registerStep(new AssertTestStep(description, assertion));

    /// <summary>
    /// Registers a step that polls <paramref name="condition"/> once per frame until it returns
    /// <see langword="true"/> or exceeds <paramref name="timeoutMs"/> / <paramref name="maxFrames"/>.
    /// </summary>
    public void AddUntilStep(string description, Func<bool> condition, double? timeoutMs = null, int? maxFrames = null)
        => registerStep(new UntilTestStep(description, condition, timeoutMs, maxFrames));

    /// <summary>
    /// Registers a step that waits for <paramref name="frames"/> update frames.
    /// </summary>
    public void AddWaitStep(string description, int frames)
        => registerStep(new WaitFramesTestStep(description, frames));

    /// <summary>
    /// Registers a step that waits until <see cref="SceneClock"/> advances by <paramref name="durationMs"/> milliseconds.
    /// </summary>
    public void AddWaitTimeStep(string description, double durationMs)
        => registerStep(new WaitTimeTestStep(description, durationMs));

    /// <summary>
    /// Registers a step that invokes <paramref name="action"/> once per frame for <paramref name="count"/> frames.
    /// </summary>
    public void AddRepeatStep(string description, Action action, int count)
        => registerStep(new RepeatTestStep(description, action, count));

    /// <summary>
    /// Registers an interactive boolean toggle step.
    /// </summary>
    public void AddToggleStep(string description, Action<bool> onToggled, bool initialValue = false)
        => registerStep(new ToggleTestStep(description, onToggled, initialValue));

    /// <summary>
    /// Registers an interactive numeric slider step.
    /// </summary>
    public void AddSliderStep<T>(string description, T min, T max, T defaultValue, Action<T> onValueChanged)
        where T : struct, INumber<T>
        => registerStep(new SliderTestStep<T>(description, min, max, defaultValue, onValueChanged));

    /// <summary>
    /// Registers a cleanup step executed after all main steps finish or immediately after any step fails.
    /// </summary>
    public void AddTearDownStep(string description, Action action)
        => Steps.AddTearDownStep(new ActionTestStep(description, action, TestStepKind.TearDown));

    /// <summary>
    /// Called once during <see cref="LoadComplete"/> to register shared setup steps ahead of constructor-registered steps.
    /// </summary>
    protected virtual void SetUpSteps()
    {
    }

    /// <inheritdoc />
    protected override void LoadComplete()
    {
        base.LoadComplete();

        isExecutingSetUpSteps = true;
        setUpInsertIndex = 0;

        try
        {
            SetUpSteps();
        }
        finally
        {
            isExecutingSetUpSteps = false;
        }
    }

    /// <inheritdoc />
    protected override void UpdateAfterChildren()
    {
        base.UpdateAfterChildren();
        Steps.Update(SceneClock);
    }

    private void registerStep(TestStep step)
    {
        if (isExecutingSetUpSteps)
        {
            Steps.InsertStep(setUpInsertIndex, step);
            setUpInsertIndex++;
        }
        else
        {
            Steps.AddStep(step);
        }
    }
}
