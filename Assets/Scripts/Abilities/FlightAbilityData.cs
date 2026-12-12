using UnityEngine;

namespace Shiftshape
{
    /// <summary>Stolen from the Bat: limited mid-air flaps plus a slow glide.</summary>
    [CreateAssetMenu(menuName = "Shiftshape/Abilities/Flight")]
    public class FlightAbilityData : AbilityData
    {
        public int maxFlaps = 3;
        public float flapVelocity = 11f;
        public float glideFallSpeed = 2f;

        public override PlayerAbility CreateAbility() => new FlightAbility(this);
    }
}
