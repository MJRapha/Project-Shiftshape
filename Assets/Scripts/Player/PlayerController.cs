using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Base platforming: run, variable-height jump, coyote time, jump buffering.
    /// Everything "stolen" (wall jump, flight, ...) plugs in through AbilityController.
    /// </summary>
    //[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(PlayerInputReader), typeof(AbilityController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] float runSpeed = 8f;
        [SerializeField] float groundAccel = 90f;
        [SerializeField] float airAccel = 60f;
        [Tooltip("17 with Gravity Scale 4 reaches the GDD's max jump height of 3.5 units (simulated at the 0.02 s physics step).")]
        [SerializeField] float jumpVelocity = 17f;
        [SerializeField, Range(0.1f, 1f)] float jumpCutMultiplier = 0.5f;
        [SerializeField] float gravityScale = 4f;
        [SerializeField] float maxFallSpeed = 20f;

        [Header("Forgiveness")]
        [SerializeField] float coyoteTime = 0.1f;
        [SerializeField] float jumpBufferTime = 0.1f;

        [Header("Sensors")]
        [SerializeField] LayerMask groundMask;
        [Tooltip("Width of the ground sensor as a fraction of the collider width. Must be < 1 so walls are never mistaken for ground.")]
        [SerializeField, Range(0.3f, 0.95f)] float groundCheckWidth = 0.8f;
        [SerializeField] float groundCheckDepth = 0.08f;
        [Tooltip("How far past the collider edge the wall sensor reaches.")]
        [SerializeField] float wallCheckExtra = 0.08f;

        public PlayerContext Context { get; private set; }

        Rigidbody2D body;
        Collider2D col;
        PlayerInputReader input;
        AbilityController abilities;
        AbsorbInteractor absorb;   // optional
        PlayerHeal heal;           // optional

        float coyoteTimer;
        float jumpBufferTimer;
        bool isJumping;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            col = GetComponent<Collider2D>();
            input = GetComponent<PlayerInputReader>();
            abilities = GetComponent<AbilityController>();
            absorb = GetComponent<AbsorbInteractor>();
            heal = GetComponent<PlayerHeal>();

            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            // Zero friction, otherwise the player sticks to walls instead of sliding down them
            col.sharedMaterial = new PhysicsMaterial2D("PlayerNoFriction") { friction = 0f, bounciness = 0f };

            Context = new PlayerContext { Body = body, Input = input, Abilities = abilities, Health = GetComponent<PlayerHealth>() };
            abilities.Init(Context);

            // Shift Forms (GDD): needs no setup in the scene
            if (GetComponent<ShiftFormController>() == null) gameObject.AddComponent<ShiftFormController>();
            // Shards (money): no setup in the scene either
            if (GetComponent<PlayerWallet>() == null) gameObject.AddComponent<PlayerWallet>();
            // The Shifter's pixel-art frames (Resources/Characters/Shifter)
            if (GetComponent<PlayerSpriteAnimator>() == null) gameObject.AddComponent<PlayerSpriteAnimator>();
        }

        bool wasGrounded = true;
        float fallSpeed;   // fastest downward speed since leaving the ground, for the landing sound

        void FixedUpdate()
        {
            Sense();
            if (Context.IsGrounded && !wasGrounded && fallSpeed > 6f)
            {
                Sfx.Play("land", Mathf.Clamp01(fallSpeed / 20f) + 0.3f);
                Fx.DustPuff(Feet, Mathf.Clamp(fallSpeed / 12f, 0.6f, 2f));
            }
            wasGrounded = Context.IsGrounded;
            fallSpeed = Context.IsGrounded ? 0f : Mathf.Max(fallSpeed, -Context.Velocity.y);
            TickTimers();

            // Reset tunables, then let abilities adjust them (wall slide, glide, ...)
            Context.GravityScale = gravityScale;
            Context.MaxFallSpeed = maxFallSpeed;
            Context.JumpMultiplier = 1f;
            abilities.Tick(Context);

            HandleJump();
            HandleHorizontal();
            ApplyGravityAndFallLimit();
        }

        // ---------------------------------------------------------------- sensing

        void Sense()
        {
            Bounds b = col.bounds;

            // Ground: a box under the feet, NARROWER than the collider so a wall beside us never counts as ground
            Vector2 groundCenter = new Vector2(b.center.x, b.min.y - groundCheckDepth * 0.25f);
            Vector2 groundSize = new Vector2(b.size.x * groundCheckWidth, groundCheckDepth);
            Context.IsGrounded = Physics2D.OverlapBox(groundCenter, groundSize, 0f, groundMask);

            // Walls: thin boxes cast sideways from the collider's centre, covering most of its height
            Vector2 castSize = new Vector2(0.02f, b.size.y * 0.8f);
            float dist = b.extents.x + wallCheckExtra;
            bool wallRight = Physics2D.BoxCast(b.center, castSize, 0f, Vector2.right, dist, groundMask);
            bool wallLeft = Physics2D.BoxCast(b.center, castSize, 0f, Vector2.left, dist, groundMask);

            Context.TouchingWall = wallRight || wallLeft;
            Context.WallDirection = wallRight ? 1 : (wallLeft ? -1 : 0);
        }

        void TickTimers()
        {
            if (Context.IsGrounded)
            {
                coyoteTimer = coyoteTime;
                isJumping = false;
                Context.AirJumpsUsed = 0;
            }
            else
            {
                coyoteTimer -= Time.fixedDeltaTime;
            }

            jumpBufferTimer -= Time.fixedDeltaTime;
            if (input.ConsumeJump()) jumpBufferTimer = jumpBufferTime;

            if (Context.ControlLockTimer > 0f) Context.ControlLockTimer -= Time.fixedDeltaTime;
        }

        // ---------------------------------------------------------------- movement

        void HandleJump()
        {
            if (jumpBufferTimer > 0f)
            {
                if (coyoteTimer > 0f)
                {
                    var v = Context.Velocity;
                    v.y = jumpVelocity * Context.JumpMultiplier;
                    Context.Velocity = v;

                    isJumping = true;
                    coyoteTimer = 0f;
                    jumpBufferTimer = 0f;
                    Sfx.Play("jump");
                    Fx.DustPuff(Feet, 0.8f);
                }
                else if (abilities.TryHandleJump(Context))
                {
                    // A stolen ability (wall jump, flap...) consumed the press
                    isJumping = false;
                    jumpBufferTimer = 0f;
                    // Face where it sends us (a wall jump goes away from the wall the player was facing)
                    if (Mathf.Abs(Context.Velocity.x) > 1f) SetFacing(Context.Velocity.x > 0f ? 1 : -1);
                }
            }

            // Variable jump height: release the button early to cut the jump short
            if (isJumping && !input.JumpHeld && Context.Velocity.y > 0f)
            {
                var v = Context.Velocity;
                v.y *= jumpCutMultiplier;
                Context.Velocity = v;
                isJumping = false;
            }
            if (Context.Velocity.y <= 0f) isJumping = false;
        }

        void HandleHorizontal()
        {
            if (Context.ControlLockTimer > 0f) return;

            // Standing still while absorbing or healing (both are "hold a button" moments)
            bool busy = (absorb != null && absorb.IsAbsorbing) || (heal != null && heal.IsHealing);
            float move = busy ? 0f : input.Move;

            float target = move * runSpeed;
            float accel = Context.IsGrounded ? groundAccel : airAccel;

            var v = Context.Velocity;
            v.x = Mathf.MoveTowards(v.x, target, accel * Time.fixedDeltaTime);
            Context.Velocity = v;

            if (Mathf.Abs(move) > 0.01f) SetFacing(move > 0f ? 1 : -1);
        }

        void ApplyGravityAndFallLimit()
        {
            body.gravityScale = Context.GravityScale;

            var v = Context.Velocity;
            if (v.y < -Context.MaxFallSpeed)
            {
                v.y = -Context.MaxFallSpeed;
                Context.Velocity = v;
            }
        }

        /// <summary>The middle of the player's feet (for dust).</summary>
        public Vector2 Feet => col != null ? new Vector2(col.bounds.center.x, col.bounds.min.y) : (Vector2)transform.position;

        public void SetFacing(int dir)
        {
            if (dir == 0 || dir == Context.Facing) return;
            Context.Facing = dir;
            var s = transform.localScale;
            s.x = Mathf.Abs(s.x) * dir;
            transform.localScale = s;
        }

        void OnDrawGizmosSelected()
        {
            var c = col != null ? col : GetComponent<Collider2D>();
            if (c == null) return;

            Bounds b = c.bounds;
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(new Vector3(b.center.x, b.min.y - groundCheckDepth * 0.25f, 0f),
                                new Vector3(b.size.x * groundCheckWidth, groundCheckDepth, 0f));
            Gizmos.color = Color.cyan;
            float dist = b.extents.x + wallCheckExtra;
            Gizmos.DrawLine(b.center, b.center + Vector3.right * dist);
            Gizmos.DrawLine(b.center, b.center + Vector3.left * dist);
        }
    }
}