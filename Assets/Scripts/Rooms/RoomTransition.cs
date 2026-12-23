using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shiftshape
{
    /// <summary>
    /// Moves the player between rooms: fade out, load the room's scene, place the player at the arrival door,
    /// set the camera limits, fade in. Also used for respawning at a bench in another room, and for loading the save.
    /// Lives on the GameSessions object (which survives room loads). Every arrival marks the room as visited.
    /// </summary>
    public class RoomTransition : MonoBehaviour
    {
        public static RoomTransition Instance { get; private set; }

        [SerializeField] float fadeTime = 0.25f;
        [SerializeField] Color fadeColor = Color.black;

        public bool IsBusy { get; private set; }
        public float LastArrivalTime { get; private set; } = -10f;

        PlayerController player;
        PlayerHealth health;
        Rigidbody2D playerBody;
        CameraFollow2D cameraFollow;
        float fade;   // 0 = clear, 1 = fully covered

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        IEnumerator Start()
        {
            FindReferences();
            yield return null;   // after GameSession.Start, which may move the player to the saved bench
            if (!IsBusy) Arrive();
        }

        /// <summary>Load another room and place the player at the door with this id.</summary>
        public void GoThroughDoor(string scene, string doorId)
        {
            if (IsBusy) return;
            Sfx.Play("door", 1f, 0.05f);
            StartCoroutine(Run(scene, doorId, null));
        }

        /// <summary>New game: cover the screen at once (the first scene is never seen) and go to the start room.</summary>
        public void StartAt(string scene, string doorId)
        {
            if (IsBusy) return;
            fade = 1f;
            StartCoroutine(Run(scene, doorId, null));
        }

        /// <summary>Like StartAt, but to a position (continuing at a bench, entering the training area).</summary>
        public void StartAt(string scene, Vector2 position)
        {
            if (IsBusy) return;
            fade = 1f;
            StartCoroutine(Run(scene, null, position));
        }

        /// <summary>Load a room (or reload this one) and place the player at a position. Used for benches and death.</summary>
        public void LoadAt(string scene, Vector2 position)
        {
            if (!IsBusy) StartCoroutine(Run(scene, null, position));
        }

        IEnumerator Run(string scene, string doorId, Vector2? position)
        {
            if (string.IsNullOrEmpty(scene) || !Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"RoomTransition: scene '{scene}' can't be loaded. Check the name, and that it is in " +
                               "File > Build Profiles > Scene List.", this);
                yield break;
            }

            IsBusy = true;
            FindReferences();
            Freeze(true);
            yield return FadeTo(1f);

            var load = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            while (!load.isDone) yield return null;
            yield return null;   // let the new room's objects run Awake/Start

            Vector2 spawn = player != null ? (Vector2)player.transform.position : Vector2.zero;
            Vector2 velocity = Vector2.zero;

            if (doorId != null)
            {
                var door = RoomDoor.Find(doorId);
                if (door != null)
                {
                    spawn = door.SpawnPosition;
                    velocity = door.ArrivalVelocity;
                }
                else
                {
                    Debug.LogWarning($"RoomTransition: no door with id '{doorId}' in scene '{scene}'. The player stays where they were.", this);
                }
            }
            else if (position.HasValue)
            {
                spawn = position.Value;
            }

            Place(spawn);
            Freeze(false);
            if (playerBody != null) playerBody.linearVelocity = velocity;
            Arrive();

            yield return FadeTo(0f);
            IsBusy = false;
        }

        /// <summary>Settles the player into the room that is loaded now.</summary>
        void Arrive()
        {
            FindReferences();
            var room = Room.Current;

            if (cameraFollow != null)
            {
                cameraFollow.SetBounds(room != null ? room.CameraBounds : null);
                cameraFollow.SetSize(room != null ? room.CameraSize : 0f, instant: true);
                cameraFollow.SnapToTarget();
            }
            if (health != null) health.SetHazardPoint(health.transform.position);   // spikes/pits send you back here

            var session = GameSession.Instance;
            if (session != null) session.MarkVisited(room != null ? room.Id : SceneManager.GetActiveScene().name);
            Music.ForRoom(room);

            LastArrivalTime = Time.time;
        }

        void Place(Vector2 position)
        {
            if (player == null) return;
            var p = player.transform.position;
            player.transform.position = new Vector3(position.x, position.y, p.z);
            if (playerBody != null) playerBody.position = position;
        }

        void Freeze(bool frozen)
        {
            if (player == null) return;
            player.enabled = !frozen;                         // no movement input
            if (playerBody != null)
            {
                playerBody.linearVelocity = Vector2.zero;
                playerBody.simulated = !frozen;               // no gravity, no collisions while loading
            }
        }

        void FindReferences()
        {
            if (player == null) player = FindFirstObjectByType<PlayerController>();
            if (player != null && playerBody == null) playerBody = player.GetComponent<Rigidbody2D>();
            if (player != null && health == null) health = player.GetComponent<PlayerHealth>();
            if (cameraFollow == null) cameraFollow = FindFirstObjectByType<CameraFollow2D>();
        }

        IEnumerator FadeTo(float target)
        {
            if (fadeTime <= 0f)
            {
                fade = target;
                yield break;
            }
            while (!Mathf.Approximately(fade, target))
            {
                fade = Mathf.MoveTowards(fade, target, Time.unscaledDeltaTime / fadeTime);
                yield return null;
            }
        }

        // Temporary full-screen fade, replace with a UI Canvas later
        void OnGUI()
        {
            if (fade <= 0f) return;
            GUI.depth = -1000;   // on top of the other temporary UI
            GUI.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
