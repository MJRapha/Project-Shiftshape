using UnityEngine;

namespace Shiftshape
{
    public class WallJumpAbility : PlayerAbility
    {
        readonly WallJumpAbilityData d;

        public WallJumpAbility(WallJumpAbilityData data) : base(data) => d = data;

        public override void Tick(PlayerContext ctx)
        {
            // Slide only while falling and pressing toward the wall
            bool pressingIntoWall = ctx.WallDirection != 0 &&
                                    Mathf.Sign(ctx.Input.Move) == ctx.WallDirection &&
                                    Mathf.Abs(ctx.Input.Move) > 0.1f;

            if (!ctx.IsGrounded && ctx.TouchingWall && pressingIntoWall && ctx.Velocity.y < 0f)
                ctx.MaxFallSpeed = d.slideSpeed;
        }

        public override bool TryHandleJump(PlayerContext ctx)
        {
            if (ctx.IsGrounded || !ctx.TouchingWall) return false;

            int away = -ctx.WallDirection;
            ctx.Velocity = new Vector2(away * d.jumpVelocity.x, d.jumpVelocity.y);
            ctx.LockControl(d.controlLockTime);
            return true;
        }
    }
}