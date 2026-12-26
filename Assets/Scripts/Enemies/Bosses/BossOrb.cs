using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// A slow glowing orb a boss shoots (see GloamwingBoss). Flies straight, hurts the player on touch, and passes
    /// through ledges: it only fades out when it leaves the arena (floor, walls, ceiling) or after a few seconds.
    /// Created from code, no prefab needed.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class BossOrb : MonoBehaviour
    {
        Vector2 velocity;
        int damage;
        float life;
        float minX, maxX, minY, maxY;
        Rigidbody2D body;
        SpriteRenderer sprite;
        Color color;

        const float Size = 0.55f;
        const float MaxLife = 6f;

        public static BossOrb Spawn(Sprite shape, Vector2 position, Vector2 velocity, int damage, float minX, float maxX, float minY, float maxY, Color color)
        {
            Sfx.PlayAt("orb", position, 0.8f, 0.15f);
            var go = new GameObject("Boss Orb");
            go.layer = 2;   // Ignore Raycast: attacks and sensors don't notice it
            go.transform.position = position;
            go.transform.localScale = new Vector3(Size, Size, 1f);

            // a glowing orb in the boss's colour (AttackArt; one unit across, so the scale sizes it)
            var frames = AttackArt.Orb();
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            sr.color = color;
            sr.sortingOrder = 6;
            go.AddComponent<SpriteFlipbook>().Play(frames, 8f);

            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.useFullKinematicContacts = true;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.45f;

            var orb = go.AddComponent<BossOrb>();
            orb.velocity = velocity;
            orb.damage = damage;
            orb.minX = minX;
            orb.maxX = maxX;
            orb.minY = minY;
            orb.maxY = maxY;
            orb.body = body;
            orb.sprite = sr;
            orb.color = color;
            return orb;
        }

        void FixedUpdate()
        {
            life += Time.fixedDeltaTime;
            var p = body.position + velocity * Time.fixedDeltaTime;
            body.MovePosition(p);

            // Pulse so it reads as light, not a solid ball
            float k = 1f + 0.15f * Mathf.Sin(life * 18f);
            transform.localScale = new Vector3(Size * k, Size * k, 1f);

            // Ledges don't stop it: only the arena's own floor, walls and ceiling do
            float r = Size * 0.3f;
            bool outside = p.x - r < minX || p.x + r > maxX || p.y - r < minY || p.y + r > maxY;
            if (outside || life >= MaxLife) Destroy(gameObject);
        }

        void OnTriggerStay2D(Collider2D other)
        {
            var health = other.GetComponentInParent<PlayerHealth>();
            if (health != null && health.TakeDamage(damage, transform.position)) Destroy(gameObject);
        }
    }
}
