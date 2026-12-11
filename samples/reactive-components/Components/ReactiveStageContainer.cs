using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Samples.ReactiveComponents.Components;

internal sealed partial class ReactiveStageContainer : Container
{
    [Resolved]
    private Bindable<Color4> accentColor = null!;

    [Resolved]
    private BindableBool maskingEnabled = null!;

    [Resolved]
    private GameHost host = null!;

    private readonly Bindable<Color4> boundAccent = new();
    private readonly BindableBool boundMasking = new();
    private Box borderFill = null!;
    private ILogger? logger;

    protected override void Load()
    {
        logger = host.LoggerFactory.CreateLogger<ReactiveStageContainer>();
        Anchor = Anchor.Centre;
        Origin = Anchor.Centre;
        RelativeSizeAxes = Axes.Both;
        Size = new Vector2(0.7f, 0.7f);
        Padding = MarginPadding.All(16f);

        borderFill = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.14f, 0.18f, 0.27f, 1f),
            Depth = 5f,
        };

        Add(borderFill);

        boundAccent.BindTo(accentColor);
        boundMasking.BindTo(maskingEnabled);
    }

    protected override void LoadComplete()
    {
        boundAccent.BindValueChanged(e =>
        {
            borderFill.Color = new Color4(
                0.08f + (e.NewValue.R * 0.16f),
                0.1f + (e.NewValue.G * 0.16f),
                0.14f + (e.NewValue.B * 0.16f),
                1f);
            if (logger is not null)
                logAccentTintUpdated(logger);
        }, runOnceImmediately: true);

        boundMasking.BindValueChanged(e => Masking = e.NewValue, runOnceImmediately: true);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            boundAccent.UnbindAll();
            boundMasking.UnbindAll();
        }

        base.Dispose(disposing);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Reactive stage updated accent tint.")]
    private static partial void logAccentTintUpdated(ILogger logger);
}
