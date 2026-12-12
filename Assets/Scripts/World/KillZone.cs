using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Trigger area (pit, spikes, void). Damages the player and sends him back to his spawn point.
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

            health.TakeDamage(damage, transform.position);
            health.RespawnAtSpawn();
        }
    }
}
