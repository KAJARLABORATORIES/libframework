using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.UI.Screens;

namespace kajarlabs.Framework.UI.Tests.Screens;

[Collection("SDL")]
public sealed partial class ScreenStackDependencyAndFocusTests
{
    [Fact]
    public void ChildScreensResolveParentCachedDependenciesAndStayScopedAcrossExits()
    {
        using var game = new DependencyScopingGame();
        using var host = new HeadlessGameHost();
        host.RunFrames(game, 2);

        Assert.True(game.Verified);
    }

    [Fact]
    public void ScreenStackScopesPositionalInputAndFocusStrictlyToCurrentScreen()
    {
        using var host = new HeadlessGameHost();
        using var game = new FocusScopingGame(host);

        // Pre-frame 1: focus window and click A1.
        host.InjectWindowFocus(true);
        host.InjectMouseMove(new Vector2(20f, 20f));
        host.InjectMouseDown(MouseButton.Left);
        host.InjectMouseUp(MouseButton.Left);

        host.RunFrames(game, 6);

        Assert.True(game.Verified);
    }

    [Fact]
    public void SteadyStateScreenStackUpdateAllocatesZeroBytes()
    {
        using var game = new SteadyStateAllocationGame();
        using var host = new HeadlessGameHost();
        host.RunFrames(game, 30);

        Assert.Equal(0L, game.SteadyStateAllocatedBytes);
    }

    private sealed record ParentToken(string Value);

    private sealed record ChildToken(string Value);

    private sealed partial class ParentServiceScreen : Screen
    {
        [Cached]
        private readonly ParentToken token;

        public ParentServiceScreen(string tokenValue)
        {
            token = new ParentToken(tokenValue);
        }

        [Resolved]
        public ScreenStack ResolvedStack { get; private set; } = null!;
    }

    private sealed partial class ChildServiceScreen : Screen
    {
        [Cached]
        private readonly ChildToken token;

        public ChildServiceScreen(string tokenValue)
        {
            token = new ChildToken(tokenValue);
        }

        [Resolved]
        public ScreenStack ResolvedStack { get; private set; } = null!;

        [Resolved]
        public ParentToken ResolvedParentToken { get; private set; } = null!;
    }

    private sealed partial class GrandChildServiceScreen : Screen
    {
        [Resolved]
        public ParentToken ResolvedParentToken { get; private set; } = null!;

        [Resolved]
        public ChildToken ResolvedChildToken { get; private set; } = null!;
    }

    private sealed partial class OptionalChildConsumerScreen : Screen
    {
        [Resolved]
        public ParentToken ResolvedParentToken { get; private set; } = null!;

        [Resolved(CanBeNull = true)]
        public ChildToken? ResolvedChildToken { get; private set; }
    }

    private sealed class FocusScreen : Screen
    {
        public FocusScreen(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public bool KeepAliveWhenSuspended { get; set; }

        public double? ExitLifetimeDuration { get; set; }

        public override void OnSuspending(ScreenTransitionEvent e)
        {
            if (KeepAliveWhenSuspended)
                LifetimeEnd = double.MaxValue;
        }

        public override bool OnExiting(ScreenTransitionEvent e)
        {
            if (ExitLifetimeDuration is { } duration)
                LifetimeEnd = Time + duration;

            return false;
        }
    }

    private sealed class FocusButton : Drawable
    {
        public FocusButton(string label)
        {
            Label = label;
        }

        public string Label { get; }

        public int ClickCount { get; private set; }

        public override bool AcceptsFocus => true;

        protected override bool OnClick(ClickEvent e)
        {
            ClickCount++;
            return true;
        }
    }

    private sealed class DependencyScopingGame : Game
    {
        private readonly ScreenStack stack = new();
        private bool ran;

        public bool Verified { get; private set; }

        protected override void Load()
        {
            Root.Add(stack);
        }

        protected override void Update()
        {
            if (ran)
                return;

            ran = true;

            var parentScreen = new ParentServiceScreen("parent-token");
            stack.Push(parentScreen);

            var childScreen = new ChildServiceScreen("child-token");
            parentScreen.Push(childScreen);

            Assert.Same(stack, parentScreen.ResolvedStack);
            Assert.Same(stack, childScreen.ResolvedStack);
            Assert.Equal("parent-token", childScreen.ResolvedParentToken.Value);

            var grandChild = new GrandChildServiceScreen();
            childScreen.Push(grandChild);

            Assert.Equal("parent-token", grandChild.ResolvedParentToken.Value);
            Assert.Equal("child-token", grandChild.ResolvedChildToken.Value);

            // Exiting back to parentScreen and pushing a sibling isolates it from the exited child's cached service.
            Assert.True(parentScreen.MakeCurrent());
            var sibling = new OptionalChildConsumerScreen();
            parentScreen.Push(sibling);

            Assert.Equal("parent-token", sibling.ResolvedParentToken.Value);
            Assert.Null(sibling.ResolvedChildToken);

            Verified = true;
        }
    }

