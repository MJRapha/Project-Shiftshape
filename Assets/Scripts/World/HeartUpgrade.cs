using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Touch to take a permanent upgrade. Taken once per save.
    /// - Heart: max health +1 (fully healed). Zone bosses drop one; beating the boss also upgrades its zone's
    ///   Shift Form (ShiftFormController reads the "boss:..." flag), so the boss hearts' text says so.
    /// - Essence Vessel: holds 3 more Essence, one more heal orb.
    /// Setup: a small sprite with a Collider2D (Is Trigger) + this script, with a unique Item Id.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class HeartUpgrade : MonoBehaviour
    {
        [Tooltip("Unique per pickup. Saved once taken.")]
        [SerializeField] string itemId = "heart_dew_mantis";
        public enum Kind { Heart, EssenceVessel }
        [SerializeField] Kind kind = Kind.Heart;
        [Tooltip("Heart: extra hearts.")]
        [SerializeField] int hearts = 1;
        [Tooltip("Essence Vessel: extra Essence (3 = one heal orb).")]
        [SerializeField] int essence = 3;
        [SerializeField] string title = "Heart of Dew";
        [SerializeField] string description = "Your health grows by one heart.";

        Vector3 basePosition;
        SpriteRenderer sprite;

        string Flag => "item:" + itemId;

        void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        bool taken;

        void OnEnable()
        {
            // the flat block becomes a drawn heart or vessel (the art is what bobs, glows and hides)
            if (sprite == null) sprite = ObjectArt.Dress(GetComponent<SpriteRenderer>(),
                                                         kind == Kind.Heart ? ObjectArt.Kind.Heart : ObjectArt.Kind.EssenceVessel);
            basePosition = transform.position;

            // Already taken in this save: stay hidden (switching the object off here would clash with it being switched on)
            var session = GameSession.Instance;
            if (session != null && session.HasFlag(Flag)) Hide();
        }

        void Hide()
        {
            taken = true;
            if (sprite != null) sprite.enabled = false;
            GetComponent<Collider2D>().enabled = false;
        }

        void Update()
        {
            if (taken) return;
            // Bob and glow so it reads as something to take
            transform.position = basePosition + Vector3.up * (0.15f * Mathf.Sin(Time.time * 3f));
            if (sprite != null)
            {
                var c = sprite.color;
                c.a = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f);
                sprite.color = c;
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            var health = other.GetComponentInParent<PlayerHealth>();
            if (taken || health == null) return;

            if (kind == Kind.Heart) health.AddMaxHealth(hearts);
            else
            {
                var pool = health.GetComponent<PlayerEssence>();
                if (pool == null) return;
                pool.AddMax(essence);
            }
            var hud = GameHUD.Instance;
            if (hud != null) hud.Banner(title, description, 3.5f);
            Sfx.Play("item_get", 1f, 0f);
            Fx.Sparkle(transform.position, Color.white, 14);
            Fx.ScreenFlash(new Color(1f, 1f, 1f, 0.35f), 0.4f);

            var session = GameSession.Instance;
            if (session != null) session.SetFlag(Flag);   // also saves the new max health / Essence
            Hide();
        }
    }
}
