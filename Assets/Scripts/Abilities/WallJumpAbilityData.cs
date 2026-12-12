using UnityEngine;

namespace Shiftshape
{
    /// <summary>Stolen from the Grasshopper: slide down walls and jump off them.</summary>
    [CreateAssetMenu(menuName = "Shiftshape/Abilities/Wall Jump")]
    public class WallJumpAbilityData : AbilityData
    {
        [Header("Wall slide")]
        public float slideSpeed = 2.5f;

        [Header("Wall jump")]
        public Vector2 jumpVelocity = new Vector2(9f, 13f);
        public float controlLockTime = 0.15f;

        public override PlayerAbility CreateAbility() => new WallJumpAbility(this);
    }
}
