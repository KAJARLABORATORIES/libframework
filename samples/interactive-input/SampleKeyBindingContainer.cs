using kajarlabs.Framework.Input;

namespace kajarlabs.Framework.Samples.InteractiveInput;

internal sealed class SampleKeyBindingContainer : KeyBindingContainer<SampleAction>
{
    public SampleKeyBindingContainer()
        : base(SimultaneousBindingMode.All)
    {
    }

    public override IEnumerable<KeyBinding<SampleAction>> DefaultKeyBindings =>
    [
        new(new KeyCombination(InputKey.Control, Key.R), SampleAction.ResetScene),
        new(new KeyCombination(Key.R), SampleAction.ToggleRotation),
        new(new KeyCombination(Key.M), SampleAction.ToggleMasking),
        new(new KeyCombination(Key.Tab), SampleAction.CycleFocus),
        new(new KeyCombination(Key.C), SampleAction.CycleAccent),
        new(new KeyCombination(InputKey.Control, InputKey.MouseWheelUp), SampleAction.ZoomIn),
        new(new KeyCombination(InputKey.Control, InputKey.MouseWheelDown), SampleAction.ZoomOut),
        new(new KeyCombination(Key.Escape), SampleAction.Exit),
    ];
}
