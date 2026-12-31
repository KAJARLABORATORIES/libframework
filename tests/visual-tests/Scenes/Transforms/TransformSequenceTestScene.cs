using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.VisualTests.Scenes.Transforms;

/// <summary>
/// Visual test verifying chained transform sequences (<c>MoveTo</c>, <c>RotateTo</c>, <c>ScaleTo</c>,
/// <c>ResizeTo</c>, <c>FadeTo</c>, <c>Spin</c>, <c>Then</c>, <c>Delay</c>, <c>BeginDelayedSequence</c>,
/// finite and infinite <c>Loop</c>, <c>OnComplete</c>/<c>OnAbort</c>, <c>ClearTransforms</c>,
/// <c>FinishTransforms</c>, custom <c>TransformTo</c>, and <c>TransformBindableTo</c>)
/// driven deterministically by <see cref="TestScene.SceneClock"/>.
/// </summary>
[TestScene(Name = "Transform Sequences", Group = "Transforms")]
public sealed partial class TransformSequenceTestScene : TestScene
{
    private Box? sequenceBox;
    private Box? loopBox;
    private Box? abortBox;
    private Box? spinnerBox;
    private CustomProgressBar? customProgressBar;
    private BindableNumber<float>? animatedProgress;
    private int sequenceCompletedCount;
    private int abortCallbackCount;
    private int finallyCallbackCount;

