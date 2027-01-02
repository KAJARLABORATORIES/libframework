using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.VisualTests.Scenes.UI;

/// <summary>
/// Visual test verifying <see cref="SliderBar{T}"/> for <see cref="float"/> and <see cref="int"/>,
/// horizontal and vertical <see cref="Direction"/>, <see cref="BindableNumber{T}.Precision"/> stepping,
/// pointer click-to-seek, drag scrubbing, mouse-wheel and keyboard navigation (<see cref="Key.Right"/>,
/// <see cref="Key.Left"/>, <see cref="Key.Home"/>, <see cref="Key.End"/>), and disabled state guards.
/// </summary>
[TestScene(Name = "SliderBar", Group = "UI")]
public sealed partial class SliderBarTestScene : ManualInputTestScene
{
    private SliderBar<float>? volumeSlider;
    private SliderBar<int>? steppedSlider;
    private SliderBar<float>? verticalSlider;
    private SliderBar<float>? disabledSlider;
    private SpriteText? summaryText;

    /// <inheritdoc />
    protected override void SetUpSteps()
    {
        AddStep("Build horizontal, stepped int, vertical, and disabled SliderBars", () =>
        {
            Clear();

            var card = new Container
            {
                Position = new Vector2(20f, 20f),
                Size = new Vector2(560f, 280f),
                Masking = true,
                CornerRadius = 12f,
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0x30363DFF),
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = Color4.FromRgba(0x161B22FF),
                    },
                ],
            };

            var leftColumn = new FillFlowContainer
            {
                Position = new Vector2(24f, 24f),
                Direction = FillDirection.Vertical,
                Width = 420f,
                AutoSizeAxes = Axes.Y,
                Spacing = new Vector2(0f, 14f),
            };

            summaryText = new SpriteText
            {
                Font = new FontUsage(size: 15f, weight: "SemiBold"),
                Color = Color4.FromRgba(0x58A6FFFF),
            };

            volumeSlider = new SliderBar<float>
            {
                Size = new Vector2(380f, 28f),
                CurrentNumber = new BindableNumber<float>(0.5f)
                {
                    MinValue = 0f,
                    MaxValue = 1f,
                    Precision = 0.01f,
                },
            };

            steppedSlider = new SliderBar<int>
            {
                Size = new Vector2(380f, 28f),
                FillColor = Color4.FromRgba(0x238636FF),
                CurrentNumber = new BindableNumber<int>(40)
                {
                    MinValue = 0,
                    MaxValue = 100,
                    Precision = 10,
                },
            };

            disabledSlider = new SliderBar<float>
            {
                Size = new Vector2(380f, 28f),
                CurrentNumber = new BindableNumber<float>(0.35f)
                {
                    MinValue = 0f,
                    MaxValue = 1f,
                    Disabled = true,
                },
            };

