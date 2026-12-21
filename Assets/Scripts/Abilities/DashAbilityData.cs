using UnityEngine;

namespace Shiftshape
{
    /// <summary>Armored Dash, stolen from the Charger (the GDD's Beetle): a quick burst forward, one per air time. Breaks cracked walls.</summary>
    [CreateAssetMenu(menuName = "Shiftshape/Abilities/Dash")]
    public class DashAbilityData : AbilityData
    {
        public float dashSpeed = 22f;
        public float dashDuration = 0.18f;
        public float cooldown = 0.35f;

        [Tooltip("Horizontal speed kept when the dash ends, so it doesn't feel like hitting a wall.")]
        public float exitSpeed = 8f;

        [Tooltip("Dashes allowed in the air before touching the ground again.")]
        public int maxAirDashes = 1;

        [Header("Beetle Form")]
        [Tooltip("Dashes recharge almost at once and chain in the air, and they hurt enemies they pass through.")]
        public float formCooldown = 0.08f;
        public int formAirDashes = 3;
        public int formDashDamage = 2;
        [Tooltip("Hit box around the player while dashing.")]
        public Vector2 formHitBoxSize = new Vector2(1.4f, 1.2f);
        [Tooltip("Layers the dash hits. Default: layer 6 (Enemy).")]
        public LayerMask formEnemyMask = 1 << 6;

        [Header("Beetle Form, upgraded (Porcelain Golem beaten)")]
        public int upgradedAirDashes = 5;
        public int upgradedDashDamage = 4;
        [Tooltip("Upgraded dashes can't be hurt.")]
        public bool upgradedDashImmune = true;

        public override PlayerAbility CreateAbility() => new DashAbility(this);
    }
}
