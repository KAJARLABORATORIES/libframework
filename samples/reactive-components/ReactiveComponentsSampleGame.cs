using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Samples.ReactiveComponents.Components;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Samples.ReactiveComponents;

internal sealed partial class ReactiveComponentsSampleGame : Game
{
    private static readonly Color4[] accent_palette =
    [
        Color4.CYAN,
        new Color4(0.35f, 0.9f, 0.55f, 1f),
        new Color4(0.98f, 0.72f, 0.25f, 1f),
        Color4.MAGENTA,
    ];

    private readonly TimeSpan? autoExitAfter;
    private double elapsedRunMs;
    private double nextPaletteSwitchMs = 1200;
    private int paletteIndex;
    private bool exitRequested;

    [Cached]
    public Bindable<Color4> AccentColor { get; } = new(accent_palette[0]);

    [Cached]
    public BindableNumber<float> PulseIntensity { get; } = new(0.5f)
    {
        MinValue = 0.2f,
        MaxValue = 1.0f,
        Precision = 0.05f,
    };

    [Cached]
    public BindableBool MaskingEnabled { get; } = new(true);

    public ReactiveComponentsSampleGame(TimeSpan? autoExitAfter)
    {
        this.autoExitAfter = autoExitAfter;
    }

    protected override void Load()
    {
        var backdrop = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.08f, 0.1f, 0.15f, 1f),
            Depth = 10f,
        };

        var reactiveStage = new ReactiveStageContainer();

        Root.AddRange([backdrop, reactiveStage]);

        // Load a primary orbital centerpiece and a batch of reactive meter bars off the update thread.
        _ = Root.LoadComponentAsync(new AsyncReactiveOrbital(), Root.Add);

        var meterBars = Enumerable.Range(0, 5)
            .Select(index => new AsyncReactiveBar(index))
            .ToArray();

        _ = Root.LoadComponentsAsync(meterBars, Root.AddRange);

        logSampleStarted(Logger, Renderer.Viewport.Width, Renderer.Viewport.Height);
    }

    protected override void Update()
    {
        var dtMs = Root.ElapsedFrameTime;
        elapsedRunMs += dtMs;

        var wave = 0.6f + (0.4f * MathF.Sin((float)(elapsedRunMs / 1000.0) * 2.2f));
        PulseIntensity.Value = wave;

        if (elapsedRunMs >= nextPaletteSwitchMs)
        {
            nextPaletteSwitchMs += 1200;
            paletteIndex = (paletteIndex + 1) % accent_palette.Length;
            AccentColor.Value = accent_palette[paletteIndex];
            MaskingEnabled.Toggle();
        }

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
        {
            AccentColor.UnbindAll();
            PulseIntensity.UnbindAll();
            MaskingEnabled.UnbindAll();
        }

        base.Dispose(disposing);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Reactive components sample started (initial viewport: {Width}x{Height}).")]
    private static partial void logSampleStarted(ILogger logger, float width, float height);
}
