using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.VisualTests.Scenes.Reactive;

/// <summary>
/// Visual test verifying compile-time <c>[Cached]</c>/<c>[Resolved]</c> dependency injection,
/// <see cref="Bindable{T}"/>, <see cref="BindableNumber{T}"/> (<c>MinValue</c>/<c>MaxValue</c>/<c>Precision</c>),
/// <see cref="BindableBool"/>, two-way <c>BindTo</c> / <c>GetBoundCopy</c>, <c>Disabled</c> propagation,
/// and asynchronous <see cref="CompositeDrawable.LoadComponentAsync{TDrawable}"/> loading.
/// </summary>
[TestScene(Name = "Bindables & DI", Group = "Reactive")]
public sealed partial class BindableAndDependencyTestScene : TestScene
{
    private ReactiveHostContainer? hostContainer;
    private ReactiveInspectorPanel? inspectorPanel;
    private AsyncResolvedBadge? asyncLoadedBadge;
    private bool asyncLoadCompleted;

    /// <summary>
    /// Initializes a new instance of the <see cref="BindableAndDependencyTestScene"/> class.
    /// </summary>
    public BindableAndDependencyTestScene()
    {
        AddStep("Mount [Cached] reactive host, bound UI controls, and start LoadComponentAsync", () =>
        {
            Clear();
            asyncLoadedBadge = null;
            asyncLoadCompleted = false;

            hostContainer = new ReactiveHostContainer
            {
                Position = new Vector2(20f, 20f),
                Size = new Vector2(560f, 300f),
            };

            inspectorPanel = new ReactiveInspectorPanel
            {
                Position = new Vector2(20f, 20f),
                Size = new Vector2(520f, 190f),
            };

            hostContainer.Add(inspectorPanel);
            Add(hostContainer);

            var badge = new AsyncResolvedBadge
            {
                Position = new Vector2(20f, 224f),
                Size = new Vector2(520f, 52f),
            };

            _ = hostContainer.LoadComponentAsync(badge, loaded =>
            {
                asyncLoadedBadge = loaded;
                hostContainer.Add(loaded);
                asyncLoadCompleted = true;
            });
        });

        AddUntilStep("Wait until LoadComponentAsync finishes and injects [Resolved] dependencies", () =>
            asyncLoadCompleted && asyncLoadedBadge is not null,
            timeoutMs: 2000.0);

        AddSliderStep("Intensity (precision 0.05)", 0f, 1f, 0.5f, value =>
        {
            if (hostContainer is not null && !hostContainer.State.Intensity.Disabled)
                hostContainer.State.Intensity.Value = value;
        });

        AddToggleStep("Active mode", enabled =>
        {
            if (hostContainer is not null && !hostContainer.State.IsActive.Disabled)
                hostContainer.State.IsActive.Value = enabled;
        }, initialValue: true);

        AddToggleStep("Lock bindables (Disabled)", disabled =>
        {
            if (hostContainer is not null)
            {
                hostContainer.State.Intensity.Disabled = disabled;
                hostContainer.State.IsActive.Disabled = disabled;
                hostContainer.State.StatusText.Disabled = disabled;
            }
        }, initialValue: false);

        AddStep("Verify clamping, precision quantization, and two-way BindTo synchronization", () =>
        {
            TestAssert.NotNull(hostContainer);
            TestAssert.NotNull(inspectorPanel);
            TestAssert.NotNull(asyncLoadedBadge);

            // Clamping above MaxValue (1.0) and quantizing to Precision (0.05).
            hostContainer.State.Intensity.Value = 1.75f;
            TestAssert.Equal(1f, hostContainer.State.Intensity.Value);

            hostContainer.State.Intensity.Value = 0.374f;
            TestAssert.True(MathF.Abs(hostContainer.State.Intensity.Value - 0.35f) < 0.001f);
            TestAssert.True(MathF.Abs(inspectorPanel.BoundIntensity.Value - 0.35f) < 0.001f);
            TestAssert.True(MathF.Abs(asyncLoadedBadge.ResolvedIntensity.Value - 0.35f) < 0.001f);

            // Mutate through child bound copy and verify propagation back to parent state.
            inspectorPanel.BoundStatus.Value = "Synced From Child";
            TestAssert.Equal("Synced From Child", hostContainer.State.StatusText.Value);
            TestAssert.Equal("Synced From Child", asyncLoadedBadge.ResolvedStatus.Value);
        });

        AddStep("Verify Disabled propagation blocks writes on bound copies", () =>
        {
            TestAssert.NotNull(hostContainer);
            TestAssert.NotNull(inspectorPanel);

            hostContainer.State.Intensity.Disabled = true;
            TestAssert.True(inspectorPanel.BoundIntensity.Disabled);

            var threw = false;

            try
            {
                inspectorPanel.BoundIntensity.Value = 0.9f;
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }

            TestAssert.True(threw);
            TestAssert.True(MathF.Abs(hostContainer.State.Intensity.Value - 0.35f) < 0.001f);

            hostContainer.State.Intensity.Disabled = false;
            TestAssert.False(inspectorPanel.BoundIntensity.Disabled);
        });

        AddAssert("DI resolution, LoadComponentAsync, bindable sync, clamping, and disabled guards passed", () =>
        {
            TestAssert.NotNull(hostContainer);
            TestAssert.NotNull(inspectorPanel);
            TestAssert.NotNull(asyncLoadedBadge);

            TestAssert.True(asyncLoadCompleted);
            TestAssert.True(ReferenceEquals(hostContainer.State, asyncLoadedBadge.ResolvedState));
            TestAssert.Equal("Synced From Child", hostContainer.State.StatusText.Value);
            TestAssert.True(hostContainer.State.IsActive.Value);
        });
    }

