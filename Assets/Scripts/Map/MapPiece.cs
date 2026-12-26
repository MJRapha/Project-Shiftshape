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

        Vector3 basePosition;

        void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        void Start()
        {
            var session = GameSession.Instance;
            if (session != null && session.HasMap(zoneId)) { gameObject.SetActive(false); return; }
            ObjectArt.Dress(GetComponent<SpriteRenderer>(), ObjectArt.Kind.MapPiece);
            basePosition = transform.position;
        }

        void Update()
        {
            // a gentle bob so it reads as something to take
            transform.position = basePosition + Vector3.up * (0.1f * Mathf.Sin(Time.time * 2.5f));
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (other.GetComponentInParent<PlayerHealth>() == null) return;

            var session = GameSession.Instance;
            if (session != null) session.RevealZone(zoneId);
            Sfx.Play("item_get", 1f, 0f);

            string zoneName = MapData.Asset != null ? MapData.Asset.ZoneName(zoneId) : zoneId;
            MapScreen.Notify($"Found the map of {zoneName}. Press Tab to view it.");
            Fx.Sparkle(transform.position, new Color(1f, 0.85f, 0.5f, 1f), 10);
            gameObject.SetActive(false);
        }
    }
}
