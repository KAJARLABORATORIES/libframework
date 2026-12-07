namespace kajarlabs.Framework.UI;

/// <summary>
/// Specifies the primary direction in which a <see cref="FillFlowContainer{T}"/> arranges its children.
/// </summary>
public enum FillDirection
{
    /// <summary>
    /// Flows children horizontally across rows, wrapping onto a new row when the available width is exceeded.
    /// </summary>
    Full,

    /// <summary>
    /// Flows children sequentially in a single horizontal row.
    /// </summary>
    Horizontal,

    /// <summary>
    /// Flows children sequentially in a single vertical column.
    /// </summary>
    Vertical,
}
