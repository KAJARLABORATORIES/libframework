using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using kajarlabs.Framework.Audio;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Graphics.Rendering.Vertices;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.IO;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Threading;
using kajarlabs.Framework.Timing;
using Microsoft.Extensions.Logging;
using SDL3;

namespace kajarlabs.Framework.Samples.AotSmoke.Checks;

internal static class CoreSubsystemsChecks
{
    public static int Run()
    {
        SDL.SetHint("SDL_VIDEO_DRIVER", "dummy");

        if (!SDL.Init(SDL.InitFlags.Video))
        {
            Console.Error.WriteLine($"SDL_Init failed: {SDL.GetError()}");
            return 1;
        }

        try
        {
            var version = SDL.GetVersion();
            Console.WriteLine($"SDL {version / 1_000_000}.{version / 1_000 % 1_000}.{version % 1_000} initialized under NativeAOT.");

            var tempRoot = Path.Combine(Path.GetTempPath(), $"kajarlabs-aot-smoke-{Guid.NewGuid():N}");

            try
            {
                var storage = new FileSystemStorage(tempRoot);
                var probeFile = "probe.txt";
                var payload = "aot-smoke";

                using (var writeStream = storage.GetStream(probeFile, FileAccess.Write, FileMode.Create))
                {
                    var bytes = Encoding.UTF8.GetBytes(payload);
                    writeStream.Write(bytes, 0, bytes.Length);
                }

                if (!storage.Exists(probeFile))
                    throw new InvalidOperationException("FileSystemStorage failed to persist smoke probe file.");

                using (var reader = new StreamReader(storage.GetStream(probeFile, FileAccess.Read, FileMode.Open), Encoding.UTF8))
                {
                    if (!string.Equals(reader.ReadToEnd(), payload, StringComparison.Ordinal))
                        throw new InvalidOperationException("FileSystemStorage returned unexpected file content.");
                }

                storage.Delete(probeFile);
            }
            finally
            {
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, recursive: true);
            }

            var stopwatch = new StopwatchClock(start: true);
            var framedClock = new FramedClock(stopwatch);
            framedClock.ProcessFrame();

            var localScheduler = new Scheduler(framedClock);
            var localExecuted = false;
            localScheduler.Add(() => localExecuted = true);
            localScheduler.Update();

            if (!localExecuted)
                throw new InvalidOperationException("Scheduler failed to execute scheduled task.");

            using var runner = new GameThreadRunner();
            using var threadExecuted = new ManualResetEventSlim(false);
            runner.Start();
            runner.Update.Scheduler.Add(() => threadExecuted.Set());

            if (!threadExecuted.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("GameThreadRunner.Update failed to execute scheduled task within timeout.");

            runner.Stop();

            Console.WriteLine("kajarlabs.Framework subsystems verified under NativeAOT.");
        }
        finally
        {
            SDL.Quit();
        }

        var hostTempRoot = Path.Combine(Path.GetTempPath(), $"kajarlabs-aot-host-{Guid.NewGuid():N}");

        try
        {
            using var host = new DummySmokeHost(new HostOptions
            {
                Organization = "kajarlabs",
                Application = "AotSmoke",
                UserDataPath = hostTempRoot,
                EnableConsoleLogging = false,
                EnableFileLogging = true,
            });

            var game = new SmokeGame();
            host.Run(game);

            if (!game.Loaded || !game.SawWindow || !game.SawRenderer || !game.SawAudio)
                throw new InvalidOperationException("GameHost failed to initialize Game, Window, Renderer, and Audio under NativeAOT.");
        }
        finally
        {
            if (Directory.Exists(hostTempRoot))
                Directory.Delete(hostTempRoot, recursive: true);
        }

        using (var headlessHost = new HeadlessGameHost())
        {
            var headlessGame = new HeadlessSmokeGame();
            headlessHost.InjectWindowFocus(true);
            headlessHost.InjectMouseMove(new Vector2(20f, 30f), new Vector2(5f, 5f));
            headlessHost.InjectMouseDown(MouseButton.Left, new Vector2(20f, 30f));
            headlessHost.InjectMouseUp(MouseButton.Left, new Vector2(20f, 30f));
            headlessHost.InjectMouseScroll(new Vector2(0f, 1f), new Vector2(20f, 30f));
            headlessHost.InjectKeyDown(Key.A, KeyModifiers.Shift);
            headlessHost.InjectTextInput("A");
            headlessHost.InjectKeyUp(Key.A, KeyModifiers.Shift);
            headlessHost.InjectWindowMouseLeave();
            headlessHost.InjectWindowFocus(false);
            headlessHost.RunFrames(headlessGame, 3);

            if (headlessGame.Updates != 3 || headlessHost.Window is not null || headlessGame.Draws == 0 || headlessHost.Renderer.Viewport.Width <= 0)
                throw new InvalidOperationException("HeadlessGameHost failed bounded execution or renderer verification under NativeAOT.");

            using var smokeTex = headlessHost.Renderer.CreateTexture(2, 2);
            smokeTex.SetData(new byte[2 * 2 * 4]);
            var white = headlessHost.Renderer.WhitePixel;

            if (white.Width != 1 || white.Height != 1 || TextureSamplerParameters.LINEAR_CLAMP.Filtering != TextureFilteringMode.Linear)
                throw new InvalidOperationException("Texture or sampler API check failed under NativeAOT.");

            if (headlessHost.Renderer.LastFrameDrawCallCount < 2 || headlessHost.Renderer.LastFrameQuadCount < 5)
                throw new InvalidOperationException("Renderer quad batch telemetry check failed under NativeAOT.");
        }

        var viewport = new Viewport(new RectangleI(0, 0, 1280, 720));
        var projection = GraphicsMath.CreateOrthographicProjection(viewport);
        var vertex = new TexturedVertex2D(Vector2.Zero, Vector2.One, Color4.WHITE.WithAlpha(0.5f));
        var clip = Vector4.Transform(new Vector4(vertex.Position, 0f, 1f), projection);
        var msdfSmokeParams = new MsdfRenderParameters(4f, 512, 256);

        if (MathF.Abs(clip.X - (-1f)) > 0.0001f
            || MathF.Abs(clip.Y - 1f) > 0.0001f
            || !BlendingParameters.ALPHA.IsEnabled
            || RuntimeHelpers.IsReferenceOrContainsReferences<MsdfRenderParameters>()
            || msdfSmokeParams.UnitRange != new Vector2(4f / 512f, 4f / 256f))
        {
            throw new InvalidOperationException("Graphics primitives failed projection or MSDF parameter check under NativeAOT.");
        }

        var quadTransform = Matrix3x2Extensions.CreateLocalTransform(new Vector2(10f, 20f), Vector2.One, Vector2.Zero, 90f, Vector2.Zero);
        var transformedQuad = new Quad(0f, 0f, 20f, 10f).Transformed(quadTransform);
        var insetRect = MarginPadding.All(2f).Deflate(transformedQuad.AABB);

        if (!transformedQuad.Contains(5f, 25f)
            || !quadTransform.TryInvert(out _)
            || insetRect.Width <= 0f
            || Anchor.Centre.GetRelativeOffset() != new Vector2(0.5f, 0.5f)
            || !Axes.Both.HasFlag(Axes.X))
        {
            throw new InvalidOperationException("Scene geometry primitives check failed under NativeAOT.");
        }

        using (var smokeDrawable = new Drawable
        {
            Position = new Vector2(50f, 40f),
            Size = new Vector2(80f, 30f),
            Origin = Anchor.Centre,
            Rotation = 45f,
            Color = Color4.CYAN,
            Alpha = 0.5f,
        })
        {
            smokeDrawable.Clock = new FramedClock(new StopwatchClock(start: true));
            var scheduledCallbackRan = false;
            smokeDrawable.Schedule(() => scheduledCallbackRan = true);
            var screenCenter = smokeDrawable.ToScreenSpace(new Vector2(40f, 15f));

            if (smokeDrawable.LoadState != LoadState.NotLoaded
                || !smokeDrawable.Contains(screenCenter)
                || !smokeDrawable.UpdateSubTree()
                || !scheduledCallbackRan
                || smokeDrawable.DrawColorInfo.Color.TopLeft.A <= 0f)
            {
                throw new InvalidOperationException("Drawable scene base check failed under NativeAOT.");
            }
        }

        using (var sceneHost = new HeadlessGameHost())
        {
            using var sceneGame = new SceneBoxSpriteSmokeGame();
            sceneHost.RunFrames(sceneGame, 8);

            if (sceneGame.SpriteDrawSize != new Vector2(16f, 8f)
                || sceneGame.ResizedChildDrawSize != new Vector2(470f, 260f)
                || sceneGame.AutoSizedClusterDrawSize != new Vector2(84f, 44f)
                || sceneHost.Renderer.LastFrameDrawCallCount < 2
                || sceneHost.Renderer.LastFrameQuadCount != 4)
            {
                throw new InvalidOperationException("Nested Container, Box, and Sprite scene check failed under NativeAOT.");
            }
        }

        using (var roundedHost = new HeadlessGameHost())
        {
            using var roundedGame = new RoundedMaskingSmokeGame();
            roundedHost.RunFrames(roundedGame, 4);

            var pillClamped = new CornerRadius(float.MaxValue).ClampTo(new Vector2(120f, 40f));

            if (MathF.Abs(pillClamped.TopLeft - 20f) > 0.01f
                || RuntimeHelpers.IsReferenceOrContainsReferences<CornerRadius>()
                || RuntimeHelpers.IsReferenceOrContainsReferences<MaskingParameters>()
                || RuntimeHelpers.IsReferenceOrContainsReferences<RoundedRectParameters>()
                || RuntimeHelpers.IsReferenceOrContainsReferences<EdgeEffectParameters>()
                || roundedGame.OutsideCornerAccepted
                || !roundedGame.InsideCenterAccepted
                || roundedHost.Renderer.LastFrameQuadCount < 4)
            {
                throw new InvalidOperationException("CornerRadius, SDF masking, RoundedBox, and EdgeEffect check failed under NativeAOT.");
            }
        }

        return 0;
    }
}

