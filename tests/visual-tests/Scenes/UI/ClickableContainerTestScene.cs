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
/// Visual test verifying <see cref="ClickableContainer"/> hover, pressed state (<see cref="ClickableContainer.IsPressed"/>),
/// pointer click, <see cref="ClickableContainer.TriggerClick"/>, keyboard activation (<see cref="Key.Enter"/> and
/// <see cref="Key.Space"/>), focus gating, and <see cref="ClickableContainer.Enabled"/> blocking.
/// </summary>
[TestScene(Name = "ClickableContainer", Group = "UI")]
public sealed partial class ClickableContainerTestScene : ManualInputTestScene
{
    private DemoClickableCard? activeCard;
    private DemoClickableCard? disabledCard;
    private SpriteText? statusText;
    private int activeCount;
    private int disabledCount;

    /// <summary>
    /// Initializes a new instance of the <see cref="ClickableContainerTestScene"/> class.
    /// </summary>
    public ClickableContainerTestScene()
    {
        AddStep("Mount enabled and disabled ClickableContainer cards", () =>
        {
            Clear();
            activeCount = 0;
            disabledCount = 0;

            statusText = new SpriteText
            {
                Position = new Vector2(24f, 20f),
                Text = "Activations: active=0 | disabled=0",
                Font = new FontUsage(size: 16f, weight: "SemiBold"),
                Color = Color4.FromRgba(0xE6EDF3FF),
            };

            activeCard = new DemoClickableCard("Interactive Card")
            {
                Position = new Vector2(24f, 64f),
                Size = new Vector2(260f, 92f),
                Action = () =>
                {
                    activeCount++;
                    updateStatus();
                },
            };

            disabledCard = new DemoClickableCard("Disabled Card")
            {
                Position = new Vector2(308f, 64f),
                Size = new Vector2(260f, 92f),
                Action = () =>
                {
                    disabledCount++;
                    updateStatus();
                },
            };
            disabledCard.Enabled.Value = false;

            AddRange([statusText, activeCard, disabledCard]);
        });

        AddToggleStep("Enable active card", enabled =>
        {
            activeCard?.Enabled.Value = enabled;
        }, initialValue: true);

        AddStep("Hover, press, and click active card", () =>
        {
            TestAssert.NotNull(activeCard);

            MoveMouseTo(activeCard);
            TestAssert.True(activeCard.IsHovered);

            PressButton(MouseButton.Left);
            TestAssert.True(activeCard.IsPressed);
            ReleaseButton(MouseButton.Left);
            TestAssert.False(activeCard.IsPressed);
        });

        AddAssert("Pointer click activated card and granted focus", () =>
        {
            TestAssert.NotNull(activeCard);
            TestAssert.Equal(1, activeCount);
            TestAssert.True(activeCard.HasFocus);
        });

        AddStep("Activate focused card via Enter, Space, and TriggerClick", () =>
        {
            TestAssert.NotNull(activeCard);

            TapKey(Key.Enter);
            TapKey(Key.Space);
            TestAssert.True(activeCard.TriggerClick());
        });

        AddAssert("Keyboard and programmatic activations incremented counter", () =>
        {
            TestAssert.Equal(4, activeCount);
        });

        AddStep("Attempt pointer click and TriggerClick on disabled card", () =>
        {
            TestAssert.NotNull(disabledCard);

            Click(disabledCard);
            TestAssert.False(disabledCard.HasFocus);
            TestAssert.False(disabledCard.AcceptsFocus);
            TestAssert.False(disabledCard.TriggerClick());
        });

        AddAssert("Disabled ClickableContainer blocked all activations and focus", () =>
        {
            TestAssert.Equal(0, disabledCount);
        });

        AddStep("Disable active card dynamically and verify focus is released", () =>
        {
            TestAssert.NotNull(activeCard);

            activeCard.Enabled.Value = false;
            TestAssert.False(activeCard.AcceptsFocus);
            Click(activeCard);
            TestAssert.False(activeCard.TriggerClick());
            activeCard.Enabled.Value = true;
        });

        AddAssert("Dynamic Enabled toggle gated activations cleanly", () =>
        {
            TestAssert.NotNull(activeCard);
            TestAssert.Equal(4, activeCount);
            TestAssert.True(activeCard.Enabled.Value);
        });
    }

    private void updateStatus()
        => statusText?.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Activations: active={activeCount} | disabled={disabledCount}");

    private sealed class DemoClickableCard : ClickableContainer
    {
        private readonly RoundedBox background;

        public DemoClickableCard(string title)
        {
            background = new RoundedBox
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                CornerRadius = 10f,
                Color = Color4.FromRgba(0x21262DFF),
                BorderThickness = 2f,
                BorderColor = Color4.FromRgba(0x30363DFF),
            };

            Add(background);
            Add(new SpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Text = title,
                Font = new FontUsage(size: 15f, weight: "SemiBold"),
                Color = Color4.FromRgba(0xE6EDF3FF),
            });
        }

        protected override void UpdateVisualState()
        {
            if (!Enabled.Value)
            {
                background.Color = Color4.FromRgba(0x161B22FF);
                background.BorderColor = Color4.FromRgba(0x21262DFF);
                Alpha = 0.55f;
                return;
            }

            Alpha = 1f;
            background.Color = IsPressed
                ? Color4.FromRgba(0x1F6FEBFF)
                : IsHovered
                    ? Color4.FromRgba(0x30363DFF)
                    : Color4.FromRgba(0x21262DFF);
            background.BorderColor = HasFocus
                ? Color4.FromRgba(0x58A6FFFF)
                : Color4.FromRgba(0x30363DFF);
        }
    }
}
