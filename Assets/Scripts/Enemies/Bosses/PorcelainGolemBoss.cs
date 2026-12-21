using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// The Porcelain Golem, boss of the Porcelain Quarry. Waits hidden until its BossArena starts the fight, then drops in.
    ///
    /// Phase 1:
    ///  - Shard Rain: raises its fists and slams the floor; porcelain shards shake loose from the ceiling (one over the
    ///    player) and fall. A mark on the floor shows where each will land.
    ///  - Shoulder Charge: flashes, then charges at the far wall (jump over it, or get on a ledge). Crashing into the
    ///    wall stuns it for a while (dull green: hit it) and knocks a few more shards loose.
    ///  - Stomp: a short hop toward the player; landing sends a shockwave both ways along the floor.
    /// Phase 2 (from half health, after a roar): it grows a porcelain shell that blocks every hit. The shell breaks when
    ///  it crashes into a wall, or when the player hits its back with Armored Dash (from the front the shell holds).
    ///  Shell broken = stunned and open to hits; when the shell grows back it sends a shockwave both ways.
    ///  Everything is faster, the rain is heavier and the stomp comes twice.
    /// Touching it hurts, except when dashing into it while its shell is broken or into its back.
    ///
    /// Setup (done in the arena scene): layer Enemy, Rigidbody2D (Dynamic), BoxCollider2D, AbsorbTarget
    /// (no Reward, knockback 0, Destroy On Death off), this script with the arena's walls, floor and ceiling.
    /// The body's sprite is used for its parts, shards and shockwaves, so a plain square works until there is art.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(AbsorbTarget))]
    public class PorcelainGolemBoss : BossBase, IEnemyArt
    {
        enum State { Dormant, Intro, Idle, RainWindup, Rain, ChargeWindup, Charge, Stunned, StompWindup, StompAir, Recover, Enrage, Dying, Dead }
        enum Attack { None, Rain, Charge, Stomp }

        [Header("Arena (world positions)")]
        [Tooltip("Inner face of the arena's left wall (or the gate).")]
        [SerializeField] float arenaLeft = 5f;
        [Tooltip("Inner face of the arena's right wall.")]
        [SerializeField] float arenaRight = 35f;
        [Tooltip("Top of the arena floor.")]
        [SerializeField] float floorY = 1f;
        [Tooltip("Bottom of the arena ceiling (where shards hang).")]
        [SerializeField] float ceilingY = 17f;
        [SerializeField] LayerMask groundMask;

        [Header("General")]
        [SerializeField] float gravityScale = 4f;
        [SerializeField] int contactDamage = 1;
        [Tooltip("Walk speed toward the player between attacks.")]
        [SerializeField] float walkSpeed = 1.6f;
        [Tooltip("Pause between attacks (phase 1 / phase 2).")]
        [SerializeField] Vector2 idleTime = new Vector2(0.7f, 0.42f);
        [Tooltip("Phase 2 starts at this fraction of health.")]
        [SerializeField, Range(0.1f, 0.9f)] float phase2At = 0.5f;

        [Header("Shard Rain")]
        [SerializeField] Vector2 rainWindup = new Vector2(0.7f, 0.5f);
        [Tooltip("Shards per slam (phase 1 / phase 2).")]
        [SerializeField] Vector2Int rainShards = new Vector2Int(5, 8);
        [Tooltip("How long a shard shakes before it falls.")]
        [SerializeField] float shardWarnTime = 0.6f;
        [SerializeField] float shardFallSpeed = 18f;
        [SerializeField] int shardDamage = 1;
        [SerializeField] Vector2 rainRecover = new Vector2(1f, 0.7f);

        [Header("Shoulder Charge")]
        [SerializeField] Vector2 chargeWindup = new Vector2(0.75f, 0.55f);
        [SerializeField] Vector2 chargeSpeed = new Vector2(16f, 19f);
        [Tooltip("Shards knocked loose when it crashes into a wall.")]
        [SerializeField] int crashShards = 3;
        [Tooltip("Stunned after a crash (and after its shell breaks).")]
        [SerializeField] Vector2 stunTime = new Vector2(1.2f, 1.6f);

        [Header("Stomp")]
        [SerializeField] Vector2 stompWindup = new Vector2(0.45f, 0.35f);
        [SerializeField] float stompHeight = 2.5f;
        [Tooltip("Furthest a stomp hops toward the player.")]
        [SerializeField] float stompReach = 7f;
        [SerializeField] float shockwaveSpeed = 8f;
        [SerializeField] float shockwaveHeight = 0.8f;
        [SerializeField] Vector2 stompRecover = new Vector2(0.8f, 0.6f);

        [Header("Look")]
        [SerializeField] SpriteRenderer sprite;
        [SerializeField] Color telegraphColor = new Color(1f, 0.45f, 0.3f, 1f);
        [SerializeField] Color tiredColor = new Color(0.45f, 0.55f, 0.4f, 1f);
        [SerializeField] Color shellColor = new Color(0.95f, 0.94f, 0.9f, 0.75f);
        [SerializeField] Color shardColor = new Color(0.95f, 0.93f, 0.88f, 1f);
        [SerializeField] Color shardMarkColor = new Color(1f, 0.5f, 0.35f, 0.7f);
        [SerializeField] Color shockwaveColor = new Color(1f, 0.85f, 0.6f, 0.9f);

        public override bool IsFighting => state != State.Dormant && state != State.Dead;

        Rigidbody2D body;
        BoxCollider2D col;
        AbsorbTarget target;
        Transform player;
        PlayerController playerController;
        Transform head, fistFront, fistBack, shell;

        State state = State.Dormant;
        Attack last1, last2;
        float timer;
        float stateTime;
        int facing = -1;
        int phase = 1;
        bool enragePending;
        bool armored;
        bool toldAboutBack;
        int stompsLeft;
        float flashTimer;
        float blockTimer;
        static readonly Color blockColor = new Color(0.55f, 0.6f, 0.68f, 1f);
        Color baseColor = Color.white;
        Vector3 baseScale;

        float HalfWidth => col.bounds.extents.x;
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
            body.mass = 60f;   // the player can't shove it around
            col.sharedMaterial = new PhysicsMaterial2D("GolemNoFriction") { friction = 0f, bounciness = 0f };

            BuildLook();
            target.Hit += _ => flashTimer = 0.08f;
            target.Blocked += () => blockTimer = 0.1f;
            target.Died += _ => StartDying();

            if (groundMask.value == 0)
                Debug.LogWarning("PorcelainGolemBoss: Ground Mask is not set (use the Ground layer), it can't tell when it lands.", this);

            SetVisible(false);
        }

        void Start()
        {
            var p = FindFirstObjectByType<PlayerHealth>();
            if (p != null)
            {
                player = p.transform;
                playerController = p.GetComponent<PlayerController>();
            }
        }

        /// <summary>Head, fists and a porcelain shell made from the body's sprite, so it reads as a golem before there is art.</summary>
        void BuildLook()
        {
            if (sprite == null) return;
            head = Part("Head", new Vector3(0.12f, 0.62f, 0f), new Vector3(0.42f, 0.3f, 1f), baseColor * new Color(0.9f, 0.9f, 0.95f, 1f));
            Part("Eye", new Vector3(0.26f, 0.65f, 0f), new Vector3(0.12f, 0.07f, 1f), new Color(1f, 0.6f, 0.25f, 1f), 2);
            fistFront = Part("Fist Front", new Vector3(0.55f, -0.05f, 0f), new Vector3(0.3f, 0.3f, 1f), baseColor * 0.85f);
            fistBack = Part("Fist Back", new Vector3(-0.55f, -0.05f, 0f), new Vector3(0.3f, 0.3f, 1f), baseColor * 0.75f, -1);
            shell = Part("Shell", Vector3.zero, new Vector3(1.12f, 1.1f, 1f), shellColor, 3);
            shell.gameObject.SetActive(false);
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
                        Enter(State.Enrage, 1f);   // a roar before the fight
                    }
                    else if (timer <= 0f) Enter(State.Idle, 0.3f);
                    break;

                case State.Idle:
                    if (player != null)
                    {
                        Face(player.position.x);
                        float dx = player.position.x - transform.position.x;
                        body.linearVelocity = new Vector2(Mathf.Abs(dx) > 3f ? Mathf.Sign(dx) * walkSpeed : 0f, body.linearVelocity.y);
                    }
                    if (timer <= 0f) NextAttack();
                    break;

                case State.RainWindup:
                    StopX();
                    if (timer <= 0f)
                    {
                        Land(waves: false);
                        ShardRain(phase == 1 ? rainShards.x : rainShards.y, aimAtPlayer: true);
                        Enter(State.Rain, 0.25f);
                    }
                    break;

                case State.Rain:
                    StopX();
                    if (timer <= 0f) Enter(State.Recover, Pick(rainRecover));
                    break;

                case State.ChargeWindup:
                    StopX();
                    if (timer <= 0f) Enter(State.Charge, 3f);
                    break;

                case State.Charge:
                {
                    body.linearVelocity = new Vector2(facing * Pick(chargeSpeed), body.linearVelocity.y);
                    bool atWall = facing > 0 ? transform.position.x >= arenaRight - HalfWidth - 0.2f
                                             : transform.position.x <= arenaLeft + HalfWidth + 0.2f;
                    if (atWall) Crash();
                    else if (timer <= 0f) Enter(State.Recover, Pick(stompRecover));
                    break;
                }

                case State.Stunned:
                    StopX();
                    if (timer <= 0f)
                    {
                        if (phase == 2)
                        {
                            SetArmor(true);   // the shell grows back, with a shockwave: don't stand next to it
                            Land(waves: true);
                        }
                        Enter(State.Idle, Pick(idleTime));
                    }
                    break;

                case State.StompWindup:
                    StopX();
                    if (timer <= 0f) Hop();
                    break;

                case State.StompAir:
                    if (stateTime > 0.15f && body.linearVelocity.y <= 0.1f && Grounded())
                    {
                        Land(waves: true);
                        if (stompsLeft > 0)
                        {
                            stompsLeft--;
                            Enter(State.StompWindup, 0.25f);
                        }
                        else Enter(State.Recover, Pick(stompRecover));
                    }
                    else if (stateTime > 3f) Enter(State.Recover, Pick(stompRecover));
                    break;

                case State.Recover:
                    body.linearVelocity = new Vector2(Mathf.MoveTowards(body.linearVelocity.x, 0f, 40f * dt), body.linearVelocity.y);
                    if (timer <= 0f) Enter(State.Idle, Pick(idleTime));
                    break;

                case State.Enrage:
                    StopX();
                    if (timer <= 0f)
                    {
                        if (phase == 2) SetArmor(true);
                        else target.Invulnerable = false;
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
                ShardRain(3, aimAtPlayer: false);
                Enter(State.Enrage, 1.4f);
                return;
            }

            float distance = player != null ? Mathf.Abs(player.position.x - transform.position.x) : 0f;
            Attack choice;
            for (int tries = 0; ; tries++)
            {
                float r = Random.value;
                if (phase == 1) choice = distance > 8f ? (r < 0.5f ? Attack.Charge : r < 0.8f ? Attack.Rain : Attack.Stomp)
                                                       : (r < 0.4f ? Attack.Stomp : r < 0.75f ? Attack.Rain : Attack.Charge);
                // Armored, the charge is the way to break the shell: it comes more often
                else choice = r < 0.42f ? Attack.Charge : r < 0.72f ? Attack.Rain : Attack.Stomp;
                if (!(choice == last1 && choice == last2) || tries > 5) break;
            }
            last2 = last1;
            last1 = choice;

            switch (choice)
            {
                case Attack.Rain:
                    Enter(State.RainWindup, Pick(rainWindup));
                    break;
                case Attack.Charge:
                    // Charge at the wall behind the player
                    if (player != null) Face(player.position.x);
                    Enter(State.ChargeWindup, Pick(chargeWindup));
                    break;
                case Attack.Stomp:
                    stompsLeft = phase == 2 ? 1 : 0;
                    Enter(State.StompWindup, Pick(stompWindup));
                    break;
            }
        }

        void Hop()
        {
            float tx = player != null ? player.position.x : transform.position.x;
            tx = Mathf.Clamp(tx, transform.position.x - stompReach, transform.position.x + stompReach);
            tx = Mathf.Clamp(tx, arenaLeft + HalfWidth + 0.5f, arenaRight - HalfWidth - 0.5f);

            float vy = Mathf.Sqrt(2f * Gravity * stompHeight);
            float flight = 2f * vy / Gravity;
            body.linearVelocity = new Vector2((tx - transform.position.x) / flight, vy);
            Face(tx);
            Enter(State.StompAir, 3f);
        }

        void Crash()
        {
            StopX();
            CameraFollow2D.Shake(0.35f, 0.4f);
            ShardRain(crashShards, aimAtPlayer: false);
            if (armored) BreakArmor(fromDash: false);
            else Enter(State.Stunned, Pick(stunTime));
        }

        void Land(bool waves)
        {
            StopX();
            CameraFollow2D.Shake(0.25f, 0.25f);
            if (!waves || sprite == null) return;
            var start = new Vector2(transform.position.x, floorY);
            BossShockwave.Spawn(sprite.sprite, start + new Vector2(HalfWidth, 0f), 1, shockwaveSpeed, shockwaveHeight, 1, arenaLeft, arenaRight, shockwaveColor);
            BossShockwave.Spawn(sprite.sprite, start - new Vector2(HalfWidth, 0f), -1, shockwaveSpeed, shockwaveHeight, 1, arenaLeft, arenaRight, shockwaveColor);
        }

        /// <summary>Shards fall across the arena, spread out so there is always room between them; one over the player if aimed.</summary>
        void ShardRain(int count, bool aimAtPlayer)
        {
            if (sprite == null || count <= 0) return;
            float left = arenaLeft + 0.6f, right = arenaRight - 0.6f;
            var xs = new float[count];
            int placed = 0;
            if (aimAtPlayer && player != null) xs[placed++] = Mathf.Clamp(player.position.x, left, right);
            for (int tries = 0; placed < count && tries < 60; tries++)
            {
                float x = Random.Range(left, right);
                bool ok = true;
                for (int i = 0; i < placed; i++) if (Mathf.Abs(xs[i] - x) < 2.6f) ok = false;
                if (ok) xs[placed++] = x;
            }
            for (int i = 0; i < placed; i++)
            {
                float warn = shardWarnTime + i * 0.12f;   // they come down one after another, not all at once
                FallingShard.Spawn(sprite.sprite, xs[i], ceilingY, floorY, warn, shardFallSpeed, shardDamage, shardColor, shardMarkColor);
            }
        }

        // ================================================================ the shell (phase 2)

        void SetArmor(bool on)
        {
            armored = on;
            target.Invulnerable = on;
            if (shell != null) shell.gameObject.SetActive(on);
        }

        void BreakArmor(bool fromDash)
        {
            if (!armored) return;
            SetArmor(false);
            HitStop.Trigger(0.08f);
            CameraFollow2D.Shake(0.3f, 0.35f);
            if (sprite != null) StartCoroutine(Burst(transform.position, 10, shellColor, 0.5f));
            if (GameHUD.Instance != null) GameHUD.Instance.Message(fromDash ? "The shell shatters!" : "The shell cracks!", 1.2f);
            Enter(State.Stunned, Pick(stunTime));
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
            if (sprite != null) StartCoroutine(Burst(transform.position, 16, baseColor, 0.9f));
            RaiseDefeated();
        }

        /// <summary>Pieces flying off (the shell breaking, or the golem bursting).</summary>
        System.Collections.IEnumerator Burst(Vector3 center, int count, Color color, float duration)
        {
            var bits = new Transform[count];
            var vel = new Vector2[count];
            var size = new float[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Golem Bit");
                go.transform.position = center + new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(-0.5f, 1f), 0f);
                size[i] = Random.Range(0.18f, 0.4f);
                go.transform.localScale = Vector3.one * size[i];
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite.sprite;
                sr.color = i % 3 == 0 ? Color.white : color;
                sr.sortingOrder = sprite.sortingOrder + 4;
                bits[i] = go.transform;
                float a = Random.Range(0.15f, Mathf.PI - 0.15f);
                vel[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(5f, 11f);
            }
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = 1f - t / duration;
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

        // ================================================================ helpers

        void OnHealthCheck()
        {
            if (phase == 1 && !enragePending && target.Health <= Mathf.CeilToInt(target.MaxHealth * phase2At))
            {
                enragePending = true;
                target.Invulnerable = true;   // no free damage between crossing 50% and the roar
                if (state == State.Idle || state == State.Recover || state == State.Stunned) NextAttack();   // roar right away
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

        bool PlayerDashing => playerController != null && playerController.Context != null && playerController.Context.IsDashing;

        // ================================================================ look

        // In phase 2 it wears its shell: the armor_ clips
        public string ArtSet => "golem";
        public string ArtClip
        {
            get
            {
                string clip;
                switch (state)
                {
                    case State.Intro: case State.Enrage: clip = "roar"; break;
                    case State.RainWindup: case State.StompWindup: clip = "raise"; break;
                    case State.Rain: clip = "slam"; break;
                    case State.ChargeWindup: clip = "windup"; break;
                    case State.Charge: clip = "charge"; break;
                    case State.StompAir: clip = "leap"; break;
                    case State.Stunned: case State.Dying: clip = "stunned"; break;
                    case State.Recover: clip = "tired"; break;
                    default: clip = body != null && Mathf.Abs(body.linearVelocity.x) > 0.3f ? "walk" : "idle"; break;
                }
                return armored ? "armor_" + clip : clip;
            }
        }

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
                case State.RainWindup:
                case State.ChargeWindup:
                case State.StompWindup:
                    c = blink ? telegraphColor : baseColor;
                    break;
                case State.Recover:
                case State.Stunned:
                    c = tiredColor;
                    break;
                case State.Enrage:
                    c = blink ? telegraphColor : Color.white;
                    break;
                case State.Dying:
                    c = blink ? Color.white : telegraphColor;
                    float k = Mathf.Clamp01(timer / 0.6f);
                    transform.localScale = new Vector3(Mathf.Abs(baseScale.x) * facing * k, baseScale.y * k, baseScale.z);
                    break;
            }
            if (flashTimer > 0f) c = Color.white;
            else if (blockTimer > 0f) c = blockColor;
            sprite.color = c;

            // Fists: raised for the slam, forward for the charge, down otherwise
            if (fistFront != null && fistBack != null)
            {
                float y = state == State.RainWindup ? 0.62f : state == State.ChargeWindup || state == State.Charge ? 0.15f : -0.05f;
                float x = state == State.ChargeWindup || state == State.Charge ? 0.68f : 0.55f;
                fistFront.localPosition = Vector3.MoveTowards(fistFront.localPosition, new Vector3(x, y, 0f), Time.deltaTime * 4f);
                fistBack.localPosition = Vector3.MoveTowards(fistBack.localPosition, new Vector3(-0.55f, y, 0f), Time.deltaTime * 4f);
            }
            if (shell != null && armored)
            {
                float pulse = 1.1f + 0.02f * Mathf.Sin(Time.time * 4f);
                shell.localScale = new Vector3(pulse + 0.02f, pulse, 1f);
            }
        }

        void OnCollisionEnter2D(Collision2D other) => Touch(other);
        void OnCollisionStay2D(Collision2D other) => Touch(other);

        void Touch(Collision2D other)
        {
            if (state == State.Dormant || state == State.Dying || state == State.Dead) return;
            var health = other.collider.GetComponentInParent<PlayerHealth>();
            if (health == null) return;

            // Armored Dash: into its back it breaks the shell; from the front the shell holds and it hurts as usual
            if (PlayerDashing)
            {
                if (!armored) return;
                bool fromBehind = Mathf.Sign(health.transform.position.x - transform.position.x) != facing;
                if (fromBehind)
                {
                    BreakArmor(fromDash: true);
                    return;
                }
                blockTimer = 0.15f;
                if (GameHUD.Instance != null && !toldAboutBack)
                {
                    toldAboutBack = true;
                    GameHUD.Instance.Message("The shell holds. Strike it from behind!", 2f);
                }
            }
            health.TakeDamage(contactDamage, transform.position);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(new Vector3(arenaLeft, floorY, 0f), new Vector3(arenaRight, floorY, 0f));
            Gizmos.DrawLine(new Vector3(arenaLeft, ceilingY, 0f), new Vector3(arenaRight, ceilingY, 0f));
            Gizmos.DrawLine(new Vector3(arenaLeft, floorY, 0f), new Vector3(arenaLeft, ceilingY, 0f));
            Gizmos.DrawLine(new Vector3(arenaRight, floorY, 0f), new Vector3(arenaRight, ceilingY, 0f));
        }
    }
}
