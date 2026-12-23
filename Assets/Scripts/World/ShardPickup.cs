using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// A Shard (money) lying in the world. Enemies drop them when they die (AbsorbTarget calls Spawn):
    /// they burst out, bounce on the floor, then fly to the player once close. Created from code, no prefab needed.
    /// Moved by hand (raycasts against the Ground layer) so they never push or block the player.
    /// </summary>
    public class ShardPickup : MonoBehaviour
    {
        const int GroundMask = 1 << 3;   // Ground layer
        const float Gravity = 28f;
        const float MagnetDelay = 0.35f;   // seconds before they start flying to the player
        const float MagnetRange = 3.5f;
        const float CollectDistance = 0.45f;
        const int BigValue = 5;
        const int MaxPieces = 12;

        static readonly Color SmallColor = new Color(1f, 0.88f, 0.55f, 1f);
        static readonly Color BigColor = new Color(1f, 0.75f, 0.3f, 1f);
        static Sprite shape;
        static PlayerWallet wallet;

        int value;
        float radius;
        Vector2 velocity;
        float age;
        bool resting;
        bool homing;
        SpriteRenderer sprite;

        /// <summary>Scatters `amount` Shards at a spot: worth 5 each as long as that keeps the count low, the rest worth 1.</summary>
        public static void Spawn(Vector2 position, int amount)
        {
            if (amount <= 0) return;

            int big = 0;
            while (amount - big * BigValue > MaxPieces - big && amount - big * BigValue >= BigValue) big++;
            int small = amount - big * BigValue;

            for (int i = 0; i < big; i++) Create(position, BigValue);
            for (int i = 0; i < small; i++) Create(position, 1);
        }

        static void Create(Vector2 position, int value)
        {
            if (shape == null) shape = UIKit.Diamond;

            var go = new GameObject(value > 1 ? "Shard (5)" : "Shard");
            go.layer = 2;   // Ignore Raycast
            go.transform.position = position;
            float size = value > 1 ? 0.42f : 0.28f;
            float scale = size / 0.64f;   // the generated shape is 0.64 units wide
            go.transform.localScale = new Vector3(scale, scale, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = shape;
            sr.color = value > 1 ? BigColor : SmallColor;
            sr.sortingOrder = 7;

            var p = go.AddComponent<ShardPickup>();
            p.value = value;
            p.radius = size * 0.5f;
            p.sprite = sr;
            p.velocity = new Vector2(Random.Range(-3.5f, 3.5f), Random.Range(5f, 9f));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            age += dt;

            if (wallet == null) wallet = FindFirstObjectByType<PlayerWallet>();
            Vector2 pos = transform.position;

            if (wallet != null && age >= MagnetDelay)
            {
                Vector2 target = (Vector2)wallet.transform.position;
                Vector2 to = target - pos;
                if (to.magnitude <= CollectDistance)
                {
                    wallet.Add(value);
                    Sfx.Play("shard", 1f, 0.12f);
                    Fx.Sparkle(transform.position, new Color(1f, 0.85f, 0.4f, 1f), 4);
                    Destroy(gameObject);
                    return;
                }
                if (!homing && to.magnitude <= MagnetRange) homing = true;
                if (homing)
                {
                    // Accelerate toward the player, through anything
                    float speed = Mathf.Min(22f, 6f + (age - MagnetDelay) * 30f);
                    transform.position = Vector2.MoveTowards(pos, target, speed * dt);
                    Spin(dt);
                    return;
                }
            }

            if (!resting) Fall(pos, dt);
            Spin(dt);
        }

        void Fall(Vector2 pos, float dt)
        {
            velocity.y -= Gravity * dt;
            Vector2 step = velocity * dt;

            // Walls
            if (step.x != 0f)
            {
                var hit = Physics2D.Raycast(pos, new Vector2(Mathf.Sign(step.x), 0f), Mathf.Abs(step.x) + radius, GroundMask);
                if (hit.collider != null)
                {
                    step.x = 0f;
                    velocity.x = -velocity.x * 0.4f;
                }
            }

            // Ceiling and floor
            if (step.y > 0f)
            {
                var hit = Physics2D.Raycast(pos, Vector2.up, step.y + radius, GroundMask);
                if (hit.collider != null)
                {
                    step.y = 0f;
                    velocity.y = 0f;
                }
            }
            else if (step.y < 0f)
            {
                var hit = Physics2D.Raycast(pos, Vector2.down, -step.y + radius, GroundMask);
                if (hit.collider != null)
                {
                    step.y = hit.point.y + radius - pos.y;
                    velocity.x *= 0.55f;
                    velocity.y = -velocity.y * 0.35f;
                    if (velocity.y < 1.5f)
                    {
                        velocity = Vector2.zero;
                        resting = true;
                    }
                }
            }

            transform.position = pos + step;
        }

        void Spin(float dt)
        {
            // A slow twinkle so they read as something to take
            float k = 0.8f + 0.2f * Mathf.Sin((age + value) * 7f);
            var c = sprite.color;
            c.a = k;
            sprite.color = c;
        }
    }
}
