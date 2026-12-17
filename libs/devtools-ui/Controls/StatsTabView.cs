using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.DevTools.Snapshots;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.DevTools.UI.Controls;

/// <summary>
/// Performance and thread statistics tab displaying live <c>Input</c>, <c>Audio</c>, <c>Update</c>,
/// and <c>Draw</c> metrics, renderer counters, GC memory stats, and a fixed-pool 60-frame bar chart.
/// Uses relative-width cards so the layout adapts cleanly to both full windows and narrow test viewports.
/// </summary>
internal sealed class StatsTabView : CompositeDrawable
{
    public const int HISTORY_CAPACITY = 60;
    private const float graph_max_ms = 20.0f;

    private readonly double[] frameTimeRing = new double[HISTORY_CAPACITY];
    private readonly Box[] graphBars = new Box[HISTORY_CAPACITY];

    private readonly SpriteText updatePrimary;
    private readonly SpriteText updateSecondary;
    private readonly SpriteText drawPrimary;
    private readonly SpriteText drawSecondary;
    private readonly SpriteText rendererPrimary;
    private readonly SpriteText rendererSecondary;
    private readonly SpriteText memoryPrimary;
    private readonly SpriteText memorySecondary;
    private readonly SpriteText auxThreadsText;

    private int historyWriteIndex;
    private int historyCount;

    public StatsTabView()
    {
        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;
        Padding = new MarginPadding(10f);

        // 4 responsive equal-width cards across 100% of available width (no wrapping or clipping).
        var cardsRow = new Container
        {
            RelativeSizeAxes = Axes.X,
            Width = 1f,
            Height = 68f,
            Children =
            [
                createMetricCard("UpdateThread", 0.00f, 0.24f, out updatePrimary, out updateSecondary),
                createMetricCard("DrawThread", 0.253f, 0.24f, out drawPrimary, out drawSecondary),
                createMetricCard("Renderer", 0.506f, 0.24f, out rendererPrimary, out rendererSecondary),
                createMetricCard("Memory & GC", 0.76f, 0.24f, out memoryPrimary, out memorySecondary),
            ],
        };

        auxThreadsText = new SpriteText
        {
            Text = "Input: --  |  Audio: --",
            Font = DevToolsTheme.FONT_SMALL,
            Color = DevToolsTheme.TEXT_MUTED,
            Position = new Vector2(2f, 76f),
        };

        var barsContainer = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = new MarginPadding { Top = 24f, Bottom = 6f, Left = 6f, Right = 6f },
        };

        // Reference guideline at ~8.33 ms (120 FPS budget).
        barsContainer.Add(new Box
        {
            RelativePositionAxes = Axes.Y,
            RelativeSizeAxes = Axes.X,
            Y = 1f - (8.33f / graph_max_ms),
            Width = 1f,
            Height = 1f,
            Color = Color4.FromRgba(0x30363D99),
        });

        var slotWidth = 1f / HISTORY_CAPACITY;

        for (var i = 0; i < HISTORY_CAPACITY; i++)
        {
            var bar = new Box
            {
                RelativePositionAxes = Axes.X,
                RelativeSizeAxes = Axes.Both,
                X = i * slotWidth,
                Width = slotWidth * 0.76f,
                Height = 0.05f,
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                Color = DevToolsTheme.STATUS_GREEN,
            };
            graphBars[i] = bar;
            barsContainer.Add(bar);
        }

