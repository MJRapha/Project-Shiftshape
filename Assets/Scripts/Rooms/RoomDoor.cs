using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// A way into another room (scene).
    ///  - Touch: walk into the trigger. Use for openings at the edge of a room.
    ///  - Interact: stand in it and press F (gamepad North). Use for doorways.
    /// Each door has an id. The door on the other side names this scene and this id, and this door names it back.
    /// Setup: a Collider2D with Is Trigger + this script. The target scene must be in the build scene list
    /// (File > Build Profiles > Scene List).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class RoomDoor : MonoBehaviour
    {
        /// <summary>Arrival: only a place to arrive at (the start point, the training area's way in). It never leads anywhere.</summary>
        public enum Mode { Touch, Interact, Arrival }

        [Tooltip("This door's id, unique within its scene.")]
        [SerializeField] string doorId = "A";

        [Header("Where it leads")]
        [Tooltip("Scene name to load, e.g. Shiftshape-Room02.")]
        [SerializeField] string targetScene;
        [Tooltip("Id of the door you arrive at in that scene.")]
        [SerializeField] string targetDoorId = "A";

        [Header("Behaviour")]
        [SerializeField] Mode mode = Mode.Touch;
        [Tooltip("Where the player appears when ARRIVING through this door, relative to it. For Touch doors keep it outside the trigger.")]
        [SerializeField] Vector2 spawnOffset = new Vector2(1.5f, 0f);
        [Tooltip("Velocity given to the player on arrival, e.g. upward for a door at the bottom of a shaft.")]
        [SerializeField] Vector2 arrivalVelocity;

        // A door can't send the player back right after they arrived (stops ping-ponging between two Touch doors)
        const float ArrivalGrace = 0.3f;

        PlayerInputReader playerInside;

        public string Id => doorId;
        public Vector2 SpawnPosition => (Vector2)transform.position + spawnOffset;
        public Vector2 ArrivalVelocity => arrivalVelocity;

        /// <summary>The door with this id in the loaded scene, or null.</summary>
        public static RoomDoor Find(string id)
        {
            foreach (var d in FindObjectsByType<RoomDoor>(FindObjectsSortMode.None))
                if (d.doorId == id) return d;
            return null;
        }

        void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null) return;

            playerInside = player.GetComponent<PlayerInputReader>();
            if (mode == Mode.Touch) TryGo();
        }

        void OnTriggerExit2D(Collider2D other)
        {
            if (other.GetComponentInParent<PlayerController>() != null) playerInside = null;
        }

        void Update()
        {
            if (mode == Mode.Interact && playerInside != null)
            {
                var transition = RoomTransition.Instance;
                if (transition == null || !transition.IsBusy) GameHUD.Prompt("Press F to enter");
            }

            if (Time.timeScale == 0f) return;   // map or pause menu open
            // A Touch door keeps trying while the player stands in it: if they ran into it during the arrival
            // grace (straight back the way they came), it still takes them once the grace is over, instead of
            // letting them walk out through the opening and off the edge of the room
            if (mode == Mode.Touch && playerInside != null) TryGo();
            if (mode == Mode.Interact && playerInside != null && playerInside.ConsumeInteract()) TryGo();
        }

        void TryGo()
        {
            var transition = RoomTransition.Instance;
            if (transition == null)
            {
                Debug.LogWarning("RoomDoor: no RoomTransition in the game (it lives on the GameSessions object).", this);
                return;
            }
            if (transition.IsBusy || Time.time - transition.LastArrivalTime < ArrivalGrace) return;

            transition.GoThroughDoor(targetScene, targetDoorId);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.1f);
            Vector3 spawn = transform.position + (Vector3)spawnOffset;
            Gizmos.DrawWireSphere(spawn, 0.25f);
            Gizmos.DrawLine(transform.position, spawn);
        }
    }
}
