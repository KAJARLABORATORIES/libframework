using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI.Tests;

[Collection("SDL")]
public sealed class SliderBarTests
{
    [Fact]
    public void HorizontalFloatSliderSupportsClickDragWheelKeyboardAndBindableSync()
    {
        using var host = new HeadlessGameHost();
        using var game = new HorizontalFloatSliderGame(host);
        host.RunFrames(game, 16);

        Assert.True(game.Verified);
    }

    [Fact]
    public void VerticalAndIntegerDoubleSlidersRespectRangePrecisionAndDisabledGating()
    {
        using var host = new HeadlessGameHost();
        using var game = new VerticalIntAndDoubleSliderGame(host);
        host.RunFrames(game, 12);

        Assert.True(game.Verified);
    }

    [Fact]
    public void CustomSliderFactoriesDisposalAndZeroSteadyStateAllocationsWork()
    {
        using var host = new HeadlessGameHost();
        using var game = new CustomSliderAndAllocationGame();
        host.RunFrames(game, 25);

        Assert.True(game.Verified);
        Assert.Equal(0L, game.SteadyStateAllocatedBytes);
    }

    private sealed class HorizontalFloatSliderGame : Game
    {
        private readonly HeadlessGameHost host;
        private readonly BindableNumber<float> external = new(0.2f)
        {
            MinValue = 0f,
            MaxValue = 1f,
            Precision = 0.1f,
        };

        private readonly SliderBar<float> slider = new()
        {
            Position = new Vector2(20f, 20f),
            Size = new Vector2(216f, 28f),
            ThumbSize = 16f,
        };

        private int frame;

        public HorizontalFloatSliderGame(HeadlessGameHost host)
        {
            this.host = host;
            slider.Current = external;
        }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            Root.Add(slider);
            host.InjectWindowFocus(true);
        }

        protected override void Update()
        {
            frame++;

            switch (frame)
            {
                case 2:
                    Assert.Same(external, slider.Current);
                    Assert.Equal(0.2f, slider.Value, 3);
                    Assert.NotNull(slider.Track);
                    Assert.NotNull(slider.Fill);
                    Assert.NotNull(slider.Thumb);
                    Assert.NotNull(slider.FocusIndicator);
                    Assert.Equal(0f, slider.FocusIndicator.Alpha);

                    // Click at 50% of usable track: x = 20 + 8 (thumbRadius) + 100 = 128.
                    host.InjectMouseMove(new Vector2(128f, 34f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(128f, 34f));
                    break;

                case 3:
                    Assert.Equal(0.5f, external.Value, 3);
                    Assert.True(slider.HasFocus);
                    Assert.Equal(1f, slider.FocusIndicator!.Alpha);

                    // Drag to 80%: x = 20 + 8 + 160 = 188.
                    host.InjectMouseMove(new Vector2(188f, 34f));
                    break;

                case 4:
                    Assert.Equal(0.8f, external.Value, 3);
                    host.InjectMouseUp(MouseButton.Left, new Vector2(188f, 34f));
                    break;

                case 5:
                    Assert.False(slider.IsDragging);

                    // Mouse wheel up steps by precision (+0.1 -> 0.9).
                    host.InjectMouseScroll(new Vector2(0f, 1f), new Vector2(188f, 34f));
                    break;

                case 6:
                    Assert.Equal(0.9f, external.Value, 3);

                    // Keyboard Left (-0.1 -> 0.8), PageDown (-0.5 -> 0.3), Home (0.0), End (1.0).
                    host.InjectKeyDown(Key.Left);
                    host.InjectKeyUp(Key.Left);
                    break;

                case 7:
                    Assert.Equal(0.8f, external.Value, 3);
                    host.InjectKeyDown(Key.PageDown);
                    host.InjectKeyUp(Key.PageDown);
                    break;

                case 8:
                    Assert.Equal(0.3f, external.Value, 3);
                    host.InjectKeyDown(Key.Home);
                    host.InjectKeyUp(Key.Home);
                    break;

                case 9:
                    Assert.Equal(0f, external.Value, 3);
                    host.InjectKeyDown(Key.End);
                    host.InjectKeyUp(Key.End);
                    break;

                case 10:
                    Assert.Equal(1f, external.Value, 3);
                    Verified = true;
                    break;
            }
        }
    }

    private sealed class VerticalIntAndDoubleSliderGame : Game
    {
        private readonly HeadlessGameHost host;