internal sealed class DummySmokeHost(HostOptions options) : GameHost(options)
{
    protected override void ConfigureSdlVideo() => SDL.SetHint("SDL_VIDEO_DRIVER", "dummy");
}

internal sealed class SmokeGame : Game
{
    public bool Loaded { get; private set; }
    public bool SawWindow { get; private set; }
    public bool SawRenderer { get; private set; }
    public bool SawAudio { get; private set; }
    private bool pushedWatchEvents;

    protected override void Load()
    {
        Loaded = true;
        SawWindow = Window?.IsCreated == true;
        SawRenderer = Renderer is IRenderer && Renderer.Viewport.Width > 0;
        Window?.SetTextInputArea(new RectangleF(10f, 20f, 120f, 32f), 8f);
        Window?.SetTextInputArea(null);

        // Keep smoke execution silent on machines with active speakers while still exercising
        // MiniaudioBackend initialization (or NullAudioBackend fallback on headless CI).
        Audio.Mixer.Master.Volume.Value = 0.0;

        if (Audio.IsInitialized && Audio.DeviceSampleRate > 0 && Audio.DeviceChannels > 0)
        {
            using var probeBus = Audio.Mixer.CreateBus("AotProbe", Audio.Mixer.Tracks);
            using var pcmSource = new SmokePcmAudioSource();
            using var pcmTrack = Audio.CreateTrack(pcmSource, "aot-probe", probeBus, leaveOpen: true);
            var clock = new AudioClock(pcmTrack);
            clock.Start();
            clock.ProcessFrame();
            _ = clock.Seek(25.0);
            clock.Stop();
            SawAudio = pcmTrack.IsLoaded;
        }
    }

