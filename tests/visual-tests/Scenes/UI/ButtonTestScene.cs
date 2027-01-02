using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.VisualTests.Scenes.UI;

/// <summary>
/// Visual test verifying <see cref="Button"/> resting, hovered, pressed, focused, and disabled states,
/// uniform and pill <see cref="CornerRadius"/>, <see cref="Button.FocusBorderThickness"/>, dynamic
/// <see cref="Button.Text"/> updates, pointer clicks, and keyboard activation (<see cref="Key.Enter"/> / <see cref="Key.Space"/>).
/// </summary>
[TestScene(Name = "Button", Group = "UI")]
public sealed partial class ButtonTestScene : ManualInputTestScene
{
    private Button? primaryButton;
    private Button? pillButton;
    private Button? disabledButton;
    private SpriteText? statusLabel;
    private int primaryClicks;
    private int pillClicks;
    private int disabledClicks;

    /// <inheritdoc />
    protected override void SetUpSteps()
    {
        AddStep("Build Button state and styling showcase", () =>
        {
            Clear();
            primaryClicks = 0;
            pillClicks = 0;
            disabledClicks = 0;

            var layout = new FillFlowContainer
            {
                Position = new Vector2(24f, 24f),
                Direction = FillDirection.Vertical,
                Width = 560f,
                AutoSizeAxes = Axes.Y,
                Spacing = new Vector2(0f, 16f),
            };

            statusLabel = new SpriteText
            {
                Text = "Primary: 0 | Pill: 0 | Disabled: 0",
                Font = new FontUsage(size: 16f, weight: "SemiBold"),
                Color = Color4.FromRgba(0x58A6FFFF),
            };

            var row = new FillFlowContainer
            {
                Direction = FillDirection.Horizontal,
                AutoSizeAxes = Axes.Both,
                Spacing = new Vector2(12f, 0f),
            };

            primaryButton = new Button
            {
                Size = new Vector2(170f, 40f),
                CornerRadius = 8f,
                FocusBorderThickness = 2.5f,
                BackgroundColor = Color4.FromRgba(0x238636FF),
                HoverColor = Color4.FromRgba(0x2EA043FF),
                PressedColor = Color4.FromRgba(0x196C2EFF),
                Text = "Primary Action",
                Font = new FontUsage(size: 14f, weight: "SemiBold"),
                Action = () =>
                {
                    primaryClicks++;
                    updateStatus();
                },
            };

            pillButton = new Button
            {
                Size = new Vector2(170f, 40f),
                CornerRadius = float.MaxValue,
                FocusBorderThickness = 2f,
                BackgroundColor = Color4.FromRgba(0x1F6FEBFF),
                HoverColor = Color4.FromRgba(0x388BFDFF),
                PressedColor = Color4.FromRgba(0x1158C7FF),
                Text = "Pill Button",
                Font = new FontUsage(size: 14f, weight: "SemiBold"),
                Action = () =>
                {
                    pillClicks++;
                    updateStatus();
                },
            };

            disabledButton = new Button
            {
                Size = new Vector2(170f, 40f),
                CornerRadius = 8f,
                Text = "Disabled",
                Font = new FontUsage(size: 14f, weight: "SemiBold"),
                Action = () =>
                {
                    disabledClicks++;
                    updateStatus();
                },
            };
            disabledButton.Enabled.Value = false;

            row.AddRange([primaryButton, pillButton, disabledButton]);
            layout.AddRange([statusLabel, row]);
            Add(layout);
        });
    }

    /// <summary>
    /// Verifies pointer hover, press, click, focus acquisition, and interactive toggle/slider controls.
    /// </summary>
    [TestScenario("Pointer hover, press & click", Order = 1)]
    public void PointerHoverAndClick()
    {
        AddToggleStep("Enable primary button", enabled =>
        {
            primaryButton?.Enabled.Value = enabled;
        }, initialValue: true);

        AddSliderStep("Primary CornerRadius", 0f, 20f, 8f, radius =>
        {
            primaryButton?.CornerRadius = radius;
        });

        AddStep("Hover, press, and click primary button", () =>
        {
            TestAssert.NotNull(primaryButton);

            MoveMouseTo(primaryButton);
            TestAssert.True(primaryButton.IsHovered);

            PressButton(MouseButton.Left);
            TestAssert.True(primaryButton.IsPressed);
            ReleaseButton(MouseButton.Left);
            TestAssert.False(primaryButton.IsPressed);
        });

        AddAssert("Primary button recorded click and acquired focus", () =>
        {
            TestAssert.NotNull(primaryButton);
            TestAssert.Equal(1, primaryClicks);
            TestAssert.True(primaryButton.HasFocus);
        });
    }

    /// <summary>
    /// Verifies keyboard activation via <see cref="Key.Enter"/> and <see cref="Key.Space"/> plus dynamic label updates.
    /// </summary>
    [TestScenario("Keyboard activation (Enter / Space)", Order = 2)]
    public void KeyboardActivation()
    {
        AddStep("Focus primary button via click", () =>
        {
            TestAssert.NotNull(primaryButton);
            Click(primaryButton);
            TestAssert.True(primaryButton.HasFocus);
        });

        AddStep("Activate focused primary button via Enter and Space, and update label text", () =>
        {
            TestAssert.NotNull(primaryButton);

            TapKey(Key.Enter);
            TapKey(Key.Space);
            primaryButton.Text = "Updated Label";
        });

        AddAssert("Keyboard activations and dynamic label update succeeded", () =>
        {
            TestAssert.NotNull(primaryButton);
            TestAssert.Equal(3, primaryClicks);
            TestAssert.Equal("Updated Label", primaryButton.Text);
        });
    }

    /// <summary>
    /// Verifies pill corner rounding, focus handoff, and disabled state input guarding.
    /// </summary>
    [TestScenario("Pill focus & disabled guard", Order = 3)]
    public void PillAndDisabledGuard()
    {
        AddStep("Click pill button and attempt clicking disabled button", () =>
        {
            TestAssert.NotNull(pillButton);
            TestAssert.NotNull(disabledButton);

            Click(pillButton);
            TestAssert.True(pillButton.HasFocus);

            Click(disabledButton);
        });

        AddAssert("Pill button focused with rounding and disabled button ignored input", () =>
        {
            TestAssert.NotNull(pillButton);
            TestAssert.NotNull(disabledButton);

            TestAssert.Equal(1, pillClicks);
            TestAssert.Equal(0, disabledClicks);
            TestAssert.True(pillButton.CornerRadius.HasRounding);
            TestAssert.False(disabledButton.HasFocus);
        });
    }

    private void updateStatus()
        => statusLabel?.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Primary: {primaryClicks} | Pill: {pillClicks} | Disabled: {disabledClicks}");
}
