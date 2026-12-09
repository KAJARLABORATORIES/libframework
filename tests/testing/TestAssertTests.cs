namespace kajarlabs.Framework.Testing.Tests;

public sealed class TestAssertTests
{
    [Fact]
    public void TrueAndFalsePassAndFailWithTestAssertionException()
    {
        TestAssert.True(true);
        TestAssert.False(false);

        var trueFailure = Assert.Throws<TestAssertionException>(static () => TestAssert.True(false, "must be true"));
        Assert.Equal("must be true", trueFailure.Message);

        var falseFailure = Assert.Throws<TestAssertionException>(static () => TestAssert.False(true, "must be false"));
        Assert.Equal("must be false", falseFailure.Message);
    }

    [Fact]
    public void EqualAndNotEqualCompareValuesWithoutCouplingToXunit()
    {
        TestAssert.Equal(42, 42);
        TestAssert.NotEqual("alpha", "beta");

        Assert.Throws<TestAssertionException>(static () => TestAssert.Equal(10, 20));
        Assert.Throws<TestAssertionException>(static () => TestAssert.NotEqual(5, 5));
    }

    [Fact]
    public void NullNotNullSameAndNotSameBehaveAsExpected()
    {
        var first = new object();
        var second = new object();

        TestAssert.Null(null);
        TestAssert.NotNull(first);
        TestAssert.Same(first, first);
        TestAssert.NotSame(first, second);

        Assert.Throws<TestAssertionException>(() => TestAssert.Null(first));
        Assert.Throws<TestAssertionException>(static () => TestAssert.NotNull(null));
        Assert.Throws<TestAssertionException>(() => TestAssert.Same(first, second));
        Assert.Throws<TestAssertionException>(() => TestAssert.NotSame(first, first));
    }

    [Fact]
    public void ThrowsCapturesExpectedExceptionAndRejectsMissingOrDifferentTypes()
    {
        var captured = TestAssert.Throws<InvalidOperationException>(static () => throw new InvalidOperationException("boom"));
        Assert.Equal("boom", captured.Message);

        Assert.Throws<TestAssertionException>(static () => TestAssert.Throws<InvalidOperationException>(static () => { }));

        var wrongType = Assert.Throws<TestAssertionException>(
            static () => TestAssert.Throws<InvalidOperationException>(static () => throw new ArgumentException("wrong")));
        Assert.IsType<ArgumentException>(wrongType.InnerException);

        Assert.Throws<TestAssertionException>(static () => TestAssert.Fail("explicit fail"));
    }
}
