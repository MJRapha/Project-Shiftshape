using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shiftshape
{
    /// <summary>
    /// Player health, damage with knockback + invulnerability frames, and a simple respawn.
    /// Taking damage interrupts an Absorb in progress, and the enemy recovers (GDD rule). It also cancels healing.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerHealth : MonoBehaviour
    {
        [SerializeField] int maxHealth = 5;
        [SerializeField] float invulnerabilityTime = 1f;
        [SerializeField] Vector2 knockback = new Vector2(8f, 6f);
        [SerializeField] float knockbackControlLock = 0.25f;

        public int Current { get; private set; }
        public int Max => maxHealth + BonusHearts;
        /// <summary>Extra hearts from upgrades (saved).</summary>
        public int BonusHearts { get; private set; }
        public bool IsFull => Current >= Max;
        /// <summary>True while a move makes the player untouchable (an upgraded form's dash or dive).</summary>
        public bool Immune => Time.time < immuneUntil;
        /// <summary>True for a moment after taking damage (the hurt frame).</summary>
        public bool RecentlyHurt => invulnTimer > invulnerabilityTime - 0.3f;
        float immuneUntil;

        /// <summary>No damage for the next few seconds. Moves call it every physics step while they last.</summary>
        public void GrantImmunity(float seconds) => immuneUntil = Mathf.Max(immuneUntil, Time.time + seconds);

        /// <summary>(current, max)</summary>
        public event Action<int, int> Changed;
        public event Action Died;

        PlayerController player;
        AbsorbInteractor absorb;
        PlayerHeal heal;
        SpriteRenderer sprite;
        Vector3 spawnPoint;
        string spawnScene;      // room (scene) of the spawn point: the last bench
        Vector3 hazardPoint;    // where spikes and pits send you back to: where you entered the room
        float invulnTimer;

        void Awake()
        {
            player = GetComponent<PlayerController>();
            absorb = GetComponent<AbsorbInteractor>();
            heal = GetComponent<PlayerHeal>();
            sprite = GetComponentInChildren<SpriteRenderer>();

            Current = Max;
            spawnPoint = transform.position;
            spawnScene = SceneManager.GetActiveScene().name;
            hazardPoint = transform.position;
        }

        void Update()
        {
            if (invulnTimer <= 0f) return;

            invulnTimer -= Time.deltaTime;
            if (sprite != null)
                sprite.enabled = invulnTimer <= 0f || ((int)(invulnTimer * 20f) % 2 == 0);   // blink
        }

        /// <param name="sourcePosition">Where the hit came from, used for knockback direction.</param>
        /// <returns>true if the damage was applied.</returns>
        public bool TakeDamage(int damage, Vector2 sourcePosition)
        {
            if (invulnTimer > 0f || Immune || Current <= 0) return false;

            Current = Mathf.Max(0, Current - damage);
            invulnTimer = invulnerabilityTime;

            if (absorb != null) absorb.Interrupt();
            if (heal != null) heal.Interrupt();

            float dir = Mathf.Sign(transform.position.x - sourcePosition.x);
            if (dir == 0f) dir = 1f;
            player.Context.Velocity = new Vector2(dir * knockback.x, knockback.y);
            player.Context.LockControl(knockbackControlLock);

            Changed?.Invoke(Current, Max);

            Sfx.Play(Current <= 0 ? "die" : "hurt", 1f, 0.02f);
            Fx.PlayerHurt(transform.position);
            if (Current <= 0) Die();
            return true;
        }

        void Die()
        {
            Died?.Invoke();

            // Back to the last bench. Its room is (re)loaded, so the enemies there reset.
            // Stolen abilities are kept (it's a Metroidvania). TODO: drop a shade...
            Current = Max;
            invulnTimer = invulnerabilityTime;
            Changed?.Invoke(Current, Max);

            var transition = RoomTransition.Instance;
            if (transition != null) transition.LoadAt(spawnScene, spawnPoint);
            else RespawnAtSpawn();
        }

        /// <summary>Moves the player to the spawn point. Only valid while the spawn point's room is the loaded one.</summary>
        public void RespawnAtSpawn()
        {
            transform.position = spawnPoint;
            player.Context.Velocity = Vector2.zero;
            hazardPoint = spawnPoint;
        }

        /// <summary>Back to where the player entered this room (spikes, pits). Keeps the current health.</summary>
        public void RespawnAtHazardPoint()
        {
            transform.position = hazardPoint;
            player.Context.Velocity = Vector2.zero;
        }

        public Vector3 SpawnPoint => spawnPoint;
        public string SpawnScene => spawnScene;

        /// <param name="scene">Room the point is in. Null = the room loaded now.</param>
        public void SetSpawnPoint(Vector3 position, string scene = null)
        {
            spawnPoint = position;
            spawnScene = string.IsNullOrEmpty(scene) ? SceneManager.GetActiveScene().name : scene;
        }

        /// <summary>Set by RoomTransition each time the player arrives in a room.</summary>
        public void SetHazardPoint(Vector3 position) => hazardPoint = position;

        /// <summary>Restores up to `amount` hearts. Returns false if already full.</summary>
        public bool Heal(int amount)
        {
            if (amount <= 0 || IsFull || Current <= 0) return false;
            Current = Mathf.Min(Max, Current + amount);
            Changed?.Invoke(Current, Max);
            return true;
        }

        /// <summary>Adds hearts to the maximum and fills them (heart upgrades, loading a save).</summary>
        public void AddMaxHealth(int hearts)
        {
            if (hearts <= 0) return;
            BonusHearts += hearts;
            Current = Max;
            Changed?.Invoke(Current, Max);
        }

        /// <summary>Full heal (used by benches).</summary>
        public void RestoreFull()
        {
            Current = Max;
            Changed?.Invoke(Current, Max);
        }
    }
}
