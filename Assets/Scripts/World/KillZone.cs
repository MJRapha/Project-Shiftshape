using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Trigger area (pit, spikes, void). Damages the player and sends them back to where they entered the room.
    /// If the damage kills them, they go back to the last bench instead (PlayerHealth handles that).
    /// A down strike on it bounces the player (pogo).
    /// Needs a Collider2D with "Is Trigger" checked.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class KillZone : MonoBehaviour
    {
        [SerializeField] int damage = 1;

        void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            var health = other.GetComponentInParent<PlayerHealth>();
            if (health == null) return;

            int before = health.Current;
            bool hit = health.TakeDamage(damage, transform.position);
            bool died = hit && before <= damage;            // then PlayerHealth sends them to the bench
            if (!died) health.RespawnAtHazardPoint();       // also when invulnerable: never leave them in the pit
        }
    }
}
