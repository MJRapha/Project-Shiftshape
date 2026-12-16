using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Touch to gain an extra heart (max health +1, fully healed). Taken once per save.
    /// Setup: a small sprite with a Collider2D (Is Trigger) + this script, with a unique Item Id.
    /// Used as the Dew Mantis reward for now. The GDD gives zone bosses a Shift Form upgrade instead,
    /// which can replace this once Shift Forms are in.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class HeartUpgrade : MonoBehaviour
    {
        [Tooltip("Unique per pickup. Saved once taken.")]
        [SerializeField] string itemId = "heart_dew_mantis";
        [SerializeField] int hearts = 1;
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
            if (sprite == null) sprite = GetComponent<SpriteRenderer>();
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

            health.AddMaxHealth(hearts);
            var hud = GameHUD.Instance;
            if (hud != null) hud.Banner(title, description, 3.5f);

            var session = GameSession.Instance;
            if (session != null) session.SetFlag(Flag);   // also saves the new max health
            Hide();
        }
    }
}
