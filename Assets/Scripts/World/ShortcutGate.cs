using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// A shortcut that opens from one side only (GDD: shortcuts that open from the other side).
    /// The barrier blocks the way; this object's trigger is the lever area, placed on the far side only.
    /// Stand in it and press F (gamepad: North): the barrier is removed for good (saved).
    /// Setup: this object = a lever sprite + a Collider2D (Is Trigger). Barrier = a separate block on the
    /// Ground layer with a solid BoxCollider2D, dragged into Barrier. Give every gate a unique Gate Id.
    /// The other room can show the same shortcut closed: put a ShortcutGate with the same Gate Id and
    /// Has Lever off on its block (Barrier = itself). It opens once the lever side was used.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ShortcutGate : MonoBehaviour
    {
        [Tooltip("Unique per gate. Saved once opened.")]
        [SerializeField] string gateId = "dew_shortcut";
        [Tooltip("Off: no lever here, this gate only opens if the lever was pulled (e.g. in another room).")]
        [SerializeField] bool hasLever = true;
        [Tooltip("The block that closes the way. Switched off when the gate opens.")]
        [SerializeField] GameObject barrier;
        [SerializeField] string prompt = "Press F to open the shortcut";
        [SerializeField] Color openedColor = new Color(0.45f, 0.45f, 0.4f, 1f);

        PlayerHealth player;
        PlayerInputReader input;
        SpriteRenderer sprite;
        bool open;

        string Flag => "gate:" + gateId;

        public bool IsOpen => open;
        public bool HasLever => hasLever;

        void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        void Start()
        {
            sprite = GetComponent<SpriteRenderer>();
            var session = GameSession.Instance;
            if (session != null && session.HasFlag(Flag)) SetOpen();
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            var h = other.GetComponentInParent<PlayerHealth>();
            if (h == null) return;
            player = h;
            input = h.GetComponent<PlayerInputReader>();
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
            if (open || player == null || !hasLever) return;
            GameHUD.Prompt(prompt);

            if (Time.timeScale == 0f) return;   // map or pause menu open
            if (input != null && input.ConsumeInteract()) Open();
        }

        void Open()
        {
            SetOpen();
            Sfx.Play("lever", 1f, 0f);
            Sfx.Play("gate_open", 1f, 0f);
            CameraFollow2D.Shake(0.2f, 0.35f);
            if (GameHUD.Instance != null) GameHUD.Instance.Message("A shortcut opened", 2.5f);
            var session = GameSession.Instance;
            if (session != null) session.SetFlag(Flag);
        }

        void SetOpen()
        {
            open = true;
            if (barrier != null) barrier.SetActive(false);
            if (!hasLever) return;
            if (sprite != null) sprite.color = openedColor;
            // The lever tips over
            transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
        }

        void OnDrawGizmosSelected()
        {
            if (barrier == null) return;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(transform.position, barrier.transform.position);
        }
    }
}