    protected override void Update()
    {
        if (!pushedWatchEvents)
        {
            pushedWatchEvents = true;

            var resizeEvent = new SDL.Event
            {
                Type = (uint)SDL.EventType.WindowPixelSizeChanged,
                Window = new SDL.WindowEvent
                {
                    Type = SDL.EventType.WindowPixelSizeChanged,
                    WindowID = 1,
                    Data1 = 800,
                    Data2 = 600,
                },
            };
            SDL.PushEvent(ref resizeEvent);

            var exposeEvent = new SDL.Event
            {
                Type = (uint)SDL.EventType.WindowExposed,
                Window = new SDL.WindowEvent
                {
                    Type = SDL.EventType.WindowExposed,
                    WindowID = 1,
                    Data1 = 1,
                },
            };
            SDL.PushEvent(ref exposeEvent);
            return;
        }

        Exit();
    }
}

internal sealed class HeadlessSmokeGame : Game
{
    private readonly ManualResetEventSlim drawObserved = new(false);
    private int draws;

    public int Updates { get; private set; }
    public int Draws => Volatile.Read(ref draws);

    protected override void Update()
    {
        Updates++;

        if (Updates >= 3 && !drawObserved.Wait(TimeSpan.FromSeconds(5)))
            throw new TimeoutException("DrawThread did not execute within timeout.");
    }

