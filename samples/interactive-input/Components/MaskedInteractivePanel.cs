using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Samples.InteractiveInput.Components;

internal sealed partial class MaskedInteractivePanel : Container
{
    [Resolved]
    private SampleSceneState sceneState = null!;

    [Resolved]
    private Game game = null!;

    private readonly BindableBool boundRotation = new();
    private readonly BindableBool boundMasking = new();
    private readonly BindableNumber<float> boundZoom = new();

    private Container outerRotating = null!;
    private Container innerCounterRotating = null!;
    private Box frameBorder = null!;
    private float scrollPanY;

    public InteractiveTile CenterTile { get; private set; } = null!;

    public override bool HandlePositionalInput => true;

    public void ResetLayout()
    {
        scrollPanY = 0f;

        if (outerRotating is not null)
        {
            outerRotating.Rotation = 0f;
            outerRotating.Position = Vector2.Zero;
        }

        innerCounterRotating?.Rotation = 0f;
    }

    protected override void Load()
    {
        Padding = MarginPadding.All(14f);

        frameBorder = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.12f, 0.16f, 0.24f, 1f),
            Depth = 10f,
        };

        outerRotating = new Container
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = new Vector2(280f, 280f),
        };

        outerRotating.Add(new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.19f, 0.27f, 0.42f, 0.85f),
            Depth = 8f,
        });

        var topLeftTile = new InteractiveTile("OuterTopLeft", new Color4(0.25f, 0.55f, 0.78f, 1f))
        {
            Anchor = Anchor.TopLeft,
            Origin = Anchor.TopLeft,
            Position = new Vector2(18f, 18f),
            Size = new Vector2(76f, 76f),
        };

        var bottomRightTile = new InteractiveTile("OuterBottomRight", new Color4(0.32f, 0.68f, 0.54f, 1f))
        {
            Anchor = Anchor.BottomRight,
            Origin = Anchor.BottomRight,
            Position = new Vector2(-18f, -18f),
            Size = new Vector2(76f, 76f),
        };

        innerCounterRotating = new Container
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = new Vector2(124f, 124f),
        };

        innerCounterRotating.Add(new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.15f, 0.20f, 0.30f, 0.95f),
            Depth = 5f,
        });

        CenterTile = new InteractiveTile("InnerCenterTile", new Color4(0.75f, 0.42f, 0.26f, 1f))
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = new Vector2(74f, 74f),
        };

        innerCounterRotating.Add(CenterTile);
        outerRotating.AddRange([topLeftTile, bottomRightTile, innerCounterRotating]);

        // Intentionally overflows the right edge of this masked panel to show mask clipping.
        var overflowTile = new InteractiveTile("OverflowMaskedTile", new Color4(0.72f, 0.28f, 0.44f, 1f))
        {
            Anchor = Anchor.BottomRight,
            Origin = Anchor.BottomLeft,
            Position = new Vector2(-56f, -12f),
            Size = new Vector2(140f, 52f),
        };

        AddRange([frameBorder, outerRotating, overflowTile]);

        boundRotation.BindTo(sceneState.RotationEnabled);
        boundMasking.BindTo(sceneState.MaskingEnabled);
        boundZoom.BindTo(sceneState.StageZoom);
    }

    protected override void LoadComplete()
    {
        boundMasking.BindValueChanged(e =>
        {
            Masking = e.NewValue;
            frameBorder.Color = e.NewValue
                ? new Color4(0.12f, 0.16f, 0.24f, 1f)
                : new Color4(0.24f, 0.15f, 0.20f, 1f);
        }, runOnceImmediately: true);

        boundZoom.BindValueChanged(e =>
        {
            outerRotating.Scale = new Vector2(e.NewValue);
        }, runOnceImmediately: true);
    }

    protected override void Update()
    {
        if (!boundRotation.Value)
            return;

        var dt = (float)ElapsedFrameTime;
        outerRotating.Rotation = (outerRotating.Rotation + (dt * 0.018f)) % 360f;
        innerCounterRotating.Rotation = (innerCounterRotating.Rotation - (dt * 0.036f)) % 360f;
    }

    protected override bool OnScroll(ScrollEvent e)
    {
        if (e.CurrentState.Modifiers.HasControl)
            return false;

        scrollPanY = Math.Clamp(scrollPanY + (e.ScrollDelta.Y * 18f), -90f, 90f);
        outerRotating.Position = new Vector2(0f, scrollPanY);
        logPanelScrolled(game.Logger, scrollPanY);
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            boundRotation.UnbindAll();
            boundMasking.UnbindAll();
            boundZoom.UnbindAll();
        }

        base.Dispose(disposing);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "MaskedInteractivePanel scrolled -> panY={PanY:0.0}")]
    private static partial void logPanelScrolled(ILogger logger, float panY);
}
