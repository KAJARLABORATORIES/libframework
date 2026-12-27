using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;
using kajarlabs.Framework.UI.Screens;

namespace kajarlabs.Framework.Samples.UiMenu;

internal sealed class UiMenuSessionState
{
    public Bindable<string> DisplayName { get; } = new("Explorer");

    public Bindable<string> Tagline { get; } = new("Navigating kajarlabs.Framework.UI");

    public BindableBool GuardedActionEnabled { get; } = new(true);

    public Bindable<int> GuardedClickCount { get; } = new(0);

    public BindableNumber<float> MasterVolume { get; } = new(0.8f)
    {
        MinValue = 0f,
        MaxValue = 1f,
        Precision = 0.05f,
    };

    public BindableBool EnableNotifications { get; } = new(true);
}

internal sealed partial class UiMenuGame : Game
{
    [Cached]
    private readonly UiMenuSessionState sessionState = new();

    private readonly TimeSpan? autoExitAfter;
    private ScreenStack screenStack = null!;
    private SpriteText screenBreadcrumb = null!;
    private double elapsedSeconds;

    public UiMenuGame(TimeSpan? autoExitAfter = null)
    {
        this.autoExitAfter = autoExitAfter;
    }

    protected override void Load()
    {
        var backdrop = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.FromRgba(0x0D1117FF),
        };

        var headerBar = new Container
        {
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 52f),
            Children =
            [
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Size = Vector2.One,
                    Color = Color4.FromRgba(0x161B22FF),
                },
                new SpriteText
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    X = 20f,
                    Text = "kajarlabs.Framework.UI",
                    Font = new FontUsage(size: 20f, weight: "SemiBold"),
                    Color = Color4.FromRgba(0x58A6FFFF),
                },
                screenBreadcrumb = new SpriteText
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Text = "Screen: Main Menu",
                    Font = new FontUsage(size: 16f),
                    Color = Color4.FromRgba(0xE6EDF3FF),
                },
                new SpriteText
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    X = -20f,
                    Text = "Tab: Focus  |  Enter/Space: Activate  |  Esc: Back",
                    Font = new FontUsage(size: 13f),
                    Color = Color4.FromRgba(0x8B949EFF),
                },
            ],
        };

        var contentHost = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = new MarginPadding(0f, 52f, 0f, 0f),
        };

        screenStack = new ScreenStack(new MainMenuScreen());
        screenStack.ScreenPushed += (_, next) => updateBreadcrumb(next);
        screenStack.ScreenExited += (_, next) => updateBreadcrumb(next);
        contentHost.Add(screenStack);

        Root.AddRange([backdrop, contentHost, headerBar, new BackKeyHandler(screenStack)]);
    }

    protected override void Update()
    {
        if (autoExitAfter is { } limit)
        {
            elapsedSeconds += Root.ElapsedFrameTime / 1000.0;

            if (elapsedSeconds >= limit.TotalSeconds)
                Exit();
        }
    }

    private sealed class BackKeyHandler : Drawable
    {
        private readonly ScreenStack stack;

        public BackKeyHandler(ScreenStack stack)
        {
            this.stack = stack;
        }

        public override bool HandleNonPositionalInput => true;

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (e.Key == Key.Escape && !e.Repeat && stack.CurrentScreen is not MainMenuScreen)
            {
                stack.Exit();
                return true;
            }

            return false;
        }
    }

    private void updateBreadcrumb(IScreen? current)
    {
        screenBreadcrumb.Text = current switch
        {
            MainMenuScreen => "Screen: Main Menu",
            CatalogScreen => "Screen: Main Menu / Catalog",
            SettingsScreen => "Screen: Main Menu / Settings",
            _ => "Screen: None",
        };
    }
}

internal sealed partial class MainMenuScreen : Screen
{
    [Resolved]
    private UiMenuSessionState sessionState { get; set; } = null!;

    [Resolved]
    private GameHost host { get; set; } = null!;

    private SpriteText profileBanner = null!;
    private Button guardedButton = null!;
    private Button toggleButton = null!;

