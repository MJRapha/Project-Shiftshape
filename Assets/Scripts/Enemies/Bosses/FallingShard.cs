using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// A porcelain shard that shakes loose from the ceiling, then falls and shatters on the floor. Hurts the player on touch.
    /// While it shakes, a faint mark on the floor shows where it will land. Spawned by bosses (see PorcelainGolemBoss).
    /// Optionally (WithShockwave) it sends a short shockwave both ways along the floor where it shatters.
    /// Created from code, no prefab needed.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class FallingShard : MonoBehaviour
    {
        float warnTime;
        float fallSpeed;
        float floorY;
        int damage;
        float timer;
        float speed;
        bool falling;
        Vector2 hangPosition;
        Rigidbody2D body;
        SpriteRenderer sprite;
        Transform mark;
        // Optional shockwave on landing
        float waveRange;
        float waveSpeed;
        float waveHeight;
        float waveMinX, waveMaxX;
        Color waveColor;

        static readonly Vector2 Size = new Vector2(0.45f, 0.9f);
        const float Gravity = 45f;

        /// <param name="x">Where it falls.</param>
        /// <param name="ceilingY">Bottom of the ceiling it hangs from.</param>
        /// <param name="floorY">Top of the floor it shatters on.</param>
        /// <param name="warnTime">How long it shakes before it falls.</param>
        public static FallingShard Spawn(Sprite shape, float x, float ceilingY, float floorY, float warnTime, float maxFallSpeed,
                                         int damage, Color color, Color markColor)
        {
            Sfx.PlayAt("falling_shard", new Vector2(x, ceilingY), 0.7f, 0.2f);
            var go = new GameObject("Falling Shard");
            go.layer = 2;   // Ignore Raycast: attacks and sensors don't notice it
            go.transform.position = new Vector3(x, ceilingY - Size.y / 2f, 0f);

            // a crystal shard in the boss's colour (AttackArt), drawn at its size
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AttackArt.Shard(Size.x, Size.y);
            sr.color = color;
            sr.sortingOrder = 5;

            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.useFullKinematicContacts = true;

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(Size.x * 0.9f, Size.y * 0.9f);

            // The landing mark: a thin flat line on the floor
            var markGo = new GameObject("Shard Mark");
            markGo.layer = 2;
            markGo.transform.position = new Vector3(x, floorY + 0.04f, 0f);
            markGo.transform.localScale = new Vector3(0.9f, 0.08f, 1f);
            var msr = markGo.AddComponent<SpriteRenderer>();
            msr.sprite = ArtLayers.White;   // a plain one-unit square, scaled to a thin line
            msr.color = markColor;
            msr.sortingOrder = 4;

            var shard = go.AddComponent<FallingShard>();
            shard.warnTime = warnTime;
            shard.fallSpeed = maxFallSpeed;
            shard.floorY = floorY;
            shard.damage = damage;
            shard.body = body;
            shard.sprite = sr;
            shard.mark = markGo.transform;
            shard.hangPosition = go.transform.position;
            return shard;
        }

        /// <summary>When it shatters on the floor, a shockwave runs `range` units each way (never past minX / maxX).</summary>
        public FallingShard WithShockwave(float range, float speed, float height, float minX, float maxX, Color color)
        {
            waveRange = range;
            waveSpeed = speed;
            waveHeight = height;
            waveMinX = minX;
            waveMaxX = maxX;
            waveColor = color;
            return this;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            timer += dt;

            if (!falling)
            {
                // Shake in place, faster as it is about to drop
                float k = Mathf.Clamp01(timer / Mathf.Max(0.01f, warnTime));
                float shake = Mathf.Sin(timer * (30f + 40f * k)) * 0.06f * (0.4f + k);
                body.MovePosition(hangPosition + new Vector2(shake, 0f));
                if (mark != null) mark.localScale = new Vector3(0.4f + 0.6f * k, 0.08f, 1f);
                if (timer >= warnTime) falling = true;
                return;
            }

            speed = Mathf.Min(fallSpeed, speed + Gravity * dt);
            var p = body.position + new Vector2(0f, -speed * dt);
            float bottom = p.y - Size.y / 2f;
            if (bottom <= floorY)
            {
                if (waveRange > 0f && sprite != null) Waves(p.x);
                Shatter();
                return;
            }
            body.MovePosition(p);
        }

        void Waves(float x)
        {
            float left = Mathf.Max(waveMinX, x - waveRange), right = Mathf.Min(waveMaxX, x + waveRange);
            BossShockwave.Spawn(sprite.sprite, new Vector2(x + 0.4f, floorY), 1, waveSpeed, waveHeight, damage, left, right, waveColor);
            BossShockwave.Spawn(sprite.sprite, new Vector2(x - 0.4f, floorY), -1, waveSpeed, waveHeight, damage, left, right, waveColor);
        }

        void Shatter()
        {
            Sfx.PlayAt("porcelain_crack", transform.position, 0.8f, 0.15f);
            Fx.Debris(new Bounds(transform.position, new Vector3(0.6f, 0.6f, 0f)), new Color(0.92f, 0.94f, 0.96f, 1f), 8);
            CameraFollow2D.Shake(0.06f, 0.1f);
            if (sprite != null) Bits(new Vector2(body.position.x, floorY + 0.2f), sprite.sprite, sprite.color);
            if (mark != null) Destroy(mark.gameObject);
            Destroy(gameObject);
        }

        /// <summary>A few tiny pieces flying off where it broke.</summary>
        static void Bits(Vector2 at, Sprite shape, Color color)
        {
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject("Shard Bit");
                go.layer = 2;
                go.transform.position = at;
                go.transform.localScale = Vector3.one * 0.4f;   // small copies of the shard
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = shape;
                sr.color = color;
                sr.sortingOrder = 5;
                var rb = go.AddComponent<Rigidbody2D>();
                rb.gravityScale = 3f;
                rb.linearVelocity = new Vector2((i - 1.5f) * 2.2f, UnityEngine.Random.Range(3f, 6f));
                Destroy(go, 0.5f);
            }
        }

        void OnDestroy()
        {
            if (mark != null) Destroy(mark.gameObject);
        }

        void OnTriggerStay2D(Collider2D other)
        {
            if (!falling) return;   // harmless while it still hangs
            var health = other.GetComponentInParent<PlayerHealth>();
            if (health != null && health.TakeDamage(damage, transform.position + Vector3.up)) Shatter();
        }
    }
}
