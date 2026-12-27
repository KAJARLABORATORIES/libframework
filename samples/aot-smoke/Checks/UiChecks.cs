using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.UI;
using kajarlabs.Framework.UI.Screens;

namespace kajarlabs.Framework.Samples.AotSmoke.Checks;

internal static class UiChecks
{
    public static void Run()
    {
        using var phase11Host = new HeadlessGameHost();
        using var phase11Game = new Phase11UiSmokeGame(phase11Host);
        phase11Host.RunFrames(phase11Game, 16);

        if (!phase11Game.Verified)
            throw new InvalidOperationException($"Phase 11 UI verification did not complete under NativeAOT (CompletedFrames={phase11Host.CompletedFrames}).");

        if (phase11Host.Renderer.LastFrameQuadCount < 1)
            throw new InvalidOperationException($"Phase 11 UI renderer produced {phase11Host.Renderer.LastFrameQuadCount} quads under NativeAOT.");

        Console.WriteLine("kajarlabs.Framework Phase 11 UI (ScreenStack, FillFlowContainer, Button, ScrollContainer, TextBox + IME) verified under NativeAOT.");
    }
}

internal sealed record Phase11SmokeToken(string Name);

internal sealed partial class Phase11MainSmokeScreen : Screen
{
    [Cached]
    private readonly Phase11SmokeToken token = new("phase11-aot");

    public bool Resumed { get; private set; }

    public override void OnResuming(ScreenTransitionEvent e)
        => Resumed = true;
}

internal sealed partial class Phase11ChildSmokeScreen : Screen
{
    private bool allowExit;

    [Resolved]
    public Phase11SmokeToken ResolvedToken { get; private set; } = null!;

    public override bool OnExiting(ScreenTransitionEvent e)
    {
        if (!allowExit)
        {
            allowExit = true;
            return true;
        }

        return false;
    }
}

internal sealed class Phase11TrackingTextBox : TextBox
{
    public bool SawNonNullTextInputArea { get; private set; }

    public bool SawClearedTextInputArea { get; private set; }

    protected override void UpdateTextInputArea(RectangleF? area, float cursorOffset)
    {
        if (area is not null)
            SawNonNullTextInputArea = true;
        else
            SawClearedTextInputArea = true;

        base.UpdateTextInputArea(area, cursorOffset);
    }
}

internal sealed class Phase11SmokeButton : Button
{
    public Drawable? InspectBackground => Background;

    public Drawable? InspectFocusIndicator => FocusIndicator;
}

internal sealed class Phase11SmokeScrollbar : Scrollbar
{
    public Phase11SmokeScrollbar(Direction direction)
        : base(direction)
    {
    }

    public Drawable? InspectTrack => Track;

    public Drawable? InspectThumb => Thumb;
}

internal sealed class Phase11SmokeScrollContainer : ScrollContainer
{
    public Phase11SmokeScrollbar? InspectScrollbar { get; private set; }

    protected override Scrollbar CreateScrollbar()
    {
        InspectScrollbar = new Phase11SmokeScrollbar(Direction);
        return InspectScrollbar;
    }
}

internal sealed class Phase11UiSmokeGame : Game
{
    private readonly HeadlessGameHost host;
    private readonly ScreenStack stack = new();
    private readonly Phase11MainSmokeScreen mainScreen = new();
    private readonly Phase11ChildSmokeScreen childScreen = new();
    private readonly FillFlowContainer flow = new()
    {
        Direction = FillDirection.Full,
        Width = 220f,
        AutoSizeAxes = Axes.Y,
        Spacing = new Vector2(10f, 8f),
    };

    private readonly Phase11SmokeScrollContainer scroll = new()
    {
        Position = new Vector2(10f, 10f),
        Size = new Vector2(240f, 90f),
    };

    private readonly Phase11SmokeButton topButton = new()
    {
        Size = new Vector2(200f, 36f),
        Text = "Top",
    };

    private readonly Phase11SmokeButton bottomButton = new()
    {
        Size = new Vector2(200f, 36f),
        Text = "Bottom",
    };

    private readonly Phase11TrackingTextBox textBox = new()
    {
        Position = new Vector2(10f, 120f),
        Size = new Vector2(220f, 36f),
    };

    private readonly SliderBar<float> floatSlider = new()
    {
        Position = new Vector2(10f, 168f),
        Size = new Vector2(200f, 28f),
        CurrentNumber = new BindableNumber<float>(0.5f)
        {
            MinValue = 0f,
            MaxValue = 1f,
            Precision = 0.1f,
        },
    };

    private readonly SliderBar<int> intSlider = new()
    {
        Position = new Vector2(10f, 202f),
        Size = new Vector2(200f, 28f),
        CurrentNumber = new BindableNumber<int>(20)
        {
            MinValue = 0,
            MaxValue = 100,
            Precision = 10,
        },
    };

    private readonly Checkbox smokeCheckbox = new()
    {
        Position = new Vector2(10f, 236f),
        LabelText = "AOT Check",
    };

    private readonly ToggleSwitch smokeToggle = new()
    {
        Position = new Vector2(140f, 236f),
        LabelText = "AOT Toggle",
    };

    private readonly BindableBool buttonEnabled = new(true);
    private readonly Bindable<string> boundText = new(string.Empty);
    private int topClicks;
    private int bottomClicks;
    private int frame;

    public Phase11UiSmokeGame(HeadlessGameHost host)
    {
        this.host = host;
        topButton.Action = () => topClicks++;
        topButton.Enabled.BindTo(buttonEnabled);
        bottomButton.Action = () => bottomClicks++;
        textBox.Current.BindTo(boundText);
    }

    public bool Verified { get; private set; }

