using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Samples.VisualTests.Scenes;

/// <summary>
/// Visual test showcasing <see cref="SliderBar{T}"/> (horizontal, vertical, integer stepped, and disabled),
/// <see cref="Checkbox"/>, and <see cref="ToggleSwitch"/> bound to <see cref="BindableNumber{T}"/> and <see cref="BindableBool"/>.
/// </summary>
[TestScene(Name = "Sliders, Checkboxes & Toggles", Group = "UI")]
public sealed partial class SliderAndToggleControlsScene : TestScene
{
    private SliderBar<float>? volumeSlider;
    private SliderBar<int>? steppedSlider;
    private SliderBar<float>? verticalSlider;
    private Checkbox? notificationsCheckbox;
    private ToggleSwitch? darkModeSwitch;
    private SpriteText? summaryText;

    /// <summary>
    /// Initializes a new instance of the <see cref="SliderAndToggleControlsScene"/> class.
    /// </summary>
    public SliderAndToggleControlsScene()
    {
        AddStep("Build slider, checkbox, and toggle showcase", () =>
        {
            Clear();

            var card = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(560f, 320f),
                Masking = true,
                CornerRadius = 14f,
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
                Font = new FontUsage(size: 16f, weight: "SemiBold"),
                Color = Color4.FromRgba(0x58A6FFFF),
            };

            volumeSlider = new SliderBar<float>
            {
                Size = new Vector2(360f, 28f),
                CurrentNumber = new BindableNumber<float>(0.65f)
                {
                    MinValue = 0f,
                    MaxValue = 1f,
                    Precision = 0.01f,
                },
            };

            steppedSlider = new SliderBar<int>
            {
                Size = new Vector2(360f, 28f),
                FillColor = Color4.FromRgba(0x238636FF),
                CurrentNumber = new BindableNumber<int>(40)
                {
                    MinValue = 0,
                    MaxValue = 100,
                    Precision = 10,
                },
            };

            var disabledSlider = new SliderBar<float>
            {
                Size = new Vector2(360f, 28f),
                CurrentNumber = new BindableNumber<float>(0.35f)
                {
                    MinValue = 0f,
                    MaxValue = 1f,
                    Disabled = true,
                },
            };

            notificationsCheckbox = new Checkbox
            {
                LabelText = "Enable desktop notifications",
                Value = true,
            };

            var disabledCheckbox = new Checkbox
            {
                LabelText = "Locked enterprise policy",
                Current = new BindableBool(true) { Disabled = true },
            };

            darkModeSwitch = new ToggleSwitch
            {
                LabelText = "Hardware accelerated effects",
                Value = true,
            };

            var offSwitch = new ToggleSwitch
            {
                LabelText = "Experimental diagnostics",
                Value = false,
            };

            verticalSlider = new SliderBar<float>(Direction.Vertical)
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                X = -32f,
                Size = new Vector2(28f, 220f),
                FillColor = Color4.FromRgba(0xA371F7FF),
                CurrentNumber = new BindableNumber<float>(0.75f)
                {
                    MinValue = 0f,
                    MaxValue = 1f,
                },
            };

            volumeSlider.Current.BindValueChanged(_ => updateSummary());
            steppedSlider.Current.BindValueChanged(_ => updateSummary());
            notificationsCheckbox.Current.BindValueChanged(_ => updateSummary());
            darkModeSwitch.Current.BindValueChanged(_ => updateSummary());
            updateSummary();

            leftColumn.AddRange([
                summaryText,
                volumeSlider,
                steppedSlider,
                disabledSlider,
                notificationsCheckbox,
                disabledCheckbox,
                darkModeSwitch,
                offSwitch,
            ]);

            card.AddRange([leftColumn, verticalSlider]);
            Add(card);
        });

        AddSliderStep("Volume", 0f, 1f, 0.65f, value => volumeSlider?.Value = value);

        AddToggleStep("Hardware effects", enabled => darkModeSwitch?.Value = enabled);

        AddAssert("Sliders, checkboxes, and toggles bound and updated cleanly", () =>
        {
            TestAssert.NotNull(volumeSlider);
            TestAssert.NotNull(steppedSlider);
            TestAssert.NotNull(verticalSlider);
            TestAssert.NotNull(notificationsCheckbox);
            TestAssert.NotNull(darkModeSwitch);

            TestAssert.Equal(40, steppedSlider.Value);
            TestAssert.True(notificationsCheckbox.Value);
            TestAssert.True(verticalSlider.NormalizedValue > 0.7);
        });
    }

    private void updateSummary()
    {
        if (summaryText is null || volumeSlider is null || steppedSlider is null || notificationsCheckbox is null || darkModeSwitch is null)
            return;

        summaryText.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Vol {(int)MathF.Round(volumeSlider.Value * 100f)}% | Step {steppedSlider.Value} | Notify={(notificationsCheckbox.Value ? "On" : "Off")} | FX={(darkModeSwitch.Value ? "On" : "Off")}");
    }
}
