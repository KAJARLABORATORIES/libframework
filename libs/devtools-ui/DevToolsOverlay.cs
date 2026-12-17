using System.Numerics;
using kajarlabs.Framework.DevTools.Snapshots;
using kajarlabs.Framework.DevTools.UI.Controls;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.DevTools.UI;

/// <summary>
/// Root in-game DevTools overlay inspired by Next.js DevIndicators and Nuxt DevTools.
/// Displays a customizable, auto-fading floating status pill that expands into a unified multi-tab drawer.
/// </summary>
public sealed class DevToolsOverlay : CompositeDrawable
{
    private const int pill_position_count = 6;

    private readonly DevToolsOverlayOptions options;
    private readonly StatsTabView statsTab;

    private double elapsedSinceRefreshMs;
    private bool hasRefreshedOnce;
    private long lastObservedLogSequenceId;
    private int observedWarningCount;
    private int observedErrorCount;

    /// <summary>
    /// Initializes a new instance of the <see cref="DevToolsOverlay"/> class.
    /// </summary>
    /// <param name="session">The <see cref="DevToolsSession"/> providing live telemetry and scene access.</param>
    /// <param name="options">Optional visual and hotkey configuration.</param>
    public DevToolsOverlay(DevToolsSession session, DevToolsOverlayOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(session);

        Session = session;
        this.options = options ?? new DevToolsOverlayOptions();
        this.options.Validate();

        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;
        Depth = float.MinValue;

        PillPosition = this.options.PillPosition;
        EnablePillAutoFade = this.options.EnablePillAutoFade;
        IsDrawerOpen = this.options.StartOpen;
        IsPillHidden = this.options.StartPillHidden;
        ActiveTab = this.options.InitialTab;

        statsTab = new StatsTabView();

        FloatingPill = new FloatingPillControl(
            EnablePillAutoFade,
            this.options.IdlePillOpacity,
            showMcpBadge: this.options.McpActivityFeed is not null,
            onOpenDrawer: () => OpenDrawer(),
            onOpenLogsWarnings: () => OpenDrawer(DevToolsTab.Logs),
            onOpenLogsErrors: () => OpenDrawer(DevToolsTab.Logs),
            onOpenMcp: () => OpenDrawer(DevToolsTab.Mcp));

        Drawer = new DevToolsDrawerControl(
            statsTab,
            PillPosition,
            EnablePillAutoFade,
            onCyclePillPosition: CyclePillPosition,
            onToggleAutoFade: TogglePillAutoFade,
            onToggleHeight: ToggleDrawerHeight,
            onClose: CloseDrawer,
            onSelectTab: SelectTab);

        AddInternal(FloatingPill);
        AddInternal(Drawer);

        FloatingPill.ApplyPosition(PillPosition);
        Drawer.SelectTab(ActiveTab);
        syncVisibility();
    }

    /// <inheritdoc />
    public override bool HandleNonPositionalInput => true;

    /// <summary>
    /// Gets the <see cref="DevToolsSession"/> backing this overlay.
    /// </summary>
    public DevToolsSession Session { get; }