    private sealed class FocusScopingGame : Game
    {
        private readonly HeadlessGameHost host;
        private readonly ScreenStack stack = new();
        private readonly FocusScreen screenA = new("A");
        private readonly FocusButton buttonA1 = new("A1") { Position = new Vector2(10f, 10f), Size = new Vector2(100f, 40f) };
        private readonly FocusButton buttonA2 = new("A2") { Position = new Vector2(10f, 60f), Size = new Vector2(100f, 40f) };
        private readonly FocusScreen screenB = new("B") { KeepAliveWhenSuspended = true, ExitLifetimeDuration = 100.0 };
        private readonly FocusButton buttonB1 = new("B1") { Position = new Vector2(200f, 10f), Size = new Vector2(100f, 40f) };
        private int frame;
        private int clicksBeforePush;
        private int bClicksBeforeExit;

        public FocusScopingGame(HeadlessGameHost host)
        {
            this.host = host;
        }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            screenA.AddRange([buttonA1, buttonA2]);
            screenB.Add(buttonB1);
            Root.Add(stack);
            stack.Push(screenA);
        }

        protected override void Update()
        {
            frame++;

            if (frame == 1)
            {
                Assert.Same(buttonA1, InputManager.FocusedDrawable);
                Assert.Equal(1, buttonA1.ClickCount);

                // Inject Tab for frame 2 -> moves focus to A2.
                host.InjectKeyDown(Key.Tab);
                host.InjectKeyUp(Key.Tab);
            }
            else if (frame == 2)
            {
                Assert.Same(buttonA2, InputManager.FocusedDrawable);

                // Push screenB while keeping screenA alive underneath: focus clears immediately.
                screenA.Push(screenB);
                Assert.Null(InputManager.FocusedDrawable);
                Assert.False(buttonA2.HasFocus);

                // Click at A1's coordinates for frame 3: must NOT hit or focus A1.
                clicksBeforePush = buttonA1.ClickCount;
                host.InjectMouseMove(new Vector2(20f, 20f));
                host.InjectMouseDown(MouseButton.Left);
                host.InjectMouseUp(MouseButton.Left);
            }
            else if (frame == 3)
            {
                Assert.Equal(clicksBeforePush, buttonA1.ClickCount);
                Assert.Null(InputManager.FocusedDrawable);

                // Tab twice inside screenB must stay on buttonB1, never leaking to screenA.
                host.InjectKeyDown(Key.Tab);
                host.InjectKeyUp(Key.Tab);
            }
            else if (frame == 4)
            {
                Assert.Same(buttonB1, InputManager.FocusedDrawable);

                host.InjectKeyDown(Key.Tab);
                host.InjectKeyUp(Key.Tab);
            }
            else if (frame == 5)
            {
                Assert.Same(buttonB1, InputManager.FocusedDrawable);

                // Exit screenB with animated lifetime: focus clears immediately and B1 ignores clicks.
                Assert.True(screenB.Exit());
                Assert.Same(screenA, stack.CurrentScreen);
                Assert.Null(InputManager.FocusedDrawable);
                Assert.False(buttonB1.HasFocus);
                Assert.True(screenB.IsAlive);

                bClicksBeforeExit = buttonB1.ClickCount;
                host.InjectMouseMove(new Vector2(220f, 20f));
                host.InjectMouseDown(MouseButton.Left);
                host.InjectMouseUp(MouseButton.Left);
                host.InjectKeyDown(Key.Tab);
                host.InjectKeyUp(Key.Tab);
            }
            else if (frame == 6)
            {
                Assert.Equal(bClicksBeforeExit, buttonB1.ClickCount);
                Assert.Same(buttonA1, InputManager.FocusedDrawable);
                Verified = true;
            }
        }
    }

    private sealed class SteadyStateAllocationGame : Game
    {
        private readonly ScreenStack stack = new();
        private readonly FocusScreen rootScreen = new("Root");
        private readonly FocusButton button = new("Btn") { Size = new Vector2(100f, 40f) };
        private int frameCount;

        public long SteadyStateAllocatedBytes { get; private set; } = -1;

        protected override void Load()
        {
            rootScreen.Add(button);
            Root.Add(stack);
            stack.Push(rootScreen);
        }

        protected override void Update()
        {
            frameCount++;

            if (frameCount == 15)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                stack.UpdateSubTree();
                var after = GC.GetAllocatedBytesForCurrentThread();
                SteadyStateAllocatedBytes = after - before;
            }
        }
    }
}
