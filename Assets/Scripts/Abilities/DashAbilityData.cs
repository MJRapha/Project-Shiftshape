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

        public override PlayerAbility CreateAbility() => new DashAbility(this);
    }
}