        // Graph card fills remaining vertical space cleanly in both Compact and Tall modes.
        var graphWrapper = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = new MarginPadding { Top = 98f },
            Child = new Container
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
                                Color = DevToolsTheme.SURFACE_CARD,
                            },
                            new SpriteText
                            {
                                Text = "Draw Work Time (last 60 frames)",
                                Font = DevToolsTheme.FONT_SMALL,
                                Color = DevToolsTheme.TEXT_MUTED,
                                Position = new Vector2(8f, 6f),
                            },
                            new SpriteText
                            {
                                Text = "Budget: 8.33 ms (120 FPS)",
                                Font = DevToolsTheme.FONT_SMALL,
                                Color = DevToolsTheme.TEXT_MUTED,
                                Anchor = Anchor.TopRight,
                                Origin = Anchor.TopRight,
                                Position = new Vector2(-8f, 6f),
                            },
                            barsContainer,
                        ],
                    },
                ],
            },
        };

        AddInternal(cardsRow);
        AddInternal(auxThreadsText);
        AddInternal(graphWrapper);
    }

    public void RecordFrameSample(double drawWorkMs)
    {
        frameTimeRing[historyWriteIndex] = Math.Max(0.0, drawWorkMs);
        historyWriteIndex = (historyWriteIndex + 1) % HISTORY_CAPACITY;

        if (historyCount < HISTORY_CAPACITY)
            historyCount++;
    }

    public void UpdateView(FrameStatsSnapshot stats)
    {
        updatePrimary.Text = string.Create(CultureInfo.InvariantCulture, $"{stats.UpdateThread.LastWorkDurationMs:0.00} ms");
        updateSecondary.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{stats.UpdateThread.TargetFrequency:0} Hz · {stats.UpdateThread.ElapsedFrameTimeMs:0.0} ms");

        drawPrimary.Text = string.Create(CultureInfo.InvariantCulture, $"{stats.DrawThread.LastWorkDurationMs:0.00} ms");
        drawPrimary.Color = stats.DrawThread.LastWorkDurationMs > 16.0
            ? DevToolsTheme.STATUS_RED
            : stats.DrawThread.LastWorkDurationMs > 8.0
                ? DevToolsTheme.STATUS_YELLOW
                : DevToolsTheme.STATUS_GREEN;
        drawSecondary.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{stats.DrawThread.TargetFrequency:0} Hz · {stats.DrawThread.ElapsedFrameTimeMs:0.0} ms");

        rendererPrimary.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{stats.LastFrameDrawCallCount} DC · {stats.LastFrameQuadCount} Q");
        rendererSecondary.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{stats.ViewportWidth:0}x{stats.ViewportHeight:0}");

        var heapMb = stats.ManagedHeapBytes / (1024.0 * 1024.0);
        memoryPrimary.Text = string.Create(CultureInfo.InvariantCulture, $"{heapMb:0.0} MB");
        memorySecondary.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"GC {stats.Gen0Collections}/{stats.Gen1Collections}/{stats.Gen2Collections}");

        auxThreadsText.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Input: {stats.InputThread.LastWorkDurationMs:0.00} ms ({stats.InputThread.TargetFrequency:0} Hz)   |   Audio: {stats.AudioThread.LastWorkDurationMs:0.00} ms ({stats.AudioThread.TargetFrequency:0} Hz)");

        updateGraphBars();
    }

    private void updateGraphBars()
    {
        var startIndex = historyCount < HISTORY_CAPACITY ? 0 : historyWriteIndex;

        for (var i = 0; i < HISTORY_CAPACITY; i++)
        {
            var bar = graphBars[i];

            if (i >= historyCount)
            {
                bar.Height = 0.04f;
                bar.Color = DevToolsTheme.BORDER_SUBTLE;
                continue;
            }

            var sampleMs = frameTimeRing[(startIndex + i) % HISTORY_CAPACITY];
            var normalized = Math.Clamp((float)(sampleMs / graph_max_ms), 0.06f, 1.0f);
            bar.Height = normalized;
            bar.Color = sampleMs > 16.0
                ? DevToolsTheme.STATUS_RED
                : sampleMs > 8.0
                    ? DevToolsTheme.STATUS_YELLOW
                    : DevToolsTheme.STATUS_GREEN;
        }
    }

    private static Container createMetricCard(
        string title,
        float relativeX,
        float relativeWidth,
        out SpriteText primaryValue,
        out SpriteText secondaryValue)
    {
        primaryValue = new SpriteText
        {
            Text = "--",
            Font = DevToolsTheme.FONT_MONO_STRONG,
            Color = DevToolsTheme.TEXT_PRIMARY,
            Position = new Vector2(0f, 18f),
        };

        secondaryValue = new SpriteText
        {
            Text = "--",
            Font = DevToolsTheme.FONT_SMALL,
            Color = DevToolsTheme.TEXT_MUTED,
            Position = new Vector2(0f, 38f),
        };

        return new Container
        {
            RelativePositionAxes = Axes.X,
            RelativeSizeAxes = Axes.Both,
            X = relativeX,
            Width = relativeWidth,
            Height = 1f,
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
                            Color = DevToolsTheme.SURFACE_CARD,
                        },
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Size = Vector2.One,
                            Padding = new MarginPadding(8f),
                            Children =
                            [
                                new SpriteText
                                {
                                    Text = title,
                                    Font = DevToolsTheme.FONT_SMALL,
                                    Color = DevToolsTheme.TEXT_MUTED,
                                },
                                primaryValue,
                                secondaryValue,
                            ],
                        },
                    ],
                },
            ],
        };
    }
}