    protected override void Load()
    {
        var card = new Container
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = new Vector2(400f, 430f),
            Masking = true,
            CornerRadius = 14f,
            BorderThickness = 1.5f,
            BorderColor = Color4.FromRgba(0x30363DFF),
            EdgeEffect = new EdgeEffectParameters
            {
                Type = EdgeEffectType.Shadow,
                Color = Color4.BLACK.WithAlpha(0.45f),
                Radius = 24f,
                Offset = new Vector2(0f, 8f),
            },
        };

        var cardBackground = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.FromRgba(0x161B22EE),
            Depth = 1f,
        };

        var cardContent = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = MarginPadding.All(28f),
        };

        var flow = new FillFlowContainer
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Direction = FillDirection.Vertical,
            AutoSizeAxes = Axes.Both,
            Spacing = new Vector2(0f, 12f),
        };

        var title = new SpriteText
        {
            Text = "Main Menu",
            Font = new FontUsage(size: 30f, weight: "Bold"),
            Color = Color4.WHITE,
        };

        profileBanner = new SpriteText
        {
            AllowMultiline = true,
            MaxWidth = 340f,
            Font = new FontUsage(size: 16f),
            Color = Color4.FromRgba(0x8B949EFF),
        };

        var browseButton = new Button
        {
            Width = 300f,
            Height = 42f,
            Text = "Browse Scrollable Catalog",
            Action = () => Push(new CatalogScreen()),
        };

        var settingsButton = new Button
        {
            Width = 300f,
            Height = 42f,
            Text = "Profile & Settings (Guarded Exit)",
            Action = () => Push(new SettingsScreen()),
        };

        toggleButton = new Button
        {
            Width = 300f,
            Height = 40f,
            Action = () => sessionState.GuardedActionEnabled.Toggle(),
        };

        guardedButton = new Button
        {
            Width = 300f,
            Height = 40f,
            Action = () => sessionState.GuardedClickCount.Value++,
        };
        guardedButton.Enabled.BindTo(sessionState.GuardedActionEnabled);

        var quitButton = new Button
        {
            Width = 300f,
            Height = 40f,
            Text = "Quit Showcase",
            BackgroundColor = Color4.FromRgba(0x4A2328FF),
            HoverColor = Color4.FromRgba(0x633036FF),
            PressedColor = Color4.FromRgba(0x36181CFF),
            Action = () => host.Exit(),
        };

        flow.AddRange([title, profileBanner, browseButton, settingsButton, toggleButton, guardedButton, quitButton]);
        cardContent.Add(flow);
        card.AddRange([cardBackground, cardContent]);
        Add(card);

        sessionState.DisplayName.BindValueChanged(_ => refreshBanner(), runOnceImmediately: true);
        sessionState.Tagline.BindValueChanged(_ => refreshBanner(), runOnceImmediately: true);
        sessionState.GuardedActionEnabled.BindValueChanged(_ => refreshButtons(), runOnceImmediately: true);
        sessionState.GuardedClickCount.BindValueChanged(_ => refreshButtons(), runOnceImmediately: true);
    }

    public override void OnResuming(ScreenTransitionEvent e)
    {
        base.OnResuming(e);
        refreshBanner();
    }

    private void refreshBanner()
    {
        profileBanner.Text = $"{sessionState.DisplayName.Value} — {sessionState.Tagline.Value}";
    }

    private void refreshButtons()
    {
        var enabled = sessionState.GuardedActionEnabled.Value;
        toggleButton.Text = enabled ? "Disable Guarded Button" : "Enable Guarded Button";
        guardedButton.Text = $"Guarded Action (Clicks: {sessionState.GuardedClickCount.Value})";
    }
}

internal sealed partial class CatalogScreen : Screen
{
    private readonly List<(string Title, string Category, string Summary, Button RowButton)> catalogRows = [];
    private TextBox searchBox = null!;
    private ScrollContainer scroll = null!;
    private SpriteText imeStatusText = null!;
    private SpriteText detailTitle = null!;
    private SpriteText detailCategory = null!;
    private SpriteText detailSummary = null!;
    private Button? selectedButton;

    protected override void Load()
    {
        Padding = MarginPadding.All(24f);

        var topControls = new FillFlowContainer
        {
            Direction = FillDirection.Horizontal,
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 0f),
            AutoSizeAxes = Axes.Y,
            Spacing = new Vector2(12f, 0f),
        };

