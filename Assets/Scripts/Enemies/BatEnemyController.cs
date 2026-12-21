using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Flying enemy (donor of Flight). Behaviour:
    ///  - Patrol: flies a fixed figure-eight pattern around its starting point.
    ///  - Chase: dives at the player when he gets close (and the bat can see him).
    ///  - Retreat: after hitting the player it backs off for a moment, so it isn't unfair.
    ///  - Staggered: when the Shift Window opens it stops flapping and drops, so the player can reach and absorb it.
    ///  - It slides along platforms and walls that are in its way (chasing, patrolling or backing off), so it goes
    ///    around a ledge instead of pushing into it. If a patrol is still blocked it turns around, and then starts
    ///    its loop again from where it is. If a chase is still blocked it backs off for a moment.
    /// Set up like the ground enemy (layer Enemy, AbsorbTarget with Reward = Flight), but use THIS
    /// script instead of EnemyController. Its Rigidbody2D gravity is controlled by the script.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(AbsorbTarget))]
    public class BatEnemyController : MonoBehaviour, IEnemyArt
    {
        enum State { Patrol, Chase, Retreat, Staggered }

        [Header("Patrol pattern (figure-eight)")]
        [SerializeField] Vector2 patrolRadius = new Vector2(4f, 1f);
        [Tooltip("Radians per second. Higher = faster loop.")]
        [SerializeField] float patrolFrequency = 0.9f;
        [SerializeField] float patrolMaxSpeed = 6f;

        [Header("Chase")]
        [SerializeField] float detectRange = 6f;
        [Tooltip("Once chasing, the bat gives up beyond this distance.")]
        [SerializeField] float loseRange = 9f;
        [SerializeField] float chaseSpeed = 6f;
        [SerializeField] float chaseAcceleration = 25f;
        [SerializeField] bool requireLineOfSight = true;
        [SerializeField] LayerMask groundMask;

        [Header("After hitting the player")]
        [SerializeField] float retreatTime = 1f;
        [SerializeField] float retreatSpeed = 5f;

        [Header("Staggered")]
        [Tooltip("Gravity applied while staggered so the bat falls within the player's reach.")]
        [SerializeField] float staggerGravity = 3f;

        [Header("Contact damage")]
        [SerializeField] int contactDamage = 1;

        Rigidbody2D body;
        AbsorbTarget target;
        Transform player;

        Vector2 home;
        float patrolTime;
        float patrolDirection = 1f;
        float chaseBlockedTime;
        float slideSign;
        float slideTimer;
        ContactFilter2D groundFilter;
        readonly RaycastHit2D[] hits = new RaycastHit2D[4];
        Vector2 lastPosition;
        float blockedTime;
        int turnsWhileBlocked;
        float retreatTimer;
        State state = State.Patrol;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            target = GetComponent<AbsorbTarget>();

            body.freezeRotation = true;
            body.gravityScale = 0f;
            home = transform.position;
            lastPosition = body.position;

            groundFilter = new ContactFilter2D();
            groundFilter.SetLayerMask(groundMask);
            groundFilter.useTriggers = false;
        }

        void Start()
        {
            var p = FindFirstObjectByType<PlayerHealth>();
            if (p != null) player = p.transform;
        }

        // The Flight donor is the Dusk Bat; ordinary bats are Mist Bats
        public string ArtSet => target != null && target.Reward != null ? "duskbat" : "mistbat";
        public string ArtClip => "fly";

        void FixedUpdate()
        {
            // ---- staggered: highest priority ----
            if (target.CanBeAbsorbed)
            {
                if (state != State.Staggered)
                {
                    state = State.Staggered;
                    body.gravityScale = staggerGravity;
                    SetVelocity(new Vector2(0f, Mathf.Min(0f, body.linearVelocity.y)));
                }
                else
                {
                    SetVelocity(new Vector2(0f, body.linearVelocity.y));   // keep x at zero, fall freely
                }
                return;
            }

            if (state == State.Staggered)
            {
                // Window closed, the bat recovered
                body.gravityScale = 0f;
                state = State.Patrol;
            }
            if (target.IsKnockedBack) return;   // let the hit push it
            if (slideTimer > 0f) slideTimer -= Time.fixedDeltaTime;

            float dist = player != null ? Vector2.Distance(player.position, transform.position) : float.MaxValue;

            switch (state)
            {
                case State.Patrol:
                    if (dist < detectRange && CanSeePlayer())
                    {
                        state = State.Chase;
                        chaseBlockedTime = 0f;
                        lastPosition = body.position;
                    }
                    break;

                case State.Chase:
                    if (dist > loseRange || !CanSeePlayer()) state = State.Patrol;
                    break;

                case State.Retreat:
                    retreatTimer -= Time.fixedDeltaTime;
                    if (retreatTimer <= 0f) state = dist < detectRange ? State.Chase : State.Patrol;
                    break;
            }

            switch (state)
            {
                case State.Patrol: DoPatrol(); break;
                case State.Chase: DoChase(); lastPatrolSpeed = 0f; break;
                case State.Retreat: DoRetreat(); lastPatrolSpeed = 0f; break;
            }

            FaceVelocity();
        }

        // ---------------------------------------------------------------- behaviours

        void DoPatrol()
        {
            CheckBlocked();
            patrolTime += Time.fixedDeltaTime * patrolDirection;

            // Lissajous / figure-eight around home: x at frequency f, y at 2f
            Vector2 pattern = home + PatternOffset(patrolTime);

            // Follow the pattern; if far from it (after a chase) this flies back at a capped speed
            Vector2 toPattern = pattern - body.position;
            Vector2 v = Steer(Vector2.ClampMagnitude(toPattern / Time.fixedDeltaTime, patrolMaxSpeed));
            SetVelocity(v);
            lastPatrolSpeed = v.magnitude;
        }

        /// <summary>
        /// Moved much less than it asked to last step: something solid is in the way. Turn around along the
        /// pattern; if it is still stuck after that, take the current spot as the pattern's new home.
        /// </summary>
        void CheckBlocked()
        {
            float wanted = lastPatrolSpeed * Time.fixedDeltaTime;
            float moved = Vector2.Distance(body.position, lastPosition);
            lastPosition = body.position;
            if (wanted < 0.02f || moved > wanted * 0.35f)
            {
                blockedTime = 0f;
                if (moved > 0.5f * wanted) turnsWhileBlocked = 0;
                return;
            }

            blockedTime += Time.fixedDeltaTime;
            if (blockedTime < 0.25f) return;
            blockedTime = 0f;

            if (turnsWhileBlocked == 0)
            {
                patrolDirection = -patrolDirection;
                turnsWhileBlocked = 1;
            }
            else
            {
                home = body.position - PatternOffset(patrolTime);
                turnsWhileBlocked = 0;
            }
        }

        float lastPatrolSpeed;

        /// <summary>
        /// If something solid is right ahead, turn the velocity along its surface (keeping the speed), toward the
        /// side closest to where it wanted to go. The side is kept for half a second so it doesn't dither.
        /// </summary>
        Vector2 Steer(Vector2 velocity)
        {
            float speed = velocity.magnitude;
            if (speed < 0.01f) return velocity;
            Vector2 dir = velocity / speed;

            int n = body.Cast(dir, groundFilter, hits, Mathf.Max(0.3f, speed * Time.fixedDeltaTime * 2f));
            if (n == 0) return velocity;

            Vector2 normal = hits[0].normal;
            if (Vector2.Dot(dir, normal) >= -0.05f) return velocity;   // already moving away from it

            Vector2 tangent = new Vector2(-normal.y, normal.x);
            if (slideTimer <= 0f) slideSign = Vector2.Dot(tangent, dir) >= 0f ? 1f : -1f;
            slideTimer = 0.5f;
            return tangent * slideSign * speed;
        }

        Vector2 PatternOffset(float t) => new Vector2(
            Mathf.Sin(t * patrolFrequency) * patrolRadius.x,
            Mathf.Sin(t * patrolFrequency * 2f) * patrolRadius.y);

        void DoChase()
        {
            if (player == null) return;

            // Still pressed against something even while sliding: back off for a moment, then try again
            float moved = Vector2.Distance(body.position, lastPosition);
            lastPosition = body.position;
            if (moved < chaseSpeed * Time.fixedDeltaTime * 0.2f) chaseBlockedTime += Time.fixedDeltaTime;
            else chaseBlockedTime = 0f;
            if (chaseBlockedTime > 0.5f)
            {
                chaseBlockedTime = 0f;
                state = State.Retreat;
                retreatTimer = retreatTime * 0.6f;
                return;
            }

            Vector2 dir = ((Vector2)player.position - body.position).normalized;
            Vector2 desired = Steer(dir * chaseSpeed);
            SetVelocity(Vector2.MoveTowards(body.linearVelocity, desired, chaseAcceleration * Time.fixedDeltaTime));
        }

        void DoRetreat()
        {
            if (player == null) return;

            // Back off and up, away from the player
            Vector2 away = ((Vector2)transform.position - (Vector2)player.position);
            away.y = Mathf.Abs(away.y) + 1f;
            SetVelocity(Steer(away.normalized * retreatSpeed));
        }

        bool CanSeePlayer()
        {
            if (player == null) return false;
            if (!requireLineOfSight) return true;
            return !Physics2D.Linecast(transform.position, player.position, groundMask);
        }

        // ---------------------------------------------------------------- helpers

        void SetVelocity(Vector2 v) => body.linearVelocity = v;   // Unity 6. On 2022/2023 use body.velocity

        void FaceVelocity()
        {
            float vx = body.linearVelocity.x;
            if (Mathf.Abs(vx) < 0.1f) return;

            var s = transform.localScale;
            s.x = Mathf.Abs(s.x) * Mathf.Sign(vx);
            transform.localScale = s;
        }

        // ---------------------------------------------------------------- damage

        void OnCollisionStay2D(Collision2D other)
        {
            if (target.CanBeAbsorbed) return;   // harmless while staggered

            var health = other.collider.GetComponentInParent<PlayerHealth>();
            if (health != null && health.TakeDamage(contactDamage, transform.position))
            {
                state = State.Retreat;
                retreatTimer = retreatTime;
            }
        }

        void OnDrawGizmosSelected()
        {
            Vector3 center = Application.isPlaying ? (Vector3)home : transform.position;

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(center, new Vector3(patrolRadius.x * 2f, patrolRadius.y * 2f, 0f));
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectRange);
            Gizmos.color = new Color(1f, 0.5f, 0f);
            Gizmos.DrawWireSphere(transform.position, loseRange);
        }
    }
}
