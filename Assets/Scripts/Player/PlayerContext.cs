using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Shared per-frame state of the player. Abilities read it and may modify
    /// GravityScale / MaxFallSpeed / velocity. PlayerController resets the tunables every physics step.
    /// </summary>
    public class PlayerContext
    {
        public Rigidbody2D Body;
        public PlayerInputReader Input;
        public AbilityController Abilities;   // passed to enemies when an ability hits them (decides if they can be stolen from)
        public PlayerHealth Health;

        // Sensors (written by PlayerController)
        public bool IsGrounded;
        public bool TouchingWall;
        public int WallDirection;   // -1 = wall on the left, 1 = wall on the right, 0 = none
        public int Facing = 1;

        // Set by the Dash ability. BreakableWall reads it.
        public bool IsDashing;

        // Tunables abilities may override during Tick (reset every FixedUpdate)
        public float GravityScale;
        public float MaxFallSpeed;
        /// <summary>Scales the ground jump (Grasshopper Form jumps higher).</summary>
        public float JumpMultiplier = 1f;

        /// <summary>
        /// Jumps used in mid-air since the ground: Flight's flaps and Grasshopper Form's air jumps share it,
        /// so the two don't add up. PlayerController resets it on the ground.
        /// </summary>
        public int AirJumpsUsed;

        // While > 0 the player cannot steer horizontally (e.g. right after a wall jump)
        public float ControlLockTimer;

        public Vector2 Velocity
        {
            get => Body.linearVelocity;   // Unity 6. On Unity 2022/2023 use Body.velocity
            set => Body.linearVelocity = value;
        }

        public void LockControl(float seconds) => ControlLockTimer = Mathf.Max(ControlLockTimer, seconds);
    }
}
