using System.Numerics;
using kajarlabs.Framework.Audio;
using kajarlabs.Framework.DevTools.Snapshots;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Threading;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.DevTools;

/// <summary>
/// Thread-safe runtime introspection and control session attached to a <see cref="GameHost"/>.
/// Safely dispatches scene graph reads and commands onto the host's <see cref="UpdateThread"/>
/// so external callers (such as an MCP server or background tooling) never race with scene updates.
/// </summary>
public sealed class DevToolsSession : IDisposable
{
    /// <summary>
    /// Default timeout applied when waiting for scheduled <see cref="UpdateThread"/> operations.
    /// </summary>
    public static readonly TimeSpan DEFAULT_TIMEOUT = TimeSpan.FromSeconds(5);

    private readonly DrawableIdRegistry idRegistry = new();
    private int disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="DevToolsSession"/> class.
    /// </summary>
    /// <param name="host">The <see cref="GameHost"/> to inspect and control.</param>
    /// <param name="logSink">Optional <see cref="RingBufferLogSink"/> attached to <paramref name="host"/>.</param>
    /// <param name="defaultTimeout">Optional default timeout for scheduled update-thread operations.</param>
    public DevToolsSession(
        GameHost host,
        RingBufferLogSink? logSink = null,
        TimeSpan? defaultTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (defaultTimeout is { } timeout && timeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(defaultTimeout), timeout, "Timeout must be positive.");

        Host = host;
        LogSink = logSink;
        DefaultTimeout = defaultTimeout ?? DEFAULT_TIMEOUT;
    }

    /// <summary>
    /// Gets the <see cref="GameHost"/> inspected by this session.
    /// </summary>
    public GameHost Host { get; }

    /// <summary>
    /// Gets the optional <see cref="RingBufferLogSink"/> associated with this session.
    /// </summary>
    public RingBufferLogSink? LogSink { get; }

    /// <summary>
    /// Gets the default timeout for scheduled <see cref="UpdateThread"/> operations.
    /// </summary>
    public TimeSpan DefaultTimeout { get; }

    /// <summary>
    /// Gets a value indicating whether this session has been disposed.
    /// </summary>
    public bool IsDisposed => Volatile.Read(ref disposed) != 0;

    /// <summary>
    /// Captures an immutable snapshot of the active scene graph rooted at <see cref="Game.Root"/>.
    /// Returns <see langword="null"/> when the host is not running or has no active game.
    /// </summary>
    public Task<SceneGraphSnapshot?> GetSceneTreeAsync(
        int maxDepth = 16,
        int maxNodes = 500,
        bool includeHidden = true,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentOutOfRangeException.ThrowIfNegative(maxDepth);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxNodes, 0);

        if (!Host.IsRunning || Host.IsExitRequested)
            return Task.FromResult<SceneGraphSnapshot?>(null);

