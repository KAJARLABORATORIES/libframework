using System.Text.Json;
using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.DevTools.Mcp;

namespace kajarlabs.Framework.Testing.Browser.Mcp;

/// <summary>
/// Contributes <see cref="TestBrowserGame"/> inspection and control tools to a <see cref="DevToolsMcpServer"/>.
/// </summary>
public sealed class TestBrowserMcpToolProvider : IDevToolsMcpToolProvider
{
    private readonly DevToolsSession session;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestBrowserMcpToolProvider"/> class.
    /// </summary>
    /// <param name="session">The <see cref="DevToolsSession"/> attached to the host running <see cref="TestBrowserGame"/>.</param>
    public TestBrowserMcpToolProvider(DevToolsSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        this.session = session;
    }

    /// <inheritdoc />
    public IReadOnlyList<DevToolsMcpTool> GetTools()
        =>
        [
            new DevToolsMcpTool(
                name: "list_test_scenes",
                description: "Lists registered TestScene descriptors in the active TestBrowserGame, optionally filtered by a query string.",
                inputSchemaJson: """
                {
                  "type": "object",
                  "properties": {
                    "query": { "type": "string", "description": "Optional case-insensitive substring matched against scene name, group, or fullName." }
                  }
                }
                """,
                handler: handleListTestScenesAsync,
                readOnly: true),
            new DevToolsMcpTool(
                name: "select_test_scene",
                description: "Selects and mounts a registered TestScene by name or fullName (Group/Name) in the active TestBrowserGame.",
                inputSchemaJson: """
                {
                  "type": "object",
                  "properties": {
                    "name": { "type": "string", "description": "Exact scene name, fullName (Group/Name), or unique substring." },
                    "autoRun": { "type": "boolean", "description": "Optional override for AutoRunOnSelect when mounting the scene." }
                  },
                  "required": ["name"]
                }
                """,
                handler: handleSelectTestSceneAsync,
                readOnly: false),
            new DevToolsMcpTool(
                name: "get_test_scene_state",
                description: "Returns the active TestScene, step runner state, clock state, and all step statuses.",
                inputSchemaJson: """
                {
                  "type": "object",
                  "properties": {}
                }
                """,
                handler: handleGetTestSceneStateAsync,
                readOnly: true),
            new DevToolsMcpTool(
                name: "run_test_steps",
                description: "Runs all remaining steps in the active TestScene, or runs up to a specific zero-based stepIndex.",
                inputSchemaJson: """
                {
                  "type": "object",
                  "properties": {
                    "stepIndex": { "type": "integer", "minimum": 0, "description": "Optional zero-based step index to run up to. Omit to run all steps." }
                  }
                }
                """,
                handler: handleRunTestStepsAsync,
                readOnly: false),
            new DevToolsMcpTool(
                name: "step_test_scene",
                description: "Advances execution by one step in the active TestScene, or resets the active scene when reset is true.",
                inputSchemaJson: """
                {
                  "type": "object",
                  "properties": {
                    "reset": { "type": "boolean", "default": false, "description": "When true, resets the active TestScene instead of stepping." }
                  }
                }
                """,
                handler: handleStepTestSceneAsync,
                readOnly: false),
            new DevToolsMcpTool(
                name: "set_clock_rate",
                description: "Adjusts the active TestScene clock playback rate, pauses/resumes the clock, or queues a single deterministic clock step in milliseconds.",
                inputSchemaJson: """
                {
                  "type": "object",
                  "properties": {
                    "rate": { "type": "number", "exclusiveMinimum": 0, "description": "Optional positive playback rate multiplier (for example, 0.5, 1.0, 2.0)." },
                    "paused": { "type": "boolean", "description": "Optional boolean to pause (true) or resume (false) the scene clock." },
                    "stepMs": { "type": "number", "exclusiveMinimum": 0, "description": "Optional deterministic clock step delta in milliseconds." }
                  }
                }
                """,
                handler: handleSetClockRateAsync,
                readOnly: false),
        ];

