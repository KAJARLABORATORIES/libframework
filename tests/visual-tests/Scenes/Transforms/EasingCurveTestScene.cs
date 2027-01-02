using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.VisualTests.Scenes.Transforms;

/// <summary>
/// Visual test comparing standard <see cref="Easing"/> curves and <see cref="CubicBezierEasingFunction"/>
/// lanes side-by-side with deterministic midpoint and endpoint progression assertions.
/// </summary>
[TestScene(Name = "Easing Curves & CubicBezier", Group = "Transforms")]
public sealed partial class EasingCurveTestScene : TestScene
{
    private const float track_start_x = 168f;
    private const float track_end_x = 548f;
    private const double race_duration_ms = 200.0;

    private static readonly (string Name, Easing Easing, uint Rgba)[] standard_lanes =
    [
        ("None (Linear)", Easing.None, 0x8B949EFF),
        ("InQuad", Easing.InQuad, 0xF85149FF),
        ("OutQuad", Easing.OutQuad, 0x3FB950FF),
        ("InOutCubic", Easing.InOutCubic, 0x58A6FFFF),
        ("OutQuint", Easing.OutQuint, 0x38BDF8FF),
        ("OutBack", Easing.OutBack, 0xF0883EFF),
        ("OutBounce", Easing.OutBounce, 0xA371F7FF),
        ("OutElastic", Easing.OutElastic, 0xF778BAFF),
    ];

    private static readonly (string Name, CubicBezierEasingFunction Bezier, uint Rgba)[] bezier_lanes =
    [
        ("Bezier EASE", CubicBezierEasingFunction.EASE, 0x7EE787FF),
        ("Bezier EASE_IN_OUT", CubicBezierEasingFunction.EASE_IN_OUT, 0xD2A8FFFF),
        ("Bezier Overshoot", new CubicBezierEasingFunction(0.34, 1.56, 0.64, 1.0), 0xFFD700FF),
    ];

    private Box?[] standardRunners = [];
    private Box?[] bezierRunners = [];
    private float linearMidpointX;
    private float inQuadMidpointX;
    private float outQuadMidpointX;
    private float overshootMidpointX;

    /// <inheritdoc />
    protected override void SetUpSteps()
    {
        AddStep("Build easing comparison lanes", () =>
        {
            Clear();

            var totalLanes = standard_lanes.Length + bezier_lanes.Length;
            standardRunners = new Box[standard_lanes.Length];
            bezierRunners = new Box[bezier_lanes.Length];

            const float lane_height = 28f;
            const float top_margin = 20f;

            for (var i = 0; i < standard_lanes.Length; i++)
            {
                var y = top_margin + (i * lane_height);
                var (name, _, rgba) = standard_lanes[i];
                standardRunners[i] = addLane(name, y, Color4.FromRgba(rgba));
            }

            for (var i = 0; i < bezier_lanes.Length; i++)
            {
                var y = top_margin + ((standard_lanes.Length + i) * lane_height) + 8f;
                var (name, _, rgba) = bezier_lanes[i];
                bezierRunners[i] = addLane(name, y, Color4.FromRgba(rgba));
            }

            // Vertical midpoint & finish reference guides.
            var guideHeight = (totalLanes * lane_height) + 12f;
            Add(new Box
            {
                Position = new Vector2((track_start_x + track_end_x) * 0.5f, top_margin - 4f),
                Size = new Vector2(1f, guideHeight),
                Color = Color4.FromRgba(0x30363DFF),
                Depth = 20f,
            });
            Add(new Box
            {
                Position = new Vector2(track_end_x + 16f, top_margin - 4f),
                Size = new Vector2(2f, guideHeight),
                Color = Color4.FromRgba(0x58A6FF66),
                Depth = 20f,
            });
        });
    }

