using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI.Screens;

/// <summary>
/// Manages a hierarchical stack of <see cref="IScreen"/> instances with deterministic lifecycle transitions,
/// parent-scoped dependency resolution, asynchronous loading, and focus isolation.
/// </summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "ScreenStack is the canonical public API name specified by the Phase 11 UI design decision (#199).")]
public class ScreenStack : CompositeDrawable
{
    private readonly List<IScreen> stack = [];
    private List<IScreen>? pendingPreLoadPushes;
    private PendingAsyncPush? activeAsyncPush;
    private InputManager? inputManager;
    private bool isTransitioning;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScreenStack"/> class.
    /// </summary>
    public ScreenStack()
        : this(baseScreen: null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ScreenStack"/> class with an optional initial <paramref name="baseScreen"/>.
    /// </summary>
    /// <param name="baseScreen">Optional initial screen pushed once the stack loads.</param>
    public ScreenStack(IScreen? baseScreen)
    {
        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;

        if (baseScreen is not null)
            Push(baseScreen);
    }

    /// <summary>
    /// Gets the currently active top screen in the stack, or <see langword="null"/> when empty.
    /// </summary>
    public IScreen? CurrentScreen => stack.Count > 0 ? stack[^1] : null;

    /// <summary>
    /// Occurs after a screen is pushed and enters the stack, passing <c>(source, destination)</c>.
    /// </summary>
    public event Action<IScreen?, IScreen>? ScreenPushed;

    /// <summary>
    /// Occurs after a screen exits the stack, passing <c>(exited, newCurrent)</c>.
    /// </summary>
    public event Action<IScreen, IScreen?>? ScreenExited;

    /// <summary>
    /// Synchronously pushes <paramref name="screen"/> onto the stack, suspending the current screen if present.
    /// </summary>
    /// <param name="screen">The screen to push onto the stack.</param>
    public void Push(IScreen screen)
    {
        var screenDrawable = validatePushTarget(screen);

        if (isTransitioning)
            throw new InvalidOperationException("Cannot push a screen while a ScreenStack transition is in progress.");

        if (activeAsyncPush is not null)
            throw new InvalidOperationException("Cannot push a screen while an asynchronous screen push is in progress.");

        if (LoadState == LoadState.NotLoaded)
        {
            prepareForStack(screen, screenDrawable);
            pendingPreLoadPushes ??= [];
            pendingPreLoadPushes.Add(screen);
            return;
        }

        flushPendingPreLoadPushes();

        var parentDependencies = getTopDependencies();
        prepareForStack(screen, screenDrawable);

        if (screenDrawable.LoadState == LoadState.NotLoaded)
        {
            try
            {
                AddInternal(screenDrawable, parentDependencies);
            }
            catch
            {
                if (screen is Screen ownedScreen && ReferenceEquals(ownedScreen.OwningStack, this))
                    ownedScreen.OwningStack = null;

                throw;
            }
        }
        else
        {
            AddInternal(screenDrawable, parentDependencies);
        }

        completePushTransition(screen);
    }

    /// <summary>
    /// Asynchronously loads <paramref name="screen"/> against the current screen's dependency scope
    /// and pushes it onto the stack on the update thread.
    /// </summary>
    /// <param name="screen">The screen to load asynchronously and push.</param>
    /// <param name="cancellationToken">Optional token used to cancel the asynchronous load.</param>
    public Task PushAsync(IScreen screen, CancellationToken cancellationToken = default)
        => pushAsyncCore(expectedSource: null, screen, cancellationToken);

    internal Task PushAsyncFrom(IScreen source, IScreen screen, CancellationToken cancellationToken)
        => pushAsyncCore(expectedSource: source, screen, cancellationToken);

    /// <summary>
    /// Exits the current screen (or <paramref name="source"/> when specified) if allowed by <see cref="IScreen.OnExiting"/>,
    /// skipping any non-resumable screens beneath it and resuming the next valid screen.
    /// </summary>
    /// <param name="source">Optional expected current screen. When non-null and not <see cref="CurrentScreen"/>, no exit occurs.</param>
    /// <returns><see langword="true"/> if the exit succeeded; <see langword="false"/> if empty, mismatched, or vetoed.</returns>
    public bool Exit(IScreen? source = null)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        if (isTransitioning)
            throw new InvalidOperationException("Cannot exit a screen while a ScreenStack transition is in progress.");

        if (stack.Count == 0)
            return false;

        var exiting = stack[^1];

        if (source is not null && !ReferenceEquals(exiting, source))
            return false;

        var destination = findResumableDestinationBelow(stack.Count - 1);

        isTransitioning = true;
        List<IScreen>? skippedScreens = null;
        var exitedToDestination = false;

        try
        {
            if (exiting.OnExiting(new ScreenTransitionEvent(exiting, destination)))
                return false;

            cancelActiveAsyncPush();

            stack.RemoveAt(stack.Count - 1);
            detachScreenLifecycle(exiting);

            while (stack.Count > 0 && !stack[^1].ValidForResume)
            {
                var skipped = stack[^1];
                stack.RemoveAt(stack.Count - 1);
                skipped.OnExiting(new ScreenTransitionEvent(skipped, destination));
                detachScreenLifecycle(skipped);
                skippedScreens ??= [];
                skippedScreens.Add(skipped);
            }

            clearFocusIfInStack();

            if (destination is not null)
            {
                if (destination is Drawable destDrawable)
                    destDrawable.LifetimeEnd = double.MaxValue;

                destination.OnResuming(new ScreenTransitionEvent(exiting, destination));
            }

            exitedToDestination = true;
        }
        finally
        {
            isTransitioning = false;
        }

        if (exitedToDestination)
        {
            ScreenExited?.Invoke(exiting, destination);

            if (skippedScreens is not null)
            {
                for (var i = 0; i < skippedScreens.Count; i++)
                    ScreenExited?.Invoke(skippedScreens[i], destination);
            }
        }

        return true;
    }

