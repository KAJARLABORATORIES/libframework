using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.VisualTests.Scenes.Input;

/// <summary>
/// Visual test verifying <see cref="KeyBindingContainer{TAction}"/> single keys, modifier chords,
/// <see cref="SimultaneousBindingMode"/> (<see cref="SimultaneousBindingMode.None"/>,
/// <see cref="SimultaneousBindingMode.All"/>, <see cref="SimultaneousBindingMode.Unique"/>),
/// press/release lifecycle, and handler consumption priority.
/// </summary>
[TestScene(Name = "KeyBindingContainer", Group = "Input")]
public sealed partial class KeyBindingContainerTestScene : ManualInputTestScene
{
    private ActionStatusTile? noneInnerHandler;
    private ActionStatusTile? noneOuterHandler;
    private ActionStatusTile? allHandler;
    private ActionStatusTile? uniqueHandler;

    /// <summary>
    /// Initializes a new instance of the <see cref="KeyBindingContainerTestScene"/> class.
    /// </summary>
    public KeyBindingContainerTestScene()
    {
        AddStep("Build KeyBindingContainer showcase across None, All, and Unique modes", () =>
        {
            Clear();

            // 1. Mode None: single keys, modifier chords, inner-vs-outer consumption, and auto-release on new binding.
            noneOuterHandler = new ActionStatusTile("None (Outer Fallback)", consumeReload: true)
            {
                Position = new Vector2(24f, 168f),
                Size = new Vector2(210f, 110f),
            };

            noneInnerHandler = new ActionStatusTile("None (Inner Consumes)", consumeReload: false)
            {
                Position = new Vector2(24f, 36f),
                Size = new Vector2(210f, 110f),
            };

            var noneModeContainer = new ConfiguredKeyBindingContainer(
                SimultaneousBindingMode.None,
                [
                    new(InputKey.FromKey(Key.Space), SampleKeyAction.Jump),
                    new(InputKey.FromKey(Key.R), SampleKeyAction.Reload),
                    new(new KeyCombination(InputKey.Control, InputKey.FromKey(Key.K)), SampleKeyAction.CommandPalette),
                    new(new KeyCombination(InputKey.Control, InputKey.Shift, InputKey.FromKey(Key.S)), SampleKeyAction.SaveAll),
                ])
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Children = [noneOuterHandler, noneInnerHandler],
            };

            // 2. Mode All: multiple bindings remain active concurrently while held.
            allHandler = new ActionStatusTile("Mode: All (Simultaneous)", consumeReload: true)
            {
                Position = new Vector2(256f, 36f),
                Size = new Vector2(210f, 110f),
            };

            var allModeContainer = new ConfiguredKeyBindingContainer(
                SimultaneousBindingMode.All,
                [
                    new(InputKey.FromKey(Key.A), SampleKeyAction.HoldAlpha),
                    new(InputKey.FromKey(Key.B), SampleKeyAction.HoldBeta),
                ])
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Child = allHandler,
            };

            // 3. Mode Unique: requires exact key match with no extra keys held.
            uniqueHandler = new ActionStatusTile("Mode: Unique (Exact)", consumeReload: true)
            {
                Position = new Vector2(488f, 36f),
                Size = new Vector2(210f, 110f),
            };

            var uniqueModeContainer = new ConfiguredKeyBindingContainer(
                SimultaneousBindingMode.Unique,
                [
                    new(InputKey.FromKey(Key.F), SampleKeyAction.ExactFilter),
                ])
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Child = uniqueHandler,
            };

