using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.DevTools.Snapshots;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.DevTools.UI.Controls;

/// <summary>
/// Compact Next.js DevIndicators / Nuxt DevTools style floating status pill.
/// Supports 6 screen anchor positions, hover auto-fade, live FPS/frame-time readout,
/// warning/error counters, and live MCP server status.
/// </summary>
internal sealed class FloatingPillControl : CompositeDrawable
{
    private readonly Box statusDot;
    private readonly SpriteText fpsText;
    private readonly SpriteText msText;
    private readonly ClickableContainer mcpButton;
    private readonly Box mcpDot;
    private readonly SpriteText mcpText;
    private readonly ClickableContainer warnButton;
    private readonly SpriteText warnText;
    private readonly ClickableContainer errorButton;
    private readonly SpriteText errorText;

    private bool autoFadeEnabled;
    private float idleOpacity;
    private bool isPointerOver;

    public FloatingPillControl(
        bool autoFadeEnabled,
        float idleOpacity,
        bool showMcpBadge,
        Action onOpenDrawer,
        Action onOpenLogsWarnings,
        Action onOpenLogsErrors,
        Action onOpenMcp)
    {
        this.autoFadeEnabled = autoFadeEnabled;
        this.idleOpacity = idleOpacity;

        Size = new Vector2(showMcpBadge ? 344f : 276f, DevToolsTheme.PILL_HEIGHT);
        Masking = true;

        // Subtle outer border + dark pill background.
        AddInternal(new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = DevToolsTheme.BORDER_SUBTLE,
        });

