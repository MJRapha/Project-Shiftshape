using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// A wave that runs along the floor and hurts the player on touch. Spawned by bosses (see DewMantisBoss).
    /// Jump over it, or stand on a ledge. Created from code, no prefab needed.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class BossShockwave : MonoBehaviour
    {
        float speed;
        int direction;
        int damage;
        float minX, maxX;
        float life;
        Rigidbody2D body;
        SpriteRenderer sprite;
        Color color;

        const float Width = 0.7f;
        const float MaxLife = 4f;

        /// <param name="shape">Unused (the wave has its own art, AttackArt); kept so callers don't change.</param>
        /// <param name="bottomCenter">Where the wave starts, on top of the floor.</param>
        /// <param name="minX">The wave disappears when it reaches this x (left wall)...</param>
        /// <param name="maxX">...or this one (right wall).</param>
        public static BossShockwave Spawn(Sprite shape, Vector2 bottomCenter, int direction, float speed, float height,
                                          int damage, float minX, float maxX, Color color)
        {
            Sfx.PlayAt("shockwave", bottomCenter, 1f, 0.05f);
            var go = new GameObject("Shockwave");
            go.layer = 2;   // Ignore Raycast: attacks and sensors don't notice it
            go.transform.position = new Vector3(bottomCenter.x, bottomCenter.y + height / 2f, 0f);

            // a crest of energy in the boss's colour, rolling the way it runs
            var frames = AttackArt.Shockwave(Width, height);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            sr.flipX = direction < 0;
            sr.color = color;
            sr.sortingOrder = 5;
            go.AddComponent<SpriteFlipbook>().Play(frames, 14f);

            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.useFullKinematicContacts = true;

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(Width, height * 0.9f);

            var wave = go.AddComponent<BossShockwave>();
            wave.speed = speed;
            wave.direction = direction >= 0 ? 1 : -1;
            wave.damage = damage;
            wave.minX = minX;
            wave.maxX = maxX;
            wave.body = body;
            wave.sprite = sr;
            wave.color = color;
            return wave;
        }

        void FixedUpdate()
        {
            life += Time.fixedDeltaTime;
            var p = body.position + new Vector2(direction * speed * Time.fixedDeltaTime, 0f);
            body.MovePosition(p);

            // Flicker a little so it reads as energy, not a solid block
            float a = 0.75f + 0.25f * Mathf.Sin(life * 40f);
            sprite.color = new Color(color.r, color.g, color.b, color.a * a);

            if (p.x <= minX || p.x >= maxX || life >= MaxLife) Destroy(gameObject);
        }

        void OnTriggerStay2D(Collider2D other)
        {
            var health = other.GetComponentInParent<PlayerHealth>();
            if (health != null) health.TakeDamage(damage, transform.position - new Vector3(direction, 0f, 0f));
        }
    }
}
