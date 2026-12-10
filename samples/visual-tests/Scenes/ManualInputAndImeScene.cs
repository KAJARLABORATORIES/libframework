using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Samples.VisualTests.Scenes;

/// <summary>
/// Visual test exercising synthetic pointer, keyboard, and IME text steps in <see cref="ManualInputTestScene"/>,
/// also supporting live interaction when <c>Live: ON</c> is toggled in <see cref="Browser.TestBrowserGame"/>.
/// </summary>
[TestScene(Name = "Pointer, Keyboard & IME", Group = "Input")]
public sealed partial class ManualInputAndImeScene : ManualInputTestScene
{
    private Button? interactiveButton;
    private TextBox? textBox;
    private SpriteText? counterLabel;
    private int clickCount;

    /// <summary>
    /// Initializes a new instance of the <see cref="ManualInputAndImeScene"/> class.
    /// </summary>
    public ManualInputAndImeScene()
    {
        AddStep("Mount interactive button and TextBox", () =>
        {
            Clear();
            clickCount = 0;

            var flow = new FillFlowContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Direction = FillDirection.Vertical,
                Width = 360f,
                AutoSizeAxes = Axes.Y,
                Spacing = new Vector2(0f, 12f),
            };

            counterLabel = new SpriteText
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Font = new FontUsage(size: 15f),
                Color = Color4.FromRgba(0xE6EDF3FF),
                Text = "Clicks: 0",
            };

            interactiveButton = new Button
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Size = new Vector2(180f, 40f),
                Text = "Click Target",
                Font = new FontUsage(size: 14f, weight: "SemiBold"),
                Action = () =>
                {
                    clickCount++;
                    counterLabel?.Text = string.Create(CultureInfo.InvariantCulture, $"Clicks: {clickCount}");
                },
            };

            textBox = new TextBox
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Size = new Vector2(300f, 38f),
                PlaceholderText = "Type here or run steps...",
                Font = new FontUsage(size: 14f),
            };

            flow.Add(counterLabel);
            flow.Add(interactiveButton);
            flow.Add(textBox);
            Add(flow);
        });

        AddStep("Move pointer onto button", () =>
        {
            TestAssert.NotNull(interactiveButton);
            MoveMouseTo(interactiveButton);
        });

        AddAssert("Button receives hover", () =>
        {
            TestAssert.NotNull(interactiveButton);
            TestAssert.True(interactiveButton.IsHovered);
        });

        AddStep("Click button", () =>
        {
            TestAssert.NotNull(interactiveButton);
            Click(interactiveButton);
        });

        AddAssert("Button click handler incremented counter", () => TestAssert.Equal(1, clickCount));

        AddStep("Focus TextBox, test IME composition, and commit text", () =>
        {
            TestAssert.NotNull(textBox);
            Click(textBox);
            EditText("ka", start: 0, length: 2);
            EditText(string.Empty);
            TypeText("kajarlabs");
            TapKey(Key.Enter);
        });

        AddAssert("TextBox holds committed text", () =>
        {
            TestAssert.NotNull(textBox);
            TestAssert.Equal("kajarlabs", textBox.Text);
        });
    }
}