        AddInternal(new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = new MarginPadding(1f),
            Child = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = DevToolsTheme.SURFACE_PANEL,
            },
        });

        statusDot = new Box
        {
            Size = new Vector2(8f, 8f),
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Color = DevToolsTheme.STATUS_GREEN,
        };

        fpsText = new SpriteText
        {
            Text = "--fps",
            Font = DevToolsTheme.FONT_SMALL,
            Color = DevToolsTheme.TEXT_PRIMARY,
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
        };

        msText = new SpriteText
        {
            Text = "--ms",
            Font = DevToolsTheme.FONT_SMALL,
            Color = DevToolsTheme.TEXT_MUTED,
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
        };

        var mainTrigger = new ClickableContainer
        {
            AutoSizeAxes = Axes.X,
            RelativeSizeAxes = Axes.Y,
            Height = 1f,
            Action = onOpenDrawer,
            Child = new FillFlowContainer
            {
                AutoSizeAxes = Axes.X,
                RelativeSizeAxes = Axes.Y,
                Height = 1f,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(6f, 0f),
                Children = [statusDot, fpsText, msText],
            },
        };

        mcpDot = new Box
        {
            Size = new Vector2(6f, 6f),
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Color = DevToolsTheme.TEXT_MUTED,
        };

        mcpText = new SpriteText
        {
            Text = "MCP",
            Font = DevToolsTheme.FONT_SMALL,
            Color = DevToolsTheme.TEXT_MUTED,
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
        };

        mcpButton = new ClickableContainer
        {
            Size = new Vector2(62f, 22f),
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Padding = new MarginPadding { Left = 6f, Right = 6f },
            Action = onOpenMcp,
            Alpha = showMcpBadge ? 1f : 0f,
            Children =
            [
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Size = Vector2.One,
                    Color = DevToolsTheme.STATUS_GREEN_TINT,
                },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.X,
                    RelativeSizeAxes = Axes.Y,
                    Height = 1f,
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(4f, 0f),
                    Children = [mcpDot, mcpText],
                },
            ],
        };

        warnText = new SpriteText
        {
            Text = "W:0",
            Font = DevToolsTheme.FONT_SMALL,
            Color = DevToolsTheme.STATUS_YELLOW,
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
        };

        warnButton = new ClickableContainer
        {
            Size = new Vector2(42f, 22f),
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Action = onOpenLogsWarnings,
            Children =
            [
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Size = Vector2.One,
                    Color = DevToolsTheme.STATUS_YELLOW_TINT,
                },
                warnText,
            ],
        };

        errorText = new SpriteText
        {
            Text = "E:0",
            Font = DevToolsTheme.FONT_SMALL,
            Color = DevToolsTheme.STATUS_RED,
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
        };

        errorButton = new ClickableContainer
        {
            Size = new Vector2(42f, 22f),
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Action = onOpenLogsErrors,
            Children =
            [
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Size = Vector2.One,
                    Color = DevToolsTheme.STATUS_RED_TINT,
                },
                errorText,
            ],
        };

        var expandBtn = DevToolsTheme.CreateHeaderButton("▲", 24f, onOpenDrawer);
        expandBtn.Anchor = Anchor.CentreLeft;
        expandBtn.Origin = Anchor.CentreLeft;

        var flow = new FillFlowContainer
        {
            AutoSizeAxes = Axes.X,
            RelativeSizeAxes = Axes.Y,
            Height = 1f,
            Direction = FillDirection.Horizontal,
            Spacing = new Vector2(8f, 0f),
            Padding = new MarginPadding { Left = 10f, Right = 10f },
            Children =
            [
                mainTrigger,
                createDivider(),
                mcpButton,
                warnButton,
                errorButton,
                createDivider(),
                expandBtn,
            ],
        };

        if (!showMcpBadge)
            flow.Remove(mcpButton, disposeImmediately: false);

        AddInternal(flow);
        applyOpacity();
    }

    public void ApplyPosition(DevToolsPillPosition position)
    {
        const float margin = DevToolsTheme.PILL_MARGIN;

        switch (position)
        {
            case DevToolsPillPosition.BottomLeft:
                Anchor = Anchor.BottomLeft;
                Origin = Anchor.BottomLeft;
                Position = new Vector2(margin, -margin);
                break;
            case DevToolsPillPosition.BottomRight:
                Anchor = Anchor.BottomRight;
                Origin = Anchor.BottomRight;
                Position = new Vector2(-margin, -margin);
                break;
            case DevToolsPillPosition.TopLeft:
                Anchor = Anchor.TopLeft;
                Origin = Anchor.TopLeft;
                Position = new Vector2(margin, margin);
                break;
            case DevToolsPillPosition.TopCenter:
                Anchor = Anchor.TopCentre;
                Origin = Anchor.TopCentre;
                Position = new Vector2(0f, margin);
                break;
            case DevToolsPillPosition.TopRight:
                Anchor = Anchor.TopRight;
                Origin = Anchor.TopRight;
                Position = new Vector2(-margin, margin);
                break;
            default:
                Anchor = Anchor.BottomCentre;
                Origin = Anchor.BottomCentre;
                Position = new Vector2(0f, -margin);
                break;
        }
    }

    public void SetAutoFade(bool enabled, float idleOpacityValue)
    {
        autoFadeEnabled = enabled;
        idleOpacity = idleOpacityValue;
        applyOpacity();
    }

    public void UpdateTelemetry(
        FrameStatsSnapshot stats,
        int warningCount,
        int errorCount,
        McpActivitySnapshot? mcp)
    {
        var drawElapsed = stats.DrawThread.ElapsedFrameTimeMs;
        var fps = drawElapsed > 0.001 ? Math.Clamp(1000.0 / drawElapsed, 0.0, 9999.0) : 0.0;
        var drawWork = stats.DrawThread.LastWorkDurationMs;

        fpsText.Text = string.Create(CultureInfo.InvariantCulture, $"{fps:0}fps");
        msText.Text = string.Create(CultureInfo.InvariantCulture, $"{drawWork:0.00}ms");

        statusDot.Color = drawWork > 16.0
            ? DevToolsTheme.STATUS_RED
            : drawWork > 8.0
                ? DevToolsTheme.STATUS_YELLOW
                : DevToolsTheme.STATUS_GREEN;

        warnText.Text = string.Create(CultureInfo.InvariantCulture, $"W:{warningCount}");
        errorText.Text = string.Create(CultureInfo.InvariantCulture, $"E:{errorCount}");

        if (mcp is not null)
        {
            mcpDot.Color = mcp.IsRunning ? DevToolsTheme.STATUS_GREEN : DevToolsTheme.TEXT_MUTED;
            mcpText.Color = mcp.IsRunning ? DevToolsTheme.STATUS_GREEN : DevToolsTheme.TEXT_MUTED;
            mcpText.Text = string.Create(CultureInfo.InvariantCulture, $"MCP {mcp.TotalCalls}");
        }
    }

    protected override bool OnHover(HoverEvent e)
    {
        isPointerOver = true;
        applyOpacity();
        return true;
    }

    protected override void OnHoverLost(HoverLostEvent e)
    {
        isPointerOver = false;
        applyOpacity();
        base.OnHoverLost(e);
    }

    private void applyOpacity()
    {
        Alpha = !autoFadeEnabled || isPointerOver ? 1f : idleOpacity;
    }

    private static Box createDivider()
        => new()
        {
            Size = new Vector2(1f, 14f),
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Color = DevToolsTheme.BORDER_SUBTLE,
        };
}