    protected override void Draw()
    {
        Interlocked.Increment(ref draws);
        Renderer.Clear(Color4.BLUE);
        Renderer.SetBlending(BlendingParameters.ALPHA);
        Renderer.SetSampler(TextureSamplerParameters.LINEAR_CLAMP);
        Renderer.SetScissor(new RectangleI(0, 0, 100, 100));
        Renderer.SetProjection(GraphicsMath.CreateOrthographicProjection(Renderer.Viewport));
        Renderer.DrawQuad(Renderer.WhitePixel, new RectangleF(10f, 10f, 32f, 32f), Color4.WHITE);
        Renderer.DrawQuad(Renderer.WhitePixel, new RectangleF(50f, 10f, 16f, 16f), new RectangleF(0f, 0f, 0.5f, 0.5f), Color4.RED);
        Renderer.DrawQuad(Renderer.WhitePixel, new Quad(70f, 10f, 16f, 16f) * Matrix3x2.CreateRotation(0.25f), Color4.GREEN);
        var msdfParams = new MsdfRenderParameters(4f, 256, 256);
        Renderer.DrawMsdfQuad(Renderer.WhitePixel, new RectangleF(10f, 50f, 20f, 20f), new RectangleF(0f, 0f, 0.25f, 0.25f), Color4.WHITE, in msdfParams);
        Renderer.DrawMsdfQuad(Renderer.WhitePixel, new Quad(34f, 50f, 20f, 20f), new RectangleF(0.25f, 0f, 0.25f, 0.25f), Color4.YELLOW, in msdfParams);
        Renderer.SetScissor(null);
        Renderer.SetProjection(null);
        drawObserved.Set();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            drawObserved.Dispose();

        base.Dispose(disposing);
    }
}

internal sealed class SceneBoxSpriteSmokeGame : Game
{
    private ITexture? spriteTexture;
    private Container? maskedContainer;
    private Container? relativeBoxHost;
    private Container<Box>? autoSizedGroup;
    private int updates;
    private int drawPostResize;

    public Vector2 SpriteDrawSize { get; private set; }

    public Vector2 ResizedChildDrawSize => relativeBoxHost?.DrawSize ?? Vector2.Zero;

    public Vector2 AutoSizedClusterDrawSize => autoSizedGroup?.DrawSize ?? Vector2.Zero;

    protected override void Load()
    {
        spriteTexture = Renderer.CreateTexture(16, 8);
        spriteTexture.SetData(new byte[16 * 8 * 4]);

        maskedContainer = new Container
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            RelativeSizeAxes = Axes.Both,
            Size = new Vector2(0.5f, 0.5f),
            Padding = MarginPadding.All(10f),
            Masking = true,
            Rotation = 15f,
        };

