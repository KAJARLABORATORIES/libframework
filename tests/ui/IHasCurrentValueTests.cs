using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI.Tests;

public sealed class IHasCurrentValueTests
{
    [Fact]
    public void ImplementingControlSupportsBidirectionalBindingAndCurrentReplacement()
    {
        var control = new TestValueControl(10);
        var model = new Bindable<int>(42);

        control.Current.BindTo(model);
        Assert.Equal(42, control.Current.Value);

        control.Current.Value = 99;
        Assert.Equal(99, model.Value);

        var replacement = new Bindable<int>(7);
        control.Current = replacement;
        Assert.Equal(7, control.Current.Value);
    }

    private sealed class TestValueControl : Drawable, IHasCurrentValue<int>
    {
        public TestValueControl(int initialValue)
        {
            Current = new Bindable<int>(initialValue);
        }

        public Bindable<int> Current { get; set; }
    }
}
