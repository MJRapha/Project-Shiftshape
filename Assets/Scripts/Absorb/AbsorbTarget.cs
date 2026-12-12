using System;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Put on a donor enemy. When hurt below the threshold, and the player does not own the reward yet,
    /// it staggers and opens a "Shift Window" in which the player can hold Absorb to steal the ability.
    /// If the window expires the enemy recovers. If the player already owns the ability, it dies normally.
    /// </summary>
    public class AbsorbTarget : MonoBehaviour
    {
        [SerializeField] AbilityData reward;
        [SerializeField] int maxHealth = 10;
        [SerializeField, Range(0.05f, 0.9f)] float staggerThreshold = 0.3f;
        [SerializeField] float shiftWindowDuration = 4f;
        [SerializeField, Range(0.1f, 1f)] float recoverHealthFraction = 0.5f;

        [Header("Feedback")]
        [SerializeField] SpriteRenderer sprite;
        [SerializeField] Color staggerColor = new Color(0.6f, 1f, 1f);

        int health;
        float windowTimer;
        Color baseColor = Color.white;

        public bool CanBeAbsorbed { get; private set; }
        public AbilityData Reward => reward;

        public event Action<AbsorbTarget> WindowOpened;
        public event Action<AbsorbTarget> WindowClosed;
        public event Action<AbsorbTarget> Absorbed;
        public event Action<AbsorbTarget> Died;

        void Awake()
        {
            health = maxHealth;
            if (sprite == null) sprite = GetComponentInChildren<SpriteRenderer>();
            if (sprite != null) baseColor = sprite.color;
        }

        void Update()
        {
            if (!CanBeAbsorbed) return;

            windowTimer -= Time.deltaTime;
            if (windowTimer <= 0f) CloseWindow(recover: true);
        }

        /// <summary>Call from your attack code. Replace with your own IDamageable later.</summary>
        public void TakeHit(int damage, AbilityController attacker)
        {
            if (CanBeAbsorbed) return;   // invulnerable while staggered

            health = Mathf.Max(0, health - damage);
            bool stealable = reward != null && attacker != null && !attacker.Has(reward);

            if (stealable && health <= Mathf.CeilToInt(maxHealth * staggerThreshold))
            {
                health = Mathf.Max(1, health);
                OpenWindow();
            }
            else if (health <= 0)
            {
                Died?.Invoke(this);
                Destroy(gameObject);
            }
        }

        /// <summary>Called by AbsorbInteractor when the hold completes.</summary>
        public bool CompleteAbsorb(AbilityController player)
        {
            if (!CanBeAbsorbed || player == null) return false;

            player.Unlock(reward);
            Absorbed?.Invoke(this);
            Destroy(gameObject);   // TODO: play dissolve VFX / drop a corpse for lore
            return true;
        }

        /// <summary>Called by AbsorbInteractor when the player is hit mid-absorb: the enemy recovers at once.</summary>
        public void FailAbsorb()
        {
            if (CanBeAbsorbed) CloseWindow(recover: true);
        }

        void OpenWindow()
        {
            CanBeAbsorbed = true;
            windowTimer = shiftWindowDuration;
            if (sprite != null) sprite.color = staggerColor;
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
