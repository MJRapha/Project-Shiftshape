using System;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// What a BossArena needs from a boss: start the fight, hide it if it was already beaten, and say when it is beaten.
    /// Every zone boss (Dew Mantis, Porcelain Golem...) derives from this.
    /// </summary>
    public abstract class BossBase : MonoBehaviour
    {
        /// <summary>Fired once the boss is beaten and its death is over (the arena opens).</summary>
        public event Action Defeated;

        public abstract bool IsFighting { get; }

        /// <summary>Called by the arena: appear and fight.</summary>
        /// <param name="passThrough">Colliders the boss ignores (ledges that are there for the player).</param>
        public abstract void BeginFight(Collider2D[] passThrough);

        /// <summary>Called by the arena when the boss was already beaten in this save.</summary>
        public abstract void HideForGood();

        protected void RaiseDefeated() => Defeated?.Invoke();
    }
}
