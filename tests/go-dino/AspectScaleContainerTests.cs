using System.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Samples.GoDino.Graphics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.GoDino.Tests;

[CollectionDefinition("GoDinoHeadless", DisableParallelization = true)]
public sealed class GoDinoHeadlessCollectionDefinition
{
}

[Collection("GoDinoHeadless")]
public sealed class AspectScaleContainerTests
{
    [Theory]
    [InlineData(1280f, 720f, 1280f / 1920f)]
    [InlineData(1920f, 1080f, 1f)]
    [InlineData(2560f, 1440f, 2560f / 1920f)]
    [InlineData(1024f, 768f, 1024f / 1920f)]
    public void ScalesUniformlyAcross16By9AndLetterboxedResolutions(float width, float height, float expectedScale)
    {
        using var host = new HeadlessGameHost();
        using var game = new AspectTestGame(new Vector2(width, height));

        host.RunFrames(game, 3);

        Assert.InRange(game.ScaleContainer.CurrentScale, expectedScale - 0.001f, expectedScale + 0.001f);
    }

    private sealed class AspectTestGame : Game
    {
        private readonly Vector2 viewportSize;

        public AspectTestGame(Vector2 viewportSize)
        {
            this.viewportSize = viewportSize;
        }

        public AspectScaleContainer ScaleContainer { get; private set; } = null!;

        protected override void Load()
        {
            ScaleContainer = new AspectScaleContainer();

            var wrapper = new Container
            {
                Size = viewportSize,
                Child = ScaleContainer,
            };

            Root.Add(wrapper);
        }
    }
}
