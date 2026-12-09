using kajarlabs.Framework.Timing;

namespace kajarlabs.Framework.Testing;

/// <summary>
/// A boolean toggle step that can be invoked both sequentially and interactively in a visual test browser.
/// </summary>
public sealed class ToggleTestStep : TestStep
{
    private readonly Action<bool> onToggled;

    internal ToggleTestStep(string description, Action<bool> onToggled, bool initialValue)
        : base(description, TestStepKind.Toggle)
    {
        ArgumentNullException.ThrowIfNull(onToggled);

        this.onToggled = onToggled;
        InitialValue = initialValue;
        Value = initialValue;
    }

    /// <summary>
    /// Occurs whenever <see cref="Value"/> is updated via <see cref="SetValue"/> or step execution.
    /// </summary>
    public event Action<bool>? ValueChanged;

    /// <summary>
    /// Gets the initial state configured when this step was registered.
    /// </summary>
    public bool InitialValue { get; }

    /// <summary>
    /// Gets the current toggle state.
    /// </summary>
    public bool Value { get; private set; }

    /// <summary>
    /// Updates <see cref="Value"/> and invokes the registered callback.
    /// </summary>
    public void SetValue(bool value)
    {
        Value = value;
        onToggled(value);
        ValueChanged?.Invoke(value);
    }

    internal override bool ExecuteFrame(IClock sceneClock, double elapsedStepWallMs, int stepFrameCount)
    {
        SetValue(Value);
        return true;
    }

    internal override void Reset()
    {
        base.Reset();
        Value = InitialValue;
    }
}
