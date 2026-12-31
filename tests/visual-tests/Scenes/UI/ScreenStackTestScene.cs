using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;
using kajarlabs.Framework.UI.Screens;

namespace kajarlabs.Framework.VisualTests.Scenes.UI;

/// <summary>
/// Visual test verifying <see cref="ScreenStack"/> and <see cref="Screen"/> lifecycle hooks
/// (<see cref="Screen.OnEntering"/>, <see cref="Screen.OnSuspending"/>, <see cref="Screen.OnResuming"/>,
/// <see cref="Screen.OnExiting"/> with exit-veto guard), <see cref="Screen.ValidForResume"/> skipping,
/// <see cref="ScreenStack.Push"/>, <see cref="ScreenStack.PushAsync"/>, <see cref="Screen.MakeCurrent"/>,
/// parent-scoped <c>[Cached]</c>/<c>[Resolved]</c> DI inheritance, and animated screen transitions.
/// </summary>
[TestScene(Name = "ScreenStack", Group = "UI")]
public sealed partial class ScreenStackTestScene : ManualInputTestScene
{
    private ScreenStack? screenStack;
    private RootDemoScreen? rootScreen;
    private TransientStepScreen? nonResumableScreen;
    private GuardedDetailScreen? guardedScreen;
    private AsyncDetailScreen? asyncScreen;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScreenStackTestScene"/> class.
    /// </summary>
    public ScreenStackTestScene()
    {
        AddStep("Mount ScreenStack with base RootDemoScreen", () =>
        {
            Clear();

            var frame = new Container
            {
                Position = new Vector2(20f, 20f),
                Size = new Vector2(560f, 300f),
                Masking = true,
                CornerRadius = 12f,
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0x30363DFF),
            };

            rootScreen = new RootDemoScreen();
            screenStack = new ScreenStack(rootScreen);

            frame.Add(screenStack);
            Add(frame);
        });

        AddAssert("Root screen entered and became CurrentScreen", () =>
        {
            TestAssert.NotNull(screenStack);
            TestAssert.NotNull(rootScreen);

            TestAssert.True(ReferenceEquals(screenStack.CurrentScreen, rootScreen));
            TestAssert.True(rootScreen.IsCurrentScreen());
            TestAssert.Equal(1, rootScreen.EnterCount);
        });

        AddStep("Push non-resumable intermediate screen (ValidForResume = false) and guarded detail screen", () =>
        {
            TestAssert.NotNull(rootScreen);

            nonResumableScreen = new TransientStepScreen();
            rootScreen.Push(nonResumableScreen);
            TestAssert.True(nonResumableScreen.IsCurrentScreen());
            TestAssert.Equal(1, rootScreen.SuspendCount);

            guardedScreen = new GuardedDetailScreen { BlockExit = true };
            nonResumableScreen.Push(guardedScreen);
        });

        AddAssert("Guarded detail screen inherited parent [Cached] context via [Resolved]", () =>
        {
            TestAssert.NotNull(screenStack);
            TestAssert.NotNull(guardedScreen);

            TestAssert.True(ReferenceEquals(screenStack.CurrentScreen, guardedScreen));
            TestAssert.Equal("RootSessionContext", guardedScreen.ResolvedContextName);
        });

        AddStep("Verify OnExiting veto blocks exit until guard is cleared", () =>
        {
            TestAssert.NotNull(guardedScreen);

            TestAssert.False(guardedScreen.Exit());
            TestAssert.True(guardedScreen.IsCurrentScreen());
            TestAssert.Equal(1, guardedScreen.ExitAttemptCount);

            guardedScreen.BlockExit = false;
            TestAssert.True(guardedScreen.Exit());
        });

        AddAssert("Exiting guarded screen skipped non-resumable screen and resumed RootDemoScreen", () =>
        {
            TestAssert.NotNull(screenStack);
            TestAssert.NotNull(rootScreen);
            TestAssert.NotNull(nonResumableScreen);

            TestAssert.True(ReferenceEquals(screenStack.CurrentScreen, rootScreen));
            TestAssert.Equal(1, rootScreen.ResumeCount);
            TestAssert.Equal(0, nonResumableScreen.ResumeCount);
        });

        AddStep("Push AsyncDetailScreen via PushAsync", () =>
        {
            TestAssert.NotNull(rootScreen);

            asyncScreen = new AsyncDetailScreen();
            _ = rootScreen.PushAsync(asyncScreen);
        });

        AddUntilStep("Wait until AsyncDetailScreen finishes async load and becomes current", () =>
            screenStack is not null && ReferenceEquals(screenStack.CurrentScreen, asyncScreen),
            timeoutMs: 2000.0);

