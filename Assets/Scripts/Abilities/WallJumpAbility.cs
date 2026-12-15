using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    public class WallJumpAbility : PlayerAbility
    {
        readonly WallJumpAbilityData d;

        // Wall kick: for a short time after pushing off a wall, enemies in front of the player get hit (once each).
        float kickTimer;
        int kickDir;
        readonly HashSet<AbsorbTarget> kicked = new HashSet<AbsorbTarget>();

        public WallJumpAbility(WallJumpAbilityData data) : base(data) => d = data;

        public override void Tick(PlayerContext ctx)
        {
            // Slide only while falling and pressing toward the wall
            bool pressingIntoWall = ctx.WallDirection != 0 &&
                                    Mathf.Sign(ctx.Input.Move) == ctx.WallDirection &&
                                    Mathf.Abs(ctx.Input.Move) > 0.1f;

            if (!ctx.IsGrounded && ctx.TouchingWall && pressingIntoWall && ctx.Velocity.y < 0f)
                ctx.MaxFallSpeed = d.slideSpeed;

            if (kickTimer > 0f)
            {
                kickTimer -= Time.fixedDeltaTime;
                KickHit(ctx);
            }
        }

        public override bool TryHandleJump(PlayerContext ctx)
        {
            if (ctx.IsGrounded || !ctx.TouchingWall) return false;

            int away = -ctx.WallDirection;
            ctx.Velocity = new Vector2(away * d.jumpVelocity.x, d.jumpVelocity.y);
            ctx.LockControl(d.controlLockTime);

            if (d.kickDamage > 0)
            {
                kickTimer = d.kickActiveTime;
                kickDir = away;
                kicked.Clear();
                KickHit(ctx);   // an enemy right next to the wall is hit on the push-off frame
            }
            return true;
        }

        void KickHit(PlayerContext ctx)
        {
            Vector2 center = ctx.Body.position + new Vector2(kickDir * d.kickBoxSize.x * 0.5f, 0f);
            var hits = Physics2D.OverlapBoxAll(center, d.kickBoxSize, 0f, d.kickEnemyMask);
            foreach (var h in hits)
            {
                var t = h.GetComponentInParent<AbsorbTarget>();
                if (t != null && kicked.Add(t)) t.TakeHit(d.kickDamage, ctx.Abilities, new Vector2(kickDir, 0f));
            }
        }
    }
}
