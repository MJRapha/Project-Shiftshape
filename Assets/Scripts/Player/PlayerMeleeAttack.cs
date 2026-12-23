using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Melee attack in four directions (GDD base abilities). Press Attack (J / gamepad X):
    ///  - forward by default, up while holding Up, down while holding Down in the air.
    ///  - Down strike (pogo): hitting an enemy or a hazard (KillZone) below bounces the player up.
    ///  - Each enemy hit gives Essence, pushes the enemy back a little and freezes the game for a moment (hit stop).
    ///  - A forward hit pushes the player back slightly (recoil).
    /// A pixel-art slash (Resources/Characters/Effects/slash_*.png) plays where the hit lands; without those
    /// files a white rectangle flashes instead. PlayerSpriteAnimator reads LastDirection / LastSwingTime for the body.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader), typeof(AbilityController), typeof(PlayerController))]
    public class PlayerMeleeAttack : MonoBehaviour
    {
        public enum Direction { Forward, Up, Down }

        [SerializeField] int damage = 2;
        [SerializeField] float cooldown = 0.35f;
        [SerializeField] LayerMask enemyMask;

        [Header("Hit areas (relative to the player)")]
        [Tooltip("Centre of the forward hit. X is flipped to the side the player faces.")]
        [SerializeField] Vector2 hitOffset = new Vector2(0.7f, 0f);
        [SerializeField] Vector2 upOffset = new Vector2(0f, 0.95f);
        [SerializeField] Vector2 downOffset = new Vector2(0f, -0.95f);
        [Tooltip("The slash art is drawn for 0.65: its edge is where hits stop.")]
        [SerializeField] float hitRadius = 0.65f;

        [Header("Feel")]
        [Tooltip("The game freezes this long when a hit lands (GDD: 0.05 s).")]
        [SerializeField] float hitStop = 0.05f;
        [Tooltip("Upward speed after a down strike hits an enemy or a hazard. 14 bounces about 2.5 units.")]
        [SerializeField] float pogoVelocity = 14f;
        [Tooltip("Speed the player is pushed back after a forward hit lands. 0 = none.")]
        [SerializeField] float recoilSpeed = 4f;

        [Header("Essence")]
        [Tooltip("Essence gained for each enemy a swing hits.")]
        [SerializeField] int essencePerHit = 1;

        [Header("Slash visual")]
        [SerializeField] bool showSlash = true;
        [Tooltip("Colour of the fallback white rectangle (used only without the slash PNGs).")]
        [SerializeField] Color slashColor = new Color(1f, 1f, 1f, 0.6f);
        [Tooltip("How long the slash shows. The pixel-art slash plays its frames over this time.")]
        [SerializeField] float slashTime = 0.15f;

        PlayerInputReader input;
        AbilityController abilities;
        PlayerController player;
        PlayerEssence essence;        // optional
        AbsorbInteractor absorb;      // optional
        PlayerHeal heal;              // optional
        float cooldownTimer;

        /// <summary>Direction of the last swing, for the body animation.</summary>
        public Direction LastDirection { get; private set; }
        /// <summary>Time.time of the last swing (-10 before the first).</summary>
        public float LastSwingTime { get; private set; } = -10f;

        static readonly HashSet<AbsorbTarget> hitThisSwing = new HashSet<AbsorbTarget>();

        void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            abilities = GetComponent<AbilityController>();
            player = GetComponent<PlayerController>();
            essence = GetComponent<PlayerEssence>();
            absorb = GetComponent<AbsorbInteractor>();
            heal = GetComponent<PlayerHeal>();
        }

        void Update()
        {
            cooldownTimer -= Time.deltaTime;
            UpdateSlash();

            if (Time.timeScale == 0f) return;   // map open or hit stop: keep the press for later
            if (!input.ConsumeAttack() || cooldownTimer > 0f) return;
            if ((absorb != null && absorb.IsAbsorbing) || (heal != null && heal.IsHealing)) return;

            cooldownTimer = cooldown;
            Attack(ChooseDirection());
        }

        Direction ChooseDirection()
        {
            if (input.Vertical > 0.5f) return Direction.Up;
            if (input.Vertical < -0.5f && !player.Context.IsGrounded) return Direction.Down;   // down only in the air
            return Direction.Forward;
        }

        void Attack(Direction dir)
        {
            var ctx = player.Context;
            Vector2 center = (Vector2)transform.position + Offset(dir, ctx.Facing);
            LastDirection = dir;
            LastSwingTime = Time.time;

            bool landed = false;
            bool pogo = false;
            hitThisSwing.Clear();

            // All layers: enemies are filtered by enemyMask, hazards are found by their KillZone component
            var hits = Physics2D.OverlapCircleAll(center, hitRadius);
            foreach (var h in hits)
            {
                if (((1 << h.gameObject.layer) & enemyMask.value) != 0)
                {
                    var target = h.GetComponentInParent<AbsorbTarget>();
                    if (target == null || !hitThisSwing.Add(target)) continue;

                    if (target.TakeHit(damage, abilities, Knockback(dir, ctx.Facing)))
                    {
                        landed = true;
                        // sparks where the swing meets the enemy, thrown the way it was going
                        Vector2 at = h.ClosestPoint(center);
                        Vector2 swing = dir == Direction.Up ? Vector2.up : dir == Direction.Down ? Vector2.down : new Vector2(ctx.Facing, 0f);
                        Fx.HitSparks(at, swing, h.bounds.size.x > 2.2f);
                        if (essence != null) essence.Add(essencePerHit);
                    }
                    if (dir == Direction.Down) pogo = true;   // bounce even off a staggered (invulnerable) enemy
                }
                else if (dir == Direction.Down && h.GetComponentInParent<KillZone>() != null)
                {
                    pogo = true;
                }
            }

            if (landed) HitStop.Trigger(hitStop);
            Sfx.Play(landed ? (pogo ? "pogo" : "attack_hit") : pogo ? "pogo" : "attack");

            if (pogo)
            {
                var v = ctx.Velocity;
                v.y = pogoVelocity;
                ctx.Velocity = v;
            }
            else if (landed && dir == Direction.Forward && recoilSpeed > 0f)
            {
                var v = ctx.Velocity;
                v.x = -ctx.Facing * recoilSpeed;
                ctx.Velocity = v;
                ctx.LockControl(0.06f);
            }

            ShowSlash(center, dir);
        }

        Vector2 Offset(Direction dir, int facing)
        {
            switch (dir)
            {
                case Direction.Up: return upOffset;
                case Direction.Down: return downOffset;
                default: return new Vector2(hitOffset.x * facing, hitOffset.y);
            }
        }

        static Vector2 Knockback(Direction dir, int facing)
        {
            switch (dir)
            {
                case Direction.Up: return Vector2.up;
                case Direction.Down: return Vector2.zero;   // the player bounces instead
                default: return new Vector2(facing, 0f);
            }
        }

        // ---------------------------------------------------------------- slash visual

        static Sprite whiteSprite;
        static Sprite[] slashFrames;   // loaded once from Resources; empty = use the white rectangle
        GameObject slash;
        SpriteRenderer slashRenderer;
        Vector2 slashOffset;
        float slashShownAt;

        void ShowSlash(Vector2 center, Direction dir)
        {
            if (!showSlash) return;
            if (slashFrames == null) slashFrames = LoadSlashFrames();

            if (slash == null)
            {
                slash = new GameObject("Attack Slash");
                slashRenderer = slash.AddComponent<SpriteRenderer>();
                slashRenderer.sortingOrder = 100;
            }

            if (slashFrames.Length > 0)
            {
                // The crescent is drawn bulging right: turned up or down, mirrored when facing left
                slash.transform.localScale = Vector3.one;
                float angle = dir == Direction.Up ? 90f : dir == Direction.Down ? -90f : 0f;
                slash.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                slashRenderer.flipX = dir == Direction.Forward && player.Context.Facing < 0;
                slashRenderer.color = Color.white;
                slashRenderer.sprite = slashFrames[0];
            }
            else
            {
                float d = hitRadius * 2f;
                slash.transform.localScale = dir == Direction.Forward ? new Vector3(d * 0.5f, d, 1f) : new Vector3(d, d * 0.5f, 1f);
                slash.transform.rotation = Quaternion.identity;
                slashRenderer.flipX = false;
                slashRenderer.sprite = WhiteSprite();
                slashRenderer.color = slashColor;
            }

            slashOffset = center - (Vector2)transform.position;
            slash.transform.position = center;
            slash.SetActive(true);
            slashShownAt = Time.unscaledTime;   // unscaled: keeps playing through the hit stop
        }

        void UpdateSlash()
        {
            if (slash == null || !slash.activeSelf) return;
            slash.transform.position = (Vector2)transform.position + slashOffset;   // follow the player

            float t = (Time.unscaledTime - slashShownAt) / Mathf.Max(0.01f, slashTime);
            if (t >= 1f)
            {
                slash.SetActive(false);
                return;
            }
            if (slashFrames.Length > 0)
                slashRenderer.sprite = slashFrames[Mathf.Min(slashFrames.Length - 1, (int)(t * slashFrames.Length))];
        }

        static Sprite[] LoadSlashFrames()
        {
            var list = new List<Sprite>();
            foreach (var s in Resources.LoadAll<Sprite>("Characters/Effects"))
                if (s.name.StartsWith("slash_")) list.Add(s);
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return list.ToArray();
        }

        static Sprite WhiteSprite()
        {
            if (whiteSprite != null) return whiteSprite;
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            return whiteSprite;
        }

        void OnDestroy()
        {
            if (slash != null) Destroy(slash);
        }

        void OnDrawGizmosSelected()
        {
            int facing = Application.isPlaying && player != null && player.Context != null ? player.Context.Facing : 1;
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position + (Vector3)Offset(Direction.Forward, facing), hitRadius);
            Gizmos.color = new Color(1f, 0.5f, 0f);
            Gizmos.DrawWireSphere(transform.position + (Vector3)upOffset, hitRadius);
            Gizmos.DrawWireSphere(transform.position + (Vector3)downOffset, hitRadius);
        }
    }
}
