using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// A partial map lying in the world (GDD: the map is not revealed automatically; maps are found or bought).
    /// Touch it to reveal its whole zone on the map. Saved at once. Hidden for good once collected.
    /// Setup: a Collider2D with Is Trigger + this script.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class MapPiece : MonoBehaviour
    {
        [Tooltip("Zone this map reveals, the same id as the rooms' Zone Id (e.g. dew_fields).")]
        [SerializeField] string zoneId = "dew_fields";

        float messageTimer;
        string message;

        void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        void Start()
        {
            var session = GameSession.Instance;
            if (session != null && session.HasMap(zoneId)) gameObject.SetActive(false);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (other.GetComponentInParent<PlayerHealth>() == null) return;

            var session = GameSession.Instance;
            if (session != null) session.RevealZone(zoneId);
            Sfx.Play("item_get", 1f, 0f);

            string zoneName = MapData.Asset != null ? MapData.Asset.ZoneName(zoneId) : zoneId;
            MapScreen.Notify($"Found the map of {zoneName}. Press Tab to view it.");
            // TODO: pickup sound / VFX
            gameObject.SetActive(false);
        }
    }
}
