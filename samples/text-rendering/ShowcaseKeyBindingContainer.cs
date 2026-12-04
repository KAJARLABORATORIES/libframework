using kajarlabs.Framework.Input;

namespace kajarlabs.Framework.Samples.TextRendering;

internal enum TextShowcaseAction
{
    ToggleAnimation,
    IncreaseSize,
    DecreaseSize,
    CycleAlignment,
    CycleMaxWidth,
    ToggleShadow,
    ToggleTypographyMode,
    Reset,
    Exit,
}

internal sealed class ShowcaseKeyBindingContainer : KeyBindingContainer<TextShowcaseAction>, IKeyBindingHandler<TextShowcaseAction>
{
    private readonly TextRenderingGame game;

    public ShowcaseKeyBindingContainer(TextRenderingGame game)
        : base(SimultaneousBindingMode.Unique)
    {
        this.game = game;
        KeyBindings =
        [
            new(new KeyCombination(Key.Space), TextShowcaseAction.ToggleAnimation),
            new(new KeyCombination(Key.Up), TextShowcaseAction.IncreaseSize),
            new(new KeyCombination(Key.Down), TextShowcaseAction.DecreaseSize),
            new(new KeyCombination(Key.A), TextShowcaseAction.CycleAlignment),
            new(new KeyCombination(Key.W), TextShowcaseAction.CycleMaxWidth),
            new(new KeyCombination(Key.S), TextShowcaseAction.ToggleShadow),
            new(new KeyCombination(Key.F), TextShowcaseAction.ToggleTypographyMode),
            new(new KeyCombination(Key.R), TextShowcaseAction.Reset),
            new(new KeyCombination(Key.Escape), TextShowcaseAction.Exit),
        ];
    }

    public bool OnPressed(KeyBindingPressEvent<TextShowcaseAction> e)
    {
        switch (e.Action)
        {
            case TextShowcaseAction.ToggleAnimation:
                game.ToggleAnimation();
                return true;

            case TextShowcaseAction.IncreaseSize:
                game.StepPreviewSize(1);
                return true;

            case TextShowcaseAction.DecreaseSize:
                game.StepPreviewSize(-1);
                return true;

            case TextShowcaseAction.CycleAlignment:
                game.CycleAlignment();
                return true;

            case TextShowcaseAction.CycleMaxWidth:
                game.CycleMaxWidth();
                return true;

            case TextShowcaseAction.ToggleShadow:
                game.ToggleShadow();
                return true;

            case TextShowcaseAction.ToggleTypographyMode:
                game.ToggleTypographyMode();
                return true;

            case TextShowcaseAction.Reset:
                game.ResetShowcase();
                return true;

            case TextShowcaseAction.Exit:
                game.Exit();
                return true;

            default:
                return false;
        }
    }

    public void OnReleased(KeyBindingReleaseEvent<TextShowcaseAction> e)
    {
    }
}
