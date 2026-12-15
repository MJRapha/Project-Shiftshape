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
        public int Max => max;

        /// <summary>(current, max)</summary>
        public event Action<int, int> Changed;

        void Awake()
        {
            Current = Mathf.Clamp(startAmount, 0, max);
        }

        public bool Has(int amount) => Current >= amount;

        public void Add(int amount)
        {
            if (amount <= 0 || Current >= max) return;
            Current = Mathf.Min(max, Current + amount);
            Changed?.Invoke(Current, max);
        }

        /// <returns>false (and spends nothing) if there isn't enough.</returns>
        public bool TrySpend(int amount)
        {
            if (amount < 0 || Current < amount) return false;
            Current -= amount;
            Changed?.Invoke(Current, max);
            return true;
        }
    }
}