    private sealed class SharedReactiveState
    {
        public BindableNumber<float> Intensity { get; } = new(0.5f)
        {
            MinValue = 0f,
            MaxValue = 1f,
            Precision = 0.05f,
        };

        public BindableBool IsActive { get; } = new(true);

        public Bindable<string> StatusText { get; } = new("Ready");
    }

    private sealed partial class ReactiveHostContainer : Container
    {
        [Cached]
        public SharedReactiveState State { get; } = new();

        public ReactiveHostContainer()
        {
            Masking = true;
            CornerRadius = 12f;
            BorderThickness = 1.5f;
            BorderColor = Color4.FromRgba(0x30363DFF);

            Add(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = Color4.FromRgba(0x161B22FF),
                Depth = 10f,
            });
        }
    }

    private sealed partial class ReactiveInspectorPanel : CompositeDrawable
    {
        private readonly SpriteText summaryLabel;
        private readonly SliderBar<float> slider;
        private readonly ToggleSwitch toggle;
        private readonly Box meterFill;

        [Resolved]
        private SharedReactiveState state = null!;

        public ReactiveInspectorPanel()
        {
            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                Width = 1f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0f, 12f),
            };

            summaryLabel = new SpriteText
            {
                Font = new FontUsage(size: 15f, weight: "SemiBold"),
                Color = Color4.FromRgba(0x58A6FFFF),
            };

            slider = new SliderBar<float>
            {
                Size = new Vector2(460f, 28f),
            };

            toggle = new ToggleSwitch
            {
                LabelText = "Active reactive state",
            };

            var meterTrack = new Container
            {
                Size = new Vector2(460f, 16f),
                Masking = true,
                CornerRadius = 6f,
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = Color4.FromRgba(0x21262DFF),
                    },
                    meterFill = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = new Vector2(0.5f, 1f),
                        Color = ColorInfo.HorizontalGradient(Color4.FromRgba(0x1F6FEBFF), Color4.FromRgba(0x3FB950FF)),
                    },
                ],
            };

            flow.AddRange([summaryLabel, slider, toggle, meterTrack]);
            AddInternal(flow);
        }

        public Bindable<float> BoundIntensity { get; private set; } = null!;

        public Bindable<bool> BoundActive { get; private set; } = null!;

        public Bindable<string> BoundStatus { get; private set; } = null!;

        protected override void Load()
        {
            base.Load();

            BoundIntensity = state.Intensity.GetBoundCopy();
            BoundActive = state.IsActive.GetBoundCopy();
            BoundStatus = state.StatusText.GetBoundCopy();

            slider.Current = BoundIntensity;
            toggle.Current = BoundActive;

            BoundIntensity.BindValueChanged(_ => refreshVisuals());
            BoundActive.BindValueChanged(_ => refreshVisuals());
            BoundStatus.BindValueChanged(_ => refreshVisuals(), runOnceImmediately: true);
        }

        private void refreshVisuals()
        {
            meterFill.Width = BoundIntensity.Value;
            meterFill.Alpha = BoundActive.Value ? 1f : 0.3f;
            summaryLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"Intensity: {BoundIntensity.Value:0.00} | Active: {BoundActive.Value} | Status: {BoundStatus.Value}");
        }
    }

    private sealed partial class AsyncResolvedBadge : CompositeDrawable
    {
        private readonly SpriteText label;

        public AsyncResolvedBadge()
        {
            AddInternal(new RoundedBox
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                CornerRadius = 8f,
                Color = Color4.FromRgba(0x1F2937FF),
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0x7EE787FF),
            });

            label = new SpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Font = new FontUsage(size: 14f, weight: "SemiBold"),
                Color = Color4.FromRgba(0x7EE787FF),
            };

            AddInternal(label);
        }

        [Resolved]
        public SharedReactiveState ResolvedState { get; private set; } = null!;

        public Bindable<float> ResolvedIntensity { get; private set; } = null!;

        public Bindable<string> ResolvedStatus { get; private set; } = null!;

        protected override void Load()
        {
            base.Load();

            ResolvedIntensity = ResolvedState.Intensity.GetBoundCopy();
            ResolvedStatus = ResolvedState.StatusText.GetBoundCopy();

            ResolvedIntensity.BindValueChanged(_ => refresh());
            ResolvedStatus.BindValueChanged(_ => refresh(), runOnceImmediately: true);
        }

        private void refresh()
            => label.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"Async Badge Loaded — Intensity={ResolvedIntensity.Value:0.00} | Status={ResolvedStatus.Value}");
    }
}