            verticalSlider = new SliderBar<float>(Direction.Vertical)
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                X = -28f,
                Size = new Vector2(28f, 210f),
                FillColor = Color4.FromRgba(0xA371F7FF),
                CurrentNumber = new BindableNumber<float>(0.25f)
                {
                    MinValue = 0f,
                    MaxValue = 1f,
                },
            };

            volumeSlider.Current.BindValueChanged(_ => updateSummary());
            steppedSlider.Current.BindValueChanged(_ => updateSummary());
            verticalSlider.Current.BindValueChanged(_ => updateSummary());
            updateSummary();

            leftColumn.AddRange([
                summaryText,
                createCaption("Continuous float [0..1, precision 0.01]"),
                volumeSlider,
                createCaption("Stepped integer [0..100, precision 10]"),
                steppedSlider,
                createCaption("Disabled slider [locked at 0.35]"),
                disabledSlider,
            ]);

            card.AddRange([leftColumn, verticalSlider]);
            Add(card);
        });
    }

    /// <summary>
    /// Verifies pointer click-and-drag scrubbing on a continuous float slider.
    /// </summary>
    [TestScenario("Continuous float scrub", Order = 1)]
    public void ContinuousFloatScrub()
    {
        AddSliderStep("Volume", 0f, 1f, 0.5f, value => volumeSlider?.Value = value);

        AddStep("Click and drag volume slider across track", () =>
        {
            TestAssert.NotNull(volumeSlider);

            var start = volumeSlider.ToScreenSpace(new Vector2(volumeSlider.DrawSize.X * 0.25f, volumeSlider.DrawSize.Y * 0.5f));
            var mid = volumeSlider.ToScreenSpace(new Vector2(volumeSlider.DrawSize.X * 0.55f, volumeSlider.DrawSize.Y * 0.5f));
            var end = volumeSlider.ToScreenSpace(new Vector2(volumeSlider.DrawSize.X * 0.8f, volumeSlider.DrawSize.Y * 0.5f));

            MoveMouseTo(start);
            PressButton(MouseButton.Left);
            MoveMouseTo(mid);
            MoveMouseTo(end);
            ReleaseButton(MouseButton.Left);
        });

        AddAssert("Volume slider scrubbed near 0.80", () =>
        {
            TestAssert.NotNull(volumeSlider);
            TestAssert.True(volumeSlider.Value > 0.72f && volumeSlider.Value < 0.88f);
        });
    }

    /// <summary>
    /// Verifies precision stepping via keyboard navigation (<see cref="Key.Right"/>, <see cref="Key.Left"/>, <see cref="Key.Home"/>, <see cref="Key.End"/>).
    /// </summary>
    [TestScenario("Stepped integer keyboard navigation", Order = 2)]
    public void SteppedIntegerKeyboardNavigation()
    {
        AddStep("Focus stepped integer slider and navigate with Right, Left, End, and Home keys", () =>
        {
            TestAssert.NotNull(steppedSlider);

            Click(steppedSlider);
            TestAssert.True(steppedSlider.HasFocus);

            steppedSlider.Value = 40;
            TapKey(Key.Right);
            TestAssert.Equal(50, steppedSlider.Value);

            TapKey(Key.Left);
            TestAssert.Equal(40, steppedSlider.Value);

            TapKey(Key.End);
            TestAssert.Equal(100, steppedSlider.Value);

            TapKey(Key.Home);
            TestAssert.Equal(0, steppedSlider.Value);

            TapKey(Key.Right);
            TapKey(Key.Right);
        });

        AddAssert("Stepped integer slider respected precision 10 across keyboard navigation", () =>
        {
            TestAssert.NotNull(steppedSlider);
            TestAssert.Equal(20, steppedSlider.Value);
        });
    }

    /// <summary>
    /// Verifies vertical slider pointer seeking and disabled slider input rejection.
    /// </summary>
    [TestScenario("Vertical seek & disabled guard", Order = 3)]
    public void VerticalAndDisabledGuard()
    {
        AddStep("Click near top of vertical slider and attempt clicking disabled slider", () =>
        {
            TestAssert.NotNull(verticalSlider);
            TestAssert.NotNull(disabledSlider);

            var topPoint = verticalSlider.ToScreenSpace(new Vector2(verticalSlider.DrawSize.X * 0.5f, verticalSlider.DrawSize.Y * 0.15f));
            Click(MouseButton.Left, topPoint);

            var disabledRight = disabledSlider.ToScreenSpace(new Vector2(disabledSlider.DrawSize.X * 0.9f, disabledSlider.DrawSize.Y * 0.5f));
            Click(MouseButton.Left, disabledRight);
        });

        AddAssert("Vertical slider moved toward high end and disabled slider stayed unchanged", () =>
        {
            TestAssert.NotNull(verticalSlider);
            TestAssert.NotNull(disabledSlider);

            TestAssert.True(verticalSlider.NormalizedValue > 0.7);
            TestAssert.True(MathF.Abs(disabledSlider.Value - 0.35f) < 0.001f);
            TestAssert.False(disabledSlider.HasFocus);
        });
    }

    private static SpriteText createCaption(string text)
        => new()
        {
            Text = text,
            Font = new FontUsage(size: 12f),
            Color = Color4.FromRgba(0x8B949EFF),
        };

    private void updateSummary()
    {
        if (summaryText is null || volumeSlider is null || steppedSlider is null || verticalSlider is null)
            return;

        summaryText.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Vol {(int)MathF.Round(volumeSlider.Value * 100f)}% | Int {steppedSlider.Value} | Vert {(int)MathF.Round(verticalSlider.Value * 100f)}%");
    }
}
