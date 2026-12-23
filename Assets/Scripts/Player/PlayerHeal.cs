using System;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Hold Heal (K / gamepad LB) to turn Essence into health (GDD: 3 Essence = 1 heart).
    /// The player stands still while healing. Keep holding to heal again.
    /// Taking damage cancels it without spending Essence, and the button must be released before trying again.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader), typeof(PlayerHealth), typeof(PlayerEssence))]
    public class PlayerHeal : MonoBehaviour
    {
        [SerializeField] int essenceCost = 3;
        [SerializeField] int heartsPerHeal = 1;
        [Tooltip("Seconds of holding for one heal.")]
        [SerializeField] float holdTime = 1f;
        [Tooltip("Only on the ground, so healing is a decision rather than a free action mid-fight.")]
        [SerializeField] bool groundedOnly = true;

        PlayerInputReader input;
        PlayerHealth health;
        PlayerEssence essence;
        PlayerController player;      // optional, for the grounded check
        AbsorbInteractor absorb;      // optional
        float hold;
        bool waitForRelease;

        public bool IsHealing { get; private set; }
        /// <summary>Essence spent per heal (the HUD draws one orb per heal).</summary>
        public int EssenceCost => essenceCost;

        /// <summary>0..1 progress of the current heal, for a UI ring.</summary>
        public event Action<float> ProgressChanged;

        void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            health = GetComponent<PlayerHealth>();
            essence = GetComponent<PlayerEssence>();
            player = GetComponent<PlayerController>();
            absorb = GetComponent<AbsorbInteractor>();
        }

        void Update()
        {
            if (!input.HealHeld) waitForRelease = false;

            bool grounded = player == null || player.Context == null || player.Context.IsGrounded;
            bool can = input.HealHeld && !waitForRelease &&
                       !health.IsFull && essence.Has(essenceCost) &&
                       (!groundedOnly || grounded) &&
                       (absorb == null || !absorb.IsAbsorbing);

            if (!can)
            {
                Stop();
                return;
            }

            if (!IsHealing || hold == 0f) Sfx.Play("heal_charge", 1f, 0f);
            IsHealing = true;
            hold += Time.deltaTime;
            if (UnityEngine.Random.value < Time.deltaTime * 14f) Fx.HealMotes(transform.position, 1);
            ProgressChanged?.Invoke(Mathf.Clamp01(hold / holdTime));

            if (hold >= holdTime)
            {
                hold = 0f;
                if (essence.TrySpend(essenceCost) && health.Heal(heartsPerHeal))
                {
                    Sfx.Play("heal", 1f, 0f);
                    Fx.HealMotes(transform.position, 14);
                }
                ProgressChanged?.Invoke(0f);
            }
        }

        /// <summary>Called by PlayerHealth when the player is hit: the heal fails, nothing is spent.</summary>
        public void Interrupt()
        {
            if (IsHealing) waitForRelease = true;
            Stop();
        }

        void Stop()
        {
            if (!IsHealing && hold == 0f) return;
            Sfx.Stop("heal_charge");
            IsHealing = false;
            hold = 0f;
            ProgressChanged?.Invoke(0f);
        }
    }
}
