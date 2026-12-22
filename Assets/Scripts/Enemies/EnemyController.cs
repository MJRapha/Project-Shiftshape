using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Basic ground enemy: patrols, turns at walls and ledges, chases the player when close,
    /// hurts on contact, and freezes completely while its Shift Window is open
    /// (AbsorbTarget.CanBeAbsorbed) so the player has time to steal its ability.
    /// Put it on the "Enemy" layer, next to an AbsorbTarget.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(AbsorbTarget))]
    public class EnemyController : MonoBehaviour, IEnemyArt
    {
        [Header("Movement")]
        [SerializeField] float patrolSpeed = 2f;
        [SerializeField] float chaseSpeed = 4.5f;
        [SerializeField] float gravityScale = 3f;

        [Header("Detection")]
        [SerializeField] float detectRange = 7f;
        [Tooltip("Once chasing, the enemy gives up beyond this distance.")]
        [SerializeField] float loseRange = 10f;

        [Header("Sensors")]
        [SerializeField] LayerMask groundMask;
        [SerializeField] float ledgeCheckDepth = 0.5f;

        [Header("Contact damage")]
        [SerializeField] int contactDamage = 1;

        Rigidbody2D body;
        Collider2D col;
        AbsorbTarget target;
        Transform player;
        EnemyRoomLeash leash;

        int facing = 1;
        bool chasing;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            col = GetComponent<Collider2D>();
            target = GetComponent<AbsorbTarget>();

            body.freezeRotation = true;
            body.gravityScale = gravityScale;

            if (groundMask.value == 0)
                Debug.LogWarning($"EnemyController on '{name}': Ground Mask is not set. Set it to the Ground layer, " +
                                 "otherwise the enemy sees a ledge everywhere and cannot patrol.", this);
            col.sharedMaterial = new PhysicsMaterial2D("EnemyNoFriction") { friction = 0f, bounciness = 0f };
        }

        void Start()
        {
            leash = GetComponent<EnemyRoomLeash>();
            var p = FindFirstObjectByType<PlayerHealth>();
            if (p != null) player = p.transform;
        }

        void FixedUpdate()
        {
            // Frozen while staggered: this is the player's chance to steal
            if (target.CanBeAbsorbed)
            {
                SetVelocityX(0f);
                chasing = false;
                return;
            }
            if (target.IsKnockedBack) return;   // let the hit push it

            float dir = facing;
            float speed = patrolSpeed;

            if (player != null)
            {
                float dx = player.position.x - transform.position.x;
                float dist = Vector2.Distance(player.position, transform.position);
                chasing = chasing ? dist < loseRange : dist < detectRange;

                if (chasing && Mathf.Abs(dx) > 0.1f)
                {
                    dir = Mathf.Sign(dx);
                    speed = chaseSpeed;
                    Face((int)dir);
                }
            }

            if (WallAhead() || !GroundAhead())
            {
                if (chasing)
                {
                    speed = 0f;                 // stand at the edge and wait
                }
                else
                {
                    Face(-facing);              // patrol: turn around
                    dir = facing;
                }
            }

            SetVelocityX(dir * speed);
        }

        // ---------------------------------------------------------------- art

        public string ArtSet => "slug";
        public string ArtClip => body != null && Mathf.Abs(body.linearVelocity.x) > 0.2f ? "crawl" : "idle";

        // ---------------------------------------------------------------- sensing

        bool WallAhead()
        {
            Bounds b = col.bounds;
            Vector2 size = new Vector2(0.02f, b.size.y * 0.6f);
            return Physics2D.BoxCast(b.center, size, 0f, Vector2.right * facing, b.extents.x + 0.1f, groundMask)
                   || (leash != null && leash.AtEdge(facing));   // the room's edge (a doorway) counts as a wall
        }

        bool GroundAhead()
        {
            Bounds b = col.bounds;
            Vector2 origin = new Vector2(b.center.x + facing * (b.extents.x + 0.1f), b.min.y + 0.1f);
            return Physics2D.Raycast(origin, Vector2.down, ledgeCheckDepth, groundMask);
        }

        // ---------------------------------------------------------------- helpers

        void SetVelocityX(float x)
        {
            var v = body.linearVelocity;   // Unity 6. On 2022/2023 use body.velocity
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
            Gizmos.color = new Color(1f, 0.5f, 0f);
            Gizmos.DrawWireSphere(transform.position, loseRange);
        }
    }
}
