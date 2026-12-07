using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.UI.Screens;

namespace kajarlabs.Framework.UI.Tests.Screens;

[Collection("SDL")]
public sealed partial class ScreenStackAsyncAndGuardsTests
{
    [Fact]
    public void PushAsyncLoadsOffUpdateThreadEntersOnUpdateThreadAndGuardsConcurrentPushes()
    {
        var ct = TestContext.Current.CancellationToken;
        using var loadStarted = new ManualResetEventSlim(false);
        using var allowFinish = new ManualResetEventSlim(false);
        using var game = new PushAsyncFlowGame(loadStarted, allowFinish, ct);
        using var host = new HeadlessGameHost();

        using var watchdog = ct.Register(host.Exit);
        host.Run(game);

        Assert.Null(game.Failure);
        Assert.True(game.Verified);
    }

    [Fact]
    public void RapidExitCancelsInFlightPushAsyncAndExternalLoadComponentAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        using var game = new RapidExitAsyncGame(ct);
        using var host = new HeadlessGameHost();

        using var watchdog = ct.Register(host.Exit);
        host.Run(game);

        Assert.Null(game.Failure);
        Assert.True(game.Verified);
    }

    [Fact]
    public void ReEntrantTransitionsInsideLifecycleHooksThrowInvalidOperationException()
    {
        using var game = new ReEntrantGuardGame();
        using var host = new HeadlessGameHost();
        host.RunFrames(game, 2);

        Assert.True(game.Verified);
    }

    [Fact]
    public void HeadlessHostSupportsLoadComponentAsyncPushFlow()
    {
        var ct = TestContext.Current.CancellationToken;
        using var game = new AsyncHostGame(ct);
        using var host = new HeadlessGameHost();

        using var watchdog = ct.Register(host.Exit);
        host.Run(game);

        Assert.NotNull(game.LoadTask);
        Assert.True(game.LoadTask.IsCompletedSuccessfully);
        Assert.True(game.ChildEntered);
        Assert.Same(game.ChildScreen, game.Stack.CurrentScreen);
    }

    [Fact]
    public async Task DisposingScreenStackDuringPushAsyncCancelsLoadAndDisposesPendingScreen()
    {
        var ct = TestContext.Current.CancellationToken;
        using var started = new ManualResetEventSlim(false);
        using var allowFinish = new ManualResetEventSlim(false);
        var pending = new AsyncChildScreen(started, allowFinish);
        using var game = new DisposeDuringAsyncGame(pending, started, ct);
        using var host = new HeadlessGameHost();

        using var watchdog = ct.Register(host.Exit);
        host.Run(game);

        Assert.NotNull(game.PushTask);
        allowFinish.Set();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => game.PushTask!);
        Assert.False(pending.Entered);
        Assert.True(pending.IsDisposed);
    }

    private sealed partial class AsyncRootScreen : Screen
    {
        [Cached(typeof(string))]
        private readonly string rootTag = "async-root-value";

        public bool VetoExit { get; set; }

        public double? ExitLifetimeDuration { get; set; }

        public override bool OnExiting(ScreenTransitionEvent e)
        {
            if (VetoExit)
                return true;

            if (ExitLifetimeDuration is { } duration)
                LifetimeEnd = Time + duration;

            return false;
        }
    }

    private sealed partial class AsyncChildScreen : Screen
    {
        private readonly ManualResetEventSlim? loadStarted;
        private readonly ManualResetEventSlim? allowFinish;

        public AsyncChildScreen(ManualResetEventSlim? loadStarted = null, ManualResetEventSlim? allowFinish = null)
        {
            this.loadStarted = loadStarted;
            this.allowFinish = allowFinish;
        }

        [Resolved]
        public string ResolvedRootTag { get; private set; } = string.Empty;

        public int LoadThreadId { get; private set; }

        public bool Entered { get; private set; }

        protected override void Load()
        {
            LoadThreadId = Environment.CurrentManagedThreadId;
            loadStarted?.Set();
            allowFinish?.Wait(TimeSpan.FromSeconds(5));
        }

        public override void OnEntering(ScreenTransitionEvent e) => Entered = true;
    }

    private sealed class ReEntrantScreen : Screen
    {
        private readonly Action<Screen>? onEnter;
        private readonly Action<Screen>? onExit;

        public ReEntrantScreen(Action<Screen>? onEnter = null, Action<Screen>? onExit = null)
        {
            this.onEnter = onEnter;
            this.onExit = onExit;
        }

        public override void OnEntering(ScreenTransitionEvent e) => onEnter?.Invoke(this);

        public override bool OnExiting(ScreenTransitionEvent e)
        {
            onExit?.Invoke(this);
            return false;
        }
    }

    private sealed class PushAsyncFlowGame : Game
    {
        private readonly ManualResetEventSlim loadStarted;
        private readonly ManualResetEventSlim allowFinish;
        private readonly CancellationToken ct;
        private readonly ScreenStack stack = new();
        private readonly AsyncRootScreen baseScreen = new();
        private readonly AsyncChildScreen asyncChild;
        private int updateThreadId;
        private int step;
        private Task? pushTask;

        public PushAsyncFlowGame(ManualResetEventSlim loadStarted, ManualResetEventSlim allowFinish, CancellationToken ct)
        {
            this.loadStarted = loadStarted;
            this.allowFinish = allowFinish;
            this.ct = ct;
            asyncChild = new AsyncChildScreen(loadStarted, allowFinish);
        }

        public Exception? Failure { get; private set; }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            updateThreadId = Environment.CurrentManagedThreadId;
            Root.Add(stack);
            stack.Push(baseScreen);
        }

        protected override void Update()
        {
            try
            {
                if (step == 0)
                {
                    pushTask = baseScreen.PushAsync(asyncChild, ct);
                    step = 1;
                }
                else if (step == 1)
                {
                    if (!loadStarted.IsSet)
                    {
                        Thread.Sleep(1);
                        return;
                    }

                    Assert.Equal(LoadState.Loading, asyncChild.LoadState);
                    Assert.NotEqual(updateThreadId, asyncChild.LoadThreadId);
                    Assert.Same(baseScreen, stack.CurrentScreen);

                    // Double-push and concurrent sync/async pushes are rejected while async push is active.
                    Assert.Throws<InvalidOperationException>(() => stack.Push(asyncChild));
                    Assert.Throws<InvalidOperationException>(() => stack.Push(new AsyncChildScreen()));
                    var concurrentTask = stack.PushAsync(new AsyncChildScreen(), ct);
                    Assert.True(concurrentTask.IsFaulted);
                    Assert.IsType<InvalidOperationException>(concurrentTask.Exception!.InnerException);

                    allowFinish.Set();
                    step = 2;
                }
                else if (step == 2)
                {
                    if (pushTask is null || !pushTask.IsCompleted)
                    {
                        Thread.Sleep(1);
                        return;
                    }

                    Assert.True(pushTask.IsCompletedSuccessfully);
                    Assert.Same(asyncChild, stack.CurrentScreen);
                    Assert.Equal(LoadState.Loaded, asyncChild.LoadState);
                    Assert.Equal("async-root-value", asyncChild.ResolvedRootTag);
                    Assert.True(asyncChild.Entered);
                    Assert.False(baseScreen.IsAlive);

                    // Re-pushing an already-pushed screen throws because ValidForPush is false.
                    Assert.False(asyncChild.ValidForPush);
                    Assert.Throws<InvalidOperationException>(() => stack.Push(asyncChild));

                    Verified = true;
                    Exit();
                }
            }
            catch (Exception ex)
            {
                Failure = ex;
                allowFinish.Set();
                Exit();
            }
        }
    }

    private sealed class RapidExitAsyncGame : Game
    {
        private readonly CancellationToken ct;
        private readonly ScreenStack stack = new();
        private readonly AsyncRootScreen first = new();
        private readonly AsyncRootScreen second = new();
        private readonly ManualResetEventSlim started1 = new(false);
        private readonly ManualResetEventSlim allow1 = new(false);
        private readonly ManualResetEventSlim started2 = new(false);
        private readonly ManualResetEventSlim allow2 = new(false);
        private AsyncChildScreen? pending1;
        private AsyncChildScreen? pending2;
        private AsyncRootScreen? animatedExiting;
        private Task? pushTask1;
        private Task? externalLoadTask;
        private int step;

        public RapidExitAsyncGame(CancellationToken ct)
        {
            this.ct = ct;
        }

        public Exception? Failure { get; private set; }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            Root.Add(stack);
            stack.Push(first);
            first.Push(second);
        }

        protected override void Update()
        {
            try
            {
                if (step == 0)
                {
                    pending1 = new AsyncChildScreen(started1, allow1);
                    pushTask1 = second.PushAsync(pending1, ct);
                    step = 1;
                }
                else if (step == 1)
                {
                    if (!started1.IsSet)
                    {
                        Thread.Sleep(1);
                        return;
                    }

                    // Vetoed exit must preserve the in-flight PushAsync.
                    second.VetoExit = true;
                    Assert.False(second.Exit());
                    Assert.Same(second, stack.CurrentScreen);

                    // Confirmed exit cancels PushAsync and disposes pending1 without entering.
                    second.VetoExit = false;
                    Assert.True(second.Exit());
                    Assert.Same(first, stack.CurrentScreen);
                    allow1.Set();
                    step = 2;
                }
                else if (step == 2)
                {
                    if (pushTask1 is null || !pushTask1.IsCompleted)
                    {
                        Thread.Sleep(1);
                        return;
                    }

                    Assert.True(pushTask1.IsCanceled);
                    Assert.False(pending1!.Entered);
                    Assert.True(pending1.IsDisposed);

                    // External LoadComponentAsync(child, parent.Push) with animated exit ignores stale Push safely.
                    animatedExiting = new AsyncRootScreen { ExitLifetimeDuration = 100.0 };
                    first.Push(animatedExiting);

                    pending2 = new AsyncChildScreen(started2, allow2);
                    externalLoadTask = animatedExiting.LoadComponentAsync(pending2, animatedExiting.Push, ct);
                    step = 3;
                }
                else if (step == 3)
                {
                    if (!started2.IsSet)
                    {
                        Thread.Sleep(1);
                        return;
                    }

                    Assert.True(animatedExiting!.Exit());
                    Assert.Same(first, stack.CurrentScreen);
                    Assert.False(animatedExiting.IsDisposed);
                    allow2.Set();
                    step = 4;
                }
                else if (step == 4)
                {
                    if (externalLoadTask is null || !externalLoadTask.IsCompleted)
                    {
                        Thread.Sleep(1);
                        return;
                    }

                    Assert.True(externalLoadTask.IsCompletedSuccessfully);
                    Assert.Same(first, stack.CurrentScreen);
                    Assert.False(pending2!.Entered);
                    Assert.True(pending2.IsDisposed);

                    Verified = true;
                    Exit();
                }
            }
            catch (Exception ex)
            {
                Failure = ex;
                allow1.Set();
                allow2.Set();
                Exit();
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (disposing)
            {
                allow1.Set();
                allow2.Set();
                started1.Dispose();
                allow1.Dispose();
                started2.Dispose();
                allow2.Dispose();
            }
        }
    }

    private sealed class ReEntrantGuardGame : Game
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

            var badEnter = new ReEntrantScreen(onEnter: s => s.Push(new ReEntrantScreen()));
            Assert.Throws<InvalidOperationException>(() => stack.Push(badEnter));

            var baseScreen = new ReEntrantScreen();
            stack.Push(baseScreen);

            var badExit = new ReEntrantScreen(onExit: s => _ = s.Exit());
            baseScreen.Push(badExit);
            Assert.Throws<InvalidOperationException>(() => badExit.Exit());

            Verified = true;
        }
    }

    private sealed class AsyncHostGame : Game
    {
        private readonly CancellationToken ct;

        public AsyncHostGame(CancellationToken ct)
        {
            this.ct = ct;
        }

        public ScreenStack Stack { get; } = new();

        public AsyncRootScreen BaseScreen { get; } = new();

        public AsyncChildScreen ChildScreen { get; } = new();

        public Task<AsyncChildScreen>? LoadTask { get; private set; }

        public bool ChildEntered => ChildScreen.Entered;

        protected override void Load()
        {
            Root.Add(Stack);
            Stack.Push(BaseScreen);
            LoadTask = BaseScreen.LoadComponentAsync(ChildScreen, BaseScreen.Push, ct);
        }

        protected override void Update()
        {
            if (LoadTask is { IsCompleted: true } && (!LoadTask.IsCompletedSuccessfully || ChildScreen.LoadState == LoadState.Loaded))
                Exit();
            else
                Thread.Sleep(1);
        }
    }

    private sealed class DisposeDuringAsyncGame : Game
    {
        private readonly ScreenStack stack = new();
        private readonly AsyncRootScreen baseScreen = new();
        private readonly AsyncChildScreen pending;
        private readonly ManualResetEventSlim started;
        private readonly CancellationToken ct;
        private int step;

        public DisposeDuringAsyncGame(AsyncChildScreen pending, ManualResetEventSlim started, CancellationToken ct)
        {
            this.pending = pending;
            this.started = started;
            this.ct = ct;
        }

        public Task? PushTask { get; private set; }

        protected override void Load()
        {
            Root.Add(stack);
            stack.Push(baseScreen);
        }

        protected override void Update()
        {
            if (step == 0)
            {
                PushTask = baseScreen.PushAsync(pending, ct);
                step = 1;
            }
            else if (step == 1)
            {
                if (!started.IsSet)
                {
                    Thread.Sleep(1);
                    return;
                }

                Root.Remove(stack, disposeImmediately: true);
                Exit();
            }
        }
    }
}
