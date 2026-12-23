using System;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Put on a donor enemy. When hurt below the threshold, and the player does not own the reward yet,
    /// it staggers and opens a "Shift Window" in which the player can hold Absorb to steal the ability.
    /// If the window expires the enemy recovers. If the player already owns the ability, it dies normally.
    /// Every enemy has one (ordinary enemies with no Reward), so this is also where enemies take damage and knockback.
    /// Enemy scripts should leave the velocity alone while IsKnockedBack is true.
    /// </summary>
    public class AbsorbTarget : MonoBehaviour
    {
        [SerializeField] AbilityData reward;
        [SerializeField] int maxHealth = 10;
        [SerializeField, Range(0.05f, 0.9f)] float staggerThreshold = 0.3f;
        [SerializeField] float shiftWindowDuration = 4f;
        [SerializeField, Range(0.1f, 1f)] float recoverHealthFraction = 0.5f;

        [Header("Knockback when hit")]
        [Tooltip("Speed the enemy is pushed away by a hit. 0 = never pushed.")]
        [SerializeField] float knockbackSpeed = 6f;
        [SerializeField] float knockbackTime = 0.12f;

        [Header("Death")]
        [Tooltip("Off for bosses: they play their own death and hide themselves.")]
        [SerializeField] bool destroyOnDeath = true;

        [Header("Shards (money)")]
        [Tooltip("Shards dropped when it dies or is absorbed. -1 = automatic: half its health, or twice its health for a boss.")]
        [SerializeField] int shardDrop = -1;

        [Header("Feedback")]
        [SerializeField] SpriteRenderer sprite;
        [SerializeField] Color staggerColor = new Color(0.6f, 1f, 1f);

        int health;
        float windowTimer;
        float knockbackTimer;
        Rigidbody2D body;
        Color baseColor = Color.white;

        public bool CanBeAbsorbed { get; private set; }
        /// <summary>Set by scripts (e.g. a boss during its intro or death): hits don't land.</summary>
        public bool Invulnerable { get; set; }
        public bool IsDead => health <= 0;
        public int Health => health;
        public int MaxHealth => maxHealth;
        public bool IsKnockedBack => knockbackTimer > 0f;
        public AbilityData Reward => reward;

        public event Action<AbsorbTarget> WindowOpened;
        public event Action<AbsorbTarget> WindowClosed;
        public event Action<AbsorbTarget> Absorbed;
        public event Action<AbsorbTarget> Died;
        /// <summary>A hit landed (after damage was applied). Argument: the damage.</summary>
        public event Action<int> Hit;
        /// <summary>A hit was refused because the target is <see cref="Invulnerable"/> (e.g. a roaring boss).</summary>
        public event Action Blocked;

        void Awake()
        {
            health = maxHealth;
            body = GetComponent<Rigidbody2D>();
            if (sprite == null) sprite = GetComponentInChildren<SpriteRenderer>();
            if (sprite != null) baseColor = sprite.color;
            // Pixel art for enemies whose script says which art it uses
            if (GetComponent<IEnemyArt>() != null && GetComponent<EnemySpriteAnimator>() == null)
                gameObject.AddComponent<EnemySpriteAnimator>();
            // Ordinary enemies stay in their room (bosses have their own arena)
            if (destroyOnDeath && GetComponent<EnemyRoomLeash>() == null)
                gameObject.AddComponent<EnemyRoomLeash>();
        }

        void Update()
        {
            if (!CanBeAbsorbed) return;

            windowTimer -= Time.deltaTime;
            if (windowTimer <= 0f) CloseWindow(recover: true);
        }

        void FixedUpdate()
        {
            if (knockbackTimer > 0f) knockbackTimer -= Time.fixedDeltaTime;
        }

        /// <summary>Call from attack code.</summary>
        /// <param name="knockbackDirection">Push direction (normalized here). Zero = no push.</param>
        /// <returns>true if the hit landed (false while staggered: invulnerable).</returns>
        public bool TakeHit(int damage, AbilityController attacker, Vector2 knockbackDirection = default)
        {
            if (Invulnerable && health > 0 && !CanBeAbsorbed) Blocked?.Invoke();
            if (CanBeAbsorbed || Invulnerable || health <= 0) return false;   // staggered, protected or already dead

            health = Mathf.Max(0, health - damage);
            Hit?.Invoke(damage);
            bool stealable = reward != null && attacker != null && !attacker.Has(reward);

            if (stealable && health <= Mathf.CeilToInt(maxHealth * staggerThreshold))
            {
                health = Mathf.Max(1, health);
                OpenWindow();
            }
            else if (health <= 0)
            {
                DropShards();
                Sfx.PlayAt(destroyOnDeath ? "enemy_die" : "boss_die", transform.position, 1f, destroyOnDeath ? 0.08f : 0f);
                var b = sprite != null ? sprite.bounds : new Bounds(transform.position, Vector3.one);
                Fx.DeathBurst(b.center, baseColor, destroyOnDeath ? Mathf.Max(b.size.x, b.size.y) : 3f);
                if (!destroyOnDeath) Fx.ScreenFlash(new Color(1f, 1f, 1f, 0.6f), 0.8f);
                Died?.Invoke(this);
                if (destroyOnDeath) Destroy(gameObject);
            }
            else if (body != null && knockbackSpeed > 0f && knockbackDirection != Vector2.zero)
            {
                body.linearVelocity = knockbackDirection.normalized * knockbackSpeed;
                knockbackTimer = knockbackTime;
            }
            return true;
        }

        /// <summary>Called by AbsorbInteractor when the hold completes.</summary>
        public bool CompleteAbsorb(AbilityController player)
        {
            if (!CanBeAbsorbed || player == null) return false;

            Sfx.Stop("absorb_charge");
            Sfx.Play("absorb", 1f, 0f);
            Fx.AbsorbComplete(sprite != null ? (Vector2)sprite.bounds.center : (Vector2)transform.position, player.transform);
            player.Unlock(reward);
            DropShards();
            Absorbed?.Invoke(this);
            Destroy(gameObject);   // TODO: play dissolve VFX / drop a corpse for lore
            return true;
        }

        /// <summary>Called by AbsorbInteractor when the player is hit mid-absorb: the enemy recovers at once.</summary>
        public void FailAbsorb()
        {
            if (CanBeAbsorbed) CloseWindow(recover: true);
        }

        /// <summary>Shards this enemy is worth (see Shard Drop).</summary>
        public int ShardValue => shardDrop >= 0 ? shardDrop
                               : destroyOnDeath ? Mathf.CeilToInt(maxHealth * 0.5f) : maxHealth * 2;

        void DropShards()
        {
            var c = sprite != null ? sprite.bounds.center : transform.position;
            ShardPickup.Spawn(c, ShardValue);
        }

        void OpenWindow()
        {
            CanBeAbsorbed = true;
            windowTimer = shiftWindowDuration;
            if (sprite != null) sprite.color = staggerColor;
            Sfx.PlayAt("stagger", transform.position, 1f, 0f);
            WindowOpened?.Invoke(this);
            // TODO: freeze enemy AI here (disable its state machine / set animator trigger)
        }

        void CloseWindow(bool recover)
        {
            CanBeAbsorbed = false;
            if (recover) health = Mathf.Max(1, Mathf.RoundToInt(maxHealth * recoverHealthFraction));
            if (sprite != null) sprite.color = baseColor;
            WindowClosed?.Invoke(this);
            // TODO: resume enemy AI
        }
    }
}
