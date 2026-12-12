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
    }
}
