using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;
using kajarlabs.Framework.Testing;

namespace kajarlabs.Framework.Samples.VisualTests.Scenes;

/// <summary>
/// Visual test verifying chained transform sequences driven deterministically by <see cref="TestScene.SceneClock"/>.
/// </summary>
[TestScene(Name = "Transforms & Easing", Group = "Transforms")]
public sealed partial class TransformsAnimationScene : TestScene
{
    private Box? animatedBox;

    /// <summary>
    /// Initializes a new instance of the <see cref="TransformsAnimationScene"/> class.
    /// </summary>
    public TransformsAnimationScene()
    {
        AddStep("Create and animate box", () =>
        {
            Clear();

            animatedBox = new Box
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Position = new Vector2(-100f, 0f),
                Size = new Vector2(72f, 72f),
                Color = Color4.FromRgba(0xA371F7FF),
            };

            Add(animatedBox);

            animatedBox.MoveTo(new Vector2(100f, 0f), 120.0, Easing.OutQuad)
                .Then()
                .RotateTo(90f, 80.0, Easing.InOutCubic);
        });

        AddWaitTimeStep("Advance transform timeline (220 ms)", 220.0);

        AddUntilStep("Wait until transforms settle", () => animatedBox is not null && !animatedBox.HasTransforms, timeoutMs: 2000.0);

        AddSliderStep("Scale (%)", 50, 200, 100, percent => animatedBox?.Scale = new Vector2(percent / 100f));

        AddAssert("Box reached target position and rotation", () =>
        {
            TestAssert.NotNull(animatedBox);
            TestAssert.True(MathF.Abs(animatedBox.Position.X - 100f) < 0.1f);
            TestAssert.True(MathF.Abs(animatedBox.Rotation - 90f) < 0.1f);
        });
    }
}
