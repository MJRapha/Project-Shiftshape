using UnityEngine;

namespace Shiftshape
{
    public class FlightAbility : PlayerAbility
    {
        readonly FlightAbilityData d;
        bool diving;

        public FlightAbility(FlightAbilityData data) : base(data) => d = data;

        float FlapVelocity => FormActive && FormUpgraded ? d.upgradedFlapVelocity : d.flapVelocity;

        public override void Tick(PlayerContext ctx)
        {
            if (diving)
            {
                Dive(ctx);
                return;
            }

            if (ctx.IsGrounded) return;

            // Glide: hold jump while falling
            if (ctx.Input.JumpHeld && ctx.Velocity.y < 0f)
                ctx.MaxFallSpeed = d.glideFallSpeed;
        }

        public override bool TryHandleJump(PlayerContext ctx)
        {
            if (ctx.IsGrounded) return false;

            // Bat Form: Down + Jump in the air dives
            if (FormActive && ctx.Input.Vertical < -0.5f)
            {
                diving = true;
                ctx.Velocity = new Vector2(0f, -d.diveSpeed);
                Sfx.Play("mantis_dive", 0.6f);
                return true;
            }

            // Bat Form: flaps are unlimited
            // Flaps share the count with Grasshopper Form's air jumps (PlayerContext.AirJumpsUsed)
            if (!FormActive && ctx.AirJumpsUsed >= d.maxFlaps) return false;

            var v = ctx.Velocity;
            v.y = FlapVelocity;
            ctx.Velocity = v;
            ctx.AirJumpsUsed++;
            Sfx.Play("flap", 1f, 0.1f);
            Fx.DustPuff(ctx.Body.position + Vector2.down * 0.4f, 0.5f);
            return true;
        }

        void Dive(PlayerContext ctx)
        {
            if (ctx.IsGrounded || !FormActive)
            {
                if (ctx.IsGrounded) CameraFollow2D.Shake(0.12f, 0.15f);
                diving = false;
                return;
            }

            ctx.GravityScale = 0f;
            ctx.MaxFallSpeed = d.diveSpeed;
            ctx.Velocity = new Vector2(ctx.Input.Move * d.diveSteer, -d.diveSpeed);
            if (FormUpgraded && d.upgradedDiveImmune && ctx.Health != null) ctx.Health.GrantImmunity(0.1f);

            // Hit what is under us, then bounce off it
            Vector2 center = ctx.Body.position + Vector2.down * (d.diveBoxSize.y * 0.5f + 0.3f);
            bool hitAny = false;
            foreach (var h in Physics2D.OverlapBoxAll(center, d.diveBoxSize, 0f, d.diveEnemyMask))
            {
                var t = h.GetComponentInParent<AbsorbTarget>();
                if (t != null && t.TakeHit(FormUpgraded ? d.upgradedDiveDamage : d.diveDamage, ctx.Abilities, Vector2.down)) hitAny = true;
            }
            if (!hitAny) return;

            diving = false;
            ctx.AirJumpsUsed = 0;
            ctx.Velocity = new Vector2(ctx.Velocity.x, FlapVelocity);
            HitStop.Trigger(0.05f);
            CameraFollow2D.Shake(0.15f, 0.2f);
        }

        protected override void OnFormEnd(PlayerContext ctx)
        {
            diving = false;
        }
    }
}
