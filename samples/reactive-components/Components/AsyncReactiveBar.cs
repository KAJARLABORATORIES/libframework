using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.ReactiveComponents.Components;

internal sealed partial class AsyncReactiveBar(int index) : Box
{
    [Resolved]
    private Bindable<Color4> accentColor = null!;

    [Resolved]
    private BindableNumber<float> pulseIntensity = null!;

    private readonly Bindable<Color4> boundAccent = new();
    private readonly BindableNumber<float> boundPulse = new();

    protected override void Load()
    {
        LoadCancellationToken.ThrowIfCancellationRequested();

        Anchor = Anchor.BottomLeft;
        Origin = Anchor.BottomLeft;
        Position = new Vector2(40f + (index * 36f), -32f);
        Size = new Vector2(24f, 40f);

        boundAccent.BindTo(accentColor);
        boundPulse.BindTo(pulseIntensity);
    }

    protected override void LoadComplete()
    {
        boundAccent.BindValueChanged(e => Color = e.NewValue, runOnceImmediately: true);
        boundPulse.BindValueChanged(e =>
        {
            var factor = 0.5f + (0.5f * ((index + 1) / 5f));
            Height = 36f + (120f * e.NewValue * factor);
        }, runOnceImmediately: true);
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
}