        AddStep("Click Back button on AsyncDetailScreen to return to RootDemoScreen", () =>
        {
            TestAssert.NotNull(asyncScreen);
            TestAssert.NotNull(asyncScreen.BackButton);

            Click(asyncScreen.BackButton);
        });

        AddAssert("RootDemoScreen resumed again with complete lifecycle counters", () =>
        {
            TestAssert.NotNull(screenStack);
            TestAssert.NotNull(rootScreen);
            TestAssert.NotNull(asyncScreen);

            TestAssert.True(ReferenceEquals(screenStack.CurrentScreen, rootScreen));
            TestAssert.Equal(1, asyncScreen.EnterCount);
            TestAssert.Equal(2, rootScreen.ResumeCount);
        });
    }

    private sealed class SessionContext(string name)
    {
        public string Name { get; } = name;
    }

    private sealed partial class RootDemoScreen : Screen
    {
        [Cached]
        private readonly SessionContext context = new("RootSessionContext");

        private readonly SpriteText statusLabel;

        public RootDemoScreen()
        {
            Add(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = Color4.FromRgba(0x161B22FF),
            });

            statusLabel = new SpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Text = "Root Screen",
                Font = new FontUsage(size: 18f, weight: "Bold"),
                Color = Color4.FromRgba(0x58A6FFFF),
            };

            Add(statusLabel);
        }

        public int EnterCount { get; private set; }

        public int SuspendCount { get; private set; }

        public int ResumeCount { get; private set; }

        public override void OnEntering(ScreenTransitionEvent e)
        {
            EnterCount++;
            this.FadeInFromZero(120.0, Easing.OutQuad);
            updateText();
        }

        public override void OnSuspending(ScreenTransitionEvent e)
        {
            SuspendCount++;
            this.FadeTo(0.25f, 100.0);
            updateText();
        }

        public override void OnResuming(ScreenTransitionEvent e)
        {
            ResumeCount++;
            this.FadeIn(120.0, Easing.OutQuad);
            updateText();
        }

        private void updateText()
            => statusLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"Root Screen (Enter:{EnterCount} Suspend:{SuspendCount} Resume:{ResumeCount})");
    }

    private sealed partial class TransientStepScreen : Screen
    {
        public TransientStepScreen()
        {
            ValidForResume = false;

            Add(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = Color4.FromRgba(0x2D1F3DFF),
            });

            Add(new SpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Text = "Transient Screen (ValidForResume = false)",
                Font = new FontUsage(size: 16f, weight: "SemiBold"),
                Color = Color4.FromRgba(0xD2A8FFFF),
            });
        }

        public int ResumeCount { get; private set; }

        public override void OnResuming(ScreenTransitionEvent e) => ResumeCount++;
    }

    private sealed partial class GuardedDetailScreen : Screen
    {
        [Resolved]
        private SessionContext resolvedContext = null!;

        public GuardedDetailScreen()
        {
            Add(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = Color4.FromRgba(0x1B2B23FF),
            });

            Add(new SpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Text = "Guarded Detail Screen",
                Font = new FontUsage(size: 18f, weight: "Bold"),
                Color = Color4.FromRgba(0x7EE787FF),
            });
        }

        public bool BlockExit { get; set; }

        public int ExitAttemptCount { get; private set; }

        public string ResolvedContextName => resolvedContext.Name;

        public override bool OnExiting(ScreenTransitionEvent e)
        {
            ExitAttemptCount++;
            return BlockExit;
        }
    }

    private sealed partial class AsyncDetailScreen : Screen
    {
        [Resolved]
        private SessionContext resolvedContext = null!;

        public AsyncDetailScreen()
        {
            Add(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = Color4.FromRgba(0x1F2937FF),
            });

            BackButton = new Button
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Y = 36f,
                Size = new Vector2(160f, 38f),
                Text = "Back to Root",
                Font = new FontUsage(size: 14f, weight: "SemiBold"),
                Action = () => Exit(),
            };

            Add(new SpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Y = -20f,
                Text = "Async Screen Loaded",
                Font = new FontUsage(size: 18f, weight: "Bold"),
                Color = Color4.FromRgba(0x38BDF8FF),
            });
            Add(BackButton);
        }

        public Button BackButton { get; }

        public int EnterCount { get; private set; }

        public override void OnEntering(ScreenTransitionEvent e)
        {
            EnterCount++;
            TestAssert.Equal("RootSessionContext", resolvedContext.Name);
            this.FadeInFromZero(100.0, Easing.OutQuad);
        }
    }
}
