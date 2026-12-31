using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.VisualTests.Scenes.Input;

/// <summary>
/// Visual test exercising pointer hover, press/release, left/right/middle click, double-click,
/// drag start/move/end threshold and delta, scroll wheel events, masked hit-test clipping,
/// and focus gain/loss via <see cref="ManualInputTestScene"/>.
/// </summary>
[TestScene(Name = "Pointer, Drag & Scroll", Group = "Input")]
public sealed partial class PointerAndDragInputTestScene : ManualInputTestScene
{
    private InteractivePointerPad? pointerPad;
    private DraggableCard? dragCard;
    private ScrollPad? scrollPad;
    private FocusPad? focusPadA;
    private FocusPad? focusPadB;
    private Container? maskedHost;
    private InteractivePointerPad? maskedInnerPad;

    /// <summary>
    /// Initializes a new instance of the <see cref="PointerAndDragInputTestScene"/> class.
    /// </summary>
    public PointerAndDragInputTestScene()
    {
        AddStep("Build pointer, drag, scroll, focus, and masked hit-test stage", () =>
        {
            Clear();

            pointerPad = new InteractivePointerPad
            {
                Position = new Vector2(20f, 20f),
                Size = new Vector2(190f, 110f),
            };

            var dragStage = new Container
            {
                Position = new Vector2(226f, 20f),
                Size = new Vector2(244f, 136f),
                Masking = true,
                CornerRadius = 10f,
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0x30363DFF),
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = Color4.FromRgba(0x161B22FF),
                    },
                    dragCard = new DraggableCard
                    {
                        Position = new Vector2(16f, 32f),
                        Size = new Vector2(104f, 70f),
                    },
                ],
            };

            scrollPad = new ScrollPad
            {
                Position = new Vector2(20f, 150f),
                Size = new Vector2(190f, 110f),
            };

            focusPadA = new FocusPad("Focus A")
            {
                Position = new Vector2(226f, 176f),
                Size = new Vector2(116f, 84f),
            };

            focusPadB = new FocusPad("Focus B")
            {
                Position = new Vector2(354f, 176f),
                Size = new Vector2(116f, 84f),
            };

