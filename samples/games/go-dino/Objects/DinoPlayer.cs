using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Samples.GoDino.Graphics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.GoDino.Objects;

/// <summary>
/// The player-controlled T-Rex handling variable-height jumps, fast-fall, ducking,
/// sprite-sheet frame animation, and forgiving AABB collision bounds.
/// </summary>
internal sealed partial class DinoPlayer : Container
{
    public const float SPRITE_WIDTH = 160f;
    public const float SPRITE_HEIGHT = 120f;
    public const float DEFAULT_X = 180f;
    public const float GROUND_TOP_Y = ScrollingGround.HORIZON_Y - 105f;

    private const float jump_velocity = -1140f;
    private const float gravity = 3200f;
    private const float fast_fall_gravity = 6800f;
    private const float early_release_velocity_cap = -420f;
    private const float base_anim_interval = 0.095f;

    private static readonly RectangleF[] frame_uvs =
    [
        new(0f / 6f, 0f, 1f / 6f, 1f), // 0: Idle
        new(1f / 6f, 0f, 1f / 6f, 1f), // 1: Run1
        new(2f / 6f, 0f, 1f / 6f, 1f), // 2: Run2
        new(3f / 6f, 0f, 1f / 6f, 1f), // 3: Duck1
        new(4f / 6f, 0f, 1f / 6f, 1f), // 4: Duck2
        new(5f / 6f, 0f, 1f / 6f, 1f), // 5: Crash
    ];

    [Resolved]
    private TextureCache textures { get; set; } = null!;

    private Sprite sprite = null!;
    private float velocityY;
    private float animTimer;
    private int animStep;
    private bool duckHeld;
    private bool jumpHeld;

    public DinoPlayer()
    {
        Position = new Vector2(DEFAULT_X, GROUND_TOP_Y);
        Size = new Vector2(SPRITE_WIDTH, SPRITE_HEIGHT);
    }

    public DinoState State { get; private set; } = DinoState.Idle;

    public bool IsGrounded => Y >= GROUND_TOP_Y - 0.01f;

    public float VerticalVelocity => velocityY;

    public RectangleF Hitbox
    {
        get
        {
            if (State == DinoState.Ducking)
                return new RectangleF(X + 24f, Y + 46f, 110f, 54f);

            return new RectangleF(X + 36f, Y + 16f, 76f, 84f);
        }
    }

    protected override void Load()
    {
        base.Load();

        sprite = new Sprite
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Texture = textures.Get("dino-sheet"),
            TextureCoords = frame_uvs[0],
            Sampler = TextureSamplerParameters.NEAREST_CLAMP,
            Color = Color4.FromRgba(0x2D333BFF),
        };

        Add(sprite);
    }

    public void SetNightMode(bool night)
    {
        if (sprite is not null)
            sprite.Color = night ? Color4.FromRgba(0xE6EDF3FF) : Color4.FromRgba(0x2D333BFF);
    }

    public void StartRunning()
    {
        if (State == DinoState.Idle)
            State = DinoState.Running;

        updateSpriteFrame();
    }

    public bool TryJump()
    {
        if (State == DinoState.Crashed)
            return false;

        jumpHeld = true;

        if (!IsGrounded)
            return false;

        velocityY = jump_velocity;
        State = DinoState.Jumping;
        updateSpriteFrame();
        return true;
    }

    public void ReleaseJump()
    {
        jumpHeld = false;

        if (State == DinoState.Jumping && velocityY < early_release_velocity_cap)
            velocityY = early_release_velocity_cap;
    }

    public void SetDucking(bool ducking)
    {
        duckHeld = ducking;

        if (State == DinoState.Crashed || State == DinoState.Idle)
            return;

        if (IsGrounded)
        {
            State = ducking ? DinoState.Ducking : DinoState.Running;
            updateSpriteFrame();
        }
    }

    public void Crash()
    {
        State = DinoState.Crashed;
        jumpHeld = false;
        duckHeld = false;
        updateSpriteFrame();
    }

    public void Reset(bool startRunning = false)
    {
        Y = GROUND_TOP_Y;
        velocityY = 0f;
        animTimer = 0f;
        animStep = 0;
        duckHeld = false;
        jumpHeld = false;
        State = startRunning ? DinoState.Running : DinoState.Idle;
        updateSpriteFrame();
    }

    public void Step(float deltaSeconds, float speedScale)
    {
        if (State is DinoState.Idle or DinoState.Crashed)
            return;

        if (!IsGrounded || velocityY < 0f)
        {
            var activeGravity = duckHeld ? fast_fall_gravity : gravity;
            velocityY += activeGravity * deltaSeconds;
            Y += velocityY * deltaSeconds;

            if (Y >= GROUND_TOP_Y)
            {
                Y = GROUND_TOP_Y;
                velocityY = 0f;
                State = duckHeld ? DinoState.Ducking : DinoState.Running;
            }
            else
            {
                State = DinoState.Jumping;
            }
        }
        else
        {
            State = duckHeld ? DinoState.Ducking : DinoState.Running;
        }

        if (State is DinoState.Running or DinoState.Ducking)
        {
            var interval = base_anim_interval / MathF.Max(1f, speedScale * 0.85f);
            animTimer += deltaSeconds;
            if (animTimer >= interval)
            {
                animTimer -= interval;
                animStep ^= 1;
            }
        }

        updateSpriteFrame();
    }

    private void updateSpriteFrame()
    {
        if (sprite is null)
            return;

        var frameIndex = State switch
        {
            DinoState.Idle => 0,
            DinoState.Jumping => 0,
            DinoState.Running => animStep == 0 ? 1 : 2,
            DinoState.Ducking => animStep == 0 ? 3 : 4,
            DinoState.Crashed => 5,
            _ => 0,
        };

        sprite.TextureCoords = frame_uvs[frameIndex];
    }
}