    /// <summary>
    /// Initializes a new instance of the <see cref="TransformSequenceTestScene"/> class.
    /// </summary>
    public TransformSequenceTestScene()
    {
        AddStep("Build transform sequence showcase", () =>
        {
            Clear();
            sequenceCompletedCount = 0;
            abortCallbackCount = 0;
            finallyCallbackCount = 0;
            animatedProgress = new BindableNumber<float>(0f) { MinValue = 0f, MaxValue = 100f };

            sequenceBox = new Box
            {
                Position = new Vector2(48f, 64f),
                Origin = Anchor.Centre,
                Size = new Vector2(56f, 56f),
                Color = Color4.FromRgba(0xA371F7FF),
            };

            loopBox = new Box
            {
                Position = new Vector2(48f, 156f),
                Origin = Anchor.Centre,
                Size = new Vector2(48f, 48f),
                Color = Color4.FromRgba(0x38BDF8FF),
            };

            abortBox = new Box
            {
                Position = new Vector2(48f, 236f),
                Origin = Anchor.Centre,
                Size = new Vector2(48f, 48f),
                Color = Color4.FromRgba(0xF85149FF),
            };

            spinnerBox = new Box
            {
                Position = new Vector2(460f, 110f),
                Origin = Anchor.Centre,
                Size = new Vector2(64f, 64f),
                Color = Color4.FromRgba(0x3FB950FF),
            };

            customProgressBar = new CustomProgressBar
            {
                Position = new Vector2(360f, 210f),
                Size = new Vector2(240f, 34f),
            };

            AddRange([
                createCaption("Chained Move + Rotate + Scale + Resize + Fade", 24f, 16f),
                sequenceBox,
                createCaption("Finite Loop (2x) + BeginDelayedSequence", 24f, 108f),
                loopBox,
                createCaption("ClearTransforms / OnAbort", 24f, 192f),
                abortBox,
                createCaption("Infinite Spin + FinishTransforms", 380f, 44f),
                spinnerBox,
                createCaption("Custom TransformTo + TransformBindableTo", 360f, 184f),
                customProgressBar,
            ]);
        });

        AddStep("Launch chained sequence, finite loop, infinite spin, abortable sequence, and custom transforms", () =>
        {
            TestAssert.NotNull(sequenceBox);
            TestAssert.NotNull(loopBox);
            TestAssert.NotNull(abortBox);
            TestAssert.NotNull(spinnerBox);
            TestAssert.NotNull(customProgressBar);
            TestAssert.NotNull(animatedProgress);

            sequenceBox
                .MoveTo(new Vector2(220f, 64f), 100.0, Easing.OutQuad)
                .Then()
                .RotateTo(90f, 60.0, Easing.InOutCubic)
                .ScaleTo(1.25f, 60.0, Easing.OutQuad)
                .Then(20.0)
                .ResizeTo(new Vector2(72f, 48f), 40.0, Easing.None)
                .FadeTo(0.8f, 40.0, Easing.None)
                .OnComplete(_ => sequenceCompletedCount++)
                .Finally(_ => finallyCallbackCount++);

            using (loopBox.BeginDelayedSequence(20.0))
            {
                loopBox
                    .MoveTo(new Vector2(220f, 156f), 50.0, Easing.OutQuad)
                    .Then()
                    .MoveTo(new Vector2(120f, 156f), 50.0, Easing.InQuad)
                    .Loop(pause: 0.0, numIterations: 2);
            }

            abortBox
                .MoveTo(new Vector2(260f, 236f), 400.0, Easing.None)
                .OnAbort(_ => abortCallbackCount++)
                .Finally(_ => finallyCallbackCount++);

            spinnerBox.Spin(200.0, RotationDirection.Counterclockwise);

            customProgressBar
                .TransformTo(static bar => bar.FillFraction, static (bar, value) => bar.FillFraction = value, 0.85f, 160.0, Easing.OutCubic)
                .TransformBindableTo(animatedProgress, 85f, 160.0, Easing.OutCubic);
        });

        AddWaitTimeStep("Advance 80 ms and abort abortBox mid-flight", 80.0);

        AddStep("Call ClearTransforms on abortBox and FinishTransforms on infinite spinner", () =>
        {
            TestAssert.NotNull(abortBox);
            TestAssert.NotNull(spinnerBox);

            TestAssert.True(abortBox.HasTransforms);
            abortBox.ClearTransforms();

            TestAssert.True(spinnerBox.HasTransforms);
            spinnerBox.FinishTransforms();
        });

        AddWaitTimeStep("Advance remaining timeline (220 ms)", 220.0);

        AddUntilStep("Wait until finite sequences complete", () =>
            sequenceBox is not null
            && loopBox is not null
            && customProgressBar is not null
            && !sequenceBox.HasTransforms
            && !loopBox.HasTransforms
            && !customProgressBar.HasTransforms,
            timeoutMs: 2000.0);

        AddSliderStep("Sequence box scale (%)", 50, 200, 125, percent =>
        {
            sequenceBox?.Scale = new Vector2(percent / 100f);
        });

        AddAssert("All sequence endpoints, loops, callbacks, custom transforms, and abort/finish controls verified", () =>
        {
            TestAssert.NotNull(sequenceBox);
            TestAssert.NotNull(loopBox);
            TestAssert.NotNull(abortBox);
            TestAssert.NotNull(spinnerBox);
            TestAssert.NotNull(customProgressBar);
            TestAssert.NotNull(animatedProgress);

            TestAssert.True(MathF.Abs(sequenceBox.Position.X - 220f) < 0.1f);
            TestAssert.True(MathF.Abs(sequenceBox.Rotation - 90f) < 0.1f);
            TestAssert.True(MathF.Abs(sequenceBox.Size.X - 72f) < 0.1f);
            TestAssert.True(MathF.Abs(sequenceBox.Size.Y - 48f) < 0.1f);
            TestAssert.True(MathF.Abs(sequenceBox.Alpha - 0.8f) < 0.01f);

            TestAssert.True(MathF.Abs(loopBox.Position.X - 120f) < 0.1f);

            TestAssert.False(abortBox.HasTransforms);
            TestAssert.True(abortBox.Position.X < 250f);
            TestAssert.Equal(1, abortCallbackCount);
            TestAssert.Equal(1, sequenceCompletedCount);
            TestAssert.Equal(2, finallyCallbackCount);

            TestAssert.False(spinnerBox.HasTransforms);

            TestAssert.True(MathF.Abs(customProgressBar.FillFraction - 0.85f) < 0.01f);
            TestAssert.True(MathF.Abs(animatedProgress.Value - 85f) < 0.1f);
        });
    }

    private static SpriteText createCaption(string text, float x, float y)
        => new()
        {
            Position = new Vector2(x, y),
            Text = text,
            Font = new FontUsage(size: 13f, weight: "SemiBold"),
            Color = Color4.FromRgba(0x8B949EFF),
        };

    private sealed class CustomProgressBar : CompositeDrawable
    {
        private readonly Box fill;

        public CustomProgressBar()
        {
            Masking = true;
            CornerRadius = 8f;
            BorderThickness = 1.5f;
            BorderColor = Color4.FromRgba(0x58A6FFFF);

            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = Color4.FromRgba(0x161B22FF),
            });

            fill = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = new Vector2(0f, 1f),
                Color = ColorInfo.HorizontalGradient(Color4.FromRgba(0x1F6FEBFF), Color4.FromRgba(0x38BDF8FF)),
            };

            AddInternal(fill);
        }

        public float FillFraction
        {
            get => fill.Width;
            set => fill.Width = Math.Clamp(value, 0f, 1f);
        }
    }
}