            maskedHost = new Container
            {
                Position = new Vector2(486f, 20f),
                Size = new Vector2(130f, 136f),
                Masking = true,
                CornerRadius = 10f,
                BorderThickness = 2f,
                BorderColor = Color4.FromRgba(0x58A6FFFF),
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = Color4.FromRgba(0x161B22FF),
                    },
                    maskedInnerPad = new InteractivePointerPad
                    {
                        Position = new Vector2(40f, 22f),
                        Size = new Vector2(160f, 92f),
                    },
                ],
            };

            AddRange([pointerPad, dragStage, scrollPad, focusPadA, focusPadB, maskedHost]);
        });

        AddStep("Hover, left-click, double-click, and right-click pointer pad", () =>
        {
            TestAssert.NotNull(pointerPad);

            MoveMouseTo(pointerPad);
            TestAssert.True(pointerPad.IsHovered);
            TestAssert.Equal(1, pointerPad.HoverEnterCount);

            Click(pointerPad, MouseButton.Left);
            Click(pointerPad, MouseButton.Left);
            Click(pointerPad, MouseButton.Right);
            Click(pointerPad, MouseButton.Middle);
        });

        AddAssert("Pointer pad recorded hover, left/right/middle clicks, and double-click", () =>
        {
            TestAssert.NotNull(pointerPad);

            // Second rapid Left click is consumed by OnDoubleClick, so LeftClicks == 1 and DoubleClicks == 1.
            TestAssert.Equal(1, pointerPad.LeftClicks);
            TestAssert.Equal(1, pointerPad.DoubleClicks);
            TestAssert.Equal(1, pointerPad.RightClicks);
            TestAssert.Equal(1, pointerPad.MiddleClicks);
        });

        AddStep("Drag card across drag stage", () =>
        {
            TestAssert.NotNull(dragCard);

            var localCenter = dragCard.DrawSize * 0.5f;
            var start = dragCard.ToScreenSpace(localCenter);
            var thresholdCross = dragCard.ToScreenSpace(localCenter + new Vector2(36f, 6f));
            var end = dragCard.ToScreenSpace(localCenter + new Vector2(90f, 16f));

            MoveMouseTo(start);
            PressButton(MouseButton.Left);
            MoveMouseTo(thresholdCross);
            MoveMouseTo(end);
            ReleaseButton(MouseButton.Left);
        });

        AddAssert("Draggable card moved by drag delta and completed DragEnd", () =>
        {
            TestAssert.NotNull(dragCard);

            TestAssert.Equal(1, dragCard.DragStartCount);
            TestAssert.True(dragCard.DragEventCount >= 1);
            TestAssert.Equal(1, dragCard.DragEndCount);
            TestAssert.False(dragCard.IsDragging);
            TestAssert.True(dragCard.Position.X > 90f);
        });

        AddStep("Dispatch vertical and horizontal scroll events onto scroll pad", () =>
        {
            TestAssert.NotNull(scrollPad);

            MoveMouseTo(scrollPad);
            Scroll(new Vector2(0f, -3f));
            Scroll(new Vector2(2f, 1f), isPrecise: true);
        });

        AddAssert("Scroll pad accumulated scroll deltas", () =>
        {
            TestAssert.NotNull(scrollPad);

            TestAssert.Equal(2, scrollPad.ScrollCount);
            TestAssert.True(MathF.Abs(scrollPad.AccumulatedScroll.X - 2f) < 0.01f);
            TestAssert.True(MathF.Abs(scrollPad.AccumulatedScroll.Y - (-2f)) < 0.01f);
        });

        AddStep("Focus pad A then transfer focus to pad B", () =>
        {
            TestAssert.NotNull(focusPadA);
            TestAssert.NotNull(focusPadB);

            Click(focusPadA);
            TestAssert.True(focusPadA.HasFocus);
            TestAssert.False(focusPadB.HasFocus);

            Click(focusPadB);
        });

        AddAssert("Focus transferred cleanly from pad A to pad B", () =>
        {
            TestAssert.NotNull(focusPadA);
            TestAssert.NotNull(focusPadB);

            TestAssert.False(focusPadA.HasFocus);
            TestAssert.True(focusPadB.HasFocus);
            TestAssert.Equal(1, focusPadA.FocusGainCount);
            TestAssert.Equal(1, focusPadA.FocusLossCount);
            TestAssert.Equal(1, focusPadB.FocusGainCount);
        });

        AddStep("Click clipped and visible regions of masked inner pad", () =>
        {
            TestAssert.NotNull(maskedHost);
            TestAssert.NotNull(maskedInnerPad);

            // Clipped region outside maskedHost's right edge must not trigger maskedInnerPad.
            var clippedPoint = maskedInnerPad.ToScreenSpace(new Vector2(140f, 46f));
            Click(MouseButton.Left, clippedPoint);
            TestAssert.Equal(0, maskedInnerPad.LeftClicks);

            // Visible region inside maskedHost must trigger maskedInnerPad.
            var visiblePoint = maskedInnerPad.ToScreenSpace(new Vector2(30f, 46f));
            Click(MouseButton.Left, visiblePoint);
        });

        AddAssert("Masked container blocked clipped clicks while allowing visible clicks", () =>
        {
            TestAssert.NotNull(maskedInnerPad);
            TestAssert.Equal(1, maskedInnerPad.LeftClicks);
        });
    }

    private sealed class InteractivePointerPad : CompositeDrawable
    {
        private readonly RoundedBox background;
        private readonly SpriteText label;

        public InteractivePointerPad()
        {
            background = new RoundedBox
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                CornerRadius = 10f,
                Color = Color4.FromRgba(0x21262DFF),
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0x30363DFF),
            };

            label = new SpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AllowMultiline = true,
                TextAlignment = TextAlignment.Centre,
                Font = new FontUsage(size: 13f, weight: "SemiBold"),
                Color = Color4.FromRgba(0xE6EDF3FF),
                Text = "Pointer Pad",
            };

            AddInternal(background);
            AddInternal(label);
        }

        public int HoverEnterCount { get; private set; }

        public int LeftClicks { get; private set; }

        public int DoubleClicks { get; private set; }

        public int RightClicks { get; private set; }

        public int MiddleClicks { get; private set; }

        public override bool HandlePositionalInput => true;

        protected override bool OnHover(HoverEvent e)
        {
            HoverEnterCount++;
            background.BorderColor = Color4.FromRgba(0x58A6FFFF);
            updateLabel();
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            background.BorderColor = Color4.FromRgba(0x30363DFF);
            base.OnHoverLost(e);
        }

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            background.Color = Color4.FromRgba(0x1F6FEBFF);
            return true;
        }

        protected override bool OnMouseUp(MouseUpEvent e)
        {
            background.Color = Color4.FromRgba(0x21262DFF);
            return base.OnMouseUp(e);
        }

        protected override bool OnClick(ClickEvent e)
        {
            switch (e.Button)
            {
                case MouseButton.Left:
                    LeftClicks++;
                    break;
                case MouseButton.Right:
                    RightClicks++;
                    break;
                case MouseButton.Middle:
                    MiddleClicks++;
                    break;
            }

            updateLabel();
            return true;
        }

        protected override bool OnDoubleClick(DoubleClickEvent e)
        {
            DoubleClicks++;
            updateLabel();
            return true;
        }

        private void updateLabel()
            => label.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"L:{LeftClicks} Dbl:{DoubleClicks}\nR:{RightClicks} M:{MiddleClicks}");
    }

    private sealed class DraggableCard : CompositeDrawable
    {
        private readonly RoundedBox background;
        private readonly SpriteText label;

        public DraggableCard()
        {
            background = new RoundedBox
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                CornerRadius = 10f,
                Color = Color4.FromRgba(0x238636FF),
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0x7EE787FF),
            };

            label = new SpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Text = "Drag Me",
                Font = new FontUsage(size: 13f, weight: "SemiBold"),
                Color = Color4.WHITE,
            };

            AddInternal(background);
            AddInternal(label);
        }

        public int DragStartCount { get; private set; }

        public int DragEventCount { get; private set; }

        public int DragEndCount { get; private set; }

        public bool IsDragging { get; private set; }

        public override bool HandlePositionalInput => true;

        protected override bool OnMouseDown(MouseDownEvent e) => e.Button == MouseButton.Left;

        protected override bool OnDragStart(DragStartEvent e)
        {
            if (e.Button != MouseButton.Left)
                return false;

            DragStartCount++;
            IsDragging = true;
            background.Color = Color4.FromRgba(0x2EA043FF);
            Position += e.Delta;
            label.Text = "Dragging...";
            return true;
        }

        protected override bool OnDrag(DragEvent e)
        {
            DragEventCount++;
            Position += e.Delta;
            return true;
        }

        protected override void OnDragEnd(DragEndEvent e)
        {
            DragEndCount++;
            IsDragging = false;
            background.Color = Color4.FromRgba(0x238636FF);
            label.Text = "Dragged";
            base.OnDragEnd(e);
        }
    }

    private sealed class ScrollPad : CompositeDrawable
    {
        private readonly SpriteText label;

        public ScrollPad()
        {
            AddInternal(new RoundedBox
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                CornerRadius = 10f,
                Color = Color4.FromRgba(0x21262DFF),
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0xA371F7FF),
            });

            label = new SpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Text = "Scroll: (0, 0)",
                Font = new FontUsage(size: 13f, weight: "SemiBold"),
                Color = Color4.FromRgba(0xD2A8FFFF),
            };

            AddInternal(label);
        }

        public int ScrollCount { get; private set; }

        public Vector2 AccumulatedScroll { get; private set; }

        public override bool HandlePositionalInput => true;

        protected override bool OnScroll(ScrollEvent e)
        {
            ScrollCount++;
            AccumulatedScroll += e.ScrollDelta;
            label.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"Scroll: ({AccumulatedScroll.X:0.#}, {AccumulatedScroll.Y:0.#})");
            return true;
        }
    }

    private sealed class FocusPad : CompositeDrawable
    {
        private readonly RoundedBox background;

        public FocusPad(string title)
        {
            background = new RoundedBox
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                CornerRadius = 10f,
                Color = Color4.FromRgba(0x21262DFF),
                BorderThickness = 2f,
                BorderColor = Color4.FromRgba(0x30363DFF),
            };

            AddInternal(background);
            AddInternal(new SpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Text = title,
                Font = new FontUsage(size: 14f, weight: "SemiBold"),
                Color = Color4.FromRgba(0xE6EDF3FF),
            });
        }

        public int FocusGainCount { get; private set; }

        public int FocusLossCount { get; private set; }

        public override bool AcceptsFocus => true;

        protected override bool OnClick(ClickEvent e) => true;

        protected override void OnFocus(FocusEvent e)
        {
            FocusGainCount++;
            background.BorderColor = Color4.FromRgba(0xFFD700FF);
            base.OnFocus(e);
        }

        protected override void OnFocusLost(FocusLostEvent e)
        {
            FocusLossCount++;
            background.BorderColor = Color4.FromRgba(0x30363DFF);
            base.OnFocusLost(e);
        }
    }
}