    /// <summary>
    /// Unwinds screens above <paramref name="target"/> until <paramref name="target"/> becomes <see cref="CurrentScreen"/>.
    /// </summary>
    /// <param name="target">The resumable screen already present in this stack to make current.</param>
    /// <returns><see langword="true"/> if <paramref name="target"/> is now <see cref="CurrentScreen"/>; <see langword="false"/> if an exit was vetoed.</returns>
    public bool MakeCurrent(IScreen target)
    {
        ArgumentNullException.ThrowIfNull(target);
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        if (isTransitioning)
            throw new InvalidOperationException("Cannot unwind the screen stack while a ScreenStack transition is in progress.");

        var targetIndex = stack.IndexOf(target);

        if (targetIndex < 0)
            throw new InvalidOperationException("The target screen is not currently in this ScreenStack.");

        if (!target.ValidForResume)
            throw new InvalidOperationException("Cannot make a screen current when ValidForResume is false.");

        if (targetIndex == stack.Count - 1)
            return true;

        var originalTop = stack[^1];
        IScreen? finalCurrent = target;
        List<IScreen>? exitedScreens = null;

        isTransitioning = true;

        try
        {
            while (stack.Count - 1 > targetIndex)
            {
                var top = stack[^1];
                var canVeto = ReferenceEquals(top, originalTop) || top.ValidForResume;

                if (top.OnExiting(new ScreenTransitionEvent(top, target)) && canVeto)
                {
                    finalCurrent = top;
                    break;
                }

                if (ReferenceEquals(top, originalTop))
                    cancelActiveAsyncPush();

                stack.RemoveAt(stack.Count - 1);
                exitedScreens ??= [];
                exitedScreens.Add(top);
                detachScreenLifecycle(top);
            }

            clearFocusIfInStack();

            if (exitedScreens is not null && finalCurrent is not null)
            {
                if (finalCurrent is Drawable currentDrawable)
                    currentDrawable.LifetimeEnd = double.MaxValue;

                finalCurrent.OnResuming(new ScreenTransitionEvent(originalTop, finalCurrent));
            }
        }
        finally
        {
            isTransitioning = false;
        }

        if (exitedScreens is not null)
        {
            for (var i = 0; i < exitedScreens.Count; i++)
                ScreenExited?.Invoke(exitedScreens[i], finalCurrent);
        }

        return ReferenceEquals(finalCurrent, target);
    }

    /// <inheritdoc />
    public override bool BuildPositionalInputQueue(Vector2 screenSpacePosition, List<Drawable> queue)
    {
        ArgumentNullException.ThrowIfNull(queue);

        if (IsDisposed || LoadState == LoadState.Loading || !IsPresent)
            return false;

        var receiveInput = ReceivePositionalInputAt(screenSpacePosition);

        if (Masking && !receiveInput)
            return false;

        if (CurrentScreen is Drawable currentDrawable)
            currentDrawable.BuildPositionalInputQueue(screenSpacePosition, queue);

        if (HandlePositionalInput && receiveInput)
            queue.Add(this);

        return true;
    }

    /// <inheritdoc />
    public override bool BuildNonPositionalInputQueue(List<Drawable> queue)
    {
        ArgumentNullException.ThrowIfNull(queue);

        if (IsDisposed || LoadState == LoadState.Loading || !IsPresent)
            return false;

        if (CurrentScreen is Drawable currentDrawable)
            currentDrawable.BuildNonPositionalInputQueue(queue);

        if (HandleNonPositionalInput)
            queue.Add(this);

        return true;
    }

    /// <inheritdoc />
    protected override bool CanChildReceiveFocus(Drawable child)
        => ReferenceEquals(child, CurrentScreen);

