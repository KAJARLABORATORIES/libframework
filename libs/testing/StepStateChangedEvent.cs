namespace kajarlabs.Framework.Testing;

/// <summary>
/// Describes a <see cref="StepStatus"/> transition emitted by <see cref="TestStepRunner.StepStateChanged"/>.
/// </summary>
/// <param name="Index">The zero-based index of the step (within main steps or teardown steps).</param>
/// <param name="Step">The step whose status changed.</param>
/// <param name="PreviousStatus">The status prior to the transition.</param>
/// <param name="CurrentStatus">The new status after the transition.</param>
public readonly record struct StepStateChangedEvent(
    int Index,
    TestStep Step,
    StepStatus PreviousStatus,
    StepStatus CurrentStatus);
