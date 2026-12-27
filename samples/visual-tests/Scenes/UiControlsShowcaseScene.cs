using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Samples.VisualTests.Scenes;

/// <summary>
/// Visual test verifying <see cref="UI"/> containers, buttons, scroll containers, and step controls.
/// </summary>
[TestScene(Name = "UI Controls", Group = "UI")]
public sealed partial class UiControlsShowcaseScene : TestScene
{
    private FillFlowContainer? buttonRow;
    private TextBox? roundedTextBox;
    private ScrollContainer? scrollContainer;
    private FillFlowContainer? scrollContent;
    private SpriteText? statusLabel;
    private int repeatTicks;

    /// <summary>
    /// Initializes a new instance of the <see cref="UiControlsShowcaseScene"/> class.
    /// </summary>
    public UiControlsShowcaseScene()
    {
        AddStep("Build UI stack", () =>
        {
            Clear();
            repeatTicks = 0;
            TornDown = false;

            var layout = new FillFlowContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Direction = FillDirection.Vertical,
                Width = 420f,
                AutoSizeAxes = Axes.Y,
                Spacing = new Vector2(0f, 12f),
            };

            statusLabel = new SpriteText
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Font = new FontUsage(size: 16f, weight: "SemiBold"),
                Color = Color4.FromRgba(0xE6EDF3FF),
                Text = "UI Controls ready",
            };

            buttonRow = new FillFlowContainer
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Direction = FillDirection.Horizontal,
                AutoSizeAxes = Axes.Both,
                Spacing = new Vector2(8f, 0f),
            };

            rebuildButtons(3);

            roundedTextBox = new TextBox
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Size = new Vector2(360f, 36f),
                CornerRadius = 10f,
                BorderThickness = 1.5f,
                PlaceholderText = "Rounded TextBox with native SDF border...",
            };

            scrollContainer = new ScrollContainer(Direction.Vertical)
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Size = new Vector2(360f, 140f),
                CornerRadius = 10f,
                BorderThickness = 1f,
                BorderColor = Color4.FromRgba(0x30363DFF),
            };

            scrollContent = new FillFlowContainer
            {
                Direction = FillDirection.Vertical,
                RelativeSizeAxes = Axes.X,
                Width = 1f,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding(6f, 6f, 16f, 6f),
                Spacing = new Vector2(0f, 6f),
            };

            for (var i = 0; i < 6; i++)
            {
                scrollContent.Add(new RoundedBox
                {
                    RelativeSizeAxes = Axes.X,
                    Size = new Vector2(1f, 34f),
                    CornerRadius = 6f,
                    Color = i % 2 == 0
                        ? Color4.FromRgba(0x21262DFF)
                        : Color4.FromRgba(0x30363DFF),
                });
            }

            scrollContainer.Add(scrollContent);
            layout.Add(statusLabel);
            layout.Add(buttonRow);
            layout.Add(roundedTextBox);
            layout.Add(scrollContainer);
            Add(layout);
        });

        AddToggleStep("Highlight first row", highlighted =>
        {
            if (scrollContent is { Children.Count: > 0 } && scrollContent.Children[0] is RoundedBox firstRow)
                firstRow.Color = highlighted ? Color4.FromRgba(0x1F6FEBFF) : Color4.FromRgba(0x21262DFF);
        });

        AddSliderStep("Button count", 1, 4, 3, rebuildButtons);

        AddRepeatStep("Pulse repeat step", () => repeatTicks++, count: 3);

        AddAssert("Scroll container overflow, rounded controls, and repeat steps ran", () =>
        {
            TestAssert.NotNull(scrollContainer);
            TestAssert.NotNull(buttonRow);
            TestAssert.NotNull(roundedTextBox);
            TestAssert.Equal(3, repeatTicks);
            TestAssert.Equal(3, buttonRow.Children.Count);
            TestAssert.True(scrollContainer.ScrollableExtent > 0f);
            TestAssert.True(roundedTextBox.CornerRadius.HasRounding);
            TestAssert.True(roundedTextBox.BorderThickness > 0f);
            TestAssert.True(scrollContainer.CornerRadius.HasRounding);
        });

        AddTearDownStep("Mark scene torn down", () => TornDown = true);
    }

    internal bool TornDown { get; private set; }

    private void rebuildButtons(int count)
    {
        if (buttonRow is null)
            return;

        buttonRow.Clear(disposeImmediately: true);

        for (var i = 0; i < count; i++)
        {
            var number = i + 1;
            buttonRow.Add(new Button
            {
                Size = new Vector2(96f, 34f),
                CornerRadius = i == 0 ? float.MaxValue : new CornerRadius(8f),
                FocusBorderThickness = 2f,
                Text = string.Create(CultureInfo.InvariantCulture, $"Action {number}"),
                Font = new FontUsage(size: 13f, weight: "SemiBold"),
                Action = () => statusLabel?.Text = string.Create(CultureInfo.InvariantCulture, $"Clicked Action {number}"),
            });
        }
    }
}
