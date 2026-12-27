using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.DevTools.Snapshots;

/// <summary>
/// Axis-aligned bounding box in screen space.
/// </summary>
public readonly record struct BoundsSnapshot(float X, float Y, float Width, float Height)
{
    /// <summary>
    /// Creates a <see cref="BoundsSnapshot"/> from the axis-aligned bounding box of a <see cref="Quad"/>.
    /// </summary>
    public static BoundsSnapshot FromQuad(in Quad quad)
    {
        var minX = MathF.Min(MathF.Min(quad.TopLeft.X, quad.TopRight.X), MathF.Min(quad.BottomLeft.X, quad.BottomRight.X));
        var minY = MathF.Min(MathF.Min(quad.TopLeft.Y, quad.TopRight.Y), MathF.Min(quad.BottomLeft.Y, quad.BottomRight.Y));
        var maxX = MathF.Max(MathF.Max(quad.TopLeft.X, quad.TopRight.X), MathF.Max(quad.BottomLeft.X, quad.BottomRight.X));
        var maxY = MathF.Max(MathF.Max(quad.TopLeft.Y, quad.TopRight.Y), MathF.Max(quad.BottomLeft.Y, quad.BottomRight.Y));
        return new BoundsSnapshot(minX, minY, maxX - minX, maxY - minY);
    }
}

/// <summary>
/// Immutable snapshot of a single <see cref="Drawable"/> node in the scene graph.
/// </summary>
public sealed record DrawableNodeSnapshot(
    long Id,
    long? ParentId,
    string TypeName,
    string FullTypeName,
    float Depth,
    float Alpha,
    bool IsPresent,
    LoadState LoadState,
    float PositionX,
    float PositionY,
    float SizeX,
    float SizeY,
    float DrawSizeX,
    float DrawSizeY,
    BoundsSnapshot ScreenSpaceBounds,
    bool Masking,
    string? Text,
    int ChildCount,
    IReadOnlyList<DrawableNodeSnapshot> Children);

/// <summary>
/// Immutable snapshot of the active scene graph rooted at <see cref="Game.Root"/>.
/// </summary>
public sealed record SceneGraphSnapshot(
    string GameTypeName,
    int TotalVisitedNodes,
    bool Truncated,
    DrawableNodeSnapshot Root);

/// <summary>
/// Immutable detailed inspection snapshot for a single <see cref="Drawable"/>.
/// </summary>
public sealed record DrawableDetailSnapshot(
    long Id,
    long? ParentId,
    string TypeName,
    string FullTypeName,
    float Depth,
    float Alpha,
    bool IsPresent,
    LoadState LoadState,
    float PositionX,
    float PositionY,
    float SizeX,
    float SizeY,
    float DrawSizeX,
    float DrawSizeY,
    float LayoutSizeX,
    float LayoutSizeY,
    float Rotation,
    float ScaleX,
    float ScaleY,
    Anchor Anchor,
    Anchor Origin,
    Axes RelativePositionAxes,
    Axes RelativeSizeAxes,
    Color4 Color,
    BoundsSnapshot ScreenSpaceBounds,
    bool HasFocus,
    bool IsHovered,
    bool IsComposite,
    bool Masking,
    Axes AutoSizeAxes,
    MarginPadding Padding,
    string? Text,
    int ChildCount,
    IReadOnlyList<long> ChildIds);

/// <summary>
/// Immutable summary of a <see cref="Drawable"/> returned from a scene search query.
/// </summary>
public sealed record DrawableMatchSnapshot(
    long Id,
    long? ParentId,
    string TypeName,
    string FullTypeName,
    bool IsPresent,
    float Alpha,
    BoundsSnapshot ScreenSpaceBounds,
    string? Text);
