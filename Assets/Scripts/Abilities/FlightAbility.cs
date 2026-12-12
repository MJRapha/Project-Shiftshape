using UnityEngine;

namespace Shiftshape
{
    public class FlightAbility : PlayerAbility
    {
        readonly FlightAbilityData d;
        int flapsUsed;

        public FlightAbility(FlightAbilityData data) : base(data) => d = data;

        public override void Tick(PlayerContext ctx)
        {
            if (ctx.IsGrounded)
            {
                flapsUsed = 0;
                return;
            }

            // Glide: hold jump while falling
            if (ctx.Input.JumpHeld && ctx.Velocity.y < 0f)
                ctx.MaxFallSpeed = d.glideFallSpeed;
        }

        public override bool TryHandleJump(PlayerContext ctx)
        {
            if (ctx.IsGrounded || flapsUsed >= d.maxFlaps) return false;

            var v = ctx.Velocity;
            v.y = d.flapVelocity;
            ctx.Velocity = v;
            flapsUsed++;
            return true;
        }
    }
}