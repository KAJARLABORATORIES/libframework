using System.Text.Json.Serialization;

namespace kajarlabs.Framework.Testing.Browser.Mcp;

/// <summary>
/// Immutable descriptor summary returned by <c>list_test_scenes</c>.
/// </summary>
public sealed record TestSceneSummarySnapshot(
    string Name,
    string Group,
    string FullName,
    string? Description,
    bool IsActive);

/// <summary>
/// Immutable snapshot of a single <see cref="TestStep"/>.
/// </summary>
public sealed record TestStepSnapshot(
    int Index,
    string Description,
    TestStepKind Kind,
    StepStatus Status,
    string? FailureMessage);

/// <summary>
/// Immutable snapshot of the active <see cref="TestScene"/> and its <see cref="TestStepRunner"/> state.
/// </summary>
public sealed record TestBrowserStateSnapshot(
    string? ActiveSceneName,
    string? ActiveSceneGroup,
    string? ActiveSceneFullName,
    StepRunnerState? RunnerState,
    int CurrentStepIndex,
    int FailedStepIndex,
    string? FailureMessage,
    bool ClockRunning,
    double ClockRate,
    double ClockCurrentTimeMs,
    IReadOnlyList<TestStepSnapshot> Steps);

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> for NativeAOT-compatible serialization
/// of <see cref="TestBrowserMcpToolProvider"/> payloads.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(TestSceneSummarySnapshot))]
[JsonSerializable(typeof(IReadOnlyList<TestSceneSummarySnapshot>))]
[JsonSerializable(typeof(TestStepSnapshot))]
[JsonSerializable(typeof(TestBrowserStateSnapshot))]
public sealed partial class TestBrowserMcpJsonContext : JsonSerializerContext;
