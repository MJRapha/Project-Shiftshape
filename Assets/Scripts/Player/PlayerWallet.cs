using System;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Shards: the money. Enemies drop them (ShardPickup), map sellers take them (MapSeller).
    /// Kept when you die. Saved with the game. PlayerController adds this component by itself.
    /// </summary>
    public class PlayerWallet : MonoBehaviour
    {
        public int Shards { get; private set; }

        /// <summary>(total, change). Change is 0 when a save is loaded.</summary>
        public event Action<int, int> Changed;

        public void Add(int amount)
        {
            if (amount <= 0) return;
            Shards += amount;
            Changed?.Invoke(Shards, amount);
        }

        /// <returns>false (and spends nothing) if there aren't enough.</returns>
        public bool TrySpend(int amount)
        {
            if (amount < 0 || Shards < amount) return false;
            Shards -= amount;
            Changed?.Invoke(Shards, -amount);
            return true;
        }

        /// <summary>Sets the amount from a save (or 0 for a new game).</summary>
        public void Restore(int amount)
        {
            Shards = Mathf.Max(0, amount);
            Changed?.Invoke(Shards, 0);
        }
    }
}
