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
/// Uses fixed-width telemetry slots so live FPS/ms updates never cause horizontal layout jitter.
/// </summary>
internal sealed class FloatingPillControl : CompositeDrawable
{
    private readonly Box statusDot;
    private readonly SpriteText fpsText;
    private readonly SpriteText msText;
    private readonly ClickableContainer? mcpButton;
    private readonly Box? mcpDot;
    private readonly SpriteText? mcpText;
    private readonly SpriteText warnText;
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

        Size = new Vector2(showMcpBadge ? 348f : 274f, DevToolsTheme.PILL_HEIGHT);
        Masking = true;

        // Crisp 1px border + dark translucent pill surface.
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
            Position = new Vector2(0f, 0f),
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Color = DevToolsTheme.STATUS_GREEN,
        };

        fpsText = new SpriteText
        {
            Text = " --fps",
            Font = DevToolsTheme.FONT_SMALL,
            Color = DevToolsTheme.TEXT_PRIMARY,
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
        };

        msText = new SpriteText
        {
            Text = "0.00ms",
            Font = DevToolsTheme.FONT_SMALL,
            Color = DevToolsTheme.TEXT_MUTED,
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
        };

        // Fixed-width telemetry container prevents horizontal layout jitter when digits change.
        var mainTrigger = new ClickableContainer
        {
            Size = new Vector2(118f, DevToolsTheme.PILL_HEIGHT - 2f),
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Action = onOpenDrawer,
            Children =
            [
                statusDot,
                new Container
                {
                    Position = new Vector2(14f, 0f),
                    Size = new Vector2(46f, 20f),
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Masking = true,
                    Child = fpsText,
                },
                new Container
                {
                    Position = new Vector2(62f, 0f),
                    Size = new Vector2(54f, 20f),
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Masking = true,
                    Child = msText,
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

        var warnButton = new ClickableContainer
        {
            Size = new Vector2(42f, 20f),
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

        var errorButton = new ClickableContainer
        {
            Size = new Vector2(42f, 20f),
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

        var expandBtn = DevToolsTheme.CreateHeaderButton("^", 24f, onOpenDrawer);
        expandBtn.Size = new Vector2(24f, 20f);
        expandBtn.Anchor = Anchor.CentreLeft;
        expandBtn.Origin = Anchor.CentreLeft;

        var items = new List<Drawable>(7)
        {
            mainTrigger,
            createDivider(),
        };

        if (showMcpBadge)
        {
            mcpDot = new Box
            {
                Size = new Vector2(6f, 6f),
                Position = new Vector2(6f, 0f),
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Color = DevToolsTheme.TEXT_MUTED,
            };

            mcpText = new SpriteText
            {
                Text = "MCP 0",
                Font = DevToolsTheme.FONT_SMALL,
                Color = DevToolsTheme.TEXT_MUTED,
                Position = new Vector2(16f, 0f),
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
            };

            mcpButton = new ClickableContainer
            {
                Size = new Vector2(64f, 20f),
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Masking = true,
                Action = onOpenMcp,
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = DevToolsTheme.STATUS_GREEN_TINT,
                    },
                    mcpDot,
                    mcpText,
                ],
            };

            items.Add(mcpButton);
        }

        items.Add(warnButton);
        items.Add(errorButton);
        items.Add(createDivider());
        items.Add(expandBtn);

        AddInternal(new FillFlowContainer
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Direction = FillDirection.Horizontal,
            Spacing = new Vector2(6f, 0f),
            Padding = new MarginPadding { Left = 10f, Right = 8f },
            Children = items,
        });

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

        if (mcp is not null && mcpDot is not null && mcpText is not null)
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
