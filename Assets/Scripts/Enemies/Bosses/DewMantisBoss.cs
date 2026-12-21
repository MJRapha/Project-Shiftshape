using System;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// The Dew Mantis, boss of the Dew Fields. Waits hidden until its BossArena starts the fight, then drops from above.
    ///
    /// Phase 1:
    ///  - Leap Slam: jumps to where the player stands and sends a shockwave both ways along the floor (jump it, or stand on a ledge).
    ///  - Scythe Dash: flashes, then charges across the arena (jump over it).
    /// Phase 2 (from half health, after a roar): everything is faster, the slam comes twice, the dash comes back,
    ///  and the Wall Dive: it leaps to a wall, clings, then dives at the player.
    /// After every attack it stops for a moment, tired: that is the time to hit it.
    ///
    /// Setup (done in the arena scene): layer Enemy, Rigidbody2D (Dynamic), BoxCollider2D, AbsorbTarget
    /// (no Reward, knockback 0, Destroy On Death off), this script with the arena's walls and floor.
    /// The body's sprite is used for the head, blades and shockwaves, so a plain square works until there is art.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(AbsorbTarget))]
    public class DewMantisBoss : BossBase, IEnemyArt
    {
        enum State { Dormant, Intro, Idle, SlamWindup, SlamAir, DashWindup, Dash, DashTurn, WallLeap, WallCling, Dive, Recover, Enrage, Dying, Dead }
        enum Attack { None, Slam, Dash, Dive }

        [Header("Arena (world positions)")]
        [Tooltip("Inner face of the arena's left wall.")]
        [SerializeField] float arenaLeft = 1f;
        [Tooltip("Inner face of the arena's right wall (or the gate).")]
        [SerializeField] float arenaRight = 26.5f;
        [Tooltip("Top of the arena floor.")]
        [SerializeField] float floorY = 1f;
        [SerializeField] LayerMask groundMask;

        [Header("General")]
        [SerializeField] float gravityScale = 4f;
        [SerializeField] int contactDamage = 1;
        [Tooltip("Pause between attacks (phase 1 / phase 2).")]
        [SerializeField] Vector2 idleTime = new Vector2(0.6f, 0.35f);
        [Tooltip("Phase 2 starts at this fraction of health.")]
        [SerializeField, Range(0.1f, 0.9f)] float phase2At = 0.5f;

        [Header("Leap Slam")]
        [SerializeField] Vector2 slamWindup = new Vector2(0.55f, 0.4f);
        [SerializeField] float slamApexHeight = 6f;
        [SerializeField] float shockwaveSpeed = 9f;
        [SerializeField] float shockwaveHeight = 0.8f;
        [SerializeField] int shockwaveDamage = 1;
        [SerializeField] Vector2 slamRecover = new Vector2(0.9f, 0.6f);

        [Header("Scythe Dash")]
        [SerializeField] Vector2 dashWindup = new Vector2(0.6f, 0.45f);
        [SerializeField] Vector2 dashSpeed = new Vector2(17f, 20f);
        [Tooltip("Phase 2: pause before dashing back.")]
        [SerializeField] float dashTurnTime = 0.35f;
        [SerializeField] Vector2 dashRecover = new Vector2(1f, 0.7f);

        [Header("Wall Dive (phase 2)")]
        [SerializeField] float wallLeapTime = 0.55f;
        [SerializeField] float clingHeight = 7f;
        [SerializeField] float clingTime = 0.6f;
        [SerializeField] float diveSpeed = 22f;
        [SerializeField] float diveRecover = 0.9f;

        [Header("Look")]
        [SerializeField] SpriteRenderer sprite;
        [SerializeField] Color telegraphColor = new Color(1f, 0.45f, 0.3f, 1f);
        [SerializeField] Color tiredColor = new Color(0.45f, 0.55f, 0.4f, 1f);
        [SerializeField] Color shockwaveColor = new Color(0.6f, 1f, 0.85f, 0.9f);

        public override bool IsFighting => state != State.Dormant && state != State.Dead;

        Rigidbody2D body;
        BoxCollider2D col;
        AbsorbTarget target;
        Transform player;
        Transform head, blade;

        State state = State.Dormant;
        Attack last1, last2;   // the two previous attacks, to avoid three of the same in a row
        float timer;
        float stateTime;
        int facing = -1;
        int phase = 1;
        bool enragePending;
        int slamsLeft;
        bool dashReturned;
        float flashTimer;
        float blockTimer;   // a refused hit: brief steel-grey flash so the player sees it didn't land
        static readonly Color blockColor = new Color(0.55f, 0.6f, 0.68f, 1f);
        Color baseColor = Color.white;
        Vector3 baseScale;
        Vector2 leapFrom, leapTo;

        float HalfWidth => col.bounds.extents.x;
        float HalfHeight => col.bounds.extents.y;
        float Pick(Vector2 perPhase) => phase == 1 ? perPhase.x : perPhase.y;
        float Gravity => Mathf.Abs(Physics2D.gravity.y) * gravityScale;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            col = GetComponent<BoxCollider2D>();
            target = GetComponent<AbsorbTarget>();
            if (sprite == null) sprite = GetComponent<SpriteRenderer>();
            if (sprite != null) baseColor = sprite.color;
            baseScale = transform.localScale;

            body.freezeRotation = true;
            body.gravityScale = gravityScale;
            body.mass = 30f;   // the player can't shove it around
            col.sharedMaterial = new PhysicsMaterial2D("MantisNoFriction") { friction = 0f, bounciness = 0f };

            BuildLook();
            target.Hit += _ => flashTimer = 0.08f;
            target.Blocked += () => blockTimer = 0.1f;
            target.Died += _ => StartDying();

            if (groundMask.value == 0)
                Debug.LogWarning("DewMantisBoss: Ground Mask is not set (use the Ground layer), it can't tell when it lands.", this);

            SetVisible(false);
        }

        void Start()
        {
            var p = FindFirstObjectByType<PlayerHealth>();
            if (p != null) player = p.transform;
        }

        /// <summary>Head and blades made from the body's sprite, so the boss reads as a creature before there is art.</summary>
        void BuildLook()
        {
            if (sprite == null) return;
            head = Part("Head", new Vector3(0.32f, 0.62f, 0f), new Vector3(0.5f, 0.36f, 1f), baseColor * new Color(0.85f, 0.95f, 0.85f, 1f));
            blade = Part("Blade", new Vector3(0.62f, 0.12f, 0f), new Vector3(0.55f, 0.12f, 1f), new Color(0.9f, 0.95f, 0.8f, 1f));
            Part("Eye", new Vector3(0.48f, 0.68f, 0f), new Vector3(0.1f, 0.1f, 1f), new Color(1f, 0.25f, 0.2f, 1f), 2);   // above the head
        }

        Transform Part(string name, Vector3 localPos, Vector3 localScale, Color color, int orderOffset = 1)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite.sprite;
            sr.color = color;
            sr.sortingOrder = sprite.sortingOrder + orderOffset;
            return go.transform;
        }

        void SetVisible(bool visible)
        {
            foreach (var r in GetComponentsInChildren<SpriteRenderer>(true)) r.enabled = visible;
            col.enabled = visible;
            body.simulated = visible;
        }

        // ================================================================ control from the arena

        /// <summary>Called by the arena: drop in and fight.</summary>
        /// <param name="passThrough">Colliders the boss ignores (the arena's ledges are for the player).</param>
        public override void BeginFight(Collider2D[] passThrough)
        {
            if (state != State.Dormant) return;
            SetVisible(true);
            if (passThrough != null)
                foreach (var c in passThrough)
                    if (c != null) Physics2D.IgnoreCollision(col, c, true);
            target.Invulnerable = true;
            body.gravityScale = gravityScale;
            body.linearVelocity = new Vector2(0f, -6f);
            Face(player != null ? player.position.x : transform.position.x - 1f);
            Enter(State.Intro, 3f);
        }

        /// <summary>Called by the arena when the boss was already beaten in this save.</summary>
        public override void HideForGood()
        {
            state = State.Dead;
            SetVisible(false);
            gameObject.SetActive(false);
        }

        // ================================================================ state machine

        void Enter(State s, float time)
        {
            state = s;
            timer = time;
            stateTime = 0f;
        }

        void FixedUpdate()
        {
            if (state == State.Dormant || state == State.Dead) return;

            float dt = Time.fixedDeltaTime;
            timer -= dt;
            stateTime += dt;

            switch (state)
            {
                case State.Intro:
                    if (stateTime > 0.2f && Grounded())
                    {
                        Land(waves: false);
                        target.Invulnerable = true;
                        Enter(State.Enrage, 1f);   // a roar before the fight
                    }
                    else if (timer <= 0f) Enter(State.Idle, 0.3f);   // never stuck in the air
                    break;

                case State.Idle:
                    StopX();
                    if (player != null) Face(player.position.x);
                    if (timer <= 0f) NextAttack();
                    break;

                case State.SlamWindup:
                    StopX();
                    if (timer <= 0f) Leap();
                    break;

                case State.SlamAir:
                    if (stateTime > 0.15f && body.linearVelocity.y <= 0.1f && Grounded())
                    {
                        Land(waves: true);
                        if (slamsLeft > 0)
                        {
                            slamsLeft--;
                            Enter(State.SlamWindup, 0.25f);
                        }
                        else Enter(State.Recover, Pick(slamRecover));
                    }
                    else if (stateTime > 3f) Enter(State.Recover, Pick(slamRecover));
                    break;

                case State.DashWindup:
                    StopX();
                    if (timer <= 0f) Enter(State.Dash, 2.5f);
                    break;

                case State.Dash:
                    body.linearVelocity = new Vector2(facing * Pick(dashSpeed), body.linearVelocity.y);
                    bool atWall = facing > 0 ? transform.position.x >= arenaRight - HalfWidth - 0.3f
                                             : transform.position.x <= arenaLeft + HalfWidth + 0.3f;
                    if (atWall || timer <= 0f)
                    {
                        StopX();
                        CameraFollow2D.Shake(0.15f, 0.15f);
                        if (phase == 2 && !dashReturned)
                        {
                            dashReturned = true;
                            Enter(State.DashTurn, dashTurnTime);
                        }
                        else Enter(State.Recover, Pick(dashRecover));
                    }
                    break;

                case State.DashTurn:
                    StopX();
                    if (timer <= 0f)
                    {
                        Face(transform.position.x - facing);   // turn around
                        Enter(State.Dash, 2.5f);
                    }
                    break;

                case State.WallLeap:
                {
                    // Arc from where it stood to the cling point
                    float t = Mathf.Clamp01(stateTime / wallLeapTime);
                    Vector2 mid = new Vector2((leapFrom.x + leapTo.x) / 2f, Mathf.Max(leapFrom.y, leapTo.y) + 2.5f);
                    Vector2 next = Bezier(leapFrom, mid, leapTo, Mathf.Clamp01((stateTime + dt) / wallLeapTime));
                    body.linearVelocity = (next - body.position) / dt;
                    if (t >= 1f)
                    {
                        body.linearVelocity = Vector2.zero;
                        if (player != null) Face(player.position.x);
                        Enter(State.WallCling, clingTime);
                    }
                    break;
                }

                case State.WallCling:
                    body.linearVelocity = Vector2.zero;
                    if (timer <= 0f)
                    {
                        Vector2 aim = player != null ? (Vector2)player.position - body.position : new Vector2(-facing, -1f);
                        if (aim.y > -0.4f * aim.magnitude) aim.y = -0.4f * aim.magnitude;   // always a dive, never a climb
                        body.linearVelocity = aim.normalized * diveSpeed;
                        Enter(State.Dive, 2f);
                    }
                    break;

                case State.Dive:
                    if (stateTime > 0.1f && Grounded())
                    {
                        body.gravityScale = gravityScale;
                        Land(waves: true, small: true);
                        Enter(State.Recover, diveRecover);
                    }
                    else if (timer <= 0f || (stateTime > 0.2f && body.linearVelocity.sqrMagnitude < 1f))
                    {
                        body.gravityScale = gravityScale;   // hit something odd: just fall
                        Enter(State.Recover, diveRecover);
                    }
                    break;

                case State.Recover:
                    body.gravityScale = gravityScale;
                    body.linearVelocity = new Vector2(Mathf.MoveTowards(body.linearVelocity.x, 0f, 40f * dt), body.linearVelocity.y);
                    if (timer <= 0f) Enter(State.Idle, Pick(idleTime));
                    break;

                case State.Enrage:
                    StopX();
                    if (timer <= 0f)
                    {
                        target.Invulnerable = false;
                        Enter(State.Idle, Pick(idleTime));
                    }
                    break;

                case State.Dying:
                    StopX();
                    if (timer <= 0f) FinishDying();
                    break;
            }
        }

        void NextAttack()
        {
            if (enragePending)
            {
                enragePending = false;
                phase = 2;
                target.Invulnerable = true;
                CameraFollow2D.Shake(0.35f, 0.6f);
                Waves(small: false);
                Enter(State.Enrage, 1.2f);
                return;
            }

            float distance = player != null ? Mathf.Abs(player.position.x - transform.position.x) : 0f;
            Attack choice;
            for (int tries = 0; ; tries++)
            {
                float r = UnityEngine.Random.value;
                if (phase == 1) choice = distance > 6f ? (r < 0.6f ? Attack.Dash : Attack.Slam) : (r < 0.6f ? Attack.Slam : Attack.Dash);
                else choice = r < 0.38f ? Attack.Slam : r < 0.7f ? Attack.Dash : Attack.Dive;
                if (!(choice == last1 && choice == last2) || tries > 5) break;
            }
            last2 = last1;
            last1 = choice;

            switch (choice)
            {
                case Attack.Slam:
                    slamsLeft = phase == 2 ? 1 : 0;
                    Enter(State.SlamWindup, Pick(slamWindup));
                    break;
                case Attack.Dash:
                    dashReturned = false;
                    if (player != null) Face(player.position.x);
                    Enter(State.DashWindup, Pick(dashWindup));
                    break;
                case Attack.Dive:
                    StartWallLeap();
                    break;
            }
        }

        void Leap()
        {
            float tx = player != null ? player.position.x : transform.position.x;
            tx = Mathf.Clamp(tx, arenaLeft + HalfWidth + 0.5f, arenaRight - HalfWidth - 0.5f);

            float vy = Mathf.Sqrt(2f * Gravity * slamApexHeight);
            float flight = 2f * vy / Gravity;
            float vx = (tx - transform.position.x) / flight;

            body.gravityScale = gravityScale;
            body.linearVelocity = new Vector2(vx, vy);
            Face(tx);
            Enter(State.SlamAir, 3f);
        }

        void StartWallLeap()
        {
            // The wall on the far side from the player, so the dive crosses the arena
            float mid = (arenaLeft + arenaRight) / 2f;
            bool playerLeft = player == null || player.position.x < mid;
            float x = playerLeft ? arenaRight - HalfWidth - 0.05f : arenaLeft + HalfWidth + 0.05f;

            leapFrom = body.position;
            leapTo = new Vector2(x, floorY + clingHeight);
            body.gravityScale = 0f;
            Face(x);
            Enter(State.WallLeap, wallLeapTime);
        }

        void Land(bool waves, bool small = false)
        {
            StopX();
            CameraFollow2D.Shake(small ? 0.2f : 0.3f, 0.25f);
            if (waves) Waves(small);
        }

        void Waves(bool small)
        {
            if (sprite == null) return;
            float speed = small ? shockwaveSpeed * 0.8f : shockwaveSpeed;
            float height = small ? shockwaveHeight * 0.75f : shockwaveHeight;
            var start = new Vector2(transform.position.x, floorY);
            BossShockwave.Spawn(sprite.sprite, start + new Vector2(HalfWidth, 0f), 1, speed, height, shockwaveDamage, arenaLeft, arenaRight, shockwaveColor);
            BossShockwave.Spawn(sprite.sprite, start - new Vector2(HalfWidth, 0f), -1, speed, height, shockwaveDamage, arenaLeft, arenaRight, shockwaveColor);
        }

        // ================================================================ death

        void StartDying()
        {
            target.Invulnerable = true;
            body.gravityScale = gravityScale;
            HitStop.Trigger(0.2f);
            CameraFollow2D.Shake(0.4f, 0.8f);
            Enter(State.Dying, 1.6f);
        }

        void FinishDying()
        {
            state = State.Dead;
            SetVisible(false);
            StartCoroutine(DeathBurst(transform.position));
            RaiseDefeated();
        }

        // ================================================================ helpers

        /// <summary>Scatter a handful of body-coloured bits so the boss bursts instead of just vanishing.</summary>
        System.Collections.IEnumerator DeathBurst(Vector3 center)
        {
            if (sprite == null) yield break;
            const int count = 14;
            var bits = new Transform[count];
            var vel = new Vector2[count];
            var size = new float[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("DeathBit");
                go.transform.position = center + new Vector3(UnityEngine.Random.Range(-0.6f, 0.6f), UnityEngine.Random.Range(-0.4f, 0.8f), 0f);
                size[i] = UnityEngine.Random.Range(0.18f, 0.38f);
                go.transform.localScale = Vector3.one * size[i];
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite.sprite;
                sr.color = i % 3 == 0 ? Color.white : baseColor;
                sr.sortingOrder = sprite.sortingOrder + 3;
                bits[i] = go.transform;
                float a = UnityEngine.Random.Range(0.15f, Mathf.PI - 0.15f);
                vel[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(5f, 11f);
            }
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                float k = 1f - t / 0.9f;
                for (int i = 0; i < count; i++)
                {
                    vel[i].y -= 25f * Time.deltaTime;
                    bits[i].position += (Vector3)(vel[i] * Time.deltaTime);
                    bits[i].localScale = Vector3.one * (size[i] * k);
                }
                yield return null;
            }
            for (int i = 0; i < count; i++) Destroy(bits[i].gameObject);
        }

        void OnHealthCheck()
        {
            if (phase == 1 && !enragePending && target.Health <= Mathf.CeilToInt(target.MaxHealth * phase2At))
            {
                enragePending = true;
                target.Invulnerable = true;   // no free damage between crossing 50% and the roar
                if (state == State.Idle || state == State.Recover) NextAttack();   // roar right away
            }
        }

        bool Grounded()
        {
            var b = col.bounds;
            return Physics2D.OverlapBox(new Vector2(b.center.x, b.min.y - 0.05f), new Vector2(b.size.x * 0.9f, 0.1f), 0f, groundMask) != null;
        }

        void StopX() => body.linearVelocity = new Vector2(0f, body.linearVelocity.y);

        void Face(float x)
        {
            int dir = x >= transform.position.x ? 1 : -1;
            facing = dir;
            transform.localScale = new Vector3(Mathf.Abs(baseScale.x) * dir, baseScale.y, baseScale.z);
        }

        static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        // ================================================================ look

        void Update()
        {
            if (state == State.Dormant || state == State.Dead || sprite == null) return;
            OnHealthCheck();

            if (flashTimer > 0f) flashTimer -= Time.deltaTime;
            if (blockTimer > 0f) blockTimer -= Time.deltaTime;

            bool blink = (int)(Time.time * 14f) % 2 == 0;
            Color c = baseColor;
            switch (state)
            {
                case State.SlamWindup:
                case State.DashWindup:
                case State.DashTurn:
                case State.WallCling:
                    c = blink ? telegraphColor : baseColor;
                    break;
                case State.Recover:
                    c = tiredColor;
                    break;
                case State.Enrage:
                    c = blink ? telegraphColor : Color.white;
                    break;
                case State.Dying:
                    c = blink ? Color.white : telegraphColor;
                    float k = Mathf.Clamp01(timer / 0.6f);   // shrink in the last 0.6 s
                    transform.localScale = new Vector3(Mathf.Abs(baseScale.x) * facing * k, baseScale.y * k, baseScale.z);
                    break;
            }
            if (flashTimer > 0f) c = Color.white;
            else if (blockTimer > 0f) c = blockColor;
            sprite.color = c;

            // Blade: raised and long when about to strike or striking
            if (blade != null)
            {
                bool striking = state == State.DashWindup || state == State.Dash || state == State.DashTurn ||
                                state == State.SlamWindup || state == State.WallCling || state == State.Dive;
                float len = striking ? 0.95f : 0.55f;
                blade.localScale = new Vector3(Mathf.MoveTowards(blade.localScale.x, len, Time.deltaTime * 4f), blade.localScale.y, 1f);
                blade.localPosition = new Vector3(0.35f + blade.localScale.x / 2f, striking ? 0.3f : 0.12f, 0f);
            }
        }

        public string ArtSet => "mantis";
        public string ArtClip
        {
            get
            {
                switch (state)
                {
                    case State.Intro: case State.Enrage: return "roar";
                    case State.SlamWindup: case State.DashWindup: case State.DashTurn: return "windup";
                    case State.SlamAir: case State.WallLeap: return "leap";
                    case State.Dash: return "dash";
                    case State.WallCling: return "cling";
                    case State.Dive: return "dive";
                    case State.Recover: case State.Dying: return "tired";
                    default: return body != null && Mathf.Abs(body.linearVelocity.x) > 0.3f ? "walk" : "idle";
                }
            }
        }

        void OnCollisionStay2D(Collision2D other)
        {
            if (state == State.Dormant || state == State.Dying || state == State.Dead) return;
            var health = other.collider.GetComponentInParent<PlayerHealth>();
            if (health != null) health.TakeDamage(contactDamage, transform.position);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(new Vector3(arenaLeft, floorY, 0f), new Vector3(arenaRight, floorY, 0f));
            Gizmos.DrawLine(new Vector3(arenaLeft, floorY, 0f), new Vector3(arenaLeft, floorY + clingHeight + 2f, 0f));
            Gizmos.DrawLine(new Vector3(arenaRight, floorY, 0f), new Vector3(arenaRight, floorY + clingHeight + 2f, 0f));
        }
    }
}
