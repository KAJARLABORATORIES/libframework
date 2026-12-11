using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Samples.InteractiveInput.Components;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Samples.InteractiveInput;

internal sealed partial class InteractiveInputSampleGame : Game
{
    private static readonly Color4[] accent_palette =
    [
        Color4.CYAN,
        new Color4(0.35f, 0.9f, 0.55f, 1f),
        new Color4(0.98f, 0.72f, 0.25f, 1f),
        Color4.MAGENTA,
    ];

    private readonly TimeSpan? autoExitAfter;
    private readonly List<Drawable> focusCycleTargets = [];

    private SampleKeyBindingContainer? keyBindingRoot;
    private SampleActionStage? actionStage;
    private MaskedInteractivePanel? maskedPanel;
    private DraggableCard? primaryCard;
    private DraggableCard? secondaryCard;
    private double elapsedRunMs;
    private int paletteIndex;
    private int focusCycleIndex = -1;
    private bool exitRequested;

    [Cached]
    public SampleSceneState SceneState { get; } = new();

    public Bindable<Color4> AccentColor => SceneState.AccentColor;

    public BindableBool RotationEnabled => SceneState.RotationEnabled;

    public BindableBool MaskingEnabled => SceneState.MaskingEnabled;

    public BindableNumber<float> StageZoom => SceneState.StageZoom;

    public InteractiveInputSampleGame(TimeSpan? autoExitAfter)
    {
        this.autoExitAfter = autoExitAfter;
    }

