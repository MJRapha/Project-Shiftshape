using System;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Player-side: hold the Absorb button next to a staggered AbsorbTarget to steal its ability.
    /// PlayerHealth calls Interrupt() when the player takes damage: the absorb fails and the enemy recovers.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader), typeof(AbilityController))]
    public class AbsorbInteractor : MonoBehaviour
    {
        [SerializeField] float range = 1.8f;
        [SerializeField] float holdTime = 1.2f;
        [SerializeField] LayerMask enemyMask;

        PlayerInputReader input;
        AbilityController abilities;
        AbsorbTarget current;
        float hold;

        public bool IsAbsorbing => current != null;

        /// <summary>0..1 progress, hook a UI ring to this.</summary>
        public event Action<float> ProgressChanged;

        void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            abilities = GetComponent<AbilityController>();
        }

        void Update()
        {
            if (!input.AbsorbHeld)
            {
                Cancel();
                return;
            }

            if (current == null || !current.CanBeAbsorbed ||
                Vector2.Distance(current.transform.position, transform.position) > range)
            {
                current = FindTarget();
                hold = 0f;
                if (current == null)
                {
                    ProgressChanged?.Invoke(0f);
                    return;
                }
            }

            if (hold == 0f) Sfx.Play("absorb_charge", 1f, 0f);
            hold += Time.deltaTime;
            ProgressChanged?.Invoke(Mathf.Clamp01(hold / holdTime));
            Fx.AbsorbStream(current.transform.position, transform, Mathf.Clamp01(hold / holdTime));

            if (hold >= holdTime)
            {
                var target = current;
                Cancel();
                target.CompleteAbsorb(abilities);
            }
        }

        /// <summary>
        /// The player was hit while absorbing (GDD: the absorb fails and the enemy recovers).
        /// Unlike Cancel() (button released), this closes the target's Shift Window.
        /// </summary>
        public void Interrupt()
        {
            var target = current;
            Cancel();
            if (target != null) target.FailAbsorb();
        }

        public void Cancel()
        {
            if (current == null && hold == 0f) return;
            if (hold > 0f) Sfx.Stop("absorb_charge");
            current = null;
            hold = 0f;
            ProgressChanged?.Invoke(0f);
        }

        AbsorbTarget FindTarget()
        {
            var hits = Physics2D.OverlapCircleAll(transform.position, range, enemyMask);
            AbsorbTarget best = null;
            float bestDist = float.MaxValue;

            foreach (var h in hits)
            {
                var t = h.GetComponentInParent<AbsorbTarget>();
                if (t == null || !t.CanBeAbsorbed) continue;

                float dist = Vector2.Distance(t.transform.position, transform.position);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = t;
                }
            }
            return best;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 1f, 1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, range);
        }
    }
}
