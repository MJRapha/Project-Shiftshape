using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Shiftshape
{
    [Serializable]
    public class SaveData
    {
        public string[] abilityIds = new string[0];
        public bool hasSpawn;
        public float spawnX;
        public float spawnY;
        public string spawnScene;                     // room of the last bench (null in old saves = first scene)
        public string[] brokenIds = new string[0];   // BreakableWall ids
        public string[] visitedRooms = new string[0]; // Room ids, for the map
        public string[] mapZones = new string[0];     // zones whose map was found
        public string[] flags = new string[0];        // one-time events: "boss:dew_mantis", "item:<id>"...
        public int bonusHearts;                       // extra max health from heart upgrades
        public int bonusEssence;                      // extra Essence capacity from Essence Vessels
        public int shards;                            // money (PlayerWallet)
    }

    /// <summary>Tiny JSON save. One-time events (bosses beaten, items taken) go in `flags`.</summary>
    public static class SaveSystem
    {
        static string FilePath => Path.Combine(Application.persistentDataPath, "shiftshape_save.json");

        public static void Save(AbilityController abilities, Vector2 spawn, string spawnScene,
                                IEnumerable<string> brokenIds, IEnumerable<string> visitedRooms, IEnumerable<string> mapZones,
                                IEnumerable<string> flags, int bonusHearts, int bonusEssence, int shards)
        {
            var ids = new string[abilities.UnlockedIds.Count];
            int i = 0;
            foreach (var id in abilities.UnlockedIds) ids[i++] = id;

            var broken = new List<string>(brokenIds);

            var data = new SaveData
            {
                abilityIds = ids,
                hasSpawn = true,
                spawnX = spawn.x,
                spawnY = spawn.y,
                spawnScene = spawnScene,
                brokenIds = broken.ToArray(),
                visitedRooms = new List<string>(visitedRooms).ToArray(),
                mapZones = new List<string>(mapZones).ToArray(),
                flags = new List<string>(flags).ToArray(),
                bonusHearts = bonusHearts,
                bonusEssence = bonusEssence,
                shards = shards
            };

            File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
        }

        public static bool TryLoad(out SaveData data)
        {
            data = null;
            if (!File.Exists(FilePath)) return false;

            data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
            return data != null;
        }

        public static void Delete()
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
            Debug.Log("Shiftshape save deleted: " + FilePath);
        }
    }
}
