using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Testing.Browser.Controls;

/// <summary>
/// Left searchable scene catalog panel grouped by <see cref="TestSceneDescriptor.Group"/>.
/// </summary>
internal sealed class SceneSidebar : Container
{
    private readonly TestSceneRegistry registry;
    private readonly Action<TestSceneDescriptor> onSceneSelected;
    private readonly List<TestSceneDescriptor> filteredDescriptors = [];
    private readonly List<SceneButton> sceneButtons = [];

    private readonly FillFlowContainer sceneListFlow;

    private TestSceneDescriptor? currentActiveDescriptor;
    private bool isSyncingSearchBox;

    public SceneSidebar(TestSceneRegistry registry, Action<TestSceneDescriptor> onSceneSelected)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(onSceneSelected);

        this.registry = registry;
        this.onSceneSelected = onSceneSelected;

        RelativeSizeAxes = Axes.Y;
        Size = new Vector2(BrowserTheme.SIDEBAR_WIDTH, 1f);
        Padding = new MarginPadding(0f, BrowserTheme.TOOLBAR_HEIGHT, 0f, 0f);
        Depth = 1f;

        var inner = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        var bg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = BrowserTheme.PANEL_BG,
            Depth = 2f,
        };

        var rightBorder = new Box
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            RelativeSizeAxes = Axes.Y,
            Size = new Vector2(1f, 1f),
            Color = BrowserTheme.BORDER_COLOR,
            Depth = 1f,
        };

        var searchContainer = new Container
        {
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 48f),
            Padding = MarginPadding.FromHorizontalVertical(8f, 8f),
            Depth = 0f,
        };

        SearchBox = new TextBox
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            PlaceholderText = "Search scenes (Ctrl+F)...",
            Font = new FontUsage(size: 13f),
        };
        SearchBox.Current.BindValueChanged(e =>
        {
            if (!isSyncingSearchBox)
                RebuildList(e.NewValue, currentActiveDescriptor);
        });
        searchContainer.Add(SearchBox);

        var scrollHost = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = new MarginPadding(6f, 48f, 6f, 8f),
            Depth = 0f,
        };

        var sceneScroll = new ScrollContainer(Direction.Vertical)
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        sceneListFlow = new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            RelativeSizeAxes = Axes.X,
            Width = 1f,
            AutoSizeAxes = Axes.Y,
            Spacing = new Vector2(0f, 4f),
        };

        sceneScroll.Add(sceneListFlow);
        scrollHost.Add(sceneScroll);
        inner.AddRange([bg, rightBorder, scrollHost, searchContainer]);
        Add(inner);
    }

    public IReadOnlyList<TestSceneDescriptor> FilteredScenes => filteredDescriptors;

    public TextBox SearchBox { get; }

    public void SetSearchFilter(string? query, TestSceneDescriptor? activeDescriptor)
    {
        var normalized = query ?? string.Empty;
        isSyncingSearchBox = true;

        try
        {
            SearchBox.Text = normalized;
        }
        finally
        {
            isSyncingSearchBox = false;
        }

        RebuildList(normalized, activeDescriptor);
    }

    public void RebuildList(string query, TestSceneDescriptor? activeDescriptor)
    {
        currentActiveDescriptor = activeDescriptor;
        registry.Filter(query, filteredDescriptors);
        sceneButtons.Clear();
        sceneListFlow.Clear(disposeImmediately: true);

        string? lastGroup = null;

        for (var i = 0; i < filteredDescriptors.Count; i++)
        {
            var descriptor = filteredDescriptors[i];

            if (!string.Equals(lastGroup, descriptor.Group, StringComparison.Ordinal))
            {
                lastGroup = descriptor.Group;
                sceneListFlow.Add(new SpriteText
                {
                    Font = new FontUsage(size: 12f, weight: "SemiBold"),
                    Color = BrowserTheme.TEXT_MUTED,
                    Text = string.IsNullOrWhiteSpace(lastGroup) ? "General" : lastGroup,
                });
            }

            var button = new SceneButton(descriptor, onSceneSelected);
            sceneButtons.Add(button);
            sceneListFlow.Add(button);
        }

        RefreshSelection(activeDescriptor);
    }

    public void RefreshSelection(TestSceneDescriptor? activeDescriptor)
    {
        currentActiveDescriptor = activeDescriptor;

        for (var i = 0; i < sceneButtons.Count; i++)
        {
            var button = sceneButtons[i];
            var selected = ReferenceEquals(button.Descriptor, activeDescriptor);

            button.BackgroundColor = selected
                ? BrowserTheme.ACCENT_BLUE
                : BrowserTheme.BUTTON_IDLE_BG;
            button.HoverColor = selected
                ? BrowserTheme.ACCENT_BLUE_HOVER
                : BrowserTheme.BUTTON_HOVER_BG;
            button.PressedColor = selected
                ? BrowserTheme.ACCENT_BLUE_PRESSED
                : BrowserTheme.BUTTON_PRESSED_BG;
        }
    }

    private sealed class SceneButton : Button
    {
        private readonly Action<TestSceneDescriptor> onSelected;

        public SceneButton(TestSceneDescriptor descriptor, Action<TestSceneDescriptor> onSelected)
        {
            Descriptor = descriptor;
            this.onSelected = onSelected;

            RelativeSizeAxes = Axes.X;
            Size = new Vector2(1f, 32f);
            Text = descriptor.Name;
            Font = new FontUsage(size: 13f);
            Action = invokeSelection;
        }

        public TestSceneDescriptor Descriptor { get; }

        private void invokeSelection()
            => onSelected(Descriptor);
    }
}