        relativeBoxHost = new Container
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            RelativeSizeAxes = Axes.Both,
            RelativePositionAxes = Axes.X,
            Size = new Vector2(0.5f, 0.5f),
            Scale = new Vector2(1.1f, 1.1f),
        };

        var box = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.RED,
            Depth = 1f,
        };

        var sprite = new Sprite
        {
            Texture = spriteTexture,
            Position = new Vector2(50f, 10f),
            TextureCoords = new RectangleF(0f, 0f, 0.5f, 0.5f),
            Sampler = TextureSamplerParameters.LINEAR_CLAMP,
            Depth = -1f,
        };

        SpriteDrawSize = sprite.DrawSize;
        relativeBoxHost.AddRange([box, sprite]);
        maskedContainer.Add(relativeBoxHost);

        autoSizedGroup = new Container<Box>
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            AutoSizeAxes = Axes.Both,
            Padding = MarginPadding.All(10f),
        };

        autoSizedGroup.AddRange([
            new Box
            {
                Size = new Vector2(30f, 20f),
                Margin = MarginPadding.All(2f),
                Color = Color4.GREEN,
            },
            new Box
            {
                Position = new Vector2(34f, 0f),
                Size = new Vector2(30f, 24f),
                Color = Color4.CYAN,
            },
        ]);

        Root.AddRange([maskedContainer, autoSizedGroup]);
    }

    protected override void Update()
    {
        updates++;

        if (updates == 3)
            maskedContainer?.Size = new Vector2(0.75f, 0.75f);

        if (updates >= 5 && !SpinWait.SpinUntil(() => Volatile.Read(ref drawPostResize) >= 2, TimeSpan.FromSeconds(5)))
            throw new TimeoutException("DrawThread did not render nested Container/Box/Sprite smoke scene within timeout.");
    }

    protected override void Draw()
    {
        if (Volatile.Read(ref updates) >= 4)
            Interlocked.Increment(ref drawPostResize);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            spriteTexture?.Dispose();

        base.Dispose(disposing);
    }
}

internal sealed class RoundedMaskingSmokeGame : Game
{
    private readonly ManualResetEventSlim drawObserved = new(false);
    private Container? roundedContainer;
    private int updates;

    public bool OutsideCornerAccepted { get; private set; } = true;
    public bool InsideCenterAccepted { get; private set; }

    protected override void Load()
    {
        roundedContainer = new Container
        {
            Size = new Vector2(120f, 40f),
            Masking = true,
            CornerRadius = new CornerRadius(20f, 10f, 0f, 10f),
            BorderThickness = 2f,
            BorderColor = ColorInfo.HorizontalGradient(Color4.CYAN, Color4.MAGENTA),
            MaskingSmoothness = 1f,
            EdgeEffect = new EdgeEffectParameters
            {
                Type = EdgeEffectType.Shadow,
                Color = Color4.BLACK.WithAlpha(0.5f),
                Radius = 12f,
                Offset = new Vector2(0f, 4f),
                Hollow = true,
            },
            Child = new RoundedBox
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                CornerRadius = float.MaxValue,
                Color = Color4.BLUE,
                BorderThickness = 1f,
                BorderColor = Color4.WHITE,
            },
        };

        var glowContainer = new Container
        {
            Position = new Vector2(140f, 0f),
            Size = new Vector2(80f, 40f),
            CornerRadius = 10f,
            EdgeEffect = new EdgeEffectParameters
            {
                Type = EdgeEffectType.Glow,
                Color = Color4.CYAN.WithAlpha(0.6f),
                Radius = 16f,
            },
        };

        Root.AddRange([roundedContainer, glowContainer]);
    }

    protected override void Update()
    {
        updates++;

        if (roundedContainer is not null)
        {
            OutsideCornerAccepted = roundedContainer.ReceivePositionalInputAt(roundedContainer.ToScreenSpace(new Vector2(1f, 1f)));
            InsideCenterAccepted = roundedContainer.ReceivePositionalInputAt(roundedContainer.ToScreenSpace(new Vector2(60f, 20f)));
        }

        if (updates >= 3 && !drawObserved.Wait(TimeSpan.FromSeconds(5)))
            throw new TimeoutException("DrawThread did not render rounded masking smoke scene within timeout.");
    }

    protected override void Draw()
    {
        if (Volatile.Read(ref updates) >= 2)
            drawObserved.Set();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            drawObserved.Dispose();

        base.Dispose(disposing);
    }
}