    protected override void Load()
    {
        var backdrop = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.07f, 0.09f, 0.13f, 1f),
            Depth = 20f,
        };

        keyBindingRoot = new SampleKeyBindingContainer
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        actionStage = new SampleActionStage(this)
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = MarginPadding.All(24f),
        };

        maskedPanel = new MaskedInteractivePanel
        {
            Anchor = Anchor.TopLeft,
            Origin = Anchor.TopLeft,
            RelativeSizeAxes = Axes.Both,
            Size = new Vector2(0.48f, 0.80f),
        };

        var dragArena = new Container
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            RelativeSizeAxes = Axes.Both,
            Size = new Vector2(0.48f, 0.54f),
            Padding = MarginPadding.All(12f),
            Masking = true,
        };

        dragArena.Add(new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.11f, 0.14f, 0.21f, 1f),
            Depth = 10f,
        });

        primaryCard = new DraggableCard("PrimaryCard", new Vector2(28f, 28f), new Color4(0.24f, 0.45f, 0.72f, 1f));
        secondaryCard = new DraggableCard("SecondaryCard", new Vector2(180f, 110f), new Color4(0.48f, 0.30f, 0.66f, 1f));
        dragArena.AddRange([primaryCard, secondaryCard]);

        var focusBar = new Container
        {
            Anchor = Anchor.BottomRight,
            Origin = Anchor.BottomRight,
            RelativePositionAxes = Axes.Y,
            Position = new Vector2(0f, -0.18f),
            RelativeSizeAxes = Axes.Both,
            Size = new Vector2(0.48f, 0.22f),
            Padding = MarginPadding.All(12f),
        };

        focusBar.Add(new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.11f, 0.14f, 0.21f, 1f),
            Depth = 10f,
        });

        var focusTargetA = new FocusTargetTile("FocusTargetA")
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            RelativeSizeAxes = Axes.Both,
            Size = new Vector2(0.28f, 0.85f),
        };

        var focusTargetB = new FocusTargetTile("FocusTargetB")
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            RelativeSizeAxes = Axes.Both,
            Size = new Vector2(0.28f, 0.85f),
        };

        var textInputTarget = new TextInputFocusTile("TextInputTarget")
        {
            Anchor = Anchor.CentreRight,
            Origin = Anchor.CentreRight,
            RelativeSizeAxes = Axes.Both,
            Size = new Vector2(0.36f, 0.85f),
        };

        focusBar.AddRange([focusTargetA, focusTargetB, textInputTarget]);

        var hudBar = actionStage.CreateBindingHud();
        actionStage.AddRange([maskedPanel, dragArena, focusBar, hudBar]);
        keyBindingRoot.Add(actionStage);

        Root.AddRange([backdrop, keyBindingRoot]);

        focusCycleTargets.AddRange([
            maskedPanel.CenterTile,
            primaryCard,
            secondaryCard,
            focusTargetA,
            focusTargetB,
            textInputTarget,
        ]);

        logSampleStarted(Logger, Renderer.Viewport.Width, Renderer.Viewport.Height);
    }

    internal void HandleSampleAction(SampleAction action)
    {
        switch (action)
        {
            case SampleAction.ToggleRotation:
                RotationEnabled.Toggle();
                logToggleRotation(Logger, RotationEnabled.Value);
                break;

            case SampleAction.ResetScene:
                RotationEnabled.Value = true;
                MaskingEnabled.Value = true;
                StageZoom.Value = 1f;
                maskedPanel?.ResetLayout();
                primaryCard?.ResetPosition();
                secondaryCard?.ResetPosition();
                logResetScene(Logger);
                break;

            case SampleAction.ToggleMasking:
                MaskingEnabled.Toggle();
                logToggleMasking(Logger, MaskingEnabled.Value);
                break;

            case SampleAction.CycleFocus:
                cycleFocus();
                break;

            case SampleAction.CycleAccent:
                paletteIndex = (paletteIndex + 1) % accent_palette.Length;
                AccentColor.Value = accent_palette[paletteIndex];
                logCycleAccent(Logger, paletteIndex);
                break;

            case SampleAction.ZoomIn:
                StageZoom.Value += 0.1f;
                logZoomIn(Logger, StageZoom.Value);
                break;

            case SampleAction.ZoomOut:
                StageZoom.Value -= 0.1f;
                logZoomOut(Logger, StageZoom.Value);
                break;

            case SampleAction.Exit:
                exitRequested = true;
                Exit();
                break;
        }
    }

    protected override void Update()
    {
        elapsedRunMs += Root.ElapsedFrameTime;

        if (autoExitAfter is { } duration && !exitRequested && elapsedRunMs >= duration.TotalMilliseconds)
        {
            exitRequested = true;
            Exit();
        }
    }

    protected override void Draw()
    {
        Renderer.Clear(new Color4(0.05f, 0.06f, 0.09f, 1f));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            SceneState.Dispose();

        base.Dispose(disposing);
    }

    private void cycleFocus()
    {
        if (focusCycleTargets.Count == 0)
            return;

        focusCycleIndex = (focusCycleIndex + 1) % focusCycleTargets.Count;
        var next = focusCycleTargets[focusCycleIndex];
        var changed = InputManager.ChangeFocus(next);

        if (Logger.IsEnabled(LogLevel.Information))
        {
            var targetName = next.GetType().Name;
            logCycleFocus(Logger, targetName, changed);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Interactive input sample started (viewport: {Width}x{Height}). Controls: hover/click/double-click tiles, scroll left panel, drag right cards, type when right-most focus box is focused. Keys: R=rotate, Ctrl+R=reset, M=masking, Tab=cycle focus, C=accent, Ctrl+Scroll=zoom, Esc=exit.")]
    private static partial void logSampleStarted(ILogger logger, float width, float height);

    [LoggerMessage(Level = LogLevel.Information, Message = "KeyBinding ToggleRotation -> RotationEnabled={Enabled}")]
    private static partial void logToggleRotation(ILogger logger, bool enabled);

    [LoggerMessage(Level = LogLevel.Information, Message = "KeyBinding ResetScene (Ctrl+R) -> scene state reset.")]
    private static partial void logResetScene(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "KeyBinding ToggleMasking -> MaskingEnabled={Enabled}")]
    private static partial void logToggleMasking(ILogger logger, bool enabled);

    [LoggerMessage(Level = LogLevel.Information, Message = "KeyBinding CycleAccent -> palette index {Index}")]
    private static partial void logCycleAccent(ILogger logger, int index);

    [LoggerMessage(Level = LogLevel.Information, Message = "KeyBinding ZoomIn -> StageZoom={Zoom:0.00}")]
    private static partial void logZoomIn(ILogger logger, float zoom);

    [LoggerMessage(Level = LogLevel.Information, Message = "KeyBinding ZoomOut -> StageZoom={Zoom:0.00}")]
    private static partial void logZoomOut(ILogger logger, float zoom);

    [LoggerMessage(Level = LogLevel.Information, Message = "KeyBinding CycleFocus -> target={Target} acquired={Acquired}")]
    private static partial void logCycleFocus(ILogger logger, string target, bool acquired);
}
