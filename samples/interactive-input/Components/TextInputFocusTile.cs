using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Samples.InteractiveInput.Components;

internal sealed partial class TextInputFocusTile : Container
{
    private readonly string name;

    [Resolved]
    private SampleSceneState sceneState = null!;

    [Resolved]
    private Game game = null!;

    private readonly Bindable<Color4> boundAccent = new();
    private Box border = null!;
    private Box fill = null!;
    private Box activityMeter = null!;
    private string buffer = string.Empty;

    public TextInputFocusTile(string name)
    {
        this.name = name;
    }

    public override bool AcceptsFocus => true;

    public override bool RequestsTextInput => true;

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
            Color = new Color4(0.18f, 0.23f, 0.32f, 1f),
            Depth = 2f,
        };

        activityMeter = new Box
        {
            Anchor = Anchor.BottomLeft,
            Origin = Anchor.BottomLeft,
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(0f, 10f),
            Color = Color4.GREEN,
        };

        inner.AddRange([fill, activityMeter]);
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
        logTextInputFocused(game.Logger, name);
    }

    protected override void OnFocusLost(FocusLostEvent e) => updateVisuals();

    protected override bool OnTextInput(TextInputEvent e)
    {
        buffer += e.Text;

        if (buffer.Length > 24)
            buffer = buffer[^24..];

        updateVisuals();
        logTextReceived(game.Logger, name, e.Text, buffer);
        return true;
    }

    protected override bool OnKeyDown(KeyDownEvent e)
    {
        if (e.Key == Key.Backspace && buffer.Length > 0)
        {
            buffer = buffer[..^1];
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
        if (border is null || fill is null || activityMeter is null)
            return;

        border.Color = HasFocus ? boundAccent.Value : new Color4(0.16f, 0.20f, 0.29f, 1f);
        fill.Color = HasFocus
            ? new Color4(0.24f, 0.34f, 0.44f, 1f)
            : IsHovered
                ? new Color4(0.22f, 0.28f, 0.38f, 1f)
                : new Color4(0.18f, 0.23f, 0.32f, 1f);
        activityMeter.Width = MathF.Min(1f, buffer.Length / 24f);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Focused {Target} (text input active).")]
    private static partial void logTextInputFocused(ILogger logger, string target);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Target} received text '{Text}' (buffer='{Buffer}').")]
    private static partial void logTextReceived(ILogger logger, string target, string text, string buffer);
}
