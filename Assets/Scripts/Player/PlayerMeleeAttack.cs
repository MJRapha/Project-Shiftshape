using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Minimal melee so you can test the steal loop right away. Press J.
    /// Replace with your real combat (directional attacks, pogo, IDamageable...) later.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader), typeof(AbilityController))]
    public class PlayerMeleeAttack : MonoBehaviour
    {
        [SerializeField] int damage = 2;
        [SerializeField] float cooldown = 0.35f;
        [SerializeField] Vector2 hitOffset = new Vector2(0.9f, 0f);
        [SerializeField] float hitRadius = 0.7f;
        [SerializeField] LayerMask enemyMask;

        PlayerInputReader input;
        AbilityController abilities;
        float cooldownTimer;

        void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            abilities = GetComponent<AbilityController>();
        }

        void Update()
        {
            cooldownTimer -= Time.deltaTime;
            if (!input.ConsumeAttack() || cooldownTimer > 0f) return;

            cooldownTimer = cooldown;

            // localScale.x is flipped by PlayerController, so the offset follows the facing automatically
            Vector2 center = transform.TransformPoint(hitOffset);
            var hits = Physics2D.OverlapCircleAll(center, hitRadius, enemyMask);
            foreach (var h in hits)
            {
                var target = h.GetComponentInParent<AbsorbTarget>();
                if (target != null) target.TakeHit(damage, abilities);
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.TransformPoint(hitOffset), hitRadius);
        }
    }
}
