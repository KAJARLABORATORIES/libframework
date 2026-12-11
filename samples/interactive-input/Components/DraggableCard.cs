using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Samples.InteractiveInput.Components;

internal sealed partial class DraggableCard : Container
{
    private readonly string name;
    private readonly Vector2 initialPosition;
    private readonly Color4 baseColor;

    [Resolved]
    private SampleSceneState sceneState = null!;

    [Resolved]
    private Game game = null!;

    private readonly Bindable<Color4> boundAccent = new();
    private Box border = null!;
    private Box body = null!;
    private Box dragStrip = null!;

    public DraggableCard(string name, Vector2 initialPosition, Color4 baseColor)
    {
        this.name = name;
        this.initialPosition = initialPosition;
        this.baseColor = baseColor;
        Position = initialPosition;
        Size = new Vector2(130f, 92f);
    }

    public override bool AcceptsFocus => true;

    public void ResetPosition()
    {
        Position = initialPosition;
        updateVisuals();
    }

    protected override void Load()
    {
        border = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.10f, 0.12f, 0.17f, 1f),
            Depth = 5f,
        };

        var inner = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = MarginPadding.All(4f),
        };

        body = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = baseColor,
        };

        dragStrip = new Box
        {
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 14f),
            Color = new Color4(0.95f, 0.95f, 0.98f, 0.35f),
            Depth = -1f,
        };

        inner.AddRange([body, dragStrip]);
        AddRange([border, inner]);

        boundAccent.BindTo(sceneState.AccentColor);
    }

    protected override void LoadComplete()
    {
        boundAccent.BindValueChanged(_ => updateVisuals(), runOnceImmediately: true);
    }

    protected override bool OnHover(HoverEvent e)
    {
        updateVisuals();
        return true;
    }

    protected override void OnHoverLost(HoverLostEvent e) => updateVisuals();

    protected override bool OnMouseDown(MouseDownEvent e) => e.Button == MouseButton.Left;

    protected override bool OnDragStart(DragStartEvent e)
    {
        if (e.Button != MouseButton.Left)
            return false;

        if (Parent is not null)
            Position += Parent.ToLocalSpace(e.ScreenSpaceMousePosition) - Parent.ToLocalSpace(e.ScreenSpaceMouseDownPosition);

        updateVisuals();
        logDragStarted(game.Logger, name);
        return true;
    }

    protected override bool OnDrag(DragEvent e)
    {
        if (Parent is not null)
            Position += Parent.ToLocalSpace(e.ScreenSpaceMousePosition) - Parent.ToLocalSpace(e.ScreenSpaceLastMousePosition);

        return true;
    }

    protected override void OnDragEnd(DragEndEvent e)
    {
        updateVisuals();
        logDragFinished(game.Logger, name, Position.X, Position.Y);
    }

    protected override void OnFocus(FocusEvent e) => updateVisuals();

    protected override void OnFocusLost(FocusLostEvent e) => updateVisuals();

    protected override bool OnKeyDown(KeyDownEvent e)
    {
        const float nudge = 12f;

        var delta = e.Key switch
        {
            Key.Left => new Vector2(-nudge, 0f),
            Key.Right => new Vector2(nudge, 0f),
            Key.Up => new Vector2(0f, -nudge),
            Key.Down => new Vector2(0f, nudge),
            _ => Vector2.Zero,
        };

        if (delta == Vector2.Zero)
            return false;

        Position += delta;
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            boundAccent.UnbindAll();

        base.Dispose(disposing);
    }

    private void updateVisuals()
    {
        if (border is null || body is null || dragStrip is null)
            return;

        border.Color = IsDragged
            ? Color4.YELLOW
            : HasFocus
                ? boundAccent.Value
                : new Color4(0.10f, 0.12f, 0.17f, 1f);

        body.Color = IsDragged
            ? new Color4(MathF.Min(1f, baseColor.R + 0.25f), MathF.Min(1f, baseColor.G + 0.25f), MathF.Min(1f, baseColor.B + 0.25f), 1f)
            : IsHovered
                ? new Color4(MathF.Min(1f, baseColor.R + 0.14f), MathF.Min(1f, baseColor.G + 0.14f), MathF.Min(1f, baseColor.B + 0.14f), 1f)
                : baseColor;

        dragStrip.Color = IsDragged ? Color4.YELLOW : new Color4(0.95f, 0.95f, 0.98f, 0.35f);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Started dragging {Card}.")]
    private static partial void logDragStarted(ILogger logger, string card);

    [LoggerMessage(Level = LogLevel.Information, Message = "Finished dragging {Card} at ({X:0.0}, {Y:0.0}).")]
    private static partial void logDragFinished(ILogger logger, string card, float x, float y);
}
