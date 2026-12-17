using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shiftshape
{
    /// <summary>
    /// Put ONE of these in the first scene, on an object with PersistentObject (it survives room loads).
    /// On start it loads the save (abilities, last bench and its room, broken walls, visited rooms, found maps),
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

        [Header("New game")]
        [Tooltip("Room a new game starts in, and the door (an Arrival door) the player appears at.")]
        [SerializeField] string startScene = "Shiftshape-DewfallGlade";
        [SerializeField] string startDoorId = "S";
        [Tooltip("Testing: a new game stays in the scene you pressed Play in (e.g. the Level1 training area) " +
                 "instead of going to the start room. Saved games always continue at their bench.")]
        [SerializeField] bool startInTraining;
        PlayerEssence essence;

        readonly HashSet<string> brokenIds = new HashSet<string>();
        readonly HashSet<string> visitedRooms = new HashSet<string>();
        readonly HashSet<string> mapZones = new HashSet<string>();
        readonly HashSet<string> flags = new HashSet<string>();
        SaveData loaded;

        public IReadOnlyCollection<string> VisitedRooms => visitedRooms;
        public IReadOnlyCollection<string> MapZones => mapZones;

        void Awake()
        {
            if (Instance != null && Instance != this) return;   // a copy from a reloaded scene: PersistentObject removes it
            Instance = this;

            if (player == null) player = FindFirstObjectByType<PlayerHealth>();
            if (abilities == null) abilities = FindFirstObjectByType<AbilityController>();
            if (player != null) essence = player.GetComponent<PlayerEssence>();

            // Read the file early (Awake) so objects like BreakableWall can query it in their own Start
            if (SaveSystem.TryLoad(out loaded))
            {
                if (loaded.brokenIds != null) foreach (var id in loaded.brokenIds) brokenIds.Add(id);
                if (loaded.visitedRooms != null) foreach (var id in loaded.visitedRooms) visitedRooms.Add(id);
                if (loaded.mapZones != null) foreach (var id in loaded.mapZones) mapZones.Add(id);
                if (loaded.flags != null) foreach (var id in loaded.flags) flags.Add(id);
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (Instance != this) return;

            if (player == null || abilities == null)
            {
                Debug.LogError("GameSession: no player (PlayerHealth + AbilityController) found in the scene. Saving is disabled.", this);
                enabled = false;
                return;
            }

            if (loaded != null)
            {
                abilities.RestoreFrom(loaded.abilityIds);
                if (loaded.bonusHearts > 0) player.AddMaxHealth(loaded.bonusHearts);
                if (loaded.bonusEssence > 0 && essence != null) essence.AddMax(loaded.bonusEssence);
            }

            // Where to continue. A save whose spot is in the scene Play was pressed in (the Level1 training area,
            // e.g. after taking its map piece) doesn't count: unless Start In Training is on, go to the start room.
            string current = SceneManager.GetActiveScene().name;
            string savedScene = loaded == null || !loaded.hasSpawn ? null
                              : string.IsNullOrEmpty(loaded.spawnScene) ? current : loaded.spawnScene;
            bool goToStart = !startInTraining && !string.IsNullOrEmpty(startScene) && current != startScene &&
                             RoomTransition.Instance != null && (savedScene == null || savedScene == current);

            if (goToStart)
            {
                StartCoroutine(GoToStart());
            }
            else if (savedScene != null)
            {
                var pos = new Vector3(loaded.spawnX, loaded.spawnY, player.transform.position.z);
                player.SetSpawnPoint(pos, savedScene);

                // Continue at the last bench, loading its room if it isn't this one
                if (savedScene != current && RoomTransition.Instance != null) RoomTransition.Instance.LoadAt(savedScene, pos);
                else player.RespawnAtSpawn();
            }

            // Subscribe AFTER restoring, so loading doesn't trigger a save
            abilities.Unlocked += _ => SaveNow();
        }

        System.Collections.IEnumerator GoToStart()
        {
            var transition = RoomTransition.Instance;
            transition.StartAt(startScene, startDoorId);
            while (transition != null && transition.IsBusy) yield return null;
            // Dying before the first bench brings you back here, not to the scene Play was pressed in
            if (player != null) player.SetSpawnPoint(player.transform.position, startScene);
        }

        public bool IsBroken(string id) => brokenIds.Contains(id);

        /// <summary>Remembered in memory now, written to disk on the next save (bench or new ability).</summary>
        public void MarkBroken(string id)
        {
            if (!string.IsNullOrEmpty(id)) brokenIds.Add(id);
        }

        public bool HasVisited(string roomId) => visitedRooms.Contains(roomId);

        /// <summary>Called by RoomTransition on every arrival. Written to disk on the next save.</summary>
        public void MarkVisited(string roomId)
        {
            if (!string.IsNullOrEmpty(roomId)) visitedRooms.Add(roomId);
        }

        public bool HasMap(string zoneId) => !string.IsNullOrEmpty(zoneId) && mapZones.Contains(zoneId);

        /// <summary>A map was found (MapPiece): show this zone on the map. Saved at once.</summary>
        public void RevealZone(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId) || !mapZones.Add(zoneId)) return;
            SaveNow();
        }

        /// <summary>One-time events: a boss beaten ("boss:dew_mantis"), an item taken ("item:...").</summary>
        public bool HasFlag(string flag) => !string.IsNullOrEmpty(flag) && flags.Contains(flag);

        /// <summary>Remembers a one-time event and saves at once.</summary>
        public void SetFlag(string flag)
        {
            if (string.IsNullOrEmpty(flag) || !flags.Add(flag)) return;
            SaveNow();
        }

        public void SaveNow()
        {
            if (player == null || abilities == null) return;
            SaveSystem.Save(abilities, player.SpawnPoint, player.SpawnScene, brokenIds, visitedRooms, mapZones,
                            flags, player.BonusHearts, essence != null ? essence.BonusMax : 0);
        }

        [ContextMenu("Delete Save")]
        void DeleteSave() => SaveSystem.Delete();
    }
}
