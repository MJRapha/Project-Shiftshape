using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Holds the abilities the player has stolen and forwards hooks to them.
    /// Add a new ability = create a new AbilityData asset; this class never changes.
    /// </summary>
    public class AbilityController : MonoBehaviour
    {
        [SerializeField] AbilityDatabase database;

        readonly List<PlayerAbility> active = new List<PlayerAbility>();
        readonly HashSet<string> unlockedIds = new HashSet<string>();
        PlayerContext ctx;

        public event Action<AbilityData> Unlocked;
        public IReadOnlyCollection<string> UnlockedIds => unlockedIds;

        /// <summary>Data of every stolen ability, in the order they run (for menus and the map).</summary>
        public IEnumerable<AbilityData> UnlockedAbilities
        {
            get { foreach (var a in active) yield return a.Data; }
        }

        /// <summary>True while loading a save, so UI (popups) can ignore these unlocks.</summary>
        public bool IsRestoring { get; private set; }

        public void Init(PlayerContext context) => ctx = context;

        /// <summary>Runtime objects of the stolen abilities (ShiftFormController uses them).</summary>
        public IReadOnlyList<PlayerAbility> Abilities => active;

        public bool Has(AbilityData data) => data != null && unlockedIds.Contains(data.id);

        /// <returns>true if the ability was newly unlocked.</returns>
        public bool Unlock(AbilityData data)
        {
            if (data == null || Has(data)) return false;

            var ability = data.CreateAbility();
            unlockedIds.Add(data.id);
            active.Add(ability);
            active.Sort((a, b) => b.Data.priority.CompareTo(a.Data.priority));

            ability.OnUnlock(ctx);
            Sfx.Play("ability_get", 1f, 0f);
            Unlocked?.Invoke(data);
            return true;
        }

        public void Tick(PlayerContext c)
        {
            for (int i = 0; i < active.Count; i++) active[i].Tick(c);
        }

        public bool TryHandleJump(PlayerContext c)
        {
            for (int i = 0; i < active.Count; i++)
                if (active[i].TryHandleJump(c)) return true;
            return false;
        }

        // ---- save / load ----

        public void RestoreFrom(IEnumerable<string> ids)
        {
            if (database == null || ids == null) return;

            IsRestoring = true;
            foreach (var id in ids)
            {
                var data = database.Find(id);
                if (data != null) Unlock(data);
            }
            IsRestoring = false;
        }
    }
}
