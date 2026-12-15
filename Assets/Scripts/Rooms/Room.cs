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

        [Tooltip("Box covering the whole room. The camera never shows outside it.")]
        [SerializeField] Collider2D cameraBounds;

        public string Id => string.IsNullOrEmpty(roomId) ? gameObject.scene.name : roomId;
        public Collider2D CameraBounds => cameraBounds;

        /// <summary>The room of the scene that is loaded now, or null.</summary>
        public static Room Current => FindFirstObjectByType<Room>();

        void Reset()
        {
            cameraBounds = GetComponent<Collider2D>();
            if (cameraBounds != null) cameraBounds.isTrigger = true;
        }
    }
}
