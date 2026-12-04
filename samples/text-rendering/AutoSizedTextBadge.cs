using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Samples.TextRendering;

internal sealed class AutoSizedTextBadge : Container
{
    private readonly Box background;
    private readonly Container content;

    public AutoSizedTextBadge(
        Color4 backgroundColor,
        MarginPadding padding,
        string text,
        FontUsage font,
        Color4 textColor,
        bool useFullGlyphHeight = true)
    {
        AutoSizeAxes = Axes.Both;

        background = new Box
        {
            Color = backgroundColor,
            Depth = 10f,
        };

        Label = new SpriteText
        {
            Text = text,
            Font = font,
            Color = textColor,
            UseFullGlyphHeight = useFullGlyphHeight,
            ShadowOffset = new Vector2(1f, 1.5f),
        };

        content = new Container
        {
            AutoSizeAxes = Axes.Both,
            Padding = padding,
        };
        content.Add(Label);

        AddRange([background, content]);
    }

    public SpriteText Label { get; }

    protected override void UpdateAfterChildren()
    {
        base.UpdateAfterChildren();
        background.Size = content.DrawSize;
    }
}
