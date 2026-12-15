using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Flying enemy (donor of Flight). Behaviour:
    ///  - Patrol: flies a fixed figure-eight pattern around its starting point.
    ///  - Chase: dives at the player when he gets close (and the bat can see him).
    ///  - Retreat: after hitting the player it backs off for a moment, so it isn't unfair.
    ///  - Staggered: when the Shift Window opens it stops flapping and drops, so the player can reach and absorb it.
    /// Set up like the ground enemy (layer Enemy, AbsorbTarget with Reward = Flight), but use THIS
    /// script instead of EnemyController. Its Rigidbody2D gravity is controlled by the script.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(AbsorbTarget))]
    public class BatEnemyController : MonoBehaviour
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
        float retreatTimer;
        State state = State.Patrol;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            target = GetComponent<AbsorbTarget>();

            body.freezeRotation = true;
            body.gravityScale = 0f;
            home = transform.position;
        }

        void Start()
        {
            var p = FindFirstObjectByType<PlayerHealth>();
            if (p != null) player = p.transform;
        }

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

            float dist = player != null ? Vector2.Distance(player.position, transform.position) : float.MaxValue;

            switch (state)
            {
                case State.Patrol:
                    if (dist < detectRange && CanSeePlayer()) state = State.Chase;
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
                case State.Chase: DoChase(); break;
                case State.Retreat: DoRetreat(); break;
            }

            FaceVelocity();
        }

        // ---------------------------------------------------------------- behaviours

        void DoPatrol()
        {
            patrolTime += Time.fixedDeltaTime;

            // Lissajous / figure-eight around home: x at frequency f, y at 2f
            Vector2 pattern = home + new Vector2(
                Mathf.Sin(patrolTime * patrolFrequency) * patrolRadius.x,
                Mathf.Sin(patrolTime * patrolFrequency * 2f) * patrolRadius.y);

            // Follow the pattern; if far from it (after a chase) this flies back at a capped speed
            Vector2 toPattern = pattern - body.position;
            SetVelocity(Vector2.ClampMagnitude(toPattern / Time.fixedDeltaTime, patrolMaxSpeed));
        }

        void DoChase()
        {
            if (player == null) return;

            Vector2 dir = ((Vector2)player.position - body.position).normalized;
            Vector2 desired = dir * chaseSpeed;
            SetVelocity(Vector2.MoveTowards(body.linearVelocity, desired, chaseAcceleration * Time.fixedDeltaTime));
        }

        void DoRetreat()
        {
            if (player == null) return;

            // Back off and up, away from the player
            Vector2 away = ((Vector2)transform.position - (Vector2)player.position);
            away.y = Mathf.Abs(away.y) + 1f;
            SetVelocity(away.normalized * retreatSpeed);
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
