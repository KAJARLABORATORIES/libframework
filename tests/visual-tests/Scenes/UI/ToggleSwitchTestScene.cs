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
/// Visual test verifying <see cref="ToggleSwitch"/> off/on states, <see cref="ToggleControl.LabelText"/>,
/// pointer click and keyboard toggling, two-way <see cref="BindableBool"/> synchronization, and disabled guards.
/// </summary>
[TestScene(Name = "ToggleSwitch", Group = "UI")]
public sealed partial class ToggleSwitchTestScene : ManualInputTestScene
{
    private BindableBool? sharedSwitchState;
    private ToggleSwitch? primarySwitch;
    private ToggleSwitch? mirroredSwitch;
    private ToggleSwitch? disabledSwitch;
    private SpriteText? statusLabel;

    /// <summary>
    /// Initializes a new instance of the <see cref="ToggleSwitchTestScene"/> class.
    /// </summary>
    public ToggleSwitchTestScene()
    {
        AddStep("Build ToggleSwitch showcase with shared BindableBool and disabled state", () =>
        {
            Clear();

            sharedSwitchState = new BindableBool(true);

            var layout = new FillFlowContainer
            {
                Position = new Vector2(24f, 24f),
                Direction = FillDirection.Vertical,
                Width = 520f,
                AutoSizeAxes = Axes.Y,
                Spacing = new Vector2(0f, 14f),
            };

            statusLabel = new SpriteText
            {
                Font = new FontUsage(size: 16f, weight: "SemiBold"),
                Color = Color4.FromRgba(0x7EE787FF),
            };

            primarySwitch = new ToggleSwitch
            {
                LabelText = "Hardware accelerated effects",
                Current = sharedSwitchState.GetBoundCopy(),
            };

            mirroredSwitch = new ToggleSwitch
            {
                LabelText = "Mirrored switch (two-way bound)",
                Current = sharedSwitchState.GetBoundCopy(),
            };

            disabledSwitch = new ToggleSwitch
            {
                LabelText = "Locked diagnostic mode (Disabled)",
                Current = new BindableBool(false) { Disabled = true },
            };

            sharedSwitchState.BindValueChanged(_ => updateStatus(), runOnceImmediately: true);

            layout.AddRange([statusLabel, primarySwitch, mirroredSwitch, disabledSwitch]);
            Add(layout);
        });

        AddToggleStep("Hardware effects", enabled =>
        {
            sharedSwitchState?.Value = enabled;
        }, initialValue: true);

        AddStep("Click primary switch to turn it off", () =>
        {
            TestAssert.NotNull(primarySwitch);
            Click(primarySwitch);
        });

        AddAssert("Both bound switches updated to off", () =>
        {
            TestAssert.NotNull(sharedSwitchState);
            TestAssert.NotNull(primarySwitch);
            TestAssert.NotNull(mirroredSwitch);

            TestAssert.False(sharedSwitchState.Value);
            TestAssert.False(primarySwitch.Value);
            TestAssert.False(mirroredSwitch.Value);
        });

        AddStep("Toggle focused switch back on via Enter key and test disabled switch guard", () =>
        {
            TestAssert.NotNull(primarySwitch);
            TestAssert.NotNull(disabledSwitch);

            TestAssert.True(primarySwitch.HasFocus);
            TapKey(Key.Enter);
            Click(disabledSwitch);
        });

        AddAssert("Keyboard Enter toggled on and disabled switch remained off", () =>
        {
            TestAssert.NotNull(sharedSwitchState);
            TestAssert.NotNull(primarySwitch);
            TestAssert.NotNull(mirroredSwitch);
            TestAssert.NotNull(disabledSwitch);

            TestAssert.True(sharedSwitchState.Value);
            TestAssert.True(primarySwitch.Value);
            TestAssert.True(mirroredSwitch.Value);
            TestAssert.False(disabledSwitch.Value);
            TestAssert.False(disabledSwitch.HasFocus);
        });
    }

    private void updateStatus()
    {
        if (statusLabel is not null && sharedSwitchState is not null)
        {
            statusLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"Effects = {(sharedSwitchState.Value ? "ON" : "OFF")}");
        }
    }
}
