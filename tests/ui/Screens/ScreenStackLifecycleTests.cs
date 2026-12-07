using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Timing;
using kajarlabs.Framework.UI.Screens;

namespace kajarlabs.Framework.UI.Tests.Screens;

[Collection("SDL")]
public sealed class ScreenStackLifecycleTests
{
    [Fact]
    public void PushAndExitEnforceDeterministicLifecycleOrderingAndEvents()
    {
        var log = new List<string>();
        var events = new List<string>();
        var first = new TrackingScreen("A", log);
        var second = new TrackingScreen("B", log);
        var third = new TrackingScreen("C", log);

        using var game = new ScreenTestGame(new ScreenStack(first));
        game.Stack.ScreenPushed += (src, dst) => events.Add($"Pushed:{nameOf(src)}->{nameOf(dst)}");
        game.Stack.ScreenExited += (exited, next) => events.Add($"Exited:{nameOf(exited)}->{nameOf(next)}");

        using var host = new HeadlessGameHost();
        var verified = false;
        game.OnUpdateFrame = frame =>
        {
            if (frame == 2)
            {
                Assert.Same(first, game.Stack.CurrentScreen);
                Assert.True(first.IsCurrentScreen());
                Assert.True(first.IsAlive);
                Assert.Equal(["A:Entering(null->A)"], log);
                Assert.Equal(["Pushed:null->A"], events);

                log.Clear();
                events.Clear();
                first.Push(second);
                Assert.Same(second, game.Stack.CurrentScreen);
                Assert.False(first.IsCurrentScreen());
                Assert.True(second.IsCurrentScreen());
                Assert.False(first.IsAlive);
                Assert.Equal(["A:Suspending(A->B)", "B:Entering(A->B)"], log);
                Assert.Equal(["Pushed:A->B"], events);

                log.Clear();
                events.Clear();
                second.Push(third);
                Assert.Same(third, game.Stack.CurrentScreen);
                Assert.Equal(["B:Suspending(B->C)", "C:Entering(B->C)"], log);
                Assert.Equal(["Pushed:B->C"], events);
            }
            else if (frame == 3)
            {
                log.Clear();
                events.Clear();
                Assert.True(third.Exit());
                Assert.Same(second, game.Stack.CurrentScreen);
                Assert.True(second.IsCurrentScreen());
                Assert.True(second.IsAlive);
                Assert.True(third.IsDisposed);
                Assert.Equal(["C:Exiting(C->B)", "B:Resuming(C->B)"], log);
                Assert.Equal(["Exited:C->B"], events);

                log.Clear();
                events.Clear();
                Assert.True(second.Exit());
                Assert.Same(first, game.Stack.CurrentScreen);
                Assert.True(first.IsCurrentScreen());
                Assert.True(second.IsDisposed);
                Assert.Equal(["B:Exiting(B->A)", "A:Resuming(B->A)"], log);
                Assert.Equal(["Exited:B->A"], events);

                log.Clear();
                events.Clear();
                Assert.True(first.Exit());
                Assert.Null(game.Stack.CurrentScreen);
                Assert.False(first.IsCurrentScreen());
                Assert.True(first.IsDisposed);
                Assert.Equal(["A:Exiting(A->null)"], log);
                Assert.Equal(["Exited:A->null"], events);

                // Exiting an empty stack is a safe no-op returning false.
                Assert.False(game.Stack.Exit());

                // Pushing onto a newly emptied stack works cleanly.
                var fourth = new TrackingScreen("D", log);
                log.Clear();
                events.Clear();
                game.Stack.Push(fourth);
                Assert.Same(fourth, game.Stack.CurrentScreen);
                Assert.Equal(["D:Entering(null->D)"], log);
                Assert.Equal(["Pushed:null->D"], events);
                verified = true;
            }
        };

        host.RunFrames(game, 3);
        Assert.True(verified);
    }

    [Fact]
    public void MakeCurrentUnwindsIntermediateScreensWithoutResumingThemAndHandlesVetoes()
    {
        var log = new List<string>();
        var events = new List<string>();
        var a = new TrackingScreen("A", log);
        var b = new TrackingScreen("B", log);
        var c = new TrackingScreen("C", log);
        var d = new TrackingScreen("D", log);

        using var game = new ScreenTestGame(new ScreenStack(a));
        game.Stack.ScreenExited += (exited, next) => events.Add($"Exited:{nameOf(exited)}->{nameOf(next)}");

        using var host = new HeadlessGameHost();
        var verified = false;
        game.OnUpdateFrame = frame =>
        {
            if (frame == 2)
            {
                a.Push(b);
                b.Push(c);
                c.Push(d);
                log.Clear();
                events.Clear();

                // Veto on intermediate screen B stops unwinding at B and resumes B.
                b.VetoExit = true;
                Assert.False(a.MakeCurrent());
                Assert.Same(b, game.Stack.CurrentScreen);
                Assert.True(d.IsDisposed);
                Assert.True(c.IsDisposed);
                Assert.False(b.IsDisposed);
                Assert.Equal(["D:Exiting(D->A)", "C:Exiting(C->A)", "B:Exiting(B->A)", "B:Resuming(D->B)"], log);
                Assert.Equal(["Exited:D->B", "Exited:C->B"], events);

                // Calling MakeCurrent on the already current screen is a no-op returning true.
                log.Clear();
                events.Clear();
                Assert.True(b.MakeCurrent());
                Assert.Empty(log);
                Assert.Empty(events);

                // Allowing B to exit completes unwinding to A.
                b.VetoExit = false;
                Assert.True(a.MakeCurrent());
                Assert.Same(a, game.Stack.CurrentScreen);
                Assert.True(b.IsDisposed);
                Assert.Equal(["B:Exiting(B->A)", "A:Resuming(B->A)"], log);
                Assert.Equal(["Exited:B->A"], events);
                verified = true;
            }
        };

        host.RunFrames(game, 2);
        Assert.True(verified);

        // Unattached or non-resumable targets throw InvalidOperationException.
        using var detached = new TrackingScreen("Detached", []);
        using var isolatedStack = new ScreenStack();
        Assert.Throws<InvalidOperationException>(() => detached.MakeCurrent());
        Assert.Throws<InvalidOperationException>(() => isolatedStack.MakeCurrent(detached));
    }

