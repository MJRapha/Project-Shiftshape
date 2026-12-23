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
        int KickDamage => !FormActive ? d.kickDamage : FormUpgraded ? d.upgradedKickDamage : d.formKickDamage;
        int AirJumps => !FormActive ? 0 : FormUpgraded ? d.upgradedAirJumps : d.formAirJumps;

        public WallJumpAbility(WallJumpAbilityData data) : base(data) => d = data;

        public override void Tick(PlayerContext ctx)
        {
            // Grasshopper Form: a wall refills the air jumps
            if (FormActive && ctx.TouchingWall) ctx.AirJumpsUsed = 0;
            if (FormActive) ctx.JumpMultiplier = FormUpgraded ? d.upgradedJumpMultiplier : d.formJumpMultiplier;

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
            if (ctx.IsGrounded) return false;
            if (!ctx.TouchingWall)
            {
                // Grasshopper Form: extra jumps in mid-air. They share the count with Flight's flaps,
                // so with Flight they are the first (stronger) of the flaps, not extra ones.
                if (ctx.AirJumpsUsed >= AirJumps) return false;
                ctx.AirJumpsUsed++;
                var v = ctx.Velocity;
                v.y = d.formAirJumpVelocity;
                ctx.Velocity = v;
                Sfx.Play("jump", 1f, 0.1f);
                Fx.DustPuff(ctx.Body.position + Vector2.down * 0.5f, 0.6f);
                return true;
            }

            int away = -ctx.WallDirection;
            ctx.Velocity = new Vector2(away * d.jumpVelocity.x, d.jumpVelocity.y);
            ctx.LockControl(d.controlLockTime);
            Sfx.Play("walljump");
            Fx.WallKick(ctx.Body.position - new Vector2(away * 0.3f, 0f), away);

            if (KickDamage > 0)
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
                if (t != null && kicked.Add(t)) t.TakeHit(KickDamage, ctx.Abilities, new Vector2(kickDir, 0f));
            }
        }
    }
}