            AddRange([uniqueModeContainer, allModeContainer, noneModeContainer]);
        });

        AddStep("Trigger single key (Space) and verify release", () =>
        {
            TestAssert.NotNull(noneInnerHandler);

            PressKey(Key.Space);
            TestAssert.True(noneInnerHandler.IsActionActive(SampleKeyAction.Jump));
            ReleaseKey(Key.Space);
            TestAssert.False(noneInnerHandler.IsActionActive(SampleKeyAction.Jump));
        });

        AddStep("Trigger modifier chord (Ctrl+K) and multi-modifier chord (Ctrl+Shift+S)", () =>
        {
            PressKey(Key.ControlLeft, KeyModifiers.Control);
            PressKey(Key.K, KeyModifiers.Control);
            ReleaseKey(Key.K, KeyModifiers.Control);

            PressKey(Key.ShiftLeft, KeyModifiers.Control | KeyModifiers.Shift);
            PressKey(Key.S, KeyModifiers.Control | KeyModifiers.Shift);
            ReleaseKey(Key.S, KeyModifiers.Control | KeyModifiers.Shift);
            ReleaseKey(Key.ShiftLeft, KeyModifiers.Control);
            ReleaseKey(Key.ControlLeft, KeyModifiers.None);
        });

        AddAssert("Consumed actions fired on inner handler without leaking to outer fallback", () =>
        {
            TestAssert.NotNull(noneInnerHandler);
            TestAssert.NotNull(noneOuterHandler);

            TestAssert.Equal(1, noneInnerHandler.GetPressCount(SampleKeyAction.Jump));
            TestAssert.Equal(1, noneInnerHandler.GetReleaseCount(SampleKeyAction.Jump));
            TestAssert.Equal(1, noneInnerHandler.GetPressCount(SampleKeyAction.CommandPalette));
            TestAssert.Equal(1, noneInnerHandler.GetPressCount(SampleKeyAction.SaveAll));

            TestAssert.Equal(0, noneOuterHandler.GetPressCount(SampleKeyAction.Jump));
            TestAssert.Equal(0, noneOuterHandler.GetPressCount(SampleKeyAction.CommandPalette));
        });

        AddStep("Trigger non-consumed Reload (Key.R) to verify fallthrough to outer handler", () =>
        {
            TapKey(Key.R);
        });

        AddAssert("Outer fallback received and released Reload", () =>
        {
            TestAssert.NotNull(noneInnerHandler);
            TestAssert.NotNull(noneOuterHandler);

            TestAssert.Equal(0, noneInnerHandler.GetPressCount(SampleKeyAction.Reload));
            TestAssert.Equal(1, noneOuterHandler.GetPressCount(SampleKeyAction.Reload));
            TestAssert.Equal(1, noneOuterHandler.GetReleaseCount(SampleKeyAction.Reload));
        });

        AddStep("Hold A and B simultaneously in Mode All", () =>
        {
            TestAssert.NotNull(allHandler);

            PressKey(Key.A);
            PressKey(Key.B);

            TestAssert.True(allHandler.IsActionActive(SampleKeyAction.HoldAlpha));
            TestAssert.True(allHandler.IsActionActive(SampleKeyAction.HoldBeta));

            ReleaseKey(Key.A);
            TestAssert.False(allHandler.IsActionActive(SampleKeyAction.HoldAlpha));
            TestAssert.True(allHandler.IsActionActive(SampleKeyAction.HoldBeta));

            ReleaseKey(Key.B);
            TestAssert.False(allHandler.IsActionActive(SampleKeyAction.HoldBeta));
        });

        AddStep("Test Mode Unique rejection with extra held key vs exact match", () =>
        {
            TestAssert.NotNull(uniqueHandler);

            // Extra held key (Key.Z) must prevent Unique binding (Key.F) from firing.
            PressKey(Key.Z);
            PressKey(Key.F);
            ReleaseKey(Key.F);
            ReleaseKey(Key.Z);

            TestAssert.Equal(0, uniqueHandler.GetPressCount(SampleKeyAction.ExactFilter));

            // Exact Key.F with no extra keys must fire and release cleanly.
            TapKey(Key.F);
        });

        AddAssert("Mode Unique triggered exactly once on exact match", () =>
        {
            TestAssert.NotNull(uniqueHandler);
            TestAssert.Equal(1, uniqueHandler.GetPressCount(SampleKeyAction.ExactFilter));
            TestAssert.Equal(1, uniqueHandler.GetReleaseCount(SampleKeyAction.ExactFilter));
        });

        AddStep("Hold Jump then press CommandPalette in Mode None to verify auto-release", () =>
        {
            TestAssert.NotNull(noneInnerHandler);

            PressKey(Key.Space);
            TestAssert.True(noneInnerHandler.IsActionActive(SampleKeyAction.Jump));

            PressKey(Key.ControlLeft, KeyModifiers.Control);
            PressKey(Key.K, KeyModifiers.Control);

            TestAssert.False(noneInnerHandler.IsActionActive(SampleKeyAction.Jump));
            TestAssert.True(noneInnerHandler.IsActionActive(SampleKeyAction.CommandPalette));

            ReleaseKey(Key.K, KeyModifiers.Control);
            ReleaseKey(Key.ControlLeft, KeyModifiers.None);
            ReleaseKey(Key.Space, KeyModifiers.None);
        });

        AddAssert("All bindings released cleanly after simultaneous transition", () =>
        {
            TestAssert.NotNull(noneInnerHandler);
            TestAssert.NotNull(allHandler);
            TestAssert.False(noneInnerHandler.IsActionActive(SampleKeyAction.Jump));
            TestAssert.False(noneInnerHandler.IsActionActive(SampleKeyAction.CommandPalette));
            TestAssert.Equal(1, allHandler.GetReleaseCount(SampleKeyAction.HoldAlpha));
            TestAssert.Equal(1, allHandler.GetReleaseCount(SampleKeyAction.HoldBeta));
        });
    }

    private enum SampleKeyAction
    {
        Jump,
        Reload,
        CommandPalette,
        SaveAll,
        HoldAlpha,
        HoldBeta,
        ExactFilter,
    }

    private sealed class ConfiguredKeyBindingContainer : KeyBindingContainer<SampleKeyAction>
    {
        private readonly KeyBinding<SampleKeyAction>[] defaultBindings;

        public ConfiguredKeyBindingContainer(SimultaneousBindingMode mode, KeyBinding<SampleKeyAction>[] bindings)
            : base(mode)
        {
            defaultBindings = bindings;
        }

        public override IEnumerable<KeyBinding<SampleKeyAction>> DefaultKeyBindings => defaultBindings;
    }

    private sealed class ActionStatusTile : CompositeDrawable, IKeyBindingHandler<SampleKeyAction>
    {
        private readonly string title;
        private readonly bool consumeReload;
        private readonly RoundedBox background;
        private readonly SpriteText statusLabel;
        private readonly Dictionary<SampleKeyAction, int> pressCounts = [];
        private readonly Dictionary<SampleKeyAction, int> releaseCounts = [];
        private readonly HashSet<SampleKeyAction> activeActions = [];

        public ActionStatusTile(string title, bool consumeReload)
        {
            this.title = title;
            this.consumeReload = consumeReload;

            background = new RoundedBox
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                CornerRadius = 10f,
                Color = Color4.FromRgba(0x21262DFF),
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0x30363DFF),
            };

            statusLabel = new SpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AllowMultiline = true,
                TextAlignment = TextAlignment.Centre,
                Font = new FontUsage(size: 13f, weight: "SemiBold"),
                Color = Color4.FromRgba(0xE6EDF3FF),
                Text = title,
            };

            AddInternal(background);
            AddInternal(statusLabel);
        }

        public bool IsActionActive(SampleKeyAction action) => activeActions.Contains(action);

        public int GetPressCount(SampleKeyAction action) => pressCounts.GetValueOrDefault(action);

        public int GetReleaseCount(SampleKeyAction action) => releaseCounts.GetValueOrDefault(action);

        public bool OnPressed(KeyBindingPressEvent<SampleKeyAction> e)
        {
            if (!consumeReload && e.Action == SampleKeyAction.Reload)
                return false;

            pressCounts[e.Action] = pressCounts.GetValueOrDefault(e.Action) + 1;
            activeActions.Add(e.Action);
            background.BorderColor = Color4.FromRgba(0x3FB950FF);
            statusLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{title}\nLast: {e.Action}");
            return true;
        }

        public void OnReleased(KeyBindingReleaseEvent<SampleKeyAction> e)
        {
            releaseCounts[e.Action] = releaseCounts.GetValueOrDefault(e.Action) + 1;
            activeActions.Remove(e.Action);

            if (activeActions.Count == 0)
                background.BorderColor = Color4.FromRgba(0x30363DFF);
        }
    }
}
