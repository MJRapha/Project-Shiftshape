using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// One per room scene. Gives the room its id (for the save and, later, the map) and the area the camera may show.
    /// Setup: an empty object with this script and a BoxCollider2D (Is Trigger) covering the whole room.
    /// Put that object on the "Ignore Raycast" layer so attacks and sensors never notice it.
    /// </summary>
    public class Room : MonoBehaviour
    {
        [Tooltip("Stable id for the save and the map. Empty = the scene's name. Do not rename after release.")]
        [SerializeField] string roomId;

        [Tooltip("Box covering the whole room. The camera never shows outside it. Also the room's outline on the map.")]
        [SerializeField] Collider2D cameraBounds;

        [Tooltip("Camera zoom in this room (orthographic size, e.g. 8 to see a whole boss arena). 0 = the normal zoom.")]
        [SerializeField] float cameraSize;

        [Tooltip("Music for this room: a track in Resources/Audio/Music (e.g. \"boss\"), or \"none\" for silence. " +
                 "Empty = the zone's track.")]
        [SerializeField] string music;

        [Tooltip("Art for this room instead of its zone's, e.g. \"dew_hollow\" (Dew moss on cave rock, for rooms next to " +
                 "the caves). Empty = the zone's art. See Art/ZoneArt.cs.")]
        [SerializeField] string artStyle;

        [Header("Map")]
        [Tooltip("Zone this room belongs to (e.g. dew_fields). Finding that zone's map reveals the room.")]
        [SerializeField] string zoneId = "dew_fields";
        [Tooltip("Moves the room on the map so it sits next to its neighbours (each room scene has its own coordinates). " +
                 "Run Shiftshape > Rebuild World Map after changing it.")]
        [SerializeField] Vector2 mapOffset;

        public string Id => string.IsNullOrEmpty(roomId) ? gameObject.scene.name : roomId;
        public Collider2D CameraBounds => cameraBounds;
        public float CameraSize => cameraSize;
        public string ZoneId => zoneId;
        public Vector2 MapOffset => mapOffset;
        public string MusicTrack => music;
        public string ArtStyle => artStyle;

        /// <summary>The room of the scene that is loaded now, or null.</summary>
        public static Room Current => FindFirstObjectByType<Room>();

        void Start()
        {
            MapData.RememberIfMissing(this);   // safety net if the World Map asset wasn't rebuilt
            ZoneArt.Dress(this);               // the zone's ground and background art (Art/ZoneArt.cs)
        }

        // Safety net: a player who somehow leaves the room (through a gap in its walls, past a door) is put back
        // where they entered it, instead of falling forever out of sight
        const float LostMargin = 2f;
        PlayerHealth player;

        void Update()
        {
            if (cameraBounds == null) return;
            if (player == null)
            {
                player = FindFirstObjectByType<PlayerHealth>();
                if (player == null) return;
            }
            var transition = RoomTransition.Instance;
            if (transition != null && transition.IsBusy) return;

            var b = cameraBounds.bounds;
            b.Expand(new Vector3(LostMargin * 2f, LostMargin * 2f, 0f));
            Vector2 p = player.transform.position;
            if (p.x < b.min.x || p.x > b.max.x || p.y < b.min.y || p.y > b.max.y)
            {
                Debug.LogWarning($"Room '{Id}': the player left the room at {p}. Sent back to where they entered it.", this);
                player.RespawnAtHazardPoint();
                var cam = FindFirstObjectByType<CameraFollow2D>();
                if (cam != null) cam.SnapToTarget();
            }
        }

        void Reset()
        {
            cameraBounds = GetComponent<Collider2D>();
            if (cameraBounds != null) cameraBounds.isTrigger = true;
        }
    }
}
