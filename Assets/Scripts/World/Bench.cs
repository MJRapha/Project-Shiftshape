using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Checkpoint. Stand in its trigger and press F (gamepad: North) to rest:
    /// full heal, respawn point set here, game saved. Resting also adds the bench to the fast-travel list,
    /// and once two or more benches are known it opens the travel menu (TravelMenu) to go to another one.
    /// The training area's benches (zone "training") never join the list.
    /// Needs a Collider2D with "Is Trigger" checked. Place it on the floor, a bit wider than the sprite.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Bench : MonoBehaviour
    {
        [Tooltip("Where the player respawns, relative to this object. Raise Y if he spawns inside the floor.")]
        [SerializeField] Vector2 respawnOffset = new Vector2(0f, 1f);
        [Tooltip("Name in the fast-travel list. Empty = the room's name (\"Shiftshape-MossyWell\" shows as \"Mossy Well\").")]
        [SerializeField] string benchName;

        GameSession session;
        PlayerHealth player;
        PlayerInputReader input;

        void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        void Start()
        {
            ObjectArt.Dress(GetComponent<SpriteRenderer>(), ObjectArt.Kind.Bench);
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
            if (player != null) GameHUD.Prompt("Press F to rest");

            if (Time.timeScale == 0f) return;   // map or pause menu open
            if (player != null && input != null && input.ConsumeInteract()) Rest();
        }

        void Rest()
        {
            Vector3 point = transform.position + (Vector3)respawnOffset;
            point.z = player.transform.position.z;

            player.SetSpawnPoint(point, gameObject.scene.name);
            player.RestoreFull();
            Sfx.Play("bench", 1f, 0f);
            if (session != null) session.SaveNow();

            if (GameHUD.Instance != null) GameHUD.Instance.Message("Rested. Game saved.", 2f);

            // Fast travel: remember this bench, then offer the others
            if (session == null || session.Training) return;
            var room = Room.Current;
            string zone = room != null ? room.ZoneId : null;
            if (zone == "training") return;

            string scene = gameObject.scene.name;
            string name = !string.IsNullOrEmpty(benchName) ? benchName : TravelMenu.PrettyName(scene);
            session.RememberBench(scene, zone, name, point);
            session.SaveNow();
            if (session.Benches.Count > 1) TravelMenu.Show(session.Benches, scene, point, player);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position + (Vector3)respawnOffset, 0.3f);
        }
    }
}