    protected override void Load()
    {
        textBox.BorderUnfocusedColor = Color4.FromRgba(0x30363DFF);
        textBox.CornerRadius = 8f;
        textBox.BorderThickness = 2f;
        topButton.FocusBorderThickness = 2f;
        flow.AddRange([topButton, new Box { Size = new Vector2(200f, 80f) }, bottomButton]);
        scroll.Add(flow);
        mainScreen.AddRange([scroll, textBox, floatSlider, intSlider, smokeCheckbox, smokeToggle]);
        Root.Add(stack);
        stack.Push(mainScreen);
        host.InjectWindowFocus(true);
    }

    protected override void Update()
    {
        frame++;

        switch (frame)
        {
            case 2:
                if (topButton.InspectBackground is null
                    || topButton.InspectBackground.DrawSize != topButton.DrawSize
                    || topButton.InspectFocusIndicator is not Container focusBorder
                    || focusBorder.Children.Count != 0
                    || focusBorder.CornerRadius != topButton.CornerRadius
                    || scroll.InspectScrollbar is null
                    || scroll.InspectScrollbar.InspectTrack is not RoundedBox trackBox
                    || scroll.InspectScrollbar.InspectThumb is not RoundedBox
                    || trackBox.DrawSize != scroll.InspectScrollbar.DrawSize
                    || textBox.CornerRadius != new CornerRadius(8f)
                    || !textBox.BorderThickness.Equals(2f))
                {
                    throw new InvalidOperationException("Button, TextBox, or Scrollbar native rounded chrome check failed under NativeAOT.");
                }

                // Offscreen bottomButton click must be blocked by ScrollContainer Masking.
                host.InjectMouseMove(new Vector2(50f, 140f));
                host.InjectMouseDown(MouseButton.Left, new Vector2(50f, 140f));
                host.InjectMouseUp(MouseButton.Left, new Vector2(50f, 140f));
                break;

            case 3:
                if (bottomClicks != 0)
                    throw new InvalidOperationException("Masked offscreen button should not receive clicks.");

                // Click visible topButton -> activates and focuses.
                host.InjectMouseMove(new Vector2(50f, 25f));
                host.InjectMouseDown(MouseButton.Left, new Vector2(50f, 25f));
                host.InjectMouseUp(MouseButton.Left, new Vector2(50f, 25f));
                break;

            case 4:
                if (topClicks != 1)
                    throw new InvalidOperationException("Visible Button click failed under NativeAOT.");

                // Bindable gating disables topButton; wheel scroll + ScrollIntoView brings bottomButton in range.
                buttonEnabled.Value = false;
                if (topButton.TriggerClick())
                    throw new InvalidOperationException("Disabled Button should not trigger.");

                host.InjectMouseScroll(new Vector2(0f, -1f), new Vector2(50f, 50f));
                scroll.ScrollIntoView(bottomButton, animated: false);

                // Focus TextBox and test Unicode + Clipboard + IME composition -> commit.
                host.InjectMouseMove(new Vector2(40f, 138f));
                host.InjectMouseDown(MouseButton.Left, new Vector2(40f, 138f));
                host.InjectMouseUp(MouseButton.Left, new Vector2(40f, 138f));
                break;

            case 5:
                if (!textBox.HasFocus || !textBox.SawNonNullTextInputArea)
                    throw new InvalidOperationException("TextBox focus or SetTextInputArea failed under NativeAOT.");

                host.InjectTextInput("A\U0001F600");
                break;

            case 6:
                textBox.SelectAll();
                if (!textBox.Cut() || Clipboard.GetText() != "A\U0001F600" || !textBox.Paste() || boundText.Value != "A\U0001F600")
                    throw new InvalidOperationException("TextBox IClipboard Cut/Paste failed under NativeAOT.");

                host.InjectTextEditing("にほん", start: 0, length: 3);
                break;

            case 7:
                if (!textBox.HasImeComposition || boundText.Value != "A\U0001F600")
                    throw new InvalidOperationException("TextBox IME pre-edit state failed under NativeAOT.");

                host.InjectTextInput("日本");
                break;

            case 8:
                if (textBox.HasImeComposition || boundText.Value != "A\U0001F600日本")
                    throw new InvalidOperationException("TextBox IME commit failed under NativeAOT.");

                // Push child screen, verify DI, veto exit once, then exit cleanly.
                mainScreen.Push(childScreen);
                if (!ReferenceEquals(stack.CurrentScreen, childScreen)
                    || childScreen.ResolvedToken.Name != "phase11-aot"
                    || childScreen.Exit()
                    || !childScreen.Exit()
                    || !ReferenceEquals(stack.CurrentScreen, mainScreen)
                    || !mainScreen.Resumed
                    || !textBox.SawClearedTextInputArea)
                {
                    throw new InvalidOperationException("ScreenStack lifecycle/DI/veto check failed under NativeAOT.");
                }

                if (!SpinWait.SpinUntil(() => host.Renderer.LastFrameQuadCount >= 1, TimeSpan.FromSeconds(5)))
                    throw new InvalidOperationException("Phase 11 UI DrawThread failed to render quads under NativeAOT.");

                floatSlider.Value = 0.8f;
                intSlider.Value = 70;
                if (MathF.Abs(floatSlider.Value - 0.8f) > 0.01f
                    || intSlider.Value != 70
                    || !smokeCheckbox.Toggle()
                    || !smokeCheckbox.Value
                    || !smokeToggle.Toggle()
                    || !smokeToggle.Value)
                {
                    throw new InvalidOperationException("SliderBar, Checkbox, or ToggleSwitch verification failed under NativeAOT.");
                }

                Verified = true;
                break;
        }
    }
}
