namespace Shiftshape
{
    /// <summary>
    /// Runtime logic of an ability. Override only the hooks you need.
    /// </summary>
    public abstract class PlayerAbility
    {
        public AbilityData Data { get; }

        protected PlayerAbility(AbilityData data) => Data = data;

        /// <summary>Called once, the moment the ability is stolen (or restored from a save).</summary>
        public virtual void OnUnlock(PlayerContext ctx) { }

        /// <summary>Called every FixedUpdate before the base movement. Adjust ctx.GravityScale, ctx.MaxFallSpeed, velocity...</summary>
        public virtual void Tick(PlayerContext ctx) { }

        /// <summary>
        /// Called when a jump press could not be served by a normal ground jump.
        /// Return true to consume the press (wall jump, mid-air flap...).
        /// </summary>
        public virtual bool TryHandleJump(PlayerContext ctx) => false;

        // ---- Shift Form (GDD): a short, Essence-paid boost of this ability. ShiftFormController turns it on and off.

        /// <summary>True while this ability's Shift Form is on.</summary>
        public bool FormActive { get; private set; }
        /// <summary>True once the zone boss that strengthens this form is beaten.</summary>
        public bool FormUpgraded { get; private set; }

        public void StartForm(PlayerContext ctx, bool upgraded)
        {
            FormUpgraded = upgraded;
            FormActive = true;
            OnFormStart(ctx);
        }

        public void EndForm(PlayerContext ctx)
        {
            if (!FormActive) return;
            FormActive = false;
            OnFormEnd(ctx);
        }

        protected virtual void OnFormStart(PlayerContext ctx) { }
        protected virtual void OnFormEnd(PlayerContext ctx) { }
    }
}
