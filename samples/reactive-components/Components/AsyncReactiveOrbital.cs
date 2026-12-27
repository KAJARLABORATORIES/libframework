using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Samples.ReactiveComponents.Components;

internal sealed partial class AsyncReactiveOrbital : Container
{
    [Resolved]
    private Bindable<Color4> accentColor = null!;

    [Resolved]
    private BindableNumber<float> pulseIntensity = null!;

    [Resolved]
    private Game game = null!;

    private readonly Bindable<Color4> boundAccent = new();
    private readonly BindableNumber<float> boundPulse = new();
    private Box coreBox = null!;
    private float currentPulse = 0.5f;

    protected override void Load()
    {
        // Simulated background work executed off the update thread.
        LoadCancellationToken.WaitHandle.WaitOne(25);
        LoadCancellationToken.ThrowIfCancellationRequested();

        Anchor = Anchor.Centre;
        Origin = Anchor.Centre;
        Size = new Vector2(180f, 180f);

        coreBox = new Box
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            RelativeSizeAxes = Axes.Both,
            Size = new Vector2(0.75f, 0.75f),
            Color = Color4.WHITE,
        };

        var cornerDot = new Box
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.Centre,
            Size = new Vector2(22f, 22f),
            Color = Color4.WHITE,
            Depth = -1f,
        };

        AddRange([coreBox, cornerDot]);

        boundAccent.BindTo(accentColor);
        boundPulse.BindTo(pulseIntensity);
    }

    protected override void LoadComplete()
    {
        logAsyncLoadCompleted(game.Logger);

        boundAccent.BindValueChanged(e => coreBox.Color = e.NewValue, runOnceImmediately: true);
        boundPulse.BindValueChanged(e =>
        {
            currentPulse = e.NewValue;
            Scale = new Vector2(0.75f + (0.45f * currentPulse));
        }, runOnceImmediately: true);
    }

    protected override void Update()
    {
        Rotation = (Rotation + (float)(ElapsedFrameTime * 0.08 * (0.5 + currentPulse))) % 360f;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            boundAccent.UnbindAll();
            boundPulse.UnbindAll();
        }

        base.Dispose(disposing);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "AsyncReactiveOrbital completed async load on update thread.")]
    private static partial void logAsyncLoadCompleted(ILogger logger);
}
