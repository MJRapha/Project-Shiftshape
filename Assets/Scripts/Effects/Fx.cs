using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Small visual effects, all from code: hit sparks, death bursts, dust, debris, healing motes, the Absorb stream,
    /// Dash afterimages and screen flashes. Particles are square pixels (32 per unit, like the art), pooled, and run on
    /// game time, so they freeze in hit stops and while paused. Nothing to set up: the runner makes itself when first used.
    /// Colours and amounts live in the methods below; every effect is one call (Fx.HitSparks(point, dir)...).
    /// </summary>
    public static class Fx
    {
        public const float Pixel = 1f / 32f;
        public static readonly Color Accent = new Color(0.45f, 0.95f, 0.85f, 1f);
        static readonly Color Dust = new Color(0.82f, 0.84f, 0.80f, 0.75f);

        static FxRunner runner;
        static FxRunner Runner
        {
            get
            {
                if (runner == null)
                {
                    var go = new GameObject("Fx");
                    Object.DontDestroyOnLoad(go);
                    runner = go.AddComponent<FxRunner>();
                }
                return runner;
            }
        }

        // ================================================================ combat

        /// <summary>A hit landing on an enemy: a white flash pop and sparks thrown along the swing.</summary>
        public static void HitSparks(Vector2 at, Vector2 dir, bool big = false)
        {
            var r = Runner;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Random.insideUnitCircle.normalized;
            r.Emit(at, Vector2.zero, 0f, 0.08f, (big ? 0.9f : 0.6f), 0.1f, Color.white, new Color(1f, 1f, 1f, 0f), 6, round: true);
            int count = big ? 12 : 7;
            for (int i = 0; i < count; i++)
            {
                Vector2 v = Rotate(dir, Random.Range(-55f, 55f)) * Random.Range(5f, big ? 13f : 10f);
                Color c = Random.value < 0.4f ? Accent : Color.white;
                r.Emit(at, v, 6f, Random.Range(0.15f, 0.3f), Pixel * Random.Range(2, 4), Pixel, c, new Color(c.r, c.g, c.b, 0f), 6,
                       drag: 4f, stretch: true);
            }
        }

        /// <summary>An enemy dies: a burst in its colour, with a puff of smoke.</summary>
        public static void DeathBurst(Vector2 at, Color color, float size = 1f)
        {
            var r = Runner;
            int count = Mathf.RoundToInt(16 * Mathf.Clamp(size, 0.6f, 3f));
            for (int i = 0; i < count; i++)
            {
                Vector2 v = Random.insideUnitCircle.normalized * Random.Range(2f, 8f) * Mathf.Sqrt(size) + Vector2.up * 2f;
                Color c = Random.value < 0.3f ? Color.white : color;
                r.Emit(at + Random.insideUnitCircle * 0.2f * size, v, 14f, Random.Range(0.35f, 0.7f),
                       Pixel * Random.Range(2, 5), Pixel, c, new Color(c.r, c.g, c.b, 0f), 6, drag: 1.5f);
            }
            Smoke(at, 6 + (int)(size * 3), 0.4f * size);
            r.Emit(at, Vector2.zero, 0f, 0.12f, 1.6f * size, 0.2f, new Color(1f, 1f, 1f, 0.8f), new Color(1f, 1f, 1f, 0f), 7, round: true);
        }

        /// <summary>The player is hit: a red edge on the screen and a few sparks.</summary>
        public static void PlayerHurt(Vector2 at)
        {
            Runner.Flash(new Color(0.85f, 0.1f, 0.15f, 0.55f), 0.35f, vignette: true);
            for (int i = 0; i < 8; i++)
            {
                Vector2 v = Random.insideUnitCircle.normalized * Random.Range(3f, 7f);
                Runner.Emit(at, v, 10f, Random.Range(0.2f, 0.35f), Pixel * 2, Pixel, new Color(1f, 0.35f, 0.35f, 1f),
                            new Color(1f, 0.2f, 0.2f, 0f), 6, drag: 3f);
            }
        }

        /// <summary>A white flash over the whole screen (stealing an ability, a boss falling).</summary>
        public static void ScreenFlash(Color color, float seconds) => Runner.Flash(color, seconds, vignette: false);

        // ================================================================ movement

        /// <summary>Dust kicked up at the feet. strength 1 = a jump; landings pass more after a long fall.</summary>
        public static void DustPuff(Vector2 feet, float strength = 1f, int side = 0)
        {
            var r = Runner;
            int count = Mathf.RoundToInt(Mathf.Lerp(4, 12, Mathf.Clamp01(strength - 0.5f)));
            for (int i = 0; i < count; i++)
            {
                float dir = side != 0 ? side : (i % 2 == 0 ? 1f : -1f);
                var v = new Vector2(dir * Random.Range(0.8f, 3.2f) * strength, Random.Range(0.2f, 1.4f));
                r.Emit(feet + new Vector2(Random.Range(-0.15f, 0.15f), 0.02f), v, -0.6f, Random.Range(0.25f, 0.5f),
                       Pixel * Random.Range(2, 4), Pixel * 5, Dust, new Color(Dust.r, Dust.g, Dust.b, 0f), 1, drag: 3f);
            }
        }

        /// <summary>Kicking off a wall: dust from the wall, thrown away from it.</summary>
        public static void WallKick(Vector2 at, int away)
        {
            for (int i = 0; i < 7; i++)
            {
                var v = new Vector2(away * Random.Range(1f, 3f), Random.Range(-1.5f, 1.5f));
                Runner.Emit(at + new Vector2(0f, Random.Range(-0.3f, 0.3f)), v, 0f, Random.Range(0.2f, 0.4f),
                            Pixel * Random.Range(2, 4), Pixel * 4, Dust, new Color(Dust.r, Dust.g, Dust.b, 0f), 1, drag: 4f);
            }
        }

        /// <summary>A fading copy of a sprite where it is now (Dash afterimages).</summary>
        public static void Ghost(SpriteRenderer source, Color tint, float seconds = 0.25f)
        {
            if (source != null && source.sprite != null) Runner.Ghost(source, tint, seconds);
        }

        // ================================================================ abilities

        /// <summary>One frame of the Absorb hold: motes pulled from the enemy into the player.</summary>
        public static void AbsorbStream(Vector2 from, Transform into, float progress)
        {
            var r = Runner;
            int count = progress > 0.6f ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                Vector2 start = from + Random.insideUnitCircle * 0.6f;
                Color c = Color.Lerp(Accent, Color.white, Random.value * 0.5f);
                r.Emit(start, Random.insideUnitCircle * 3f, 0f, 0.9f, Pixel * Random.Range(2, 4), Pixel * 2, c, c, 6,
                       target: into, homing: Mathf.Lerp(10f, 22f, progress));
            }
        }

        /// <summary>The steal completes: the enemy bursts into light and a ring closes on the player.</summary>
        public static void AbsorbComplete(Vector2 enemy, Transform player)
        {
            var r = Runner;
            for (int i = 0; i < 30; i++)
            {
                Vector2 v = Random.insideUnitCircle.normalized * Random.Range(3f, 9f);
                Color c = Random.value < 0.5f ? Accent : Color.white;
                r.Emit(enemy, v, 0f, 1.2f, Pixel * Random.Range(2, 5), Pixel * 2, c, c, 7, drag: 2f,
                       target: player, homing: 14f, homingDelay: 0.25f);
            }
            r.Emit(enemy, Vector2.zero, 0f, 0.3f, 0.4f, 3.5f, new Color(1f, 1f, 1f, 0.9f), new Color(Accent.r, Accent.g, Accent.b, 0f), 7, round: true);
            ScreenFlash(new Color(1f, 1f, 1f, 0.45f), 0.4f);
        }

        /// <summary>Healing: soft motes rising around the player.</summary>
        public static void HealMotes(Vector2 at, int count = 10)
        {
            for (int i = 0; i < count; i++)
            {
                var start = at + new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(-0.5f, 0.3f));
                var c = Color.Lerp(Accent, new Color(0.7f, 1f, 0.75f, 1f), Random.value);
                Runner.Emit(start, new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(1.5f, 3f)), -1f, Random.Range(0.5f, 0.9f),
                            Pixel * Random.Range(2, 4), Pixel, c, new Color(c.r, c.g, c.b, 0f), 6, drag: 1f);
            }
        }

        /// <summary>A Shift Form starts: a ring of the form's colour bursting out from the player.</summary>
        public static void FormBurst(Vector2 at, Color color)
        {
            for (int i = 0; i < 20; i++)
            {
                float a = i / 20f * Mathf.PI * 2f;
                var v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 6f;
                Runner.Emit(at, v, 0f, 0.4f, Pixel * 3, Pixel, color, new Color(color.r, color.g, color.b, 0f), 6, drag: 5f);
            }
        }

        // ================================================================ world

        /// <summary>Chunks that fall and bounce off nothing (a cracked wall breaking, a shard shattering).</summary>
        public static void Debris(Bounds area, Color color, int count = 24)
        {
            for (int i = 0; i < count; i++)
            {
                var p = new Vector2(Random.Range(area.min.x, area.max.x), Random.Range(area.min.y, area.max.y));
                var v = new Vector2(Random.Range(-4f, 4f), Random.Range(1f, 6f));
                var c = Color.Lerp(color, Color.black, Random.value * 0.35f);
                Runner.Emit(p, v, 22f, Random.Range(0.6f, 1.1f), Pixel * Random.Range(3, 8), Pixel * 2, c,
                            new Color(c.r, c.g, c.b, 0f), 4, spin: Random.Range(-720f, 720f));
            }
            Smoke(area.center, count / 3, Mathf.Max(area.extents.x, area.extents.y) * 0.6f);
        }

        /// <summary>A few sparkles (picking up Shards and items).</summary>
        public static void Sparkle(Vector2 at, Color color, int count = 5)
        {
            for (int i = 0; i < count; i++)
            {
                var v = Random.insideUnitCircle * 2.5f + Vector2.up;
                Runner.Emit(at, v, 0f, Random.Range(0.25f, 0.45f), Pixel * 2, 0f, color, new Color(color.r, color.g, color.b, 0f), 6, drag: 3f);
            }
        }

        public static void Smoke(Vector2 at, int count, float radius)
        {
            var c = new Color(0.75f, 0.78f, 0.8f, 0.35f);
            for (int i = 0; i < count; i++)
            {
                var p = at + Random.insideUnitCircle * radius;
                Runner.Emit(p, new Vector2(Random.Range(-0.6f, 0.6f), Random.Range(0.3f, 1.2f)), 0f, Random.Range(0.5f, 0.9f),
                            Pixel * 6, Pixel * 14, c, new Color(c.r, c.g, c.b, 0f), 3, drag: 1f, round: true);
            }
        }

        static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }

    /// <summary>Runs Fx's particles, afterimages and screen flashes. Made by Fx itself; don't add it by hand.</summary>
    public class FxRunner : MonoBehaviour
    {
        const int MaxParticles = 500;
        const int MaxGhosts = 16;

        struct Particle
        {
            public Vector2 pos, vel;
            public float gravity, drag, life, age, size0, size1, spin, angle, homing, homingDelay;
            public Color color0, color1;
            public bool stretch, alive;
            public Transform target;
        }

        readonly Particle[] particles = new Particle[MaxParticles];
        readonly SpriteRenderer[] renderers = new SpriteRenderer[MaxParticles];
        readonly SpriteRenderer[] ghosts = new SpriteRenderer[MaxGhosts];
        readonly float[] ghostLife = new float[MaxGhosts], ghostAge = new float[MaxGhosts];
        readonly Color[] ghostTint = new Color[MaxGhosts];
        int nextParticle, nextGhost;
        Sprite square, round;

        Color flashColor;
        float flashTime, flashAge;
        bool flashVignette;
        Texture2D vignette;

        void Awake()
        {
            square = MakeSprite(4, false);
            round = MakeSprite(16, true);
            for (int i = 0; i < MaxParticles; i++)
            {
                var go = new GameObject("p");
                go.transform.SetParent(transform, false);
                renderers[i] = go.AddComponent<SpriteRenderer>();
                renderers[i].sprite = square;
                go.SetActive(false);
            }
            for (int i = 0; i < MaxGhosts; i++)
            {
                var go = new GameObject("ghost");
                go.transform.SetParent(transform, false);
                ghosts[i] = go.AddComponent<SpriteRenderer>();
                ghosts[i].sortingOrder = 1;   // behind the player (2)
                go.SetActive(false);
            }
        }

        static Sprite MakeSprite(int size, bool circle)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            float c = (size - 1) / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x - c, y - c).magnitude / (size / 2f);
                    px[y * size + x] = !circle || d <= 1f ? Color.white : Color.clear;
                }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);   // 1 unit across
        }

        public void Emit(Vector2 pos, Vector2 vel, float gravity, float life, float size0, float size1, Color color0, Color color1,
                         int order, float drag = 0f, bool round = false, bool stretch = false, float spin = 0f,
                         Transform target = null, float homing = 0f, float homingDelay = 0f)
        {
            int i = nextParticle;
            nextParticle = (nextParticle + 1) % MaxParticles;   // the oldest is reused when the pool is full
            particles[i] = new Particle
            {
                pos = pos, vel = vel, gravity = gravity, drag = drag, life = Mathf.Max(0.01f, life), age = 0f,
                size0 = size0, size1 = size1, spin = spin, angle = Random.Range(0f, 90f), color0 = color0, color1 = color1,
                stretch = stretch, alive = true, target = target, homing = homing, homingDelay = homingDelay
            };
            var sr = renderers[i];
            sr.sprite = round ? this.round : square;
            sr.sortingOrder = order;
            sr.gameObject.SetActive(true);
            Apply(i);
        }

        public void Ghost(SpriteRenderer source, Color tint, float seconds)
        {
            int i = nextGhost;
            nextGhost = (nextGhost + 1) % MaxGhosts;
            var g = ghosts[i];
            g.sprite = source.sprite;
            g.flipX = source.flipX;
            g.transform.position = source.transform.position;
            g.transform.rotation = source.transform.rotation;
            g.transform.localScale = source.transform.lossyScale;
            ghostLife[i] = seconds;
            ghostAge[i] = 0f;
            ghostTint[i] = tint;
            g.color = tint;
            g.gameObject.SetActive(true);
        }

        public void Flash(Color color, float seconds, bool vignette)
        {
            flashColor = color;
            flashTime = seconds;
            flashAge = 0f;
            flashVignette = vignette;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < MaxParticles; i++)
            {
                if (!particles[i].alive) continue;
                ref var p = ref particles[i];
                p.age += dt;
                if (p.age >= p.life)
                {
                    Kill(i);
                    continue;
                }
                if (p.homing > 0f && p.target != null && p.age > p.homingDelay)
                {
                    Vector2 to = (Vector2)p.target.position - p.pos;
                    if (to.magnitude < 0.25f) { Kill(i); continue; }   // arrived
                    p.vel = Vector2.Lerp(p.vel, to.normalized * Mathf.Max(6f, p.homing), Mathf.Clamp01(dt * 8f));
                }
                else
                {
                    p.vel.y -= p.gravity * dt;
                    if (p.drag > 0f) p.vel *= Mathf.Max(0f, 1f - p.drag * dt);
                }
                p.pos += p.vel * dt;
                p.angle += p.spin * dt;
                Apply(i);
            }

            for (int i = 0; i < MaxGhosts; i++)
            {
                if (!ghosts[i].gameObject.activeSelf) continue;
                ghostAge[i] += dt;
                float t = ghostAge[i] / ghostLife[i];
                if (t >= 1f) { ghosts[i].gameObject.SetActive(false); continue; }
                var c = ghostTint[i];
                c.a *= 1f - t;
                ghosts[i].color = c;
            }

            if (flashTime > 0f) flashAge += Time.unscaledDeltaTime;
        }

        void Apply(int i)
        {
            ref var p = ref particles[i];
            float t = p.age / p.life;
            var tr = renderers[i].transform;
            tr.position = new Vector3(p.pos.x, p.pos.y, 0f);
            float s = Mathf.Lerp(p.size0, p.size1, t);
            if (p.stretch && p.vel.sqrMagnitude > 0.01f)
            {
                // sparks stretch along their flight
                tr.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(p.vel.y, p.vel.x) * Mathf.Rad2Deg);
                tr.localScale = new Vector3(s * Mathf.Clamp(1f + p.vel.magnitude * 0.25f, 1f, 4f), s, 1f);
            }
            else
            {
                tr.rotation = Quaternion.Euler(0f, 0f, p.angle);
                tr.localScale = new Vector3(s, s, 1f);
            }
            renderers[i].color = Color.Lerp(p.color0, p.color1, t);
        }

        void Kill(int i)
        {
            particles[i].alive = false;
            particles[i].target = null;
            renderers[i].gameObject.SetActive(false);
        }

        void OnGUI()
        {
            if (flashTime <= 0f || flashAge >= flashTime) return;
            float a = flashColor.a * (1f - flashAge / flashTime);
            GUI.depth = -500;
            GUI.color = new Color(flashColor.r, flashColor.g, flashColor.b, a);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), flashVignette ? Vignette() : Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        Texture2D Vignette()
        {
            if (vignette != null) return vignette;
            const int size = 64;
            vignette = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f).magnitude;
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((d - 0.45f) / 0.6f));
                }
            vignette.SetPixels(px);
            vignette.Apply();
            return vignette;
        }
    }
}