        return ExecuteOnUpdateThreadAsync(
            () => captureSceneGraphOnUpdateThread(maxDepth, maxNodes, includeHidden),
            cancellationToken);
    }

    /// <summary>
    /// Searches the active scene graph for drawables matching the optional filters.
    /// </summary>
    public Task<IReadOnlyList<DrawableMatchSnapshot>> FindDrawablesAsync(
        string? typeNameContains = null,
        string? textContains = null,
        bool onlyPresent = false,
        int maxResults = 100,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxResults, 0);

        if (!Host.IsRunning || Host.IsExitRequested)
            return Task.FromResult<IReadOnlyList<DrawableMatchSnapshot>>([]);

        return ExecuteOnUpdateThreadAsync<IReadOnlyList<DrawableMatchSnapshot>>(
            () => findDrawablesOnUpdateThread(typeNameContains, textContains, onlyPresent, maxResults),
            cancellationToken);
    }

    /// <summary>
    /// Returns a detailed inspection snapshot for the live <see cref="Drawable"/> identified by <paramref name="drawableId"/>,
    /// or <see langword="null"/> if no matching drawable is currently in the active scene graph.
    /// </summary>
    public Task<DrawableDetailSnapshot?> InspectDrawableAsync(
        long drawableId,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        if (drawableId <= 0 || !Host.IsRunning || Host.IsExitRequested)
            return Task.FromResult<DrawableDetailSnapshot?>(null);

        return ExecuteOnUpdateThreadAsync(
            () => inspectDrawableOnUpdateThread(drawableId),
            cancellationToken);
    }

    /// <summary>
    /// Captures a snapshot of host thread timings, renderer counters, and GC/memory statistics.
    /// </summary>
    public FrameStatsSnapshot GetFrameStats()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        var renderer = Host.Renderer;
        var viewport = renderer.Viewport;
        var threads = Host.Threads;

        return new FrameStatsSnapshot(
            DateTimeOffset.UtcNow,
            viewport.Width,
            viewport.Height,
            renderer.LastFrameDrawCallCount,
            renderer.LastFrameQuadCount,
            GC.GetTotalMemory(forceFullCollection: false),
            GC.GetTotalAllocatedBytes(precise: false),
            GC.CollectionCount(0),
            GC.CollectionCount(1),
            GC.CollectionCount(2),
            captureThreadStats(threads.Input),
            captureThreadStats(threads.Audio),
            captureThreadStats(threads.Update),
            captureThreadStats(threads.Draw));
    }

    /// <summary>
    /// Captures a snapshot of <see cref="GameHost.Audio"/> device state and all active mixer buses.
    /// </summary>
    public AudioStateSnapshot GetAudioState()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        var audio = Host.Audio;
        var buses = new List<AudioBus>(8);
        audio.Mixer.CopyBuses(buses);

        var busSnapshots = new List<AudioBusSnapshot>(buses.Count);

        for (var i = 0; i < buses.Count; i++)
        {
            var bus = buses[i];
            busSnapshots.Add(new AudioBusSnapshot(
                bus.Name,
                bus.Parent?.Name,
                bus.Volume.Value,
                bus.AggregateVolume,
                bus.Balance.Value,
                bus.AggregateBalance,
                bus.Frequency.Value,
                bus.AggregateFrequency,
                bus.IsDisposed));
        }

        return new AudioStateSnapshot(
            audio.IsInitialized,
            audio.IsUsingNullBackend,
            audio.DeviceSampleRate,
            audio.DeviceChannels,
            audio.DevicePeriodFrames,
            audio.ActiveTrackCount,
            audio.ActiveSampleCount,
            busSnapshots);
    }

    /// <summary>
    /// Queries retained log entries from <see cref="LogSink"/>, or returns an empty snapshot if no sink is attached.
    /// </summary>
    public LogSnapshot GetLogs(
        LogLevel? minLevel = null,
        string? categoryContains = null,
        long? afterSequenceId = null,
        int maxCount = 200)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        return LogSink is { } sink
            ? sink.GetSnapshot(minLevel, categoryContains, afterSequenceId, maxCount)
            : new LogSnapshot(0, 0, 0, []);
    }

    /// <summary>
    /// Captures the next rendered frame from <see cref="GameHost"/> and encodes it as a PNG byte array.
    /// Returns <see langword="null"/> when the host is not running, the window is minimized/inactive,
    /// the active renderer does not support readback, or the capture times out after <see cref="DefaultTimeout"/>.
    /// </summary>
    public async Task<byte[]?> CaptureScreenshotPngAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        cancellationToken.ThrowIfCancellationRequested();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(DefaultTimeout);

        Graphics.CapturedFrame? frame;

        try
        {
            frame = await Host.CaptureFrameAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }

        if (frame is null)
            return null;

        return PngEncoder.EncodeRgba8(frame.Width, frame.Height, frame.Rgba8Pixels.Span);
    }

    /// <summary>
    /// Enqueues a synthetic pointer move event at <paramref name="position"/> in viewport coordinates.
    /// </summary>
    public void SendMouseMove(Vector2 position, Vector2? delta = null)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        Host.InjectMouseMove(position, delta);
    }

    /// <summary>
    /// Enqueues a synthetic mouse button down or up event.
    /// </summary>
    public void SendMouseButton(MouseButton button, bool isDown, Vector2? position = null)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        if (isDown)
            Host.InjectMouseDown(button, position);
        else
            Host.InjectMouseUp(button, position);
    }

    /// <summary>
    /// Enqueues a synthetic mouse click (move, press, release) at <paramref name="position"/>.
    /// </summary>
    public void SendMouseClick(Vector2 position, MouseButton button = MouseButton.Left)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        Host.InjectWindowFocus(true);
        Host.InjectMouseMove(position);
        Host.InjectMouseDown(button, position);
        Host.InjectMouseUp(button, position);
    }

    /// <summary>
    /// Enqueues a synthetic mouse wheel scroll event.
    /// </summary>
    public void SendMouseScroll(Vector2 scrollDelta, Vector2? position = null, bool isPrecise = false)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        Host.InjectMouseScroll(scrollDelta, position, isPrecise);
    }

    /// <summary>
    /// Enqueues a synthetic keyboard key press or release event.
    /// </summary>
    public void SendKey(Key key, bool isDown, KeyModifiers modifiers = KeyModifiers.None, bool repeat = false)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        if (isDown)
            Host.InjectKeyDown(key, modifiers, repeat);
        else
            Host.InjectKeyUp(key, modifiers);
    }

    /// <summary>
    /// Enqueues a synthetic UTF-8 text input event.
    /// </summary>
    public void SendTextInput(string text)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        Host.InjectTextInput(text);
    }

    /// <summary>
    /// Executes <paramref name="callback"/> on the host's <see cref="UpdateThread"/> and returns its result.
    /// Runs inline if already on the <see cref="UpdateThread"/>; otherwise schedules and awaits completion with <see cref="DefaultTimeout"/>.
    /// </summary>
    public async Task<T> ExecuteOnUpdateThreadAsync<T>(
        Func<T> callback,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentNullException.ThrowIfNull(callback);
        cancellationToken.ThrowIfCancellationRequested();

        var updateThread = Host.Threads.Update;

        if (!Host.IsRunning || Host.IsExitRequested)
            throw new InvalidOperationException("Cannot schedule work on UpdateThread while GameHost is not running.");

        if (updateThread.IsCurrentThread)
            return callback();

        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

        updateThread.Scheduler.Add(() =>
        {
            if (tcs.Task.IsCompleted)
                return;

            try
            {
                tcs.TrySetResult(callback());
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(DefaultTimeout);

        try
        {
            return await tcs.Task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"Timed out after {DefaultTimeout.TotalMilliseconds:F0}ms waiting for UpdateThread to execute DevTools operation.");
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Interlocked.Exchange(ref disposed, 1);
    }

    private SceneGraphSnapshot? captureSceneGraphOnUpdateThread(int maxDepth, int maxNodes, bool includeHidden)
    {
        var game = Host.ActiveGame;
        if (game is null)
            return null;

        var visited = 0;
        var truncated = false;
        var childrenScratch = new List<Drawable>(16);

        var rootNode = buildNodeSnapshot(
            game.Root,
            parentId: null,
            depth: 0,
            maxDepth,
            maxNodes,
            includeHidden,
            childrenScratch,
            ref visited,
            ref truncated);

        return new SceneGraphSnapshot(
            game.GetType().Name,
            visited,
            truncated,
            rootNode);
    }

    private DrawableNodeSnapshot buildNodeSnapshot(
        Drawable drawable,
        long? parentId,
        int depth,
        int maxDepth,
        int maxNodes,
        bool includeHidden,
        List<Drawable> childrenScratch,
        ref int visited,
        ref bool truncated)
    {
        visited++;
        var id = idRegistry.GetOrCreateId(drawable);
        var type = drawable.GetType();
        var masking = drawable is CompositeDrawable composite && composite.Masking;
        var text = drawable is SpriteText spriteText ? spriteText.Text : null;

        var childCount = 0;
        List<DrawableNodeSnapshot> childSnapshots;

        if (drawable is CompositeDrawable parentComposite)
        {
            var startIndex = childrenScratch.Count;
            parentComposite.CopyInternalChildren(childrenScratch);
            childCount = childrenScratch.Count - startIndex;

            if (depth >= maxDepth)
            {
                if (childCount > 0)
                    truncated = true;

                childSnapshots = [];
            }
            else
            {
                childSnapshots = new List<DrawableNodeSnapshot>(childCount);

                for (var i = startIndex; i < startIndex + childCount; i++)
                {
                    var child = childrenScratch[i];

                    if (!includeHidden && !child.IsPresent)
                        continue;

                    if (visited >= maxNodes)
                    {
                        truncated = true;
                        break;
                    }

                    childSnapshots.Add(buildNodeSnapshot(
                        child,
                        id,
                        depth + 1,
                        maxDepth,
                        maxNodes,
                        includeHidden,
                        childrenScratch,
                        ref visited,
                        ref truncated));
                }
            }

            childrenScratch.RemoveRange(startIndex, childCount);
        }
        else
        {
            childSnapshots = [];
        }

        var quad = drawable.ScreenSpaceDrawQuad;

        return new DrawableNodeSnapshot(
            id,
            parentId,
            type.Name,
            type.FullName ?? type.Name,
            drawable.Depth,
            drawable.Alpha,
            drawable.IsPresent,
            drawable.LoadState,
            drawable.Position.X,
            drawable.Position.Y,
            drawable.Size.X,
            drawable.Size.Y,
            drawable.DrawSize.X,
            drawable.DrawSize.Y,
            BoundsSnapshot.FromQuad(in quad),
            masking,
            text,
            childCount,
            childSnapshots);
    }

    private List<DrawableMatchSnapshot> findDrawablesOnUpdateThread(
        string? typeNameContains,
        string? textContains,
        bool onlyPresent,
        int maxResults)
    {
        var game = Host.ActiveGame;
        if (game is null)
            return [];

        var hasTypeFilter = !string.IsNullOrEmpty(typeNameContains);
        var hasTextFilter = !string.IsNullOrEmpty(textContains);

        var matches = new List<DrawableMatchSnapshot>(Math.Min(32, maxResults));
        var stack = new Stack<(Drawable Node, long? ParentId)>();
        var childrenScratch = new List<Drawable>(16);

        stack.Push((game.Root, null));

        while (stack.Count > 0 && matches.Count < maxResults)
        {
            var (current, parentId) = stack.Pop();
            var id = idRegistry.GetOrCreateId(current);

            if (!onlyPresent || current.IsPresent)
            {
                var type = current.GetType();
                var text = current is SpriteText spriteText ? spriteText.Text : null;

                var typeMatches = !hasTypeFilter
                    || type.Name.Contains(typeNameContains!, StringComparison.OrdinalIgnoreCase)
                    || (type.FullName is { } fullName
                        && fullName.Contains(typeNameContains!, StringComparison.OrdinalIgnoreCase));

                var textMatches = !hasTextFilter
                    || (text is not null
                        && text.Contains(textContains!, StringComparison.OrdinalIgnoreCase));

                if (typeMatches && textMatches)
                {
                    var quad = current.ScreenSpaceDrawQuad;
                    matches.Add(new DrawableMatchSnapshot(
                        id,
                        parentId,
                        type.Name,
                        type.FullName ?? type.Name,
                        current.IsPresent,
                        current.Alpha,
                        BoundsSnapshot.FromQuad(in quad),
                        text));
                }
            }

            if (current is CompositeDrawable composite)
            {
                childrenScratch.Clear();
                composite.CopyInternalChildren(childrenScratch);

                for (var i = childrenScratch.Count - 1; i >= 0; i--)
                    stack.Push((childrenScratch[i], id));
            }
        }

        return matches;
    }

    private DrawableDetailSnapshot? inspectDrawableOnUpdateThread(long drawableId)
    {
        var game = Host.ActiveGame;
        if (game is null)
            return null;

        var stack = new Stack<(Drawable Node, long? ParentId)>();
        var childrenScratch = new List<Drawable>(16);

        stack.Push((game.Root, null));

        while (stack.Count > 0)
        {
            var (current, parentId) = stack.Pop();
            var id = idRegistry.GetOrCreateId(current);

            if (id == drawableId)
            {
                var type = current.GetType();
                var isComposite = current is CompositeDrawable;
                var masking = false;
                var autoSizeAxes = Axes.None;
                var padding = MarginPadding.ZERO;
                List<long> childIds;

                if (current is CompositeDrawable composite)
                {
                    masking = composite.Masking;
                    autoSizeAxes = composite.AutoSizeAxes;
                    padding = composite.Padding;

                    childrenScratch.Clear();
                    composite.CopyInternalChildren(childrenScratch);
                    childIds = new List<long>(childrenScratch.Count);

                    for (var i = 0; i < childrenScratch.Count; i++)
                        childIds.Add(idRegistry.GetOrCreateId(childrenScratch[i]));
                }
                else
                {
                    childIds = [];
                }

                var quad = current.ScreenSpaceDrawQuad;

                return new DrawableDetailSnapshot(
                    id,
                    parentId,
                    type.Name,
                    type.FullName ?? type.Name,
                    current.Depth,
                    current.Alpha,
                    current.IsPresent,
                    current.LoadState,
                    current.Position.X,
                    current.Position.Y,
                    current.Size.X,
                    current.Size.Y,
                    current.DrawSize.X,
                    current.DrawSize.Y,
                    current.LayoutSize.X,
                    current.LayoutSize.Y,
                    current.Rotation,
                    current.Scale.X,
                    current.Scale.Y,
                    current.Anchor,
                    current.Origin,
                    current.RelativePositionAxes,
                    current.RelativeSizeAxes,
                    current.Color,
                    BoundsSnapshot.FromQuad(in quad),
                    current.HasFocus,
                    current.IsHovered,
                    isComposite,
                    masking,
                    autoSizeAxes,
                    padding,
                    current is SpriteText spriteText ? spriteText.Text : null,
                    childIds.Count,
                    childIds);
            }

            if (current is CompositeDrawable parentComposite)
            {
                childrenScratch.Clear();
                parentComposite.CopyInternalChildren(childrenScratch);

                for (var i = childrenScratch.Count - 1; i >= 0; i--)
                    stack.Push((childrenScratch[i], id));
            }
        }

        return null;
    }

    private static ThreadStatsSnapshot captureThreadStats(GameThread thread)
        => new(
            thread.Name,
            thread.State,
            thread.FrameCount,
            thread.TargetFrequency,
            thread.Clock.ElapsedFrameTime,
            thread.LastWorkDurationMs);
}