        var backButton = new Button
        {
            Size = new Vector2(100f, 38f),
            Text = "Back",
            Action = () => Exit(),
        };

        searchBox = new TextBox
        {
            Size = new Vector2(460f, 38f),
            PlaceholderText = "Search 24 items (supports IME, Ctrl/Cmd+C/V)...",
        };
        searchBox.Current.BindValueChanged(change => applyFilter(change.NewValue));

        imeStatusText = new SpriteText
        {
            Y = 10f,
            Text = "IME: idle",
            Font = new FontUsage(size: 14f),
            Color = Color4.FromRgba(0x8B949EFF),
        };

        topControls.AddRange([backButton, searchBox, imeStatusText]);

        var body = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = new MarginPadding(0f, 54f, 0f, 0f),
        };

        scroll = new ScrollContainer
        {
            RelativeSizeAxes = Axes.Both,
            Size = new Vector2(0.58f, 1f),
            ClampExtension = 24f,
        };

        var listFlow = new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 0f),
            AutoSizeAxes = Axes.Y,
            Padding = new MarginPadding(0f, 0f, 16f, 0f),
            Spacing = new Vector2(0f, 8f),
        };

        string[] categories = ["Layout", "Controls", "Navigation", "Input & IME", "Rendering"];

        for (var i = 1; i <= 24; i++)
        {
            var category = categories[(i - 1) % categories.Length];
            var title = $"UI Component #{i:00} ({category})";
            var summary = $"Interactive item {i} inside ScrollContainer + FillFlowContainer. Supports wheel, drag, and scrollbar thumb.";

            var rowButton = new Button
            {
                RelativeSizeAxes = Axes.X,
                Size = new Vector2(1f, 44f),
                Text = title,
            };
            rowButton.Action = () => selectItem(title, category, summary, rowButton);

            catalogRows.Add((title, category, summary, rowButton));
            listFlow.Add(rowButton);
        }

        scroll.Add(listFlow);

        var detailPanel = new Container
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            RelativeSizeAxes = Axes.Both,
            Size = new Vector2(0.40f, 1f),
            Masking = true,
            CornerRadius = 12f,
            BorderThickness = 1.5f,
            BorderColor = Color4.FromRgba(0x30363DFF),
        };

        detailPanel.Add(new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.FromRgba(0x161B22FF),
            Depth = 1f,
        });

        var detailContent = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = MarginPadding.All(20f),
        };

        var detailFlow = new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 0f),
            AutoSizeAxes = Axes.Y,
            Spacing = new Vector2(0f, 12f),
        };

        detailTitle = new SpriteText
        {
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 0f),
            AllowMultiline = true,
            Font = new FontUsage(size: 22f, weight: "SemiBold"),
            Color = Color4.WHITE,
        };

        detailCategory = new SpriteText
        {
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 0f),
            AllowMultiline = true,
            Font = new FontUsage(size: 15f),
            Color = Color4.FromRgba(0x58A6FFFF),
        };

        detailSummary = new SpriteText
        {
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 0f),
            AllowMultiline = true,
            Font = new FontUsage(size: 15f),
            Color = Color4.FromRgba(0xC9D1D9FF),
        };

        var scrollIntoViewButton = new Button
        {
            Size = new Vector2(220f, 38f),
            Text = "Scroll Selected Into View",
            Action = () =>
            {
                if (selectedButton is not null)
                    scroll.ScrollIntoView(selectedButton);
            },
        };

        detailFlow.AddRange([detailTitle, detailCategory, detailSummary, scrollIntoViewButton]);
        detailContent.Add(detailFlow);
        detailPanel.Add(detailContent);

        body.AddRange([scroll, detailPanel]);
        AddRange([topControls, body]);

        if (catalogRows.Count > 0)
        {
            var (Title, Category, Summary, RowButton) = catalogRows[0];
            selectItem(Title, Category, Summary, RowButton);
        }
    }

    protected override void Update()
    {
        base.Update();

        imeStatusText.Text = searchBox.HasImeComposition
            ? $"IME: \"{searchBox.ImeCompositionText}\" [{searchBox.ImeCompositionSelectionStart}+{searchBox.ImeCompositionSelectionLength}]"
            : "IME: idle";

        imeStatusText.Color = searchBox.HasImeComposition
            ? Color4.FromRgba(0x58A6FFFF)
            : Color4.FromRgba(0x8B949EFF);

        var width = detailSummary.DrawSize.X;

        if (width > 0f && !detailSummary.MaxWidth.Equals(width))
            detailSummary.MaxWidth = width;
    }

    private void selectItem(string title, string category, string summary, Button rowButton)
    {
        selectedButton = rowButton;
        detailTitle.Text = title;
        detailCategory.Text = $"Category: {category}";
        detailSummary.Text = summary;
    }

    private void applyFilter(string query)
    {
        var trimmed = query.Trim();

        for (var i = 0; i < catalogRows.Count; i++)
        {
            var (Title, Category, _, RowButton) = catalogRows[i];
            var match = trimmed.Length == 0
                || Title.Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || Category.Contains(trimmed, StringComparison.OrdinalIgnoreCase);

            RowButton.Alpha = match ? 1f : 0f;
        }
    }
}

