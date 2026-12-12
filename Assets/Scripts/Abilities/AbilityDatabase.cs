using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>Lookup table id -> AbilityData, used when loading a save.</summary>
    [CreateAssetMenu(menuName = "Shiftshape/Ability Database")]
    public class AbilityDatabase : ScriptableObject
    {
        public List<AbilityData> all = new List<AbilityData>();

        public AbilityData Find(string id)
        {
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].id == id) return all[i];
            return null;
        }
    }
}
