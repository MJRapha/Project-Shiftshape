using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Grasshopper, the donor of Wall Jump. It shows the player the move before they can steal it (GDD pillar 2):
    ///  - Patrol: walks, turns at walls and ledges.
    ///  - Windup: stops and flashes green (telegraph) before every leap.
    ///  - Airborne: leaps at a nearby wall, or hops straight at the player when no wall is in reach.
    ///  - WallCling: sticks to the wall and slides down slowly, like the player's wall slide.
    ///    Then it kicks off: to the opposite wall if there is one (zig-zag up a shaft), and the last kick
    ///    of an attack is a flat, fast kick toward the player.
    ///  - Recover: lands and stands still for a moment. This is the opening to hit it.
    ///  - Staggered: Shift Window open. It drops to the ground, freezes and is harmless.
    /// While it hasn't spotted the player it also does a short wall-hop now and then, so the player
    /// can watch the move from a distance.
    ///
    /// Setup: same as EnemyController (layer Enemy, Rigidbody2D Dynamic, BoxCollider2D,
    /// AbsorbTarget with Reward = Wall Jump), with this script instead of EnemyController.
    /// Place it near a wall or at the bottom of a narrow shaft so it has something to jump on.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(AbsorbTarget))]
    public class GrasshopperEnemyController : MonoBehaviour, IEnemyArt
    {
        enum State { Patrol, Windup, Airborne, WallCling, Recover, Staggered }

        [Header("Patrol")]
        [SerializeField] float patrolSpeed = 1.5f;
        [SerializeField] float gravityScale = 3f;

        [Header("Detection")]
        [SerializeField] float detectRange = 7f;
        [SerializeField] bool requireLineOfSight = true;

        [Header("Leap")]
        [SerializeField] float windupTime = 0.35f;
        [Tooltip("How far to each side it looks for a wall to leap at.")]
        [SerializeField] float wallSeekRange = 4f;
        [Tooltip("Height of the band, from its feet up, searched for walls. Lets it find shaft walls that start above its head.")]
        [SerializeField] float wallSeekHeight = 3f;
        [Tooltip("Leap toward a wall.")]
        [SerializeField] Vector2 wallLeapVelocity = new Vector2(6f, 16f);
        [Tooltip("Hop straight at the player when no wall is in reach.")]
        [SerializeField] Vector2 hopVelocity = new Vector2(6f, 10f);
        [Tooltip("Seconds between leaps, counted from the moment it takes off.")]
        [SerializeField] float leapCooldown = 1.2f;

        [Header("Wall jump (the move the player steals)")]
        [SerializeField] float clingTime = 0.3f;
        [SerializeField] float clingSlideSpeed = 1f;
        [Tooltip("Kick across to the opposite wall. Same feel as the player's wall jump.")]
        [SerializeField] Vector2 wallJumpVelocity = new Vector2(8f, 14f);
        [Tooltip("Last kick of an attack: flatter and faster, toward the player.")]
        [SerializeField] Vector2 kickVelocity = new Vector2(10f, 5f);
        [Tooltip("Wall-to-wall jumps in one attack before the final kick.")]
        [SerializeField] int maxWallJumps = 3;
        [Tooltip("Stops climbing once this high above where the leap started, so it stays near home.")]
        [SerializeField] float maxClimbHeight = 6f;

        [Header("Idle demo")]
        [Tooltip("Seconds between wall-hop demos while it hasn't spotted the player. 0 = never.")]
        [SerializeField] float idleDemoInterval = 4f;
        [Tooltip("Wall-to-wall jumps in an idle demo.")]
        [SerializeField] int idleDemoWallJumps = 2;

        [Header("Recover")]
        [SerializeField] float recoverTime = 0.6f;

        [Header("Sensors")]
        [SerializeField] LayerMask groundMask;
        [SerializeField] float ledgeCheckDepth = 0.5f;

        [Header("Damage and feedback")]
        [SerializeField] int contactDamage = 1;
        [SerializeField] SpriteRenderer sprite;
        [Tooltip("Telegraph tint before a leap. Green is the GDD's accent color for the Grasshopper.")]
        [SerializeField] Color windupColor = new Color(0.55f, 1f, 0.35f);

        // Just after leaving a wall, ignore it, otherwise the wall sensor grabs the same wall again.
        const float ReclingDelay = 0.08f;
        // Safety net: if it somehow never lands or clings (resting on a corner), give up after this long.
        const float MaxAirTime = 3f;

        Rigidbody2D body;
        Collider2D col;
        AbsorbTarget target;
        EnemyRoomLeash leash;
        Transform player;

        State state = State.Patrol;
        float timer;
        float cooldown;
        float idleTimer;
        float airTime;
        int facing = 1;
        int airDir = 1;        // horizontal direction of the current jump: the wall it may cling to is on this side
        int clingsLeft;        // how many more times it may grab a wall in the current chain
        float chainStartY;
        bool attacking;        // true = chain started because it saw the player (last kick goes at them)
        Color baseColor = Color.white;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            col = GetComponent<Collider2D>();
            target = GetComponent<AbsorbTarget>();
            if (sprite == null) sprite = GetComponentInChildren<SpriteRenderer>();
            if (sprite != null) baseColor = sprite.color;

            body.freezeRotation = true;
            body.gravityScale = gravityScale;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;   // fast wall kicks must not tunnel

            if (groundMask.value == 0)
                Debug.LogWarning($"GrasshopperEnemyController on '{name}': Ground Mask is not set. Set it to the Ground layer, " +
                                 "otherwise it cannot find walls, floors or ledges.", this);
            col.sharedMaterial = new PhysicsMaterial2D("GrasshopperNoFriction") { friction = 0f, bounciness = 0f };

            idleTimer = idleDemoInterval;
        }

        void Start()
        {
            leash = GetComponent<EnemyRoomLeash>();
            var p = FindFirstObjectByType<PlayerHealth>();
            if (p != null) player = p.transform;
        }

        void FixedUpdate()
        {
            // ---- Shift Window open: drop to the ground and freeze (AbsorbTarget handles the tint) ----
            if (target.CanBeAbsorbed)
            {
                if (state != State.Staggered)
                {
                    state = State.Staggered;
                    body.gravityScale = gravityScale;   // it may have been clinging with gravity off
                }
                SetVelocity(new Vector2(0f, Mathf.Min(0f, body.linearVelocity.y)));
                return;
            }
            if (state == State.Staggered) EnterPatrol();
            if (target.IsKnockedBack)
            {
                // Let the hit push it. A hit while clinging knocks it off the wall (gravity was off there).
                if (state == State.WallCling)
                {
                    state = State.Airborne;
                    airTime = 0f;
                    clingsLeft = 0;
                    body.gravityScale = gravityScale;
                }
                return;
            }

            float dt = Time.fixedDeltaTime;
            if (cooldown > 0f) cooldown -= dt;

            switch (state)
            {
                case State.Patrol:
                    DoPatrol();
                    if (cooldown > 0f || !IsGrounded()) break;

                    if (PlayerDetected())
                    {
                        StartWindup(attack: true);
                    }
                    else if (idleDemoInterval > 0f)
                    {
                        idleTimer -= dt;
                        if (idleTimer <= 0f)
                        {
                            idleTimer = idleDemoInterval;
                            if (FindWall(false, out _)) StartWindup(attack: false);
                        }
                    }
                    break;

                case State.Windup:
                    SetVelocityX(0f);
                    timer -= dt;
                    if (timer <= 0f) Leap();
                    break;

                case State.Airborne:
                    airTime += dt;
                    // Only grab a wall that is level with its body (not the bottom tip of a wall over a doorway)
                    if (clingsLeft > 0 && airTime > ReclingDelay && TouchingWall(airDir) && WallAtCenter(airDir))
                        EnterCling();
                    else if ((airTime > 0.1f && IsGrounded() && body.linearVelocity.y <= 0.01f) || airTime > MaxAirTime)
                        EnterRecover();
                    break;

                case State.WallCling:
                    SetVelocity(new Vector2(0f, -clingSlideSpeed));
                    timer -= dt;
                    if (IsGrounded()) EnterRecover();   // slid all the way down
                    else if (!WallAtCenter(airDir)) LetGo();   // slid off the bottom of the wall (a doorway below)
                    else if (timer <= 0f) KickOffWall();
                    break;

                case State.Recover:
                    SetVelocityX(0f);
                    timer -= dt;
                    if (timer <= 0f) EnterPatrol();
                    break;
            }
        }

        // ---------------------------------------------------------------- states

        void EnterPatrol()
        {
            state = State.Patrol;
            body.gravityScale = gravityScale;
            SetColor(baseColor);
        }

        void StartWindup(bool attack)
        {
            state = State.Windup;
            timer = windupTime;
            attacking = attack && player != null;
            if (attacking) Face(DirTo(player));
            SetVelocityX(0f);
            SetColor(windupColor);
        }

        void Leap()
        {
            SetColor(baseColor);
            cooldown = leapCooldown;
            chainStartY = body.position.y;
            clingsLeft = (attacking ? maxWallJumps : idleDemoWallJumps) + 1;   // +1: the wall it kicks off last

            if (FindWall(attacking, out int wallSide))
                Launch(wallSide, wallLeapVelocity);
            else if (attacking)
                Launch(DirTo(player), hopVelocity);   // no wall around: plain hop at the player
            else
                EnterPatrol();
        }

        public string ArtSet => "grasshopper";
        public string ArtClip
        {
            get
            {
                float vy = body != null ? body.linearVelocity.y : 0f;
                switch (state)
                {
                    case State.Windup: return "crouch";
                    case State.WallCling: return "cling";
                    case State.Airborne: return vy > 0f ? "jump" : "fall";
                    default: return Mathf.Abs(vy) > 1f ? (vy > 0f ? "jump" : "fall") : "idle";
                }
            }
        }

        void Launch(int dir, Vector2 velocity)
        {
            state = State.Airborne;
            airTime = 0f;
            airDir = dir;
            Face(dir);
            body.gravityScale = gravityScale;
            SetVelocity(new Vector2(dir * velocity.x, velocity.y));
        }

        void EnterCling()
        {
            state = State.WallCling;
            timer = clingTime;
            clingsLeft--;
            body.gravityScale = 0f;
            SetVelocity(new Vector2(0f, -clingSlideSpeed));
            Face(-airDir);   // back to the wall, ready to kick
        }

        void KickOffWall()
        {
            int away = -airDir;
            bool canClimb = clingsLeft > 0 &&
                            body.position.y - chainStartY < maxClimbHeight &&
                            WallInBand(away, out _);

            if (canClimb)
            {
                Launch(away, wallJumpVelocity);   // across to the opposite wall
                return;
            }

            clingsLeft = 0;   // the chain is over: no more grabbing walls until it lands
            Launch(away, attacking ? kickVelocity : wallJumpVelocity);
        }

        void LetGo()
        {
            state = State.Airborne;
            airTime = 0f;
            clingsLeft = 0;
            body.gravityScale = gravityScale;
            SetVelocity(Vector2.zero);
        }

        void EnterRecover()
        {
            state = State.Recover;
            timer = recoverTime;
            body.gravityScale = gravityScale;
            SetVelocityX(0f);
        }

        void DoPatrol()
        {
            if (!IsGrounded()) return;   // falling: let gravity work
            if (TouchingWall(facing) || !GroundAhead() || (leash != null && leash.AtEdge(facing))) Face(-facing);
            SetVelocityX(facing * patrolSpeed);
        }

        // ---------------------------------------------------------------- choosing a wall

        /// <summary>Picks a wall to leap at, on either side. False if there is none in reach.</summary>
        bool FindWall(bool attack, out int side)
        {
            bool right = WallInBand(1, out float distRight);
            bool left = WallInBand(-1, out float distLeft);
            side = 0;

            if (!right && !left) return false;

            if (right && left)
            {
                // Attack: take the wall AWAY from the player, so the kick off it comes back at them.
                // Demo: the nearer wall.
                if (attack && player != null) side = -DirTo(player);
                else side = distRight <= distLeft ? 1 : -1;
                return true;
            }

            side = right ? 1 : -1;
            float wallDist = right ? distRight : distLeft;

            // The only wall is on the player's side and the player is closer than it: just hop at them.
            if (attack && player != null && side == DirTo(player) &&
                Mathf.Abs(player.position.x - transform.position.x) < wallDist)
                return false;

            return true;
        }

        /// <summary>
        /// Looks sideways for a wall anywhere in a band from just above its feet up to wallSeekHeight,
        /// so walls of a shaft that start above its head are found too.
        /// </summary>
        bool WallInBand(int dir, out float distance)
        {
            Bounds b = col.bounds;
            var origin = new Vector2(b.center.x, b.min.y + 0.1f + wallSeekHeight * 0.5f);   // +0.1: never hit the floor
            var size = new Vector2(0.05f, wallSeekHeight);

            RaycastHit2D hit = Physics2D.BoxCast(origin, size, 0f, new Vector2(dir, 0f), wallSeekRange, groundMask);
            distance = hit.collider != null ? hit.distance : 0f;
            return hit.collider != null;
        }

        // ---------------------------------------------------------------- sensing / helpers

        bool PlayerDetected()
        {
            if (player == null) return false;
            if (Vector2.Distance(player.position, transform.position) > detectRange) return false;
            return !requireLineOfSight || !Physics2D.Linecast(transform.position, player.position, groundMask);
        }

        bool IsGrounded()
        {
            Bounds b = col.bounds;
            var center = new Vector2(b.center.x, b.min.y - 0.02f);
            var size = new Vector2(b.size.x * 0.8f, 0.06f);   // narrower than the body so a wall never counts as floor
            return Physics2D.OverlapBox(center, size, 0f, groundMask);
        }

        bool TouchingWall(int dir)
        {
            Bounds b = col.bounds;
            var size = new Vector2(0.02f, b.size.y * 0.6f);
            return Physics2D.BoxCast(b.center, size, 0f, new Vector2(dir, 0f), b.extents.x + 0.08f, groundMask);
        }

        bool WallAtCenter(int dir)
        {
            Bounds b = col.bounds;
            return Physics2D.Raycast(b.center, new Vector2(dir, 0f), b.extents.x + 0.15f, groundMask);
        }

        bool GroundAhead()
        {
            Bounds b = col.bounds;
            var origin = new Vector2(b.center.x + facing * (b.extents.x + 0.1f), b.min.y + 0.1f);
            return Physics2D.Raycast(origin, Vector2.down, ledgeCheckDepth, groundMask);
        }

        int DirTo(Transform t) => t.position.x >= transform.position.x ? 1 : -1;

        void SetVelocity(Vector2 v) => body.linearVelocity = v;   // Unity 6. On 2022/2023 use body.velocity

        void SetVelocityX(float x)
        {
            var v = body.linearVelocity;
            v.x = x;
            body.linearVelocity = v;
        }

        void Face(int dir)
        {
            if (dir == 0 || dir == facing) return;
            facing = dir;
            var s = transform.localScale;
            s.x = Mathf.Abs(s.x) * dir;
            transform.localScale = s;
        }

        void SetColor(Color c)
        {
            if (sprite != null) sprite.color = c;
        }

        // ---------------------------------------------------------------- damage

        void OnCollisionStay2D(Collision2D other)
        {
            if (target.CanBeAbsorbed) return;   // harmless while staggered

            var health = other.collider.GetComponentInParent<PlayerHealth>();
            if (health != null) health.TakeDamage(contactDamage, transform.position);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectRange);

            // Wall-seek band, both sides
            var c = col != null ? col : GetComponent<Collider2D>();
            if (c == null) return;
            Bounds b = c.bounds;
            float y = b.min.y + 0.1f + wallSeekHeight * 0.5f;
            Gizmos.color = new Color(0.55f, 1f, 0.35f);
            Gizmos.DrawWireCube(new Vector3(b.center.x, y, 0f), new Vector3(wallSeekRange * 2f, wallSeekHeight, 0f));
        }
    }
}
