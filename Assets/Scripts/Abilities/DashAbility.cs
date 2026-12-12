using UnityEngine;

namespace Shiftshape
{
    public class DashAbility : PlayerAbility
    {
        readonly DashAbilityData d;

        bool dashing;
        float timer;
        float cooldown;
        int dir = 1;
        int airDashesUsed;

        public DashAbility(DashAbilityData data) : base(data) => d = data;

        public override void Tick(PlayerContext ctx)
        {
            float dt = Time.fixedDeltaTime;

            if (cooldown > 0f) cooldown -= dt;
            if (ctx.IsGrounded && !dashing) airDashesUsed = 0;

            bool pressed = ctx.Input.ConsumeDash();

            if (!dashing)
            {
                if (!pressed || cooldown > 0f) return;
                if (!ctx.IsGrounded && airDashesUsed >= d.maxAirDashes) return;

                dashing = true;
                ctx.IsDashing = true;
                timer = d.dashDuration;
                dir = ctx.Facing == 0 ? 1 : ctx.Facing;
                if (!ctx.IsGrounded) airDashesUsed++;
            }

            timer -= dt;
            bool hitWall = ctx.TouchingWall && ctx.WallDirection == dir;

            if (timer <= 0f || hitWall)
            {
                dashing = false;
                ctx.IsDashing = false;
                cooldown = d.cooldown;

                var v = ctx.Velocity;
                v.x = Mathf.Clamp(v.x, -d.exitSpeed, d.exitSpeed);
                ctx.Velocity = v;
                return;
            }

            // During the dash: no gravity, fixed horizontal speed, no steering
            ctx.GravityScale = 0f;
            ctx.Velocity = new Vector2(dir * d.dashSpeed, 0f);
            ctx.LockControl(dt * 1.5f);
        }
    }
}
