using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Checkpoint. Stand in its trigger and press F (gamepad: North) to rest:
    /// full heal, respawn point set here, game saved.
    /// Needs a Collider2D with "Is Trigger" checked. Place it on the floor, a bit wider than the sprite.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Bench : MonoBehaviour
    {
        [Tooltip("Where the player respawns, relative to this object. Raise Y if he spawns inside the floor.")]
        [SerializeField] Vector2 respawnOffset = new Vector2(0f, 1f);

        GameSession session;
        PlayerHealth player;
        PlayerInputReader input;
        float messageTimer;

        void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        void Start()
        {
            session = FindFirstObjectByType<GameSession>();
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
            if (messageTimer > 0f) messageTimer -= Time.deltaTime;

            if (Time.timeScale == 0f) return;   // map open
            if (player != null && input != null && input.ConsumeInteract()) Rest();
        }

        void Rest()
        {
            Vector3 point = transform.position + (Vector3)respawnOffset;
            point.z = player.transform.position.z;

            player.SetSpawnPoint(point, gameObject.scene.name);
            player.RestoreFull();
            if (session != null) session.SaveNow();

            messageTimer = 1.5f;
        }

        // Throw-away prompt, replace with real UI later
        void OnGUI()
        {
            float w = 220f;
            var rect = new Rect((Screen.width - w) / 2f, Screen.height - 60f, w, 24f);

            if (messageTimer > 0f) GUI.Label(rect, "Rested. Game saved.");
            else if (player != null) GUI.Label(rect, "Press F to rest");
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position + (Vector3)respawnOffset, 0.3f);
        }
    }
}
