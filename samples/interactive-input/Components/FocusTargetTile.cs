using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Samples.InteractiveInput.Components;

internal sealed partial class FocusTargetTile : Container
{
    private readonly string name;

    [Resolved]
    private SampleSceneState sceneState = null!;

    [Resolved]
    private Game game = null!;

    private readonly Bindable<Color4> boundAccent = new();
    private Box border = null!;
    private Box fill = null!;

    public FocusTargetTile(string name)
    {
        this.name = name;
    }

    public override bool AcceptsFocus => true;

    protected override void Load()
    {
        border = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.16f, 0.20f, 0.29f, 1f),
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
            Color = new Color4(0.20f, 0.25f, 0.36f, 1f),
        };

        inner.Add(fill);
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

    protected override void OnFocus(FocusEvent e)
    {
        updateVisuals();
        logFocusSwitched(game.Logger, name);
    }

    protected override void OnFocusLost(FocusLostEvent e) => updateVisuals();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            boundAccent.UnbindAll();

        base.Dispose(disposing);
    }

    private void updateVisuals()
    {
        if (border is null || fill is null)
            return;

        border.Color = HasFocus ? boundAccent.Value : new Color4(0.16f, 0.20f, 0.29f, 1f);
        fill.Color = HasFocus
            ? new Color4(0.27f, 0.36f, 0.50f, 1f)
            : IsHovered
                ? new Color4(0.24f, 0.30f, 0.42f, 1f)
                : new Color4(0.20f, 0.25f, 0.36f, 1f);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Focus switched to {Target}.")]
    private static partial void logFocusSwitched(ILogger logger, string target);
}