    /// <inheritdoc />
    protected override void CacheDependencies(DependencyCollection dependencies)
    {
        base.CacheDependencies(dependencies);
        dependencies.Cache(this);
    }

    /// <inheritdoc />
    protected override void Load()
    {
        base.Load();
        Dependencies.TryGet(out inputManager);
    }

    /// <inheritdoc />
    protected override void LoadComplete()
    {
        base.LoadComplete();
        flushPendingPreLoadPushes();
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (!disposing || IsDisposed)
            return;

        cancelActiveAsyncPush();

        if (pendingPreLoadPushes is not null)
        {
            for (var i = 0; i < pendingPreLoadPushes.Count; i++)
            {
                var pending = pendingPreLoadPushes[i];

                if (pending is Screen ownedScreen && ReferenceEquals(ownedScreen.OwningStack, this))
                    ownedScreen.OwningStack = null;

                if (pending is Drawable drawable && !drawable.IsDisposed && drawable.Parent is null)
                    drawable.Dispose();
            }

            pendingPreLoadPushes.Clear();
            pendingPreLoadPushes = null;
        }

        for (var i = 0; i < stack.Count; i++)
        {
            if (stack[i] is Screen ownedScreen && ReferenceEquals(ownedScreen.OwningStack, this))
                ownedScreen.OwningStack = null;
        }

        stack.Clear();
        inputManager = null;
        base.Dispose(disposing);
    }

    private async Task pushAsyncCore(IScreen? expectedSource, IScreen screen, CancellationToken cancellationToken)
    {
        var screenDrawable = validatePushTarget(screen);

        if (LoadState == LoadState.NotLoaded)
            throw new InvalidOperationException("Cannot push a screen asynchronously before ScreenStack is loaded.");

        flushPendingPreLoadPushes();

        if (isTransitioning)
            throw new InvalidOperationException("Cannot push a screen while a ScreenStack transition is in progress.");

        if (activeAsyncPush is not null)
            throw new InvalidOperationException("Cannot push a screen while an asynchronous screen push is in progress.");

        if (screenDrawable.LoadState == LoadState.Loading)
            throw new InvalidOperationException("Cannot push a screen while it is already loading.");

        if (cancellationToken.IsCancellationRequested)
        {
            screenDrawable.Dispose();
            await Task.FromCanceled(cancellationToken).ConfigureAwait(false);
            return;
        }

        var sourceAtStart = expectedSource ?? CurrentScreen;

        if (expectedSource is not null && !ReferenceEquals(CurrentScreen, expectedSource))
            return;

        var parentDependencies = getTopDependencies();
        prepareForStack(screen, screenDrawable);

        var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var pending = new PendingAsyncPush(screen, screenDrawable, sourceAtStart, linkedCts);
        activeAsyncPush = pending;

        try
        {
            await LoadComponentAsync(
                screenDrawable,
                parentDependencies,
                loaded => completePendingAsyncPush(pending, loaded),
                linkedCts.Token).ConfigureAwait(false);
        }
        catch
        {
            cleanupAbortedAsyncPush(pending);
            throw;
        }
        finally
        {
            if (ReferenceEquals(activeAsyncPush, pending))
                activeAsyncPush = null;

            linkedCts.Dispose();
        }
    }

    private void completePendingAsyncPush(PendingAsyncPush pending, Drawable loadedDrawable)
    {
        if (ReferenceEquals(activeAsyncPush, pending))
            activeAsyncPush = null;

        if (pending.Cts.IsCancellationRequested
            || IsDisposed
            || loadedDrawable.IsDisposed
            || !ReferenceEquals(CurrentScreen, pending.ExpectedSource))
        {
            if (pending.Screen is Screen ownedScreen && ReferenceEquals(ownedScreen.OwningStack, this))
                ownedScreen.OwningStack = null;

            if (!loadedDrawable.IsDisposed && loadedDrawable.Parent is null)
                loadedDrawable.Dispose();

            return;
        }

        AddInternal(loadedDrawable, getTopDependencies());
        completePushTransition(pending.Screen);
    }

    private void cleanupAbortedAsyncPush(PendingAsyncPush pending)
    {
        if (ReferenceEquals(activeAsyncPush, pending))
            activeAsyncPush = null;

        if (pending.Screen is Screen ownedScreen && ReferenceEquals(ownedScreen.OwningStack, this))
            ownedScreen.OwningStack = null;

        if (!pending.ScreenDrawable.IsDisposed && pending.ScreenDrawable.Parent is null)
            pending.ScreenDrawable.Dispose();
    }