        private readonly SliderBar<int> verticalIntSlider = new(Direction.Vertical)
        {
            Position = new Vector2(20f, 20f),
            Size = new Vector2(28f, 216f),
            ThumbSize = 16f,
            CurrentNumber = new BindableNumber<int>(20)
            {
                MinValue = 0,
                MaxValue = 100,
                Precision = 10,
            },
        };

        private readonly SliderBar<double> doubleSlider = new()
        {
            Position = new Vector2(80f, 20f),
            Size = new Vector2(200f, 28f),
            CurrentNumber = new BindableNumber<double>(2.5)
            {
                MinValue = 0.0,
                MaxValue = 10.0,
                Precision = 0.5,
            },
        };

        private int frame;

        public VerticalIntAndDoubleSliderGame(HeadlessGameHost host)
        {
            this.host = host;
        }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            Root.AddRange([verticalIntSlider, doubleSlider]);
            host.InjectWindowFocus(true);
        }

        protected override void Update()
        {
            frame++;

            switch (frame)
            {
                case 2:
                    Assert.Equal(0.25, doubleSlider.NormalizedValue, 4);

                    // Vertical slider: top = 100, bottom = 0. Click 25% from top (y = 20 + 8 + 50 = 78 -> value 75 -> snapped 80).
                    host.InjectMouseMove(new Vector2(34f, 78f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(34f, 78f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(34f, 78f));
                    break;

                case 3:
                    Assert.Equal(80, verticalIntSlider.Value);

                    // Disable and ensure pointer, wheel, and keyboard are blocked.
                    verticalIntSlider.Current.Disabled = true;
                    Assert.False(verticalIntSlider.AcceptsFocus);

                    host.InjectMouseDown(MouseButton.Left, new Vector2(34f, 220f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(34f, 220f));
                    host.InjectMouseScroll(new Vector2(0f, -1f), new Vector2(34f, 100f));
                    host.InjectKeyDown(Key.Left);
                    host.InjectKeyUp(Key.Left);
                    break;

                case 4:
                    Assert.Equal(80, verticalIntSlider.Value);
                    Assert.Equal(0f, verticalIntSlider.FocusIndicator!.Alpha);

                    // Plain Bindable<double> assignment binds cleanly via IHasCurrentValue<double>.
                    var plain = new Bindable<double>(0.5);
                    doubleSlider.Current = plain;
                    Assert.Equal(0.5, doubleSlider.Value, 4);
                    doubleSlider.Value = 0.75;
                    Assert.Equal(0.75, plain.Value, 4);
                    Verified = true;
                    break;
            }
        }
    }

    private sealed class CustomSlider : SliderBar<float>
    {
        public bool CustomStateCalled { get; private set; }

        protected override Drawable CreateTrack() => new Box { Alpha = 0.6f };

        protected override Drawable CreateFill() => new Box { Alpha = 0.9f };

        protected override Drawable CreateThumb() => new Box { Alpha = 0.95f };

        protected override Drawable? CreateFocusIndicator() => null;

        protected override void UpdateVisualState()
        {
            CustomStateCalled = true;
            base.UpdateVisualState();
        }
    }

    private sealed class CustomSliderAndAllocationGame : Game
    {
        private readonly BindableNumber<float> external = new(0.4f) { MinValue = 0f, MaxValue = 1f };
        private readonly CustomSlider slider = new()
        {
            Size = new Vector2(200f, 28f),
        };

        private int frame;

        public bool Verified { get; private set; }

        public long SteadyStateAllocatedBytes { get; private set; } = -1;

        protected override void Load()
        {
            slider.Current = external;
            Root.Add(slider);
        }

        protected override void Update()
        {
            frame++;

            if (frame == 2)
            {
                Assert.True(slider.CustomStateCalled);
                Assert.Null(slider.FocusIndicator);
                Assert.Equal(0.6f, slider.Track!.Alpha);
                Assert.Equal(0.9f, slider.Fill!.Alpha);
                Assert.Equal(0.95f, slider.Thumb!.Alpha);
            }
            else if (frame == 15)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                slider.UpdateSubTree();
                var after = GC.GetAllocatedBytesForCurrentThread();
                SteadyStateAllocatedBytes = after - before;
            }
            else if (frame == 18)
            {
                // Disposing slider unsubscribes from external bindable without breaking external listeners.
                var externalUpdates = 0;
                external.ValueChanged += _ => externalUpdates++;
                Root.Remove(slider, disposeImmediately: true);
                external.Value = 0.9f;
                Assert.Equal(1, externalUpdates);
                Verified = true;
            }
        }
    }
}
