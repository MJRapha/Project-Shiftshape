using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Sells a zone's map for Shards (GDD: the map is not revealed automatically; maps are found or bought).
    /// Stand next to the seller and press F (gamepad: North) to buy. Bought maps are saved at once.
    /// Setup: a sprite with a Collider2D (Is Trigger) a bit wider than the seller + this script.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class MapSeller : MonoBehaviour
    {
        [Tooltip("Zone whose map is sold, the same id as the rooms' Zone Id (e.g. dew_fields).")]
        [SerializeField] string zoneId = "dew_fields";
        [SerializeField] int price = 25;

        PlayerHealth player;
        PlayerInputReader input;
        PlayerWallet wallet;
        SpriteRenderer art;

        void Start()
        {
            art = ObjectArt.Dress(GetComponent<SpriteRenderer>(), ObjectArt.Kind.MapSeller);
        }

        void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        string ZoneName => MapData.Asset != null ? MapData.Asset.ZoneName(zoneId) : zoneId;
        bool Sold => GameSession.Instance != null && GameSession.Instance.HasMap(zoneId);

        void OnTriggerEnter2D(Collider2D other)
        {
            var h = other.GetComponentInParent<PlayerHealth>();
            if (h == null) return;
            player = h;
            input = h.GetComponent<PlayerInputReader>();
            wallet = h.GetComponent<PlayerWallet>();
        }

        void OnTriggerExit2D(Collider2D other)
        {
            if (player != null && other.GetComponentInParent<PlayerHealth>() == player)
            {
                player = null;
                input = null;
            }
        }

        void Update()
        {
            if (player == null) return;
            // turn to face the customer (the art faces right)
            if (art != null) art.flipX = player.transform.position.x < transform.position.x;

            if (Sold) GameHUD.Prompt("Map seller: \"Safe travels.\"");
            else GameHUD.Prompt($"Press F to buy the map of {ZoneName} ({price} Shards)");

            if (Time.timeScale == 0f) return;   // map or pause menu open
            if (input != null && input.ConsumeInteract() && !Sold) Buy();
        }

        void Buy()
        {
            var hud = GameHUD.Instance;
            if (wallet == null || !wallet.TrySpend(price))
            {
                if (hud != null) hud.Message($"Not enough Shards. Defeat enemies to collect them.", 2.5f);
                Sfx.Play("no_essence", 1f, 0f);
                return;
            }

            var session = GameSession.Instance;
            if (session != null) session.RevealZone(zoneId);   // saves (the Shards spent too)
            Sfx.Play("buy", 1f, 0f);
            MapScreen.Notify($"Bought the map of {ZoneName}. Press Tab to view it.");
        }
    }
}