    private void cancelActiveAsyncPush()
    {
        if (activeAsyncPush is not { } pending)
            return;

        activeAsyncPush = null;
        pending.Cts.Cancel();

        if (pending.Screen is Screen ownedScreen && ReferenceEquals(ownedScreen.OwningStack, this))
            ownedScreen.OwningStack = null;

        if (!pending.ScreenDrawable.IsDisposed && pending.ScreenDrawable.Parent is null)
            pending.ScreenDrawable.Dispose();
    }

    private void flushPendingPreLoadPushes()
    {
        if (pendingPreLoadPushes is null || pendingPreLoadPushes.Count == 0)
            return;

        var pending = pendingPreLoadPushes;
        pendingPreLoadPushes = null;

        for (var i = 0; i < pending.Count; i++)
        {
            var screen = pending[i];

            if (screen is not Drawable screenDrawable || screenDrawable.IsDisposed)
                continue;

            var parentDependencies = getTopDependencies();
            AddInternal(screenDrawable, parentDependencies);
            completePushTransition(screen);
        }
    }

    private void completePushTransition(IScreen next)
    {
        var previous = CurrentScreen;
        var transition = new ScreenTransitionEvent(previous, next);

        isTransitioning = true;

        try
        {
            if (previous is not null)
            {
                if (previous is Drawable prevDrawable)
                    prevDrawable.LifetimeEnd = prevDrawable.Time;

                previous.OnSuspending(transition);
            }

            stack.Add(next);
            clearFocusIfInStack();
            next.OnEntering(transition);
        }
        finally
        {
            isTransitioning = false;
        }

        ScreenPushed?.Invoke(previous, next);
    }

    private void detachScreenLifecycle(IScreen exiting)
    {
        if (exiting is Screen ownedScreen && ReferenceEquals(ownedScreen.OwningStack, this))
            ownedScreen.OwningStack = null;

        if (exiting is not Drawable exitingDrawable || exitingDrawable.IsDisposed)
            return;

        var hasAnimatedExitLifetime = exitingDrawable.LifetimeEnd < double.MaxValue
            && double.IsFinite(exitingDrawable.LifetimeEnd)
            && exitingDrawable.LifetimeEnd > exitingDrawable.Time;

        if (hasAnimatedExitLifetime)
        {
            exitingDrawable.RemoveWhenNotAlive = true;
            return;
        }

        if (ReferenceEquals(exitingDrawable.Parent, this))
            RemoveInternal(exitingDrawable, disposeImmediately: true);
        else
            exitingDrawable.Dispose();
    }

    private IScreen? findResumableDestinationBelow(int topIndex)
    {
        for (var i = topIndex - 1; i >= 0; i--)
        {
            if (stack[i].ValidForResume)
                return stack[i];
        }

        return null;
    }

    private IReadOnlyDependencyCollection getTopDependencies()
        => stack.Count > 0 && stack[^1] is Drawable topDrawable
            ? topDrawable.Dependencies
            : Dependencies;

    private Drawable validatePushTarget(IScreen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        if (screen is not Drawable screenDrawable)
            throw new ArgumentException("Screen must derive from Drawable.", nameof(screen));

        ObjectDisposedException.ThrowIf(screenDrawable.IsDisposed, screenDrawable);

        if (!screen.ValidForPush)
            throw new InvalidOperationException("Cannot push a screen whose ValidForPush property is false.");

        if (screenDrawable.LoadState == LoadState.Loading)
            throw new InvalidOperationException("Cannot push a screen while it is already loading.");

        if (screenDrawable.Parent is not null)
            throw new InvalidOperationException("Cannot push a screen that already has a parent Drawable.");

        return screenDrawable;
    }

    private void prepareForStack(IScreen screen, Drawable screenDrawable)
    {
        screen.ValidForPush = false;
        screenDrawable.RemoveWhenNotAlive = false;

        if (screen is Screen ownedScreen)
        {
            ownedScreen.OwningStack = this;
            ownedScreen.WasAttachedToStack = true;
        }
    }

    private void clearFocusIfInStack()
    {
        if (inputManager?.FocusedDrawable is not { } focused)
            return;

        if (isDescendant(focused))
            inputManager.ChangeFocus(null);
    }

    private bool isDescendant(Drawable target)
    {
        for (Drawable? current = target; current is not null; current = current.Parent)
        {
            if (ReferenceEquals(current, this))
                return true;
        }

        return false;
    }

    private sealed class PendingAsyncPush
    {
        public PendingAsyncPush(
            IScreen screen,
            Drawable screenDrawable,
            IScreen? expectedSource,
            CancellationTokenSource cts)
        {
            Screen = screen;
            ScreenDrawable = screenDrawable;
            ExpectedSource = expectedSource;
            Cts = cts;
        }

        public IScreen Screen { get; }

        public Drawable ScreenDrawable { get; }

        public IScreen? ExpectedSource { get; }

        public CancellationTokenSource Cts { get; }
    }
}