    /// <summary>
    /// Gets a value indicating whether the unified DevTools drawer is currently expanded.
    /// </summary>
    public bool IsDrawerOpen { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the floating status pill is currently hidden.
    /// </summary>
    public bool IsPillHidden { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the floating pill fades to <see cref="DevToolsOverlayOptions.IdlePillOpacity"/> when not hovered.
    /// </summary>
    public bool EnablePillAutoFade { get; private set; }

    /// <summary>
    /// Gets the current screen anchor position of the floating pill.
    /// </summary>
    public DevToolsPillPosition PillPosition { get; private set; }

    /// <summary>
    /// Gets the currently selected tab inside the unified drawer.
    /// </summary>
    public DevToolsTab ActiveTab { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the unified drawer is currently in tall height mode.
    /// </summary>
    public bool IsTallMode { get; private set; }

    internal FloatingPillControl FloatingPill { get; }

    internal DevToolsDrawerControl Drawer { get; }

    /// <summary>
    /// Expands the unified DevTools drawer, optionally switching to <paramref name="tab"/>.
    /// </summary>
    public void OpenDrawer(DevToolsTab? tab = null)
    {
        if (tab is { } targetTab)
            SelectTab(targetTab);

        IsDrawerOpen = true;
        syncVisibility();
        refreshTelemetry();
    }

    /// <summary>
    /// Collapses the unified DevTools drawer back to the floating pill.
    /// </summary>
    public void CloseDrawer()
    {
        IsDrawerOpen = false;
        syncVisibility();
    }

    /// <summary>
    /// Toggles the unified DevTools drawer open or closed.
    /// </summary>
    public void ToggleDrawer()
    {
        if (IsDrawerOpen)
            CloseDrawer();
        else
            OpenDrawer();
    }

    /// <summary>
    /// Toggles complete visibility of the floating status pill (collapsing the drawer if hiding).
    /// </summary>
    public void TogglePillVisibility()
    {
        IsPillHidden = !IsPillHidden;

        if (IsPillHidden)
            IsDrawerOpen = false;

        syncVisibility();
    }

    /// <summary>
    /// Selects the active tab inside the unified DevTools drawer.
    /// </summary>
    public void SelectTab(DevToolsTab tab)
    {
        ActiveTab = tab;
        Drawer.SelectTab(tab);
    }

    /// <summary>
    /// Moves the floating status pill to <paramref name="position"/>.
    /// </summary>
    public void SetPillPosition(DevToolsPillPosition position)
    {
        PillPosition = position;
        FloatingPill.ApplyPosition(position);
        Drawer.UpdatePositionLabel(position);
    }

    /// <summary>
    /// Cycles the floating status pill through all 6 screen anchor positions.
    /// </summary>
    public void CyclePillPosition()
    {
        var next = (DevToolsPillPosition)(((int)PillPosition + 1) % pill_position_count);
        SetPillPosition(next);
    }

    /// <summary>
    /// Toggles idle auto-fade opacity on the floating status pill.
    /// </summary>
    public void TogglePillAutoFade()
    {
        EnablePillAutoFade = !EnablePillAutoFade;
        FloatingPill.SetAutoFade(EnablePillAutoFade, options.IdlePillOpacity);
        Drawer.UpdateAutoFadeVisual(EnablePillAutoFade);
    }

    /// <summary>
    /// Toggles the unified drawer between compact and tall height modes.
    /// </summary>
    public void ToggleDrawerHeight()
    {
        IsTallMode = !IsTallMode;
        Drawer.SetTallMode(IsTallMode);
    }

    internal void SetTabContent(DevToolsTab tab, Drawable content) => Drawer.SetTabContent(tab, content);

    /// <inheritdoc />
    protected override void Update()
    {
        base.Update();

        if (Session.IsDisposed || (!IsDrawerOpen && IsPillHidden))
            return;

        if (IsDrawerOpen && ActiveTab == DevToolsTab.Stats)
            statsTab.RecordFrameSample(Session.Host.Threads.Draw.LastWorkDurationMs);

        elapsedSinceRefreshMs += Clock?.ElapsedFrameTime ?? 16.0;

        if (!hasRefreshedOnce || elapsedSinceRefreshMs >= options.RefreshIntervalMs)
        {
            elapsedSinceRefreshMs = 0;
            hasRefreshedOnce = true;
            refreshTelemetry();
        }
    }

    /// <inheritdoc />
    protected override bool OnKeyDown(KeyDownEvent e)
    {
        if (e.Repeat)
            return base.OnKeyDown(e);

        var shiftPressed = (e.Modifiers & KeyModifiers.Shift) != 0;
        var ctrlPressed = (e.Modifiers & KeyModifiers.Control) != 0;

        if (shiftPressed && e.Key == options.TogglePillKey)
        {
            TogglePillVisibility();
            return true;
        }

        if (!shiftPressed && !ctrlPressed && e.Key == options.ToggleDrawerKey)
        {
            ToggleDrawer();
            return true;
        }

        if (ctrlPressed && IsDrawerOpen)
        {
            switch (e.Key)
            {
                case Key.Number1:
                    SelectTab(DevToolsTab.Stats);
                    return true;
                case Key.Number2:
                    SelectTab(DevToolsTab.Logs);
                    return true;
                case Key.Number3:
                    SelectTab(DevToolsTab.Scene);
                    return true;
                case Key.Number4:
                    SelectTab(DevToolsTab.Audio);
                    return true;
                case Key.Number5:
                    SelectTab(DevToolsTab.Mcp);
                    return true;
            }
        }

        return base.OnKeyDown(e);
    }

    private void syncVisibility()
    {
        Drawer.Alpha = IsDrawerOpen ? 1f : 0f;
        FloatingPill.Alpha = IsDrawerOpen || IsPillHidden
            ? 0f
            : EnablePillAutoFade && !FloatingPill.IsHovered
                ? options.IdlePillOpacity
                : 1f;
    }

    private void refreshTelemetry()
    {
        var frameStats = Session.GetFrameStats();
        updateLogCounters();
        var mcpSnapshot = options.McpActivityFeed?.GetSnapshot(maxCount: 1);

        FloatingPill.UpdateTelemetry(frameStats, observedWarningCount, observedErrorCount, mcpSnapshot);
        Drawer.UpdateHeaderTelemetry(frameStats, observedErrorCount, mcpSnapshot);

        if (IsDrawerOpen && ActiveTab == DevToolsTab.Stats)
            statsTab.UpdateView(frameStats);
    }

    private void updateLogCounters()
    {
        if (Session.LogSink is null)
            return;

        var incremental = Session.GetLogs(
            minLevel: LogLevel.Warning,
            afterSequenceId: lastObservedLogSequenceId,
            maxCount: 256);

        lastObservedLogSequenceId = incremental.LatestSequenceId;

        for (var i = 0; i < incremental.Entries.Count; i++)
        {
            var level = incremental.Entries[i].Level;
            if (level == LogLevel.Warning)
                observedWarningCount++;
            else if (level >= LogLevel.Error)
                observedErrorCount++;
        }
    }
}
