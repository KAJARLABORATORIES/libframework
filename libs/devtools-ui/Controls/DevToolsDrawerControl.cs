using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.DevTools.Snapshots;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.DevTools.UI.Controls;

/// <summary>
/// Unified Nuxt DevTools style bottom drawer with header controls, left navigation rail,
/// and swappable tab content views.
/// </summary>
internal sealed class DevToolsDrawerControl : CompositeDrawable
{
    private readonly SpriteText headerSummary;
    private readonly Button positionButton;
    private readonly Button autoFadeButton;
    private readonly Button heightButton;
    private readonly TabRailItem[] tabItems;
    private readonly Drawable[] tabContents = new Drawable[5];
    private readonly Container contentHost;

    private DevToolsTab activeTab;
    private bool isTall;

    public DevToolsDrawerControl(
        StatsTabView statsTab,
        DevToolsPillPosition initialPosition,
        bool initialAutoFade,
        Action onCyclePillPosition,
        Action onToggleAutoFade,
        Action onToggleHeight,
        Action onClose,
        Action<DevToolsTab> onSelectTab)
    {
        RelativeSizeAxes = Axes.X;
        Width = 1f;
        Height = DevToolsTheme.COMPACT_DRAWER_HEIGHT;
        Anchor = Anchor.BottomCentre;
        Origin = Anchor.BottomCentre;
        Padding = new MarginPadding { Left = 12f, Right = 12f, Bottom = 10f };

        headerSummary = new SpriteText
        {
            Text = "--fps · --ms · 0 DC · 0 Q",
            Font = DevToolsTheme.FONT_SMALL,
            Color = DevToolsTheme.TEXT_MUTED,
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
        };

        positionButton = DevToolsTheme.CreateHeaderButton(
            DevToolsTheme.FormatPositionShort(initialPosition),
            84f,
            onCyclePillPosition);
        positionButton.Anchor = Anchor.CentreLeft;
        positionButton.Origin = Anchor.CentreLeft;

        autoFadeButton = DevToolsTheme.CreateHeaderButton(
            initialAutoFade ? "Fade: ON" : "Fade: OFF",
            70f,
            onToggleAutoFade);
        autoFadeButton.Anchor = Anchor.CentreLeft;
        autoFadeButton.Origin = Anchor.CentreLeft;

        heightButton = DevToolsTheme.CreateHeaderButton("Tall", 58f, onToggleHeight);
        heightButton.Anchor = Anchor.CentreLeft;
        heightButton.Origin = Anchor.CentreLeft;

        var closeButton = DevToolsTheme.CreateHeaderButton("X", 28f, onClose);
        closeButton.Anchor = Anchor.CentreLeft;
        closeButton.Origin = Anchor.CentreLeft;

        var headerBar = new Container
        {
            RelativeSizeAxes = Axes.X,
            Width = 1f,
            Height = DevToolsTheme.HEADER_HEIGHT,
            Children =
            [
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Size = Vector2.One,
                    Color = DevToolsTheme.SURFACE_DARK,
                },
                new Box
                {
                    RelativeSizeAxes = Axes.X,
                    Width = 1f,
                    Height = 1f,
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    Color = DevToolsTheme.BORDER_SUBTLE,
                },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.X,
                    RelativeSizeAxes = Axes.Y,
                    Height = 1f,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(8f, 0f),
                    Padding = new MarginPadding { Left = 12f },
                    Children =
                    [
                        new Box
                        {
                            Size = new Vector2(8f, 8f),
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Color = DevToolsTheme.STATUS_GREEN,
                        },
                        new SpriteText
                        {
                            Text = "kajarlabs DevTools",
                            Font = DevToolsTheme.FONT_TITLE,
                            Color = DevToolsTheme.TEXT_PRIMARY,
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                        },
                        headerSummary,
                    ],
                },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.X,
                    RelativeSizeAxes = Axes.Y,
                    Height = 1f,
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(6f, 0f),
                    Padding = new MarginPadding { Right = 10f },
                    Children = [positionButton, autoFadeButton, heightButton, closeButton],
                },
            ],
        };

        tabItems =
        [
            new TabRailItem("Stats", () => onSelectTab(DevToolsTab.Stats)),
            new TabRailItem("Logs", () => onSelectTab(DevToolsTab.Logs)),
            new TabRailItem("Scene", () => onSelectTab(DevToolsTab.Scene)),
            new TabRailItem("Audio", () => onSelectTab(DevToolsTab.Audio)),
            new TabRailItem("MCP", () => onSelectTab(DevToolsTab.Mcp)),
        ];

        var navRail = new Container
        {
            RelativeSizeAxes = Axes.Y,
            Width = DevToolsTheme.NAV_RAIL_WIDTH,
            Height = 1f,
            Children =
            [
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Size = Vector2.One,
                    Color = DevToolsTheme.SURFACE_DARK,
                },
                new Box
                {
                    RelativeSizeAxes = Axes.Y,
                    Width = 1f,
                    Height = 1f,
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    Color = DevToolsTheme.BORDER_SUBTLE,
                },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Size = Vector2.One,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding(6f),
                    Spacing = new Vector2(0f, 4f),
                    Children = tabItems,
                },
            ],
        };

        contentHost = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = new MarginPadding { Left = DevToolsTheme.NAV_RAIL_WIDTH },
        };

        tabContents[(int)DevToolsTab.Stats] = statsTab;
        tabContents[(int)DevToolsTab.Logs] = createPlaceholderTab("Logs Tab", "Live RingBufferLogSink viewer coming in #251.");
        tabContents[(int)DevToolsTab.Scene] = createPlaceholderTab("Scene Inspector", "Drawable tree, property view, and Pick mode coming in #252.");
        tabContents[(int)DevToolsTab.Audio] = createPlaceholderTab("Audio Mixer", "Live AudioBus sliders and mute controls coming in #253.");
        tabContents[(int)DevToolsTab.Mcp] = createPlaceholderTab("MCP Activity", "Live MCP server status and tool call log coming in #251.");

        for (var i = 0; i < tabContents.Length; i++)
        {
            tabContents[i].Alpha = 0f;
            contentHost.Add(tabContents[i]);
        }

        var bodyContainer = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = new MarginPadding { Top = DevToolsTheme.HEADER_HEIGHT },
            Children = [navRail, contentHost],
        };

        AddInternal(new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Masking = true,
            Children =
            [
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Size = Vector2.One,
                    Color = DevToolsTheme.BORDER_SUBTLE,
                },
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Size = Vector2.One,
                    Padding = new MarginPadding(1f),
                    Children =
                    [
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Size = Vector2.One,
                            Color = DevToolsTheme.SURFACE_PANEL,
                        },
                        headerBar,
                        bodyContainer,
                    ],
                },
            ],
        });

        UpdateAutoFadeVisual(initialAutoFade);
        SelectTab(DevToolsTab.Stats);
    }

    public void SelectTab(DevToolsTab tab)
    {
        activeTab = tab;

        for (var i = 0; i < tabItems.Length; i++)
        {
            var isSelected = i == (int)tab;
            tabItems[i].SetActive(isSelected);
            tabContents[i].Alpha = isSelected ? 1f : 0f;
        }
    }

    public void SetTabContent(DevToolsTab tab, Drawable content)
    {
        ArgumentNullException.ThrowIfNull(content);

        var index = (int)tab;
        contentHost.Remove(tabContents[index], disposeImmediately: true);
        tabContents[index] = content;
        content.Alpha = activeTab == tab ? 1f : 0f;
        contentHost.Add(content);
    }

    public void SetTallMode(bool tall)
    {
        isTall = tall;
        Height = isTall ? DevToolsTheme.TALL_DRAWER_HEIGHT : DevToolsTheme.COMPACT_DRAWER_HEIGHT;
        heightButton.Text = isTall ? "Compact" : "Tall";
    }

    public void UpdatePositionLabel(DevToolsPillPosition position)
    {
        positionButton.Text = DevToolsTheme.FormatPositionShort(position);
    }

    public void UpdateAutoFadeVisual(bool enabled)
    {
        autoFadeButton.Text = enabled ? "Fade: ON" : "Fade: OFF";
        autoFadeButton.BackgroundColor = enabled ? DevToolsTheme.ACCENT_BLUE_TINT : DevToolsTheme.BUTTON_IDLE;
        autoFadeButton.TextColor = enabled ? DevToolsTheme.ACCENT_BLUE_BRIGHT : DevToolsTheme.TEXT_MUTED;
    }

    public void UpdateHeaderTelemetry(FrameStatsSnapshot stats, int errorCount, McpActivitySnapshot? mcp)
    {
        var drawElapsed = stats.DrawThread.ElapsedFrameTimeMs;
        var fps = drawElapsed > 0.001 ? Math.Clamp(1000.0 / drawElapsed, 0.0, 9999.0) : 0.0;

        headerSummary.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{fps:0}fps · {stats.DrawThread.LastWorkDurationMs:0.00}ms · {stats.LastFrameDrawCallCount} DC · {stats.LastFrameQuadCount} Q");

        tabItems[(int)DevToolsTab.Logs].SetBadge(errorCount > 0 ? errorCount.ToString(CultureInfo.InvariantCulture) : string.Empty, DevToolsTheme.STATUS_RED);

        if (mcp is not null)
        {
            tabItems[(int)DevToolsTab.Mcp].SetBadge(
                mcp.TotalCalls.ToString(CultureInfo.InvariantCulture),
                mcp.IsRunning ? DevToolsTheme.STATUS_GREEN : DevToolsTheme.TEXT_MUTED);
        }
    }

    private static Container createPlaceholderTab(string title, string description)
        => new()
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Child = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0f, 6f),
                Children =
                [
                    new SpriteText
                    {
                        Text = title,
                        Font = DevToolsTheme.FONT_TITLE,
                        Color = DevToolsTheme.TEXT_PRIMARY,
                    },
                    new SpriteText
                    {
                        Text = description,
                        Font = DevToolsTheme.FONT_BODY,
                        Color = DevToolsTheme.TEXT_MUTED,
                    },
                ],
            },
        };

    private sealed class TabRailItem : ClickableContainer
    {
        private readonly Box activeBackground;
        private readonly Box activeIndicator;
        private readonly SpriteText label;
        private readonly SpriteText badgeText;

        public TabRailItem(string text, Action onClick)
        {
            RelativeSizeAxes = Axes.X;
            Width = 1f;
            Height = 30f;
            Action = onClick;

            activeBackground = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = DevToolsTheme.ACCENT_BLUE_TINT,
                Alpha = 0f,
            };

            activeIndicator = new Box
            {
                RelativeSizeAxes = Axes.Y,
                Width = 2f,
                Height = 1f,
                Color = DevToolsTheme.ACCENT_BLUE_BRIGHT,
                Alpha = 0f,
            };

            label = new SpriteText
            {
                Text = text,
                Font = DevToolsTheme.FONT_BODY,
                Color = DevToolsTheme.TEXT_MUTED,
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Position = new Vector2(10f, 0f),
            };

            badgeText = new SpriteText
            {
                Text = string.Empty,
                Font = DevToolsTheme.FONT_SMALL,
                Color = DevToolsTheme.TEXT_MUTED,
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                Position = new Vector2(-8f, 0f),
            };

            Children = [activeBackground, activeIndicator, label, badgeText];
        }

        public void SetActive(bool active)
        {
            activeBackground.Alpha = active ? 1f : 0f;
            activeIndicator.Alpha = active ? 1f : 0f;
            label.Color = active ? DevToolsTheme.TEXT_PRIMARY : DevToolsTheme.TEXT_MUTED;
        }

        public void SetBadge(string text, Color4 color)
        {
            badgeText.Text = text;
            badgeText.Color = color;
        }
    }
}
