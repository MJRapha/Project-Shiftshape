using System.Collections.Generic;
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
        readonly HashSet<AbsorbTarget> rammed = new HashSet<AbsorbTarget>();

        int AirDashes => !FormActive ? d.maxAirDashes : FormUpgraded ? d.upgradedAirDashes : d.formAirDashes;
        float Cooldown => FormActive ? d.formCooldown : d.cooldown;

        public DashAbility(DashAbilityData data) : base(data) => d = data;

        int ghostTick;
        SpriteRenderer playerSprite;

        public override void Tick(PlayerContext ctx)
        {
            float dt = Time.fixedDeltaTime;

            if (cooldown > 0f) cooldown -= dt;
            if (ctx.IsGrounded && !dashing) airDashesUsed = 0;

            bool pressed = ctx.Input.ConsumeDash();

            if (!dashing)
            {
                if (!pressed || cooldown > 0f) return;
                if (!ctx.IsGrounded && airDashesUsed >= AirDashes) return;

                dashing = true;
                ctx.IsDashing = true;
                timer = d.dashDuration;
                dir = ctx.Facing == 0 ? 1 : ctx.Facing;
                if (!ctx.IsGrounded) airDashesUsed++;
                rammed.Clear();
                Sfx.Play("dash");
                if (ctx.IsGrounded) Fx.DustPuff(ctx.Body.position + Vector2.down * 0.5f, 1.2f, -dir);
                ghostTick = 0;
            }

            // afterimages along the dash, every other physics step
            if (ghostTick++ % 2 == 0)
            {
                if (playerSprite == null) playerSprite = ctx.Body.GetComponent<SpriteRenderer>();
                Fx.Ghost(playerSprite, new Color(1f, 0.7f, 0.35f, 0.55f));
            }

            timer -= dt;
            bool hitWall = ctx.TouchingWall && ctx.WallDirection == dir;

            // A cracked wall in the way breaks and the dash keeps going (GDD: Armored Dash breaks cracked walls).
            // Done here rather than only in BreakableWall's collision callback, because the dash would
            // otherwise end on this sensor before the physics contact ever happens.
            if (hitWall && TryBreakWallAhead(ctx)) hitWall = false;

            if (timer <= 0f || hitWall)
            {
                dashing = false;
                ctx.IsDashing = false;
                cooldown = Cooldown;

                var v = ctx.Velocity;
                v.x = Mathf.Clamp(v.x, -d.exitSpeed, d.exitSpeed);
                ctx.Velocity = v;
                return;
            }

            // During the dash: no gravity, fixed horizontal speed, no steering
            ctx.GravityScale = 0f;
            ctx.Velocity = new Vector2(dir * d.dashSpeed, 0f);
            ctx.LockControl(dt * 1.5f);

            if (FormActive) Ram(ctx);
        }

        /// <summary>Beetle Form: the dash hurts every enemy it passes through, once each.</summary>
        void Ram(PlayerContext ctx)
        {
            if (FormUpgraded && d.upgradedDashImmune && ctx.Health != null) ctx.Health.GrantImmunity(0.1f);

            int damage = FormUpgraded ? d.upgradedDashDamage : d.formDashDamage;
            foreach (var h in Physics2D.OverlapBoxAll(ctx.Body.position, d.formHitBoxSize, 0f, d.formEnemyMask))
            {
                var t = h.GetComponentInParent<AbsorbTarget>();
                if (t == null || !rammed.Add(t)) continue;
                if (!t.TakeHit(damage, ctx.Abilities, new Vector2(dir, 0.3f))) continue;
                HitStop.Trigger(0.04f);
                // Ramming an enemy doesn't hurt you back (its contact damage would otherwise land at once)
                if (ctx.Health != null) ctx.Health.GrantImmunity(0.3f);
            }
        }

        const float WallProbeDistance = 0.15f;
        static readonly List<RaycastHit2D> probeHits = new List<RaycastHit2D>();

        bool TryBreakWallAhead(PlayerContext ctx)
        {
            bool broke = false;
            int count = ctx.Body.Cast(new Vector2(dir, 0f), probeHits, WallProbeDistance);
            for (int i = 0; i < count; i++)
            {
                var wall = probeHits[i].collider.GetComponentInParent<BreakableWall>();
                if (wall != null && wall.Break()) broke = true;
            }
            return broke;
        }
    }
}