    private async Task<DevToolsMcpToolResult> handleListTestScenesAsync(JsonElement? args, CancellationToken ct)
    {
        var query = getOptionalString(args, "query");

        return await session.ExecuteOnUpdateThreadAsync(() =>
        {
            if (!tryGetBrowser(out var browser, out var error))
                return error!;

            var scenes = browser!.Registry.Scenes;
            var active = browser.ActiveDescriptor;
            var hasQuery = !string.IsNullOrWhiteSpace(query);
            var list = new List<TestSceneSummarySnapshot>(scenes.Count);

            for (var i = 0; i < scenes.Count; i++)
            {
                var descriptor = scenes[i];

                if (hasQuery
                    && !descriptor.Name.Contains(query!, StringComparison.OrdinalIgnoreCase)
                    && !descriptor.Group.Contains(query!, StringComparison.OrdinalIgnoreCase)
                    && !descriptor.FullName.Contains(query!, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                list.Add(new TestSceneSummarySnapshot(
                    descriptor.Name,
                    descriptor.Group,
                    descriptor.FullName,
                    descriptor.Description,
                    ReferenceEquals(descriptor, active)));
            }

            return DevToolsMcpToolResult.FromText(
                JsonSerializer.Serialize<IReadOnlyList<TestSceneSummarySnapshot>>(
                    list,
                    TestBrowserMcpJsonContext.Default.IReadOnlyListTestSceneSummarySnapshot));
        }, ct).ConfigureAwait(false);
    }

    private async Task<DevToolsMcpToolResult> handleSelectTestSceneAsync(JsonElement? args, CancellationToken ct)
    {
        var name = getOptionalString(args, "name");
        if (string.IsNullOrWhiteSpace(name))
            return DevToolsMcpToolResult.Error("Required parameter 'name' is missing.");

        var autoRunOverride = getOptionalNullableBool(args, "autoRun");

        return await session.ExecuteOnUpdateThreadAsync(() =>
        {
            if (!tryGetBrowser(out var browser, out var error))
                return error!;

            var descriptor = resolveDescriptor(browser!.Registry, name, out var resolveError);
            if (descriptor is null)
                return DevToolsMcpToolResult.Error(resolveError!);

            var previousAutoRun = browser.AutoRunOnSelect;

            if (autoRunOverride.HasValue)
                browser.AutoRunOnSelect = autoRunOverride.Value;

            try
            {
                browser.SelectScene(descriptor);
            }
            finally
            {
                if (autoRunOverride.HasValue)
                    browser.AutoRunOnSelect = previousAutoRun;
            }

            var state = captureState(browser);
            return DevToolsMcpToolResult.FromText(
                JsonSerializer.Serialize(state, TestBrowserMcpJsonContext.Default.TestBrowserStateSnapshot));
        }, ct).ConfigureAwait(false);
    }

    private async Task<DevToolsMcpToolResult> handleGetTestSceneStateAsync(JsonElement? _, CancellationToken ct)
    {
        return await session.ExecuteOnUpdateThreadAsync(() =>
        {
            if (!tryGetBrowser(out var browser, out var error))
                return error!;

            var state = captureState(browser!);
            return DevToolsMcpToolResult.FromText(
                JsonSerializer.Serialize(state, TestBrowserMcpJsonContext.Default.TestBrowserStateSnapshot));
        }, ct).ConfigureAwait(false);
    }

    private async Task<DevToolsMcpToolResult> handleRunTestStepsAsync(JsonElement? args, CancellationToken ct)
    {
        var stepIndex = getOptionalNullableInt(args, "stepIndex");

        return await session.ExecuteOnUpdateThreadAsync(() =>
        {
            if (!tryGetBrowser(out var browser, out var error))
                return error!;

            if (browser!.ActiveScene is null)
                return DevToolsMcpToolResult.Error("No TestScene is currently active.");

            if (stepIndex is { } targetIndex)
            {
                if (targetIndex < 0 || targetIndex >= browser.ActiveScene.Steps.Steps.Count)
                {
                    return DevToolsMcpToolResult.Error(
                        $"stepIndex {targetIndex} is out of range [0, {browser.ActiveScene.Steps.Steps.Count - 1}].");
                }

                browser.RunToStep(targetIndex);
            }
            else
            {
                browser.RunAllSteps();
            }

            var state = captureState(browser);
            return DevToolsMcpToolResult.FromText(
                JsonSerializer.Serialize(state, TestBrowserMcpJsonContext.Default.TestBrowserStateSnapshot));
        }, ct).ConfigureAwait(false);
    }

    private async Task<DevToolsMcpToolResult> handleStepTestSceneAsync(JsonElement? args, CancellationToken ct)
    {
        var reset = getOptionalBool(args, "reset", false);

        return await session.ExecuteOnUpdateThreadAsync(() =>
        {
            if (!tryGetBrowser(out var browser, out var error))
                return error!;

            if (browser!.ActiveScene is null)
                return DevToolsMcpToolResult.Error("No TestScene is currently active.");

            if (reset)
                browser.ResetActiveScene();
            else
                browser.StepNext();

            var state = captureState(browser);
            return DevToolsMcpToolResult.FromText(
                JsonSerializer.Serialize(state, TestBrowserMcpJsonContext.Default.TestBrowserStateSnapshot));
        }, ct).ConfigureAwait(false);
    }

    private async Task<DevToolsMcpToolResult> handleSetClockRateAsync(JsonElement? args, CancellationToken ct)
    {
        var rate = getOptionalNullableDouble(args, "rate");
        var paused = getOptionalNullableBool(args, "paused");
        var stepMs = getOptionalNullableDouble(args, "stepMs");

        if (rate is { } r && (!double.IsFinite(r) || r <= 0))
            return DevToolsMcpToolResult.Error("rate must be a positive finite number.");

        if (stepMs is { } s && (!double.IsFinite(s) || s <= 0))
            return DevToolsMcpToolResult.Error("stepMs must be a positive finite number.");

        return await session.ExecuteOnUpdateThreadAsync(() =>
        {
            if (!tryGetBrowser(out var browser, out var error))
                return error!;

            if (browser!.ActiveScene is null)
                return DevToolsMcpToolResult.Error("No TestScene is currently active.");

            if (rate.HasValue)
                browser.SetClockRate(rate.Value);

            if (paused.HasValue)
                browser.SetClockPaused(paused.Value);

            if (stepMs.HasValue)
                browser.StepClockOnce(stepMs.Value);

            var state = captureState(browser);
            return DevToolsMcpToolResult.FromText(
                JsonSerializer.Serialize(state, TestBrowserMcpJsonContext.Default.TestBrowserStateSnapshot));
        }, ct).ConfigureAwait(false);
    }

    private bool tryGetBrowser(out TestBrowserGame? browser, out DevToolsMcpToolResult? error)
    {
        if (session.Host.ActiveGame is TestBrowserGame activeBrowser)
        {
            browser = activeBrowser;
            error = null;
            return true;
        }

        browser = null;
        error = DevToolsMcpToolResult.Error("Active Game on GameHost is not a TestBrowserGame.");
        return false;
    }

    private static TestSceneDescriptor? resolveDescriptor(
        TestSceneRegistry registry,
        string query,
        out string? error)
    {
        var scenes = registry.Scenes;

        for (var i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].FullName.Equals(query, StringComparison.OrdinalIgnoreCase)
                || scenes[i].Name.Equals(query, StringComparison.OrdinalIgnoreCase))
            {
                error = null;
                return scenes[i];
            }
        }

        TestSceneDescriptor? partial = null;
        var matchCount = 0;

        for (var i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].FullName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || scenes[i].Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                partial = scenes[i];
                matchCount++;
            }
        }

        if (matchCount == 1)
        {
            error = null;
            return partial;
        }

        error = matchCount == 0
            ? $"No TestScene matched '{query}'."
            : $"Ambiguous TestScene query '{query}' matched {matchCount} scenes; specify exact fullName.";
        return null;
    }

    private static TestBrowserStateSnapshot captureState(TestBrowserGame browser)
    {
        var descriptor = browser.ActiveDescriptor;
        var scene = browser.ActiveScene;

        if (scene is null)
        {
            return new TestBrowserStateSnapshot(
                descriptor?.Name,
                descriptor?.Group,
                descriptor?.FullName,
                RunnerState: null,
                CurrentStepIndex: -1,
                FailedStepIndex: -1,
                FailureMessage: null,
                ClockRunning: false,
                ClockRate: 1.0,
                ClockCurrentTimeMs: 0.0,
                Steps: []);
        }

        var runner = scene.Steps;
        var stepSnapshots = new List<TestStepSnapshot>(runner.Steps.Count);

        for (var i = 0; i < runner.Steps.Count; i++)
        {
            var step = runner.Steps[i];
            stepSnapshots.Add(new TestStepSnapshot(
                step.Index,
                step.Description,
                step.Kind,
                step.Status,
                step.FailureException?.Message));
        }

        return new TestBrowserStateSnapshot(
            descriptor?.Name,
            descriptor?.Group,
            descriptor?.FullName,
            runner.State,
            runner.CurrentStepIndex,
            runner.FailedStepIndex,
            runner.FailureException?.Message,
            scene.SceneClock.IsRunning,
            scene.SceneClock.Rate,
            scene.SceneClock.CurrentTime,
            stepSnapshots);
    }

    private static string? getOptionalString(JsonElement? args, string propertyName)
        => args is { ValueKind: JsonValueKind.Object } obj
            && obj.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind == JsonValueKind.String
                ? prop.GetString()
                : null;

    private static bool getOptionalBool(JsonElement? args, string propertyName, bool defaultValue)
        => args is { ValueKind: JsonValueKind.Object } obj
            && obj.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? prop.GetBoolean()
                : defaultValue;

    private static bool? getOptionalNullableBool(JsonElement? args, string propertyName)
        => args is { ValueKind: JsonValueKind.Object } obj
            && obj.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? prop.GetBoolean()
                : null;

    private static int? getOptionalNullableInt(JsonElement? args, string propertyName)
        => args is { ValueKind: JsonValueKind.Object } obj
            && obj.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind == JsonValueKind.Number
            && prop.TryGetInt32(out var value)
                ? value
                : null;

    private static double? getOptionalNullableDouble(JsonElement? args, string propertyName)
        => args is { ValueKind: JsonValueKind.Object } obj
            && obj.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind == JsonValueKind.Number
            && prop.TryGetDouble(out var value)
                ? value
                : null;
}
