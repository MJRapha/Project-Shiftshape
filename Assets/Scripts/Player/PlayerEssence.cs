using System;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Essence: energy gained by hitting enemies (PlayerMeleeAttack) and spent on healing (PlayerHeal).
    /// The GDD's Shift Forms will spend from the same pool later.
    /// </summary>
    public class PlayerEssence : MonoBehaviour
    {
        [Tooltip("Most Essence the player can hold. 9 = three heals.")]
        [SerializeField] int max = 9;
        [SerializeField] int startAmount = 0;

        public int Current { get; private set; }
        public int Max => max + BonusMax;
        /// <summary>Extra capacity from Essence Vessels (saved).</summary>
        public int BonusMax { get; private set; }

        /// <summary>(current, max)</summary>
        public event Action<int, int> Changed;

        void Awake()
        {
            Current = Mathf.Clamp(startAmount, 0, Max);
        }

        public bool Has(int amount) => Current >= amount;

        public void Add(int amount)
        {
            if (amount <= 0 || Current >= Max) return;
            Current = Mathf.Min(Max, Current + amount);
            Changed?.Invoke(Current, Max);
        }

        /// <returns>false (and spends nothing) if there isn't enough.</returns>
        public bool TrySpend(int amount)
        {
            if (amount < 0 || Current < amount) return false;
            Current -= amount;
            Changed?.Invoke(Current, Max);
            return true;
        }

        /// <summary>Raises the most Essence the player can hold (Essence Vessel) and fills the new space.</summary>
        public void AddMax(int amount)
        {
            if (amount <= 0) return;
            BonusMax += amount;
            Current = Mathf.Min(Max, Current + amount);
            Changed?.Invoke(Current, Max);
        }
    }
}
