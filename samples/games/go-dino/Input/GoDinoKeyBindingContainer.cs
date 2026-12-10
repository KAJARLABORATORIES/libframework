using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.GoDino.Input;

/// <summary>
/// Maps keyboard bindings to <see cref="GoDinoAction"/> events and dispatches them to
/// descendant <see cref="IKeyBindingHandler{TAction}"/> screens and components.
/// </summary>
internal sealed class GoDinoKeyBindingContainer : KeyBindingContainer<GoDinoAction>
{
    public GoDinoKeyBindingContainer()
        : base(SimultaneousBindingMode.All)
    {
        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;
    }

    public override IEnumerable<KeyBinding<GoDinoAction>> DefaultKeyBindings =>
    [
        new(new KeyCombination(Key.Space), GoDinoAction.Jump),
        new(new KeyCombination(Key.Up), GoDinoAction.Jump),
        new(new KeyCombination(Key.W), GoDinoAction.Jump),

        new(new KeyCombination(Key.Down), GoDinoAction.Duck),
        new(new KeyCombination(Key.S), GoDinoAction.Duck),

        new(new KeyCombination(Key.P), GoDinoAction.Pause),
        new(new KeyCombination(Key.Escape), GoDinoAction.Pause),

        new(new KeyCombination(Key.R), GoDinoAction.Restart),
        new(new KeyCombination(Key.Enter), GoDinoAction.Restart),

        new(new KeyCombination(Key.M), GoDinoAction.ToggleMute),
        new(new KeyCombination(Key.B), GoDinoAction.ToggleMusic),
    ];
}
