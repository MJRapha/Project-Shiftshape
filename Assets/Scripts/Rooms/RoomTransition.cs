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

        // ---------------------------------------------------------------- iris wipe

        Texture2D iris;          // black with a round hole in the middle
        Vector2 irisCenter;      // where the circle closes to and opens from, in GUI pixels

        /// <summary>
        /// The screen closes in a circle around the player and opens again around them in the new room.
        /// `fade` 0 = fully open, 1 = fully black.
        /// </summary>
        void OnGUI()
        {
            if (fade <= 0f) return;
            GUI.depth = -1000;   // on top of the other temporary UI
            GUI.color = fadeColor;

            if (fade >= 0.999f)
            {
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                return;
            }

            if (Event.current.type == EventType.Repaint) TrackPlayer();
            float maxR = new Vector2(Mathf.Max(irisCenter.x, Screen.width - irisCenter.x),
                                     Mathf.Max(irisCenter.y, Screen.height - irisCenter.y)).magnitude;
            float t = 1f - fade;
            float r = maxR * t * t * (3f - 2f * t);   // eased
            var hole = new Rect(irisCenter.x - r, irisCenter.y - r, r * 2f, r * 2f);

            GUI.DrawTexture(hole, Iris());
            // black everywhere around the hole's square
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Mathf.Max(0f, hole.yMin)), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, hole.yMax, Screen.width, Mathf.Max(0f, Screen.height - hole.yMax)), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, hole.yMin, Mathf.Max(0f, hole.xMin), hole.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(hole.xMax, hole.yMin, Mathf.Max(0f, Screen.width - hole.xMax), hole.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void TrackPlayer()
        {
            var cam = Camera.main;
            if (cam == null || player == null)
            {
                irisCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                return;
            }
            Vector3 sp = cam.WorldToScreenPoint(player.transform.position);
            irisCenter = new Vector2(Mathf.Clamp(sp.x, 0f, Screen.width), Mathf.Clamp(Screen.height - sp.y, 0f, Screen.height));
        }

        Texture2D Iris()
        {
            if (iris != null) return iris;
            const int size = 256;
            iris = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            float c = (size - 1) / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x - c, y - c).magnitude;
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(d - (size / 2f - 1.5f)));   // soft 1-pixel edge
                }
            iris.SetPixels(px);
            iris.Apply();
            return iris;
        }
    }
}