    /// <summary>
    /// Verifies midpoint divergence across InQuad, Linear, OutQuad, and CubicBezier overshoot curves.
    /// </summary>
    [TestScenario("Midpoint curve divergence", Order = 1)]
    public void MidpointCurveDivergence()
    {
        AddStep("Start synchronized easing race (200 ms)", startRace);

        AddWaitTimeStep("Advance to ~50% midpoint (100 ms)", race_duration_ms * 0.5);

        AddStep("Sample midpoint positions", () =>
        {
            TestAssert.NotNull(standardRunners[0]);
            TestAssert.NotNull(standardRunners[1]);
            TestAssert.NotNull(standardRunners[2]);
            TestAssert.NotNull(bezierRunners[2]);

            linearMidpointX = standardRunners[0]!.X;
            inQuadMidpointX = standardRunners[1]!.X;
            outQuadMidpointX = standardRunners[2]!.X;
            overshootMidpointX = bezierRunners[2]!.X;
        });

        AddAssert("Midpoint positions reflect InQuad < Linear < OutQuad and overshoot curve leads", () =>
        {
            TestAssert.True(inQuadMidpointX < linearMidpointX - 40f);
            TestAssert.True(outQuadMidpointX > linearMidpointX + 40f);
            TestAssert.True(overshootMidpointX > linearMidpointX + 60f);
        });
    }

    /// <summary>
    /// Verifies every easing and CubicBezier runner converges cleanly to the finish line.
    /// </summary>
    [TestScenario("Full race endpoint convergence", Order = 2)]
    public void FullRaceConvergence()
    {
        AddStep("Start synchronized easing race (200 ms)", startRace);

        AddWaitTimeStep("Advance to race completion (220 ms)", race_duration_ms + 20.0);

        AddUntilStep("Wait until all runners finish", () =>
        {
            for (var i = 0; i < standardRunners.Length; i++)
            {
                if (standardRunners[i] is null || standardRunners[i]!.HasTransforms)
                    return false;
            }

            for (var i = 0; i < bezierRunners.Length; i++)
            {
                if (bezierRunners[i] is null || bezierRunners[i]!.HasTransforms)
                    return false;
            }

            return true;
        }, timeoutMs: 2000.0);

        AddAssert("Every easing and CubicBezier runner converged cleanly to finish line", () =>
        {
            for (var i = 0; i < standardRunners.Length; i++)
            {
                TestAssert.NotNull(standardRunners[i]);
                TestAssert.True(MathF.Abs(standardRunners[i]!.X - track_end_x) < 0.1f);
            }

            for (var i = 0; i < bezierRunners.Length; i++)
            {
                TestAssert.NotNull(bezierRunners[i]);
                TestAssert.True(MathF.Abs(bezierRunners[i]!.X - track_end_x) < 0.1f);
            }
        });
    }

    private Box addLane(string label, float y, Color4 runnerColor)
    {
        Add(new SpriteText
        {
            Position = new Vector2(18f, y + 3f),
            Text = label,
            Font = new FontUsage(size: 13f, weight: "SemiBold"),
            Color = Color4.FromRgba(0xE6EDF3FF),
        });

        Add(new Box
        {
            Position = new Vector2(track_start_x, y + 10f),
            Size = new Vector2(track_end_x - track_start_x + 16f, 2f),
            Color = Color4.FromRgba(0x21262DFF),
            Depth = 10f,
        });

        var runner = new Box
        {
            Position = new Vector2(track_start_x, y + 3f),
            Size = new Vector2(16f, 16f),
            Color = runnerColor,
        };

        Add(runner);
        return runner;
    }

    private void startRace()
    {
        for (var i = 0; i < standardRunners.Length; i++)
        {
            if (standardRunners[i] is { } runner)
            {
                runner.ClearTransforms();
                runner.X = track_start_x;
                runner.MoveToX(track_end_x, race_duration_ms, standard_lanes[i].Easing);
            }
        }

        for (var i = 0; i < bezierRunners.Length; i++)
        {
            if (bezierRunners[i] is { } runner)
            {
                runner.ClearTransforms();
                runner.X = track_start_x;
                runner.MoveToX(track_end_x, race_duration_ms, bezier_lanes[i].Bezier);
            }
        }
    }
}
