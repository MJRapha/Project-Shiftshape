using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Stolen from the Grasshopper: slide down walls and jump off them.
    /// Combat use (GDD): the push off the wall is a kick. Enemies you launch into right after it take damage.
    /// </summary>
    [CreateAssetMenu(menuName = "Shiftshape/Abilities/Wall Jump")]
    public class WallJumpAbilityData : AbilityData
    {
        [Header("Wall slide")]
        public float slideSpeed = 2.5f;

        [Header("Wall jump")]
        public Vector2 jumpVelocity = new Vector2(9f, 13f);
        public float controlLockTime = 0.15f;

        [Header("Wall kick (combat)")]
        [Tooltip("Damage to enemies you launch into right after pushing off a wall. 0 = no kick.")]
        public int kickDamage = 2;
        [Tooltip("How long after the push-off the kick can still hit.")]
        public float kickActiveTime = 0.2f;
        [Tooltip("Hit box in front of the player, on the side away from the wall.")]
        public Vector2 kickBoxSize = new Vector2(1.2f, 1.4f);
        [Tooltip("Layers the kick hits. Default: layer 6 (Enemy).")]
        public LayerMask kickEnemyMask = 1 << 6;

        [Header("Grasshopper Form")]
        [Tooltip("Ground jumps go this much higher in the form (1.15 = 15% faster take-off).")]
        public float formJumpMultiplier = 1.15f;
        [Tooltip("Extra jumps in the air, refilled on the ground or a wall.")]
        public int formAirJumps = 1;
        public float formAirJumpVelocity = 14f;
        [Tooltip("Wall kick damage in the form.")]
        public int formKickDamage = 4;

        [Header("Grasshopper Form, upgraded (Dew Mantis beaten)")]
        public float upgradedJumpMultiplier = 1.25f;
        public int upgradedAirJumps = 2;
        public int upgradedKickDamage = 6;

        public override PlayerAbility CreateAbility() => new WallJumpAbility(this);
    }
}
