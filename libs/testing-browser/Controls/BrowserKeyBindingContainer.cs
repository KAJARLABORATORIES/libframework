using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Testing.Browser.Controls;

/// <summary>
/// Root key-binding container mapping global browser shortcuts to <see cref="TestBrowserAction"/> commands.
/// </summary>
internal sealed class BrowserKeyBindingContainer : KeyBindingContainer<TestBrowserAction>, IKeyBindingHandler<TestBrowserAction>
{
    private static readonly InputKey primary_modifier = OperatingSystem.IsMacOS()
        ? InputKey.Super
        : InputKey.Control;

    private static readonly KeyBinding<TestBrowserAction>[] default_key_bindings =
    [
        new(new KeyCombination(primary_modifier, Key.F), TestBrowserAction.FocusSearch),
        new(new KeyCombination(primary_modifier, Key.Enter), TestBrowserAction.RunAll),
        new(new KeyCombination(Key.F10), TestBrowserAction.StepNext),
        new(new KeyCombination(Key.F5), TestBrowserAction.ResetScene),
        new(new KeyCombination(primary_modifier, Key.R), TestBrowserAction.ResetScene),
        new(new KeyCombination(primary_modifier, Key.Space), TestBrowserAction.ToggleClockPlayPause),
    ];

    private readonly TestBrowserGame browser;

    public BrowserKeyBindingContainer(TestBrowserGame browser)
    {
        this.browser = browser;
        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;
    }

    public override IEnumerable<KeyBinding<TestBrowserAction>> DefaultKeyBindings => default_key_bindings;

    public bool OnPressed(KeyBindingPressEvent<TestBrowserAction> e)
    {
        if (e.Repeat)
            return false;

        switch (e.Action)
        {
            case TestBrowserAction.FocusSearch:
                browser.FocusSearchBox();
                return true;

            case TestBrowserAction.RunAll:
                browser.RunAllSteps();
                return true;

            case TestBrowserAction.StepNext:
                browser.StepNext();
                return true;

            case TestBrowserAction.ResetScene:
                browser.ResetActiveScene();
                return true;

            case TestBrowserAction.ToggleClockPlayPause:
                browser.ToggleClockPaused();
                return true;

            default:
                return false;
        }
    }
}
