using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Put ONE of these in the scene. On start it loads the save (abilities, last bench, broken walls),
    /// and it saves automatically whenever a new ability is stolen. Benches call SaveNow().
    ///
    /// While testing: right-click this component's header > "Delete Save" to start fresh,
    /// otherwise you keep the abilities you already stole.
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        public static GameSession Instance { get; private set; }

        [SerializeField] PlayerHealth player;
        [SerializeField] AbilityController abilities;

        readonly HashSet<string> brokenIds = new HashSet<string>();
        SaveData loaded;

        void Awake()
        {
            Instance = this;

            if (player == null) player = FindFirstObjectByType<PlayerHealth>();
            if (abilities == null) abilities = FindFirstObjectByType<AbilityController>();

            // Read the file early (Awake) so objects like BreakableWall can query it in their own Start
            if (SaveSystem.TryLoad(out loaded) && loaded.brokenIds != null)
                foreach (var id in loaded.brokenIds) brokenIds.Add(id);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (player == null || abilities == null)
            {
                Debug.LogError("GameSession: no player (PlayerHealth + AbilityController) found in the scene. Saving is disabled.", this);
                enabled = false;
                return;
            }

            if (loaded != null)
            {
                abilities.RestoreFrom(loaded.abilityIds);

                if (loaded.hasSpawn)
                {
                    var pos = new Vector3(loaded.spawnX, loaded.spawnY, player.transform.position.z);
                    player.SetSpawnPoint(pos);
                    player.RespawnAtSpawn();
                }
            }

            // Subscribe AFTER restoring, so loading doesn't trigger a save
            abilities.Unlocked += _ => SaveNow();
        }

        public bool IsBroken(string id) => brokenIds.Contains(id);

        /// <summary>Remembered in memory now, written to disk on the next save (bench or new ability).</summary>
        public void MarkBroken(string id)
        {
            if (!string.IsNullOrEmpty(id)) brokenIds.Add(id);
        }

        public void SaveNow()
        {
            if (player == null || abilities == null) return;
            SaveSystem.Save(abilities, player.SpawnPoint, brokenIds);
        }

        [ContextMenu("Delete Save")]
        void DeleteSave() => SaveSystem.Delete();
    }
}
