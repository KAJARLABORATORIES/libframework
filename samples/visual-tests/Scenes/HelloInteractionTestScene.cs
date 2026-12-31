using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Samples.VisualTests.Scenes;

/// <summary>
/// Minimal <see cref="ManualInputTestScene"/> demonstrating synthetic pointer interaction with a <see cref="Button"/>.
/// </summary>
[TestScene(Name = "Hello Interaction", Group = "Getting Started")]
public sealed partial class HelloInteractionTestScene : ManualInputTestScene
{
    private Button? button;
    private SpriteText? statusLabel;
    private int clicks;

    /// <summary>
    /// Initializes a new instance of the <see cref="HelloInteractionTestScene"/> class.
    /// </summary>
    public HelloInteractionTestScene()
    {
        AddStep("Mount interactive button", () =>
        {
            Clear();
            clicks = 0;

            var layout = new FillFlowContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Direction = FillDirection.Vertical,
                AutoSizeAxes = Axes.Both,
                Spacing = new Vector2(0f, 12f),
            };

            statusLabel = new SpriteText
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Text = "Clicks: 0",
                Font = new FontUsage(size: 16f),
                Color = Color4.FromRgba(0xE6EDF3FF),
            };

            button = new Button
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Size = new Vector2(160f, 40f),
                Text = "Click Me",
                Font = new FontUsage(size: 14f, weight: "SemiBold"),
                Action = () =>
                {
                    clicks++;
                    statusLabel?.Text = string.Create(CultureInfo.InvariantCulture, $"Clicks: {clicks}");
                },
            };

            layout.Add(statusLabel);
            layout.Add(button);
            Add(layout);
        });

        AddStep("Hover and click button", () =>
        {
            TestAssert.NotNull(button);
            MoveMouseTo(button);
            Click(button);
        });

        AddAssert("Button recorded click", () =>
        {
            TestAssert.NotNull(button);
            TestAssert.True(button.IsHovered);
            TestAssert.Equal(1, clicks);
        });
    }
}
