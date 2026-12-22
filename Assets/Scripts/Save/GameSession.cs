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
        PlayerEssence essence;
        PlayerWallet wallet;
        // Added by PlayerController in its own Awake, so looked up when first needed
        PlayerWallet Wallet => wallet != null ? wallet : wallet = player != null ? player.GetComponent<PlayerWallet>() : null;

        /// <summary>How the title screen started this run.</summary>
        public enum StartMode { Continue, NewGame, Training }

        /// <summary>True in the training area (title screen > Training Area): nothing is saved.</summary>
        public bool Training { get; private set; }
        /// <summary>A save file was found (the title screen offers Continue).</summary>
        public bool HasSave => loaded != null;
        bool begun;

        readonly HashSet<string> brokenIds = new HashSet<string>();
        readonly HashSet<string> visitedRooms = new HashSet<string>();
        readonly HashSet<string> mapZones = new HashSet<string>();
        readonly HashSet<string> flags = new HashSet<string>();
        readonly List<BenchSpot> benches = new List<BenchSpot>();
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
                if (loaded.benches != null) foreach (var b in loaded.benches) if (b != null && !string.IsNullOrEmpty(b.scene)) benches.Add(b);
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

            // The title screen chooses how to start (Begin). Without one, continue straight away.
            if (!TitleScreen.IsOpen) Begin(StartMode.Continue);
        }

        /// <summary>Starts the run: continue the save, start a new game, or enter the training area.</summary>
        public void Begin(StartMode mode)
        {
            if (begun || player == null || abilities == null) return;
            begun = true;
            string current = SceneManager.GetActiveScene().name;
            var transition = RoomTransition.Instance;

            if (mode != StartMode.Continue)
            {
                // Start from nothing. New Game also erases the file; the training area just never writes it.
                if (mode == StartMode.NewGame) SaveSystem.Delete();
                loaded = null;
                brokenIds.Clear();
                visitedRooms.Clear();
                mapZones.Clear();
                flags.Clear();
                benches.Clear();
            }

            if (mode == StartMode.Training)
            {
                Training = true;
                // Reload this scene so walls, pickups and enemies come back as they were before any save
                Vector2 here = player.transform.position;
                player.SetSpawnPoint(here, current);
                if (transition != null) transition.StartAt(current, here);
                if (GameHUD.Instance != null) GameHUD.Instance.Message("Training Area: nothing is saved here", 3f);
                return;
            }

            if (loaded != null)
            {
                abilities.RestoreFrom(loaded.abilityIds);
                if (loaded.bonusHearts > 0) player.AddMaxHealth(loaded.bonusHearts);
                if (loaded.bonusEssence > 0 && essence != null) essence.AddMax(loaded.bonusEssence);
                if (Wallet != null) Wallet.Restore(loaded.shards);
            }

            // Where to continue. A save whose spot is in the scene Play was pressed in (the Level1 training area,
            // from before the title screen) doesn't count: go to the start room.
            string savedScene = loaded == null || !loaded.hasSpawn ? null
                              : string.IsNullOrEmpty(loaded.spawnScene) ? current : loaded.spawnScene;
            bool goToStart = !string.IsNullOrEmpty(startScene) && current != startScene &&
                             transition != null && (savedScene == null || savedScene == current);

            if (goToStart)
            {
                StartCoroutine(GoToStart());
            }
            else if (savedScene != null)
            {
                var pos = new Vector3(loaded.spawnX, loaded.spawnY, player.transform.position.z);
                player.SetSpawnPoint(pos, savedScene);

                // Continue at the last bench, loading its room
                if (transition != null) transition.StartAt(savedScene, pos);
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

        /// <summary>A map was found (MapPiece) or bought (MapSeller): show this zone on the map. Saved at once.</summary>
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

        /// <summary>Benches rested at, in the order they were found: the fast-travel list.</summary>
        public IReadOnlyList<BenchSpot> Benches => benches;

        /// <summary>A bench was rested at: add it to the fast-travel list (or update it). Written on the next save.</summary>
        public void RememberBench(string scene, string zoneId, string name, Vector2 point)
        {
            if (string.IsNullOrEmpty(scene) || Training) return;
            BenchSpot spot = null;
            foreach (var b in benches)
                if (b.scene == scene && (new Vector2(b.x, b.y) - point).sqrMagnitude < 4f) { spot = b; break; }
            if (spot == null) benches.Add(spot = new BenchSpot());
            spot.scene = scene;
            spot.zoneId = zoneId;
            spot.name = name;
            spot.x = point.x;
            spot.y = point.y;
        }

        public void SaveNow()
        {
            if (player == null || abilities == null || Training || !begun) return;
            SaveSystem.Save(abilities, player.SpawnPoint, player.SpawnScene, brokenIds, visitedRooms, mapZones,
                            flags, player.BonusHearts, essence != null ? essence.BonusMax : 0, Wallet != null ? Wallet.Shards : 0,
                            benches);
        }

        [ContextMenu("Delete Save")]
        void DeleteSave() => SaveSystem.Delete();
    }
}
