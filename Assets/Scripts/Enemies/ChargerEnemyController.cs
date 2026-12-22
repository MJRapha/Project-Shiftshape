using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Ground enemy that teaches the Dash (donor of Dash): it patrols, and when the player is in front of it
    /// it freezes and flashes (telegraph), then charges in a straight line, then is briefly exposed (recover).
    /// While staggered by the Shift Window it freezes completely and is harmless.
    /// Hit from behind, it turns to face the attacker (and charges if the player is in range).
    /// Same setup as EnemyController: layer Enemy, Rigidbody2D Dynamic, BoxCollider2D, AbsorbTarget (Reward = Dash).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(AbsorbTarget))]
    public class ChargerEnemyController : MonoBehaviour, IEnemyArt
    {
        enum State { Patrol, Telegraph, Charge, Recover, Staggered }

        [Header("Patrol")]
        [SerializeField] float patrolSpeed = 1.5f;
        [SerializeField] float gravityScale = 3f;

        [Header("Charge")]
        [SerializeField] float triggerRange = 6f;
        [Tooltip("Player must be roughly on the same level to trigger a charge.")]
        [SerializeField] float verticalTolerance = 1.5f;
        [SerializeField] float telegraphTime = 0.6f;
        [SerializeField] float chargeSpeed = 14f;
        [SerializeField] float chargeDuration = 0.6f;
        [SerializeField] float recoverTime = 1.2f;

        [Header("Sensors")]
        [SerializeField] LayerMask groundMask;
        [SerializeField] float ledgeCheckDepth = 0.5f;

        [Header("Damage and feedback")]
        [SerializeField] int contactDamage = 1;
        [SerializeField] SpriteRenderer sprite;
        [SerializeField] Color telegraphColor = new Color(1f, 0.4f, 0.4f);

        Rigidbody2D body;
        Collider2D col;
        AbsorbTarget target;
        EnemyRoomLeash leash;
        Transform player;

        State state = State.Patrol;
        float timer;
        int facing = 1;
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

            if (groundMask.value == 0)
                Debug.LogWarning($"ChargerEnemyController on '{name}': Ground Mask is not set. Set it to the Ground layer, " +
                                 "otherwise the enemy sees a ledge everywhere and cannot patrol or charge.", this);
            col.sharedMaterial = new PhysicsMaterial2D("ChargerNoFriction") { friction = 0f, bounciness = 0f };
        }

        void Start()
        {
            leash = GetComponent<EnemyRoomLeash>();
            var p = FindFirstObjectByType<PlayerHealth>();
            if (p != null) player = p.transform;
            target.Hit += OnHit;
        }

        void OnDestroy()
        {
            if (target != null) target.Hit -= OnHit;
        }

        /// <summary>Attacked: turn toward the player. While patrolling it then sees them and winds up a charge;
        /// while recovering it stays open (the punish window) but faces them for its next charge.</summary>
        void OnHit(int damage)
        {
            if (player == null || target.CanBeAbsorbed) return;
            if (state != State.Patrol && state != State.Recover) return;   // mid wind-up or charge: keep going
            float dx = player.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.05f) Face(dx > 0f ? 1 : -1);
        }

        void FixedUpdate()
        {
            // Shift Window open: completely frozen (AbsorbTarget handles the tint)
            if (target.CanBeAbsorbed)
            {
                state = State.Staggered;
                SetVelocityX(0f);
                return;
            }
            if (state == State.Staggered) EnterPatrol();
            if (target.IsKnockedBack) return;   // let the hit push it

            float dt = Time.fixedDeltaTime;

            switch (state)
            {
                case State.Patrol:
                    DoPatrol();
                    if (PlayerInFront()) EnterTelegraph();
                    break;

                case State.Telegraph:
                    SetVelocityX(0f);
                    timer -= dt;
                    if (timer <= 0f) EnterCharge();
                    break;

                case State.Charge:
                    timer -= dt;
                    SetVelocityX(facing * chargeSpeed);
                    if (timer <= 0f || WallAhead() || !GroundAhead()) EnterRecover();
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
            SetColor(baseColor);
        }

        void EnterTelegraph()
        {
            state = State.Telegraph;
            timer = telegraphTime;
            Face(player.position.x >= transform.position.x ? 1 : -1);
            SetColor(telegraphColor);
        }

        void EnterCharge()
        {
            state = State.Charge;
            timer = chargeDuration;
            SetColor(baseColor);
        }

        void EnterRecover()
        {
            state = State.Recover;
            timer = recoverTime;
            SetVelocityX(0f);
        }

        void DoPatrol()
        {
            if (WallAhead() || !GroundAhead()) Face(-facing);
            SetVelocityX(facing * patrolSpeed);
        }

        bool PlayerInFront()
        {
            if (player == null) return false;

            Vector2 d = player.position - transform.position;
            if (Mathf.Abs(d.y) > verticalTolerance || Mathf.Abs(d.x) > triggerRange) return false;
            if (Mathf.Sign(d.x) != facing) return false;

            // Walls between us block the trigger
            return !Physics2D.Linecast(transform.position, player.position, groundMask);
        }

        // ---------------------------------------------------------------- sensing / helpers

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

        void SetVelocityX(float x)
        {
            var v = body.linearVelocity;   // Unity 6. On 2022/2023 use body.velocity
            v.x = x;
            body.linearVelocity = v;
        }

        // The Dash donor is the Beetle-Bull; ordinary chargers are Shard Beetles
        public string ArtSet => target != null && target.Reward != null ? "bull" : "beetle";
        public string ArtClip
        {
            get
            {
                switch (state)
                {
                    case State.Telegraph: return "windup";
                    case State.Charge: return "charge";
                    case State.Recover: return "dazed";
                    default: return body != null && Mathf.Abs(body.linearVelocity.x) > 0.2f ? "walk" : "idle";
                }
            }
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

        void OnCollisionStay2D(Collision2D other)
        {
            if (target.CanBeAbsorbed) return;   // harmless while staggered

            var health = other.collider.GetComponentInParent<PlayerHealth>();
            if (health != null) health.TakeDamage(contactDamage, transform.position);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(transform.position, new Vector3(triggerRange * 2f, verticalTolerance * 2f, 0f));
        }
    }
}
