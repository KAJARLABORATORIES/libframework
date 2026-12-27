using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Samples.InteractiveInput;

internal sealed class SampleSceneState : IDisposable
{
    public Bindable<Color4> AccentColor { get; } = new(Color4.CYAN);

    public BindableBool RotationEnabled { get; } = new(true);

    public BindableBool MaskingEnabled { get; } = new(true);

    public BindableNumber<float> StageZoom { get; } = new(1f)
    {
        MinValue = 0.6f,
        MaxValue = 1.6f,
        Precision = 0.05f,
    };

    public void Dispose()
    {
        AccentColor.UnbindAll();
        RotationEnabled.UnbindAll();
        MaskingEnabled.UnbindAll();
        StageZoom.UnbindAll();
    }
}