    [Fact]
    public void OnExitingVetoCancelsExitWithoutMutatingStackOrDisposing()
    {
        var log = new List<string>();
        var a = new TrackingScreen("A", log);
        var b = new TrackingScreen("B", log) { VetoExit = true };
        var exitedEventFired = false;

        using var game = new ScreenTestGame(new ScreenStack(a));
        game.Stack.ScreenExited += (_, _) => exitedEventFired = true;

        using var host = new HeadlessGameHost();
        var verified = false;
        game.OnUpdateFrame = frame =>
        {
            if (frame == 2)
            {
                a.Push(b);
                log.Clear();

                Assert.False(b.Exit());
                Assert.False(exitedEventFired);
                Assert.Same(b, game.Stack.CurrentScreen);
                Assert.True(b.IsCurrentScreen());
                Assert.False(b.IsDisposed);
                Assert.False(a.IsAlive);
                Assert.Equal(["B:Exiting(B->A)"], log);

                // Clearing veto lets exit succeed.
                b.VetoExit = false;
                Assert.True(b.Exit());
                Assert.True(exitedEventFired);
                Assert.Same(a, game.Stack.CurrentScreen);
                Assert.True(b.IsDisposed);
                verified = true;
            }
        };

        host.RunFrames(game, 2);
        Assert.True(verified);
    }

    [Fact]
    public void ValidForResumeFalseScreensAreSkippedAndExitedOnChildExit()
    {
        var log = new List<string>();
        var events = new List<string>();
        var a = new TrackingScreen("A", log);
        var b = new TrackingScreen("B", log) { ValidForResume = false };
        var c = new TrackingScreen("C", log) { ValidForResume = false };
        var d = new TrackingScreen("D", log);

        using var game = new ScreenTestGame(new ScreenStack(a));
        game.Stack.ScreenExited += (exited, next) => events.Add($"Exited:{nameOf(exited)}->{nameOf(next)}");

        using var host = new HeadlessGameHost();
        var verified = false;
        game.OnUpdateFrame = frame =>
        {
            if (frame == 2)
            {
                a.Push(b);
                b.Push(c);
                c.Push(d);
                log.Clear();
                events.Clear();

                Assert.True(d.Exit());
                Assert.Same(a, game.Stack.CurrentScreen);
                Assert.True(d.IsDisposed);
                Assert.True(c.IsDisposed);
                Assert.True(b.IsDisposed);
                Assert.False(a.IsDisposed);
                Assert.Equal(["D:Exiting(D->A)", "C:Exiting(C->A)", "B:Exiting(B->A)", "A:Resuming(D->A)"], log);
                Assert.Equal(["Exited:D->A", "Exited:C->A", "Exited:B->A"], events);

                // MakeCurrent rejects a screen with ValidForResume = false.
                var nonResumable = new TrackingScreen("NR", log) { ValidForResume = false };
                var top = new TrackingScreen("Top", log);
                a.Push(nonResumable);
                nonResumable.Push(top);
                Assert.Throws<InvalidOperationException>(() => nonResumable.MakeCurrent());

                // Exiting when all remaining screens have ValidForResume = false empties the stack.
                a.ValidForResume = false;
                log.Clear();
                Assert.True(top.Exit());
                Assert.Null(game.Stack.CurrentScreen);
                Assert.True(top.IsDisposed);
                Assert.True(nonResumable.IsDisposed);
                Assert.True(a.IsDisposed);
                verified = true;
            }
        };

        host.RunFrames(game, 2);
        Assert.True(verified);
    }

