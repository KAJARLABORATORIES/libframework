using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;

namespace kajarlabs.Framework.Samples.VisualTests.Scenes;

/// <summary>
/// Minimal <see cref="TestScene"/> demonstrating setup, toggle/slider controls, and assertions.
/// </summary>
[TestScene(Name = "Hello Box", Group = "Getting Started")]
public sealed partial class HelloBoxTestScene : TestScene
{
    private Box? box;

    /// <summary>
    /// Initializes a new instance of the <see cref="HelloBoxTestScene"/> class.
    /// </summary>
    public HelloBoxTestScene()
    {
        AddStep("Create centered box", () =>
        {
            Clear();

            box = new Box
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(120f, 120f),
                Color = Color4.FromRgba(0x38BDF8FF),
            };

            Add(box);
        });

        AddToggleStep("Highlight accent color", enabled =>
        {
            box?.Color = enabled ? Color4.FromRgba(0xA371F7FF) : Color4.FromRgba(0x38BDF8FF);
        });

        AddSliderStep("Box size", 60, 240, 120, size =>
        {
            box?.Size = new Vector2(size);
        });

        AddAssert("Box is centered and visible", () =>
        {
            TestAssert.NotNull(box);
            TestAssert.True(box.DrawSize.X >= 60f);
            TestAssert.True(box.IsPresent);
        });
    }
}
