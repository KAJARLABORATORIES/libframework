using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.InteractiveInput.Components;

internal sealed class SampleActionStage : Container, IKeyBindingHandler<SampleAction>
{
    private readonly InteractiveInputSampleGame game;
    private readonly Dictionary<SampleAction, Box> actionIndicators = [];

    public SampleActionStage(InteractiveInputSampleGame game)
    {
        this.game = game;
    }

    public Container CreateBindingHud()
    {
        var hud = new Container
        {
            Anchor = Anchor.BottomCentre,
            Origin = Anchor.BottomCentre,
            RelativeSizeAxes = Axes.Both,
            Size = new Vector2(1f, 0.13f),
            Padding = MarginPadding.All(10f),
        };

        hud.Add(new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.11f, 0.13f, 0.19f, 1f),
            Depth = 10f,
        });

        SampleAction[] hudActions =
        [
            SampleAction.ToggleRotation,
            SampleAction.ResetScene,
            SampleAction.ToggleMasking,
            SampleAction.CycleFocus,
            SampleAction.CycleAccent,
            SampleAction.ZoomIn,
            SampleAction.ZoomOut,
        ];

        var slotWidth = 1f / hudActions.Length;

        for (var i = 0; i < hudActions.Length; i++)
        {
            var slot = new Container
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                RelativePositionAxes = Axes.X,
                Position = new Vector2(i * slotWidth, 0f),
                RelativeSizeAxes = Axes.Both,
                Size = new Vector2(slotWidth, 1f),
                Padding = new MarginPadding(6f, 4f, 6f, 4f),
            };

            var indicator = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = new Color4(0.20f, 0.24f, 0.34f, 1f),
            };

            actionIndicators[hudActions[i]] = indicator;
            slot.Add(indicator);
            hud.Add(slot);
        }

        return hud;
    }

    public bool OnPressed(KeyBindingPressEvent<SampleAction> e)
    {
        if (actionIndicators.TryGetValue(e.Action, out var indicator))
            indicator.Color = Color4.YELLOW;

        game.HandleSampleAction(e.Action);
        return true;
    }

    public void OnReleased(KeyBindingReleaseEvent<SampleAction> e)
    {
        if (actionIndicators.TryGetValue(e.Action, out var indicator))
            indicator.Color = new Color4(0.20f, 0.24f, 0.34f, 1f);
    }
}
