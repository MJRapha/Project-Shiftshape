using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// The Gloamwing, boss of the Twilight Caves: a huge moth-bat that fights in the air. Waits hidden until its
    /// BossArena starts the fight, then flutters down from the dark.
    /// Most of the time it hovers high above the player: Flight (flaps + glide) is how you reach it.
    ///
    /// Phase 1:
    ///  - Swoop: flashes, then dives in an arc through where the player stands and pulls up low on the far side.
    ///    After the swoop it hangs low for a moment, tired: easy to hit from the ground.
    ///  - Echo Orbs: a fan of slow glowing orbs aimed at the player. They fly through ledges.
    ///  - Crystal Shriek: flies up under the ceiling and shrieks; crystals shake loose and fall (a mark shows where).
    /// Phase 2 (from half health, after a roar): faster, the swoop comes twice, more orbs, more crystals, and each
    ///  crystal sends a short shockwave both ways along the floor where it shatters.
    /// Touching it hurts.
    ///
    /// Setup (done in the arena scene): layer Enemy, Rigidbody2D (Dynamic, gravity 0), BoxCollider2D, AbsorbTarget
    /// (no Reward, knockback 0, Destroy On Death off), this script with the arena's walls, floor and ceiling.
    /// The body's sprite is used for wings, orbs and crystals, so a plain square works until there is art.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(AbsorbTarget))]
    public class GloamwingBoss : BossBase, IEnemyArt
    {
        enum State { Dormant, Intro, Hover, SwoopWindup, Swoop, OrbWindup, ShriekRise, ShriekWindup, Recover, Enrage, Dying, Dead }
        enum Attack { None, Swoop, Orbs, Shriek }

        [Header("Arena (world positions)")]
        [SerializeField] float arenaLeft = 1f;
        [SerializeField] float arenaRight = 39f;
        [Tooltip("Top of the arena floor.")]
        [SerializeField] float floorY = 1f;
        [Tooltip("Bottom of the arena ceiling.")]
        [SerializeField] float ceilingY = 23f;
        [SerializeField] LayerMask groundMask;

        [Header("General")]
        [SerializeField] int contactDamage = 1;
        [Tooltip("How high above the floor it hovers between attacks.")]
        [SerializeField] float hoverHeight = 10f;
        [Tooltip("How far to the side of the player it likes to hover.")]
        [SerializeField] float hoverOffset = 4f;
        [SerializeField] Vector2 flySpeed = new Vector2(7f, 9f);
        [Tooltip("Time hovering between attacks (phase 1 / phase 2).")]
        [SerializeField] Vector2 hoverTime = new Vector2(1.1f, 0.75f);
        [Tooltip("Phase 2 starts at this fraction of health.")]
        [SerializeField, Range(0.1f, 0.9f)] float phase2At = 0.5f;

        [Header("Swoop")]
        [SerializeField] Vector2 swoopWindup = new Vector2(0.65f, 0.45f);
        [SerializeField] Vector2 swoopDuration = new Vector2(1.05f, 0.85f);
        [Tooltip("Where the swoop ends, above the floor (low enough to hit from the ground).")]
        [SerializeField] float swoopEndHeight = 2.6f;
        [SerializeField] Vector2 swoopRecover = new Vector2(1.1f, 0.8f);

        [Header("Echo Orbs")]
        [SerializeField] Vector2 orbWindup = new Vector2(0.55f, 0.4f);
        [SerializeField] Vector2Int orbCount = new Vector2Int(3, 5);
        [Tooltip("Total angle of the fan, in degrees.")]
        [SerializeField] float orbSpread = 50f;
        [SerializeField] Vector2 orbSpeed = new Vector2(6f, 7.5f);
        [SerializeField] Vector2 orbRecover = new Vector2(0.7f, 0.5f);

        [Header("Crystal Shriek")]
        [SerializeField] Vector2 shriekWindup = new Vector2(0.6f, 0.45f);
        [SerializeField] Vector2Int crystals = new Vector2Int(5, 7);
        [SerializeField] float crystalWarnTime = 0.75f;
        [SerializeField] float crystalFallSpeed = 18f;
        [SerializeField] float shockwaveSpeed = 8f;
        [Tooltip("Phase 2: how far each crystal's shockwave runs each way.")]
        [SerializeField] float crystalWaveRange = 3.5f;
        [SerializeField] Vector2 shriekRecover = new Vector2(0.9f, 0.7f);

        [Header("Look")]
        [SerializeField] SpriteRenderer sprite;
        [SerializeField] Color telegraphColor = new Color(1f, 0.55f, 0.3f, 1f);
        [SerializeField] Color tiredColor = new Color(0.45f, 0.55f, 0.4f, 1f);
        [SerializeField] Color wingColor = new Color(0.45f, 0.35f, 0.65f, 1f);
        [SerializeField] Color orbColor = new Color(0.75f, 0.9f, 1f, 0.95f);
        [SerializeField] Color crystalColor = new Color(0.6f, 0.85f, 1f, 1f);
        [SerializeField] Color crystalMarkColor = new Color(0.6f, 0.85f, 1f, 0.6f);
        [SerializeField] Color shockwaveColor = new Color(0.7f, 0.6f, 1f, 0.9f);

        public override bool IsFighting => state != State.Dormant && state != State.Dead;

        Rigidbody2D body;
        BoxCollider2D col;
        AbsorbTarget target;
        Transform player;
        Transform wingFront, wingBack;

        State state = State.Dormant;
        Attack last1, last2;
        float timer;
        float stateTime;
        int facing = -1;
        int phase = 1;
        bool enragePending;
        int swoopsLeft;
        float flashTimer;
        float blockTimer;
        static readonly Color blockColor = new Color(0.55f, 0.6f, 0.68f, 1f);
        Color baseColor = Color.white;
        Vector3 baseScale;
        Vector2 swoopFrom, swoopMid, swoopTo;
        float hoverSide = 1f;
        float hoverSeed;

        float HalfWidth => col.bounds.extents.x;
        float HalfHeight => col.bounds.extents.y;
        float Pick(Vector2 perPhase) => phase == 1 ? perPhase.x : perPhase.y;
        int Pick(Vector2Int perPhase) => phase == 1 ? perPhase.x : perPhase.y;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            col = GetComponent<BoxCollider2D>();
            target = GetComponent<AbsorbTarget>();
            if (sprite == null) sprite = GetComponent<SpriteRenderer>();
            if (sprite != null) baseColor = sprite.color;
            baseScale = transform.localScale;

            body.freezeRotation = true;
            body.gravityScale = 0f;
            body.mass = 30f;

            BuildLook();
            target.Hit += _ => flashTimer = 0.08f;
            target.Blocked += () => blockTimer = 0.1f;
            target.Died += _ => StartDying();

            if (groundMask.value == 0)
                Debug.LogWarning("GloamwingBoss: Ground Mask is not set (use the Ground layer), its orbs won't stop at walls.", this);

            hoverSeed = Random.value * 10f;
            SetVisible(false);
        }

        void Start()
        {
            var p = FindFirstObjectByType<PlayerHealth>();
            if (p != null) player = p.transform;
        }

        /// <summary>Wings, head and eyes made from the body's sprite, so it reads as a creature before there is art.</summary>
        void BuildLook()
        {
            if (sprite == null) return;
            wingBack = Part("Wing Back", new Vector3(-0.55f, 0.2f, 0f), new Vector3(0.9f, 1.1f, 1f), wingColor * 0.8f, -1);
            wingFront = Part("Wing Front", new Vector3(0.1f, 0.25f, 0f), new Vector3(0.9f, 1.2f, 1f), wingColor, 1);
            Part("Head", new Vector3(0.5f, 0.1f, 0f), new Vector3(0.3f, 0.45f, 1f), baseColor * 0.9f, 2);
            Part("Eye", new Vector3(0.58f, 0.2f, 0f), new Vector3(0.09f, 0.09f, 1f), new Color(1f, 0.75f, 0.3f, 1f), 3);
            Part("Antenna", new Vector3(0.55f, 0.48f, 0f), new Vector3(0.05f, 0.35f, 1f), baseColor * 0.8f, 2);
        }

        Transform Part(string name, Vector3 localPos, Vector3 localScale, Color color, int orderOffset)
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
            body.position = new Vector2((arenaLeft + arenaRight) / 2f, ceilingY - HalfHeight - 0.3f);
            Face(player != null ? player.position.x : transform.position.x - 1f);
            Enter(State.Intro, 1.6f);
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
                    FlyTo(new Vector2((arenaLeft + arenaRight) / 2f, floorY + hoverHeight), 4f);
                    if (timer <= 0f)
                    {
                        CameraFollow2D.Shake(0.25f, 0.5f);
                        Enter(State.Enrage, 1f);   // a shriek before the fight
                    }
                    break;

                case State.Hover:
                    FlyTo(HoverPoint(), Pick(flySpeed));
                    if (player != null) Face(player.position.x);
                    if (timer <= 0f) NextAttack();
                    break;

                case State.SwoopWindup:
                    // Draws back a little before the dive
                    FlyTo(swoopFrom + new Vector2(-facing * 1.2f, 1f), 3f);
                    if (timer <= 0f) StartSwoop();
                    break;

                case State.Swoop:
                {
                    float duration = Pick(swoopDuration);
                    float t = Mathf.Clamp01((stateTime + dt) / duration);
                    // Ease in: slow to start, fastest at the bottom of the arc
                    Vector2 next = Bezier(swoopFrom, swoopMid, swoopTo, t);
                    body.linearVelocity = (next - body.position) / dt;
                    if (stateTime >= duration)
                    {
                        body.linearVelocity = Vector2.zero;
                        if (swoopsLeft > 0)
                        {
                            swoopsLeft--;
                            PrepareSwoop();
                            Enter(State.SwoopWindup, 0.3f);
                        }
                        else Enter(State.Recover, Pick(swoopRecover));
                    }
                    break;
                }

                case State.OrbWindup:
                    FlyTo(HoverPoint(), Pick(flySpeed) * 0.5f);
                    if (player != null) Face(player.position.x);
                    if (timer <= 0f)
                    {
                        FireOrbs();
                        Enter(State.Recover, Pick(orbRecover));
                    }
                    break;

                case State.ShriekRise:
                {
                    var top = new Vector2(Mathf.Clamp(body.position.x, arenaLeft + 6f, arenaRight - 6f), ceilingY - HalfHeight - 1f);
                    FlyTo(top, Pick(flySpeed) * 1.3f);
                    if (Vector2.Distance(body.position, top) < 0.4f || timer <= 0f) Enter(State.ShriekWindup, Pick(shriekWindup));
                    break;
                }

                case State.ShriekWindup:
                    body.linearVelocity = Vector2.zero;
                    if (timer <= 0f)
                    {
                        Shriek();
                        Enter(State.Recover, Pick(shriekRecover));
                    }
                    break;

                case State.Recover:
                    // Tired: hangs where it is, drifting down slowly
                    body.linearVelocity = Vector2.MoveTowards(body.linearVelocity, new Vector2(0f, -0.4f), 30f * dt);
                    if (body.position.y < floorY + HalfHeight + 1.2f) body.linearVelocity = new Vector2(body.linearVelocity.x, 0f);
                    if (timer <= 0f) Enter(State.Hover, Pick(hoverTime));
                    break;

                case State.Enrage:
                    body.linearVelocity = Vector2.MoveTowards(body.linearVelocity, Vector2.zero, 30f * dt);
                    if (timer <= 0f)
                    {
                        target.Invulnerable = false;
                        Enter(State.Hover, Pick(hoverTime));
                    }
                    break;

                case State.Dying:
                    // Falls out of the air
                    body.linearVelocity = new Vector2(0f, Mathf.Max(body.linearVelocity.y - 30f * dt, -12f));
                    if (body.position.y <= floorY + HalfHeight + 0.05f)
                        body.linearVelocity = Vector2.zero;
                    if (timer <= 0f) FinishDying();
                    break;
            }

            KeepInside();
        }

        /// <summary>Above the player and to one side, bobbing gently. Switches side now and then.</summary>
        Vector2 HoverPoint()
        {
            float px = player != null ? player.position.x : (arenaLeft + arenaRight) / 2f;
            float bob = Mathf.Sin((Time.time + hoverSeed) * 2.2f) * 0.6f;
            float x = Mathf.Clamp(px + hoverSide * hoverOffset, arenaLeft + HalfWidth + 1f, arenaRight - HalfWidth - 1f);
            return new Vector2(x, floorY + hoverHeight + bob);
        }

        void FlyTo(Vector2 point, float speed)
        {
            Vector2 to = point - body.position;
            Vector2 want = Vector2.ClampMagnitude(to * 3f, speed);
            body.linearVelocity = Vector2.MoveTowards(body.linearVelocity, want, 25f * Time.fixedDeltaTime);
        }

        void KeepInside()
        {
            var p = body.position;
            float minX = arenaLeft + HalfWidth, maxX = arenaRight - HalfWidth;
            float minY = floorY + HalfHeight, maxY = ceilingY - HalfHeight;
            if (p.x < minX || p.x > maxX || p.y < minY || p.y > maxY)
                body.position = new Vector2(Mathf.Clamp(p.x, minX, maxX), Mathf.Clamp(p.y, minY, maxY));
        }

        void NextAttack()
        {
            if (enragePending)
            {
                enragePending = false;
                phase = 2;
                target.Invulnerable = true;
                CameraFollow2D.Shake(0.35f, 0.6f);
                Enter(State.Enrage, 1.3f);
                return;
            }

            Attack choice;
            for (int tries = 0; ; tries++)
            {
                float r = Random.value;
                choice = r < 0.42f ? Attack.Swoop : r < 0.74f ? Attack.Orbs : Attack.Shriek;
                if (!(choice == last1 && choice == last2) && !(choice == Attack.Shriek && last1 == Attack.Shriek) || tries > 6) break;
            }
            last2 = last1;
            last1 = choice;
            hoverSide = -hoverSide;   // next time it hovers on the other side

            switch (choice)
            {
                case Attack.Swoop:
                    swoopsLeft = phase == 2 ? 1 : 0;
                    PrepareSwoop();
                    Enter(State.SwoopWindup, Pick(swoopWindup));
                    break;
                case Attack.Orbs:
                    Enter(State.OrbWindup, Pick(orbWindup));
                    break;
                case Attack.Shriek:
                    Enter(State.ShriekRise, 2f);
                    break;
            }
        }

        void PrepareSwoop()
        {
            swoopFrom = body.position;
            if (player != null) Face(player.position.x);
        }

        /// <summary>An arc from where it is, down through the player, up a little on the far side.</summary>
        void StartSwoop()
        {
            Vector2 start = body.position;
            float px = player != null ? player.position.x : (arenaLeft + arenaRight) / 2f;
            float py = player != null ? player.position.y : floorY + 1f;
            Face(px);

            float lowY = Mathf.Max(floorY + HalfHeight + 0.3f, py);
            float endX = Mathf.Clamp(px + facing * Mathf.Max(6f, Mathf.Abs(px - start.x)), arenaLeft + HalfWidth + 0.5f, arenaRight - HalfWidth - 0.5f);
            Vector2 end = new Vector2(endX, floorY + HalfHeight + swoopEndHeight);
            Vector2 bottom = new Vector2(px, lowY);
            // Control point so the curve passes through `bottom` at t = 0.5
            swoopFrom = start;
            swoopMid = 2f * bottom - 0.5f * (start + end);
            swoopTo = end;
            Enter(State.Swoop, Pick(swoopDuration));
        }

        void FireOrbs()
        {
            if (sprite == null || player == null) return;
            int count = Pick(orbCount);
            Vector2 from = body.position + new Vector2(facing * HalfWidth * 0.6f, 0f);
            Vector2 aim = ((Vector2)player.position - from).normalized;
            float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
            for (int i = 0; i < count; i++)
            {
                float a = (count == 1 ? 0f : -orbSpread / 2f + orbSpread * i / (count - 1)) + baseAngle;
                Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                BossOrb.Spawn(sprite.sprite, from, dir * Pick(orbSpeed), 1, arenaLeft, arenaRight, floorY, ceilingY, orbColor);
            }
            CameraFollow2D.Shake(0.1f, 0.15f);
        }

        void Shriek()
        {
            CameraFollow2D.Shake(0.3f, 0.4f);
            if (sprite == null) return;
            int count = Pick(crystals);
            float left = arenaLeft + 0.6f, right = arenaRight - 0.6f;
            var xs = new float[count];
            int placed = 0;
            if (player != null) xs[placed++] = Mathf.Clamp(player.position.x, left, right);
            for (int tries = 0; placed < count && tries < 60; tries++)
            {
                float x = Random.Range(left, right);
                bool ok = true;
                for (int i = 0; i < placed; i++) if (Mathf.Abs(xs[i] - x) < 2.8f) ok = false;
                if (ok) xs[placed++] = x;
            }
            for (int i = 0; i < placed; i++)
            {
                var crystal = FallingShard.Spawn(sprite.sprite, xs[i], ceilingY, floorY, crystalWarnTime + i * 0.1f, crystalFallSpeed, 1, crystalColor, crystalMarkColor);
                if (phase == 2) crystal.WithShockwave(crystalWaveRange, shockwaveSpeed, 0.6f, arenaLeft, arenaRight, shockwaveColor);
            }
        }

        // ================================================================ death

        void StartDying()
        {
            target.Invulnerable = true;
            HitStop.Trigger(0.2f);
            CameraFollow2D.Shake(0.4f, 0.8f);
            Enter(State.Dying, 1.6f);
        }

        void FinishDying()
        {
            state = State.Dead;
            SetVisible(false);
            if (sprite != null) StartCoroutine(Burst(transform.position, 16, wingColor, 0.9f));
            RaiseDefeated();
        }

        System.Collections.IEnumerator Burst(Vector3 center, int count, Color color, float duration)
        {
            var bits = new Transform[count];
            var vel = new Vector2[count];
            var size = new float[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Gloamwing Bit");
                go.transform.position = center + new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(-0.4f, 0.6f), 0f);
                size[i] = Random.Range(0.15f, 0.35f);
                go.transform.localScale = Vector3.one * size[i];
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite.sprite;
                sr.color = i % 3 == 0 ? new Color(1f, 0.85f, 0.5f, 1f) : color;
                sr.sortingOrder = sprite.sortingOrder + 4;
                bits[i] = go.transform;
                float a = Random.Range(0f, Mathf.PI * 2f);
                vel[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(3f, 8f);
            }
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = 1f - t / duration;
                for (int i = 0; i < count; i++)
                {
                    vel[i].y -= 8f * Time.deltaTime;   // dust: falls slowly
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
                if (state == State.Hover || state == State.Recover) NextAttack();
            }
        }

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

        public string ArtSet => "gloamwing";
        public string ArtClip
        {
            get
            {
                switch (state)
                {
                    case State.SwoopWindup: return "windup";
                    case State.Swoop: return "swoop";
                    case State.OrbWindup: return "cast";
                    case State.Intro: case State.ShriekWindup: case State.Enrage: return "shriek";
                    case State.Recover: case State.Dying: return "tired";
                    default: return "fly";
                }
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
                case State.SwoopWindup:
                case State.OrbWindup:
                case State.ShriekWindup:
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
                    float k = Mathf.Clamp01(timer / 0.6f);
                    transform.localScale = new Vector3(Mathf.Abs(baseScale.x) * facing * k, baseScale.y * k, baseScale.z);
                    break;
            }
            if (flashTimer > 0f) c = Color.white;
            else if (blockTimer > 0f) c = blockColor;
            sprite.color = c;

            // Wings: flap fast while flying, slow when tired, folded during the swoop
            if (wingFront != null && wingBack != null)
            {
                float speed = state == State.Recover ? 5f : state == State.Dying ? 2f : 14f;
                float flap = state == State.Swoop ? 0.45f : 0.75f + 0.45f * Mathf.Sin(Time.time * speed);
                wingFront.localScale = new Vector3(0.9f, 1.2f * flap, 1f);
                wingBack.localScale = new Vector3(0.9f, 1.1f * (1.5f - flap * 0.6f), 1f);
                wingFront.localPosition = new Vector3(0.1f, 0.25f + 0.25f * (flap - 0.75f), 0f);
            }
        }

        void OnCollisionEnter2D(Collision2D other) => Touch(other);
        void OnCollisionStay2D(Collision2D other) => Touch(other);

        void Touch(Collision2D other)
        {
            if (state == State.Dormant || state == State.Dying || state == State.Dead) return;
            var health = other.collider.GetComponentInParent<PlayerHealth>();
            if (health != null) health.TakeDamage(contactDamage, transform.position);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(new Vector3(arenaLeft, floorY, 0f), new Vector3(arenaRight, floorY, 0f));
            Gizmos.DrawLine(new Vector3(arenaLeft, ceilingY, 0f), new Vector3(arenaRight, ceilingY, 0f));
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(new Vector3(arenaLeft, floorY + hoverHeight, 0f), new Vector3(arenaRight, floorY + hoverHeight, 0f));
        }
    }
}