    [Fact]
    public void AnimatedExitWithFutureLifetimeEndRemainsAliveUntilExpiredAndDisposesAutomatically()
    {
        var clock = new ManualClock { CurrentTime = 100.0 };
        var stack = new ScreenStack();
        var first = new TrackingScreen("First", []);
        var animated = new TrackingScreen("Animated", []) { ExitLifetimeDuration = 50.0 };

        using var game = new ClockedScreenTestGame(stack, clock);
        var beforeExpiryAlive = false;
        var beforeExpiryDisposed = true;
        var afterExpiryDisposed = false;

        using var host = new HeadlessGameHost();
        game.OnUpdateFrame = frame =>
        {
            if (frame == 1)
            {
                stack.Push(first);
                first.Push(animated);

                Assert.True(animated.Exit());
                Assert.Same(first, stack.CurrentScreen);
                Assert.False(animated.IsCurrentScreen());
                Assert.False(animated.IsDisposed);
                Assert.True(animated.IsAlive);
                Assert.True(animated.RemoveWhenNotAlive);

                // Advance to 140 (< 150) for this frame's InputManager.UpdateSubTree.
                clock.CurrentTime = 140.0;
            }
            else if (frame == 2)
            {
                beforeExpiryAlive = animated.IsAlive;
                beforeExpiryDisposed = animated.IsDisposed;

                // Advance to 150 (== LifetimeEnd) so this frame's UpdateSubTree expires and disposes it.
                clock.CurrentTime = 150.0;
            }
            else if (frame == 3)
            {
                afterExpiryDisposed = animated.IsDisposed;
            }
        };

        host.RunFrames(game, 4);

        Assert.True(beforeExpiryAlive);
        Assert.False(beforeExpiryDisposed);
        Assert.True(afterExpiryDisposed);
    }

    [Fact]
    public void PushingOntoPrePopulatedScreenStackDuringGameLoadFlushesInitialScreenFirst()
    {
        var log = new List<string>();
        var first = new TrackingScreen("First", log);
        var second = new TrackingScreen("Second", log);
        var stack = new ScreenStack(first);

        using var game = new PreLoadChainGame(stack, second);
        using var host = new HeadlessGameHost();
        host.RunFrames(game, 2);

        Assert.Same(second, stack.CurrentScreen);
        Assert.Equal(["First:Entering(null->First)", "First:Suspending(First->Second)", "Second:Entering(First->Second)"], log);
    }

    private sealed class PreLoadChainGame : Game
    {
        private readonly ScreenStack stack;
        private readonly IScreen second;

        public PreLoadChainGame(ScreenStack stack, IScreen second)
        {
            this.stack = stack;
            this.second = second;
        }

        protected override void Load()
        {
            Root.Add(stack);
            stack.Push(second);
        }
    }

    private static string nameOf(IScreen? screen)
        => screen is TrackingScreen ts ? ts.Name : "null";

    private sealed class ManualClock : IFrameBasedClock
    {
        public double CurrentTime { get; set; }

        public double Rate { get; set; } = 1.0;

        public bool IsRunning => true;

        public double ElapsedFrameTime => 16.0;

        public void ProcessFrame()
        {
        }
    }

    private sealed class ScreenTestGame : Game
    {
        private int frameIndex;

        public ScreenTestGame(ScreenStack stack)
        {
            Stack = stack;
        }

        public ScreenStack Stack { get; }

        public Action<int>? OnUpdateFrame { get; set; }

        protected override void Load()
        {
            Root.Add(Stack);
        }

        protected override void Update()
        {
            frameIndex++;
            OnUpdateFrame?.Invoke(frameIndex);
        }
    }

    private sealed class ClockedScreenTestGame : Game
    {
        private readonly ScreenStack stack;
        private readonly ManualClock clock;
        private int frameIndex;

        public ClockedScreenTestGame(ScreenStack stack, ManualClock clock)
        {
            this.stack = stack;
            this.clock = clock;
        }

        public Action<int>? OnUpdateFrame { get; set; }

        protected override void Load()
        {
            var container = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Size = System.Numerics.Vector2.One,
                Clock = clock,
                ProcessCustomClock = false,
            };
            container.Add(stack);
            Root.Add(container);
        }

        protected override void Update()
        {
            frameIndex++;
            OnUpdateFrame?.Invoke(frameIndex);
        }
    }

    private sealed class TrackingScreen : Screen
    {
        private readonly List<string> log;

        public TrackingScreen(string name, List<string> log)
        {
            Name = name;
            this.log = log;
        }

        public string Name { get; }

        public bool VetoExit { get; set; }

        public double? ExitLifetimeDuration { get; set; }

        public override void OnEntering(ScreenTransitionEvent e)
            => log.Add($"{Name}:Entering({nameOf(e.Source)}->{nameOf(e.Destination)})");

        public override void OnSuspending(ScreenTransitionEvent e)
            => log.Add($"{Name}:Suspending({nameOf(e.Source)}->{nameOf(e.Destination)})");

        public override void OnResuming(ScreenTransitionEvent e)
            => log.Add($"{Name}:Resuming({nameOf(e.Source)}->{nameOf(e.Destination)})");

        public override bool OnExiting(ScreenTransitionEvent e)
        {
            log.Add($"{Name}:Exiting({nameOf(e.Source)}->{nameOf(e.Destination)})");

            if (VetoExit)
                return true;

            if (ExitLifetimeDuration is { } duration)
                LifetimeEnd = Time + duration;

            return false;
        }
    }
}
