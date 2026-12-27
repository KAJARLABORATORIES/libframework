using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Samples.InteractiveInput.Components;

internal sealed partial class InteractiveTile : Container
{
    private readonly string name;
    private readonly Color4 baseColor;

    [Resolved]
    private SampleSceneState sceneState = null!;

    [Resolved]
    private Game game = null!;

    private readonly Bindable<Color4> boundAccent = new();
    private Box focusFrame = null!;
    private Box fill = null!;
    private Box activeBadge = null!;
    private bool isPressed;
    private bool toggled;
    private double flashRemainingMs;

    public InteractiveTile(string name, Color4 baseColor)
    {
        this.name = name;
        this.baseColor = baseColor;
    }

    public override bool AcceptsFocus => true;

    protected override void Load()
    {
        focusFrame = new Box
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

        fill = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = baseColor,
        };

        activeBadge = new Box
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            Position = new Vector2(-4f, 4f),
            Size = new Vector2(12f, 12f),
            Color = Color4.WHITE,
            Alpha = 0f,
            Depth = -1f,
        };

        inner.AddRange([fill, activeBadge]);
        AddRange([focusFrame, inner]);

        boundAccent.BindTo(sceneState.AccentColor);
    }

    protected override void LoadComplete()
    {
        boundAccent.BindValueChanged(_ => updateVisuals(), runOnceImmediately: true);
    }

    protected override void Update()
    {
        if (flashRemainingMs > 0)
        {
            flashRemainingMs = Math.Max(0, flashRemainingMs - ElapsedFrameTime);
            updateVisuals();
        }
    }

    protected override bool OnHover(HoverEvent e)
    {
        updateVisuals();
        return true;
    }

    protected override void OnHoverLost(HoverLostEvent e) => updateVisuals();

    protected override bool OnMouseDown(MouseDownEvent e)
    {
        if (e.Button != MouseButton.Left)
            return false;

        isPressed = true;
        updateVisuals();
        return true;
    }

    protected override bool OnMouseUp(MouseUpEvent e)
    {
        isPressed = false;
        updateVisuals();
        return true;
    }

    protected override bool OnClick(ClickEvent e)
    {
        toggled = !toggled;
        flashRemainingMs = 220;
        updateVisuals();
        logTileClicked(game.Logger, name, toggled);
        return true;
    }

    protected override bool OnDoubleClick(DoubleClickEvent e)
    {
        flashRemainingMs = 450;
        Scale = Scale == Vector2.One ? new Vector2(1.15f) : Vector2.One;
        updateVisuals();
        logTileDoubleClicked(game.Logger, name, Scale.X);
        return true;
    }

    protected override void OnFocus(FocusEvent e)
    {
        updateVisuals();
        logTileFocused(game.Logger, name);
    }

    protected override void OnFocusLost(FocusLostEvent e) => updateVisuals();

    protected override bool OnKeyDown(KeyDownEvent e)
    {
        if (e.Key is Key.Space or Key.Enter)
        {
            toggled = !toggled;
            flashRemainingMs = 220;
            updateVisuals();
            return true;
        }

        return false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            boundAccent.UnbindAll();

        base.Dispose(disposing);
    }

    private void updateVisuals()
    {
        if (fill is null || focusFrame is null || activeBadge is null)
            return;

        focusFrame.Color = HasFocus ? boundAccent.Value : new Color4(0.10f, 0.12f, 0.17f, 1f);
        activeBadge.Alpha = toggled ? 1f : 0f;

        if (flashRemainingMs > 0)
            fill.Color = Color4.WHITE;
        else if (isPressed)
            fill.Color = new Color4(baseColor.R * 0.65f, baseColor.G * 0.65f, baseColor.B * 0.65f, 1f);
        else if (IsHovered)
            fill.Color = new Color4(MathF.Min(1f, baseColor.R + 0.22f), MathF.Min(1f, baseColor.G + 0.22f), MathF.Min(1f, baseColor.B + 0.22f), 1f);
        else
            fill.Color = baseColor;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Clicked {Tile} (toggled={Toggled}).")]
    private static partial void logTileClicked(ILogger logger, string tile, bool toggled);

    [LoggerMessage(Level = LogLevel.Information, Message = "Double-clicked {Tile} -> scale={Scale}.")]
    private static partial void logTileDoubleClicked(ILogger logger, string tile, float scale);

    [LoggerMessage(Level = LogLevel.Information, Message = "Focused {Tile}.")]
    private static partial void logTileFocused(ILogger logger, string tile);
}
