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

        [Header("Bat Form")]
        [Tooltip("In the form flaps are unlimited. Hold Down and press Jump in the air to dive.")]
        public float diveSpeed = 24f;
        [Tooltip("Left/right steering speed while diving.")]
        public float diveSteer = 4f;
        public int diveDamage = 3;
        [Tooltip("Hit box under the player while diving.")]
        public Vector2 diveBoxSize = new Vector2(1.2f, 1f);
        [Tooltip("Layers the dive hits. Default: layer 6 (Enemy).")]
        public LayerMask diveEnemyMask = 1 << 6;

        [Header("Bat Form, upgraded (Gloamwing beaten)")]
        public float upgradedFlapVelocity = 12.5f;
        public int upgradedDiveDamage = 5;
        [Tooltip("The upgraded dive can't be hurt.")]
        public bool upgradedDiveImmune = true;

        public override PlayerAbility CreateAbility() => new FlightAbility(this);
    }
}