internal sealed partial class SettingsScreen : Screen
{
    [Resolved]
    private UiMenuSessionState sessionState { get; set; } = null!;

    private TextBox nameBox = null!;
    private TextBox taglineBox = null!;
    private SliderBar<float> volumeSlider = null!;
    private ToggleSwitch guardedSwitch = null!;
    private Checkbox notificationsCheckbox = null!;
    private SpriteText statusBanner = null!;
    private SpriteText imeFeedback = null!;
    private bool allowDiscardExit;
    private bool awaitingConfirmation;

    protected override void Load()
    {
        var card = new Container
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = new Vector2(520f, 510f),
            Masking = true,
            CornerRadius = 14f,
            BorderThickness = 1.5f,
            BorderColor = Color4.FromRgba(0x30363DFF),
            EdgeEffect = new EdgeEffectParameters
            {
                Type = EdgeEffectType.Shadow,
                Color = Color4.BLACK.WithAlpha(0.45f),
                Radius = 24f,
                Offset = new Vector2(0f, 8f),
            },
        };

        card.Add(new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.FromRgba(0x161B22FF),
            Depth = 1f,
        });

        var cardContent = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = MarginPadding.All(28f),
        };

        var flow = new FillFlowContainer
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Direction = FillDirection.Vertical,
            AutoSizeAxes = Axes.Both,
            Spacing = new Vector2(0f, 12f),
        };

        var title = new SpriteText
        {
            Text = "Profile & Settings",
            Font = new FontUsage(size: 26f, weight: "Bold"),
            Color = Color4.WHITE,
        };

        var nameLabel = new SpriteText
        {
            Text = "Display Name (max 24 runes):",
            Font = new FontUsage(size: 14f),
            Color = Color4.FromRgba(0xC9D1D9FF),
        };

        nameBox = new TextBox
        {
            Size = new Vector2(420f, 38f),
            LengthLimit = 24,
            Text = sessionState.DisplayName.Value,
            PlaceholderText = "Enter display name...",
        };
        nameBox.Current.BindValueChanged(_ => resetExitWarning());

        var taglineLabel = new SpriteText
        {
            Text = "Bio / Tagline:",
            Font = new FontUsage(size: 14f),
            Color = Color4.FromRgba(0xC9D1D9FF),
        };

        taglineBox = new TextBox
        {
            Size = new Vector2(420f, 38f),
            LengthLimit = 60,
            Text = sessionState.Tagline.Value,
            PlaceholderText = "Enter bio or tagline...",
        };
        taglineBox.Current.BindValueChanged(_ => resetExitWarning());

        var volumeLabel = new SpriteText
        {
            Text = "Master Volume:",
            Font = new FontUsage(size: 14f),
            Color = Color4.FromRgba(0xC9D1D9FF),
        };

        volumeSlider = new SliderBar<float>
        {
            Size = new Vector2(420f, 28f),
        };
        volumeSlider.Current.BindTo(sessionState.MasterVolume);

        guardedSwitch = new ToggleSwitch
        {
            LabelText = "Enable Guarded Button",
        };
        guardedSwitch.Current.BindTo(sessionState.GuardedActionEnabled);

        notificationsCheckbox = new Checkbox
        {
            LabelText = "Enable status notifications",
        };
        notificationsCheckbox.Current.BindTo(sessionState.EnableNotifications);

        imeFeedback = new SpriteText
        {
            Text = "IME: idle",
            Font = new FontUsage(size: 13f),
            Color = Color4.FromRgba(0x8B949EFF),
        };

        statusBanner = new SpriteText
        {
            AllowMultiline = true,
            MaxWidth = 420f,
            Text = "Edit fields or press Back / Esc to test guarded exit.",
            Font = new FontUsage(size: 14f),
            Color = Color4.FromRgba(0x8B949EFF),
        };

        var actions = new FillFlowContainer
        {
            Direction = FillDirection.Horizontal,
            AutoSizeAxes = Axes.Both,
            Spacing = new Vector2(10f, 0f),
        };

        var saveButton = new Button
        {
            Size = new Vector2(130f, 38f),
            Text = "Save & Back",
            BackgroundColor = Color4.FromRgba(0x238636FF),
            HoverColor = Color4.FromRgba(0x2EA043FF),
            PressedColor = Color4.FromRgba(0x196C2EFF),
            Action = saveAndExit,
        };

        var discardButton = new Button
        {
            Size = new Vector2(140f, 38f),
            Text = "Discard & Back",
            BackgroundColor = Color4.FromRgba(0x4A2328FF),
            HoverColor = Color4.FromRgba(0x633036FF),
            PressedColor = Color4.FromRgba(0x36181CFF),
            Action = () =>
            {
                allowDiscardExit = true;
                Exit();
            },
        };

        var backButton = new Button
        {
            Size = new Vector2(130f, 38f),
            Text = "Back",
            Action = () => Exit(),
        };

        actions.AddRange([saveButton, discardButton, backButton]);
        flow.AddRange([title, nameLabel, nameBox, taglineLabel, taglineBox, volumeLabel, volumeSlider, guardedSwitch, notificationsCheckbox, imeFeedback, statusBanner, actions]);
        cardContent.Add(flow);
        card.Add(cardContent);
        Add(card);
    }

    protected override void Update()
    {
        base.Update();

        if (nameBox.HasImeComposition)
        {
            imeFeedback.Text = $"IME (Name): \"{nameBox.ImeCompositionText}\"";
            imeFeedback.Color = Color4.FromRgba(0x58A6FFFF);
        }
        else if (taglineBox.HasImeComposition)
        {
            imeFeedback.Text = $"IME (Tagline): \"{taglineBox.ImeCompositionText}\"";
            imeFeedback.Color = Color4.FromRgba(0x58A6FFFF);
        }
        else
        {
            imeFeedback.Text = "IME: idle";
            imeFeedback.Color = Color4.FromRgba(0x8B949EFF);
        }
    }

    public override bool OnExiting(ScreenTransitionEvent e)
    {
        if (allowDiscardExit || !hasUnsavedChanges())
            return false;

        if (!awaitingConfirmation)
        {
            awaitingConfirmation = true;
            statusBanner.Text = "Unsaved changes! Press Back/Esc again or click Discard & Back.";
            statusBanner.Color = Color4.FromRgba(0xF0883EFF);
            return true;
        }

        return false;
    }

    private bool hasUnsavedChanges()
        => !string.Equals(nameBox.Text, sessionState.DisplayName.Value, StringComparison.Ordinal)
            || !string.Equals(taglineBox.Text, sessionState.Tagline.Value, StringComparison.Ordinal);

    private void resetExitWarning()
    {
        awaitingConfirmation = false;

        if (hasUnsavedChanges())
        {
            statusBanner.Text = "Unsaved changes pending.";
            statusBanner.Color = Color4.FromRgba(0xD29922FF);
        }
        else
        {
            statusBanner.Text = "All changes saved.";
            statusBanner.Color = Color4.FromRgba(0x8B949EFF);
        }
    }

    private void saveAndExit()
    {
        sessionState.DisplayName.Value = nameBox.Text;
        sessionState.Tagline.Value = taglineBox.Text;
        allowDiscardExit = true;
        Exit();
    }
}
