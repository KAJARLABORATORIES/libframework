using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.GoDino.Graphics;

/// <summary>
/// Scales a fixed 16:9 virtual coordinate canvas (1920x1080 FHD by default) uniformly to fit any
/// parent viewport while preserving aspect ratio and centering with letterboxing.
/// </summary>
internal sealed class AspectScaleContainer : Container
{
    public const float DEFAULT_VIRTUAL_WIDTH = 1920f;
    public const float DEFAULT_VIRTUAL_HEIGHT = 1080f;

    private readonly Container content;
    private Vector2 lastObservedDrawSize = new(-1f, -1f);

    public AspectScaleContainer(Vector2? virtualSize = null)
    {
        VirtualSize = virtualSize ?? new Vector2(DEFAULT_VIRTUAL_WIDTH, DEFAULT_VIRTUAL_HEIGHT);

        if (VirtualSize.X <= 0f || VirtualSize.Y <= 0f)
            throw new ArgumentOutOfRangeException(nameof(virtualSize), VirtualSize, "Virtual size must be positive.");

        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;

        AddInternal(new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.FromRgba(0x0A0D12FF),
            Depth = 10f,
        });

        content = new Container
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = VirtualSize,
            Masking = true,
            Depth = 0f,
        };

        AddInternal(content);
    }

    public Vector2 VirtualSize { get; }

    public float CurrentScale => content.Scale.X;

    protected override Container<Drawable> Content => content;

    protected override void Update()
    {
        base.Update();

        var available = DrawSize;
        if (available == lastObservedDrawSize)
            return;

        lastObservedDrawSize = available;

        if (available.X <= 0f || available.Y <= 0f)
        {
            content.Scale = Vector2.Zero;
            return;
        }

        var scaleX = available.X / VirtualSize.X;
        var scaleY = available.Y / VirtualSize.Y;
        var uniformScale = MathF.Max(0f, MathF.Min(scaleX, scaleY));
        content.Scale = new Vector2(uniformScale);
    }
}
