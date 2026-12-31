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
/// Visual test verifying <see cref="Checkbox"/> unchecked/checked states, <see cref="ToggleControl.LabelText"/>,
/// pointer click and keyboard toggling, two-way <see cref="BindableBool"/> synchronization, and disabled guards.
/// </summary>
[TestScene(Name = "Checkbox", Group = "UI")]
public sealed partial class CheckboxTestScene : ManualInputTestScene
{
    private BindableBool? sharedOption;
    private Checkbox? primaryCheckbox;
    private Checkbox? mirroredCheckbox;
    private Checkbox? disabledCheckbox;
    private SpriteText? statusLabel;

    /// <summary>
    /// Initializes a new instance of the <see cref="CheckboxTestScene"/> class.
    /// </summary>
    public CheckboxTestScene()
    {
        AddStep("Build Checkbox showcase with shared BindableBool and disabled guard", () =>
        {
            Clear();

            sharedOption = new BindableBool(false);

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
                Color = Color4.FromRgba(0x58A6FFFF),
            };

            primaryCheckbox = new Checkbox
            {
                LabelText = "Enable desktop notifications",
                Current = sharedOption.GetBoundCopy(),
            };

            mirroredCheckbox = new Checkbox
            {
                LabelText = "Mirrored bound copy (stays in sync)",
                Current = sharedOption.GetBoundCopy(),
            };

            disabledCheckbox = new Checkbox
            {
                LabelText = "Locked enterprise policy (Disabled)",
                Current = new BindableBool(true) { Disabled = true },
            };

            sharedOption.BindValueChanged(_ => updateStatus(), runOnceImmediately: true);

            layout.AddRange([statusLabel, primaryCheckbox, mirroredCheckbox, disabledCheckbox]);
            Add(layout);
        });

        AddToggleStep("Shared option value", enabled =>
        {
            sharedOption?.Value = enabled;
        }, initialValue: false);

        AddStep("Click primary checkbox to check it", () =>
        {
            TestAssert.NotNull(primaryCheckbox);
            Click(primaryCheckbox);
        });

        AddAssert("Both bound checkboxes became checked", () =>
        {
            TestAssert.NotNull(sharedOption);
            TestAssert.NotNull(primaryCheckbox);
            TestAssert.NotNull(mirroredCheckbox);

            TestAssert.True(sharedOption.Value);
            TestAssert.True(primaryCheckbox.Value);
            TestAssert.True(mirroredCheckbox.Value);
        });

        AddStep("Toggle focused checkbox via Space key and attempt clicking disabled checkbox", () =>
        {
            TestAssert.NotNull(primaryCheckbox);
            TestAssert.NotNull(disabledCheckbox);

            TestAssert.True(primaryCheckbox.HasFocus);
            TapKey(Key.Space);

            Click(disabledCheckbox);
        });

        AddAssert("Keyboard Space toggled off and disabled checkbox stayed locked on", () =>
        {
            TestAssert.NotNull(sharedOption);
            TestAssert.NotNull(primaryCheckbox);
            TestAssert.NotNull(mirroredCheckbox);
            TestAssert.NotNull(disabledCheckbox);

            TestAssert.False(sharedOption.Value);
            TestAssert.False(primaryCheckbox.Value);
            TestAssert.False(mirroredCheckbox.Value);
            TestAssert.True(disabledCheckbox.Value);
            TestAssert.False(disabledCheckbox.HasFocus);
        });
    }

    private void updateStatus()
    {
        if (statusLabel is not null && sharedOption is not null)
        {
            statusLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"SharedOption = {(sharedOption.Value ? "Checked" : "Unchecked")}");
        }
    }
}
