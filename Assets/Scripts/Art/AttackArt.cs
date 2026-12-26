using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Pixel art for the bosses' attacks: floor shockwaves, glowing orbs and falling shards. Drawn in light greys so
    /// each boss's colour tints them (SpriteRenderer.color), and shared by every boss. Made once, kept for the game.
    /// </summary>
    public static class AttackArt
    {
        const int PPU = ZoneArt.PPU;
        static readonly Dictionary<int, Sprite[]> waves = new Dictionary<int, Sprite[]>();
        static Sprite[] orb;
        static Sprite shard;

        static Sprite Make(int w, int h, Color[] px, Vector2 pivot, float ppu = PPU)
        {
            var tex = ZoneArt.MakeTexture(w, h, px);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, ppu);
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return s;
        }

        // ================================================================ shockwave

        /// <summary>Frames of a wave running right (flip it for left), `width` x `height` units, pivot in the middle.</summary>
        public static Sprite[] Shockwave(float width, float height)
        {
            int w = Mathf.Max(8, Mathf.RoundToInt(width * PPU)), h = Mathf.Max(8, Mathf.RoundToInt(height * PPU));
            int key = w * 10000 + h;
            if (waves.TryGetValue(key, out var frames)) return frames;
            frames = new Sprite[3];
            for (int f = 0; f < 3; f++) frames[f] = Make(w, h, PaintWave(w, h, f), new Vector2(0.5f, 0.5f));
            waves[key] = frames;
            return frames;
        }

        /// <summary>
        /// One frame: a solid bright crest leaning forward with a dark edge on its front and top (so it shows on light
        /// and dark backgrounds alike), and a thin tail fading out behind it.
        /// </summary>
        public static Color[] PaintWave(int w, int h, int frame)
        {
            var c = new Color[w * h];
            var core = new bool[w * h];
            for (int y = 0; y < h; y++)
            {
                float t = (y + 0.5f) / h;                                    // 0 at the top, 1 at the floor
                float front = (w - 2) - (1f - t) * (1f - t) * w * 0.4f;      // leans forward at the top
                front -= ArtNoise.Hash(y / 2, frame, 17) > 0.7f ? 1f : 0f;   // a ripple running down the front
                float thick = 2f + 4f * t;                                   // the crest thickens towards the floor
                float tail = w * (0.25f + 0.6f * t);
                if (t < 0.15f) { thick *= t / 0.15f + 0.3f; tail *= t / 0.15f; }   // a pointed tip
                for (int x = 0; x < w; x++)
                {
                    if (x > front) continue;
                    float back = front - x;
                    if (back <= thick)
                    {
                        float v = back < 1.5f ? 1f : Mathf.Lerp(1f, 0.82f, back / thick);
                        c[x + y * w] = new Color(v, v, v, 1f);
                        core[x + y * w] = true;
                    }
                    else if (back <= thick + tail)
                    {
                        float s = 1f - (back - thick) / tail;                  // 1 next to the crest, 0 at the end
                        float a = s * s * 0.75f;
                        if (ArtNoise.Hash(x, y / 2 + frame * 5, 23) > 0.85f) a = Mathf.Min(1f, a + 0.3f);   // light streaks
                        c[x + y * w] = new Color(0.85f, 0.85f, 0.85f, a);
                    }
                }
            }
            // the dark edge: on the crest's front and top
            Color edge = new Color(0.22f, 0.22f, 0.25f, 1f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = x + y * w;
                    if (core[i] || c[i].a > 0.3f) continue;   // only on empty pixels, not in the tail
                    bool front = x > 0 && core[i - 1];
                    bool top = y < h - 1 && core[i + w];
                    if (front || top) c[i] = edge;
                }
            // sparks flying off the top
            for (int k = 0; k < 3; k++)
            {
                int x = Mathf.Clamp(Mathf.RoundToInt(w * (0.35f + 0.2f * k)) - frame, 0, w - 1);
                int y = Mathf.Clamp(Mathf.RoundToInt(h * 0.12f) + (k + frame) % 3 - 2, 0, h - 1);
                if (c[x + y * w].a < 0.5f) c[x + y * w] = Color.white;
            }
            return c;
        }

        // ================================================================ orb

        /// <summary>Frames of a glowing orb one unit across (scale it to size), pivot in the middle.</summary>
        public static Sprite[] Orb()
        {
            if (orb != null) return orb;
            orb = new Sprite[2];
            for (int f = 0; f < 2; f++) orb[f] = Make(32, 32, PaintOrb(f), new Vector2(0.5f, 0.5f));
            return orb;
        }

        public static Color[] PaintOrb(int frame)
        {
            const int n = 32;
            var c = new Color[n * n];
            float cx = n / 2f, cy = n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x + 0.5f - cx, y + 0.5f - cy).magnitude / (n / 2f);
                    if (d >= 1f) continue;
                    Color col;
                    if (d < 0.22f) col = Color.white;                                        // hot core
                    else if (d < 0.38f) col = new Color(0.92f, 0.92f, 0.92f, 1f);
                    else if (d < 0.44f) col = new Color(0.75f, 0.75f, 0.75f, 1f);
                    else if (d < 0.52f) col = new Color(0.25f, 0.25f, 0.28f, 1f);            // a dark rim: shows on light backgrounds
                    else { float a = (1f - d) / 0.48f; col = new Color(0.85f, 0.85f, 0.85f, a * a * 0.5f); }    // halo
                    c[x + y * n] = col;
                }
            // a glint, and four twinkling points that turn between frames
            c[12 + 11 * n] = c[13 + 11 * n] = c[12 + 12 * n] = new Color(1f, 1f, 1f, 1f);
            for (int k = 0; k < 4; k++)
            {
                float ang = (k * 90f + frame * 45f) * Mathf.Deg2Rad;
                int x = Mathf.RoundToInt(cx + Mathf.Cos(ang) * 12f), y = Mathf.RoundToInt(cy + Mathf.Sin(ang) * 12f);
                if (x >= 0 && x < n && y >= 0 && y < n) c[x + y * n] = new Color(1f, 1f, 1f, 0.95f);
            }
            return c;
        }

        // ================================================================ falling shard

        /// <summary>A crystal shard pointing down, `width` x `height` units, pivot in the middle.</summary>
        public static Sprite Shard(float width, float height)
        {
            if (shard != null) return shard;
            int w = Mathf.Max(6, Mathf.RoundToInt(width * PPU)), h = Mathf.Max(8, Mathf.RoundToInt(height * PPU));
            return shard = Make(w, h, PaintShard(w, h), new Vector2(0.5f, 0.5f));
        }

        public static Color[] PaintShard(int w, int h)
        {
            var c = new Color[w * h];
            float mid = (w - 1) / 2f;
            Color light = new Color(1f, 1f, 1f, 1f), face = new Color(0.86f, 0.86f, 0.86f, 1f), shade = new Color(0.62f, 0.62f, 0.62f, 1f);
            Color line = new Color(0.28f, 0.28f, 0.3f, 1f);
            for (int y = 0; y < h; y++)
            {
                float t = (float)y / (h - 1);                       // 0 at the broken top, 1 at the point
                float half = (w / 2f) * (1f - t * t * 0.3f - t * 0.7f) + 0.3f;
                if (y < 3) half = w / 2f - (3 - y) * 0.6f;          // a jagged broken top
                for (int x = 0; x < w; x++)
                {
                    float dx = x - mid;
                    if (Mathf.Abs(dx) > half) continue;
                    Color col = dx < -0.5f ? light : (dx > 0.5f ? shade : face);
                    if (Mathf.Abs(dx) > half - 1f) col = line;
                    c[x + y * w] = col;
                }
            }
            // a bright ridge down the left face
            for (int y = 2; y < h * 0.7f; y++)
            {
                int x = Mathf.RoundToInt(mid - 1 - (y / (float)h) * 0.5f);
                if (x >= 0 && c[x + y * w].a > 0f && c[x + y * w].r > 0.5f) c[x + y * w] = Color.white;
            }
            return c;
        }
    }
}
