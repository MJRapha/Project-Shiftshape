using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Pixel art for the HUD: hearts, empty heart slots, Essence orbs (back, liquid, rim) and the heal ring.
    /// Also the Shards (money): the pickups in the world (ShardPickup) and the HUD counter's icon, in greys for the gold tints.
    /// The full heart is painted red (GameHUD's Heart Color stays white so it isn't tinted); the rest are drawn in
    /// greys so GameHUD's colours (Heart Slot Color, Essence Color...) tint them. The animations (flash, break,
    /// pop, fill) keep working. Point-filtered, made once. A Sprite set on GameHUD replaces each one.
    /// </summary>
    public static class HudArt
    {
        static Sprite heart, heartSlot, orbBack, orbFill, orbRim, healRing;

        public static Sprite Heart => heart != null ? heart : heart = Make("HUD Heart", HeartSize, HeartSize, PaintHeart(false));
        public static Sprite HeartSlot => heartSlot != null ? heartSlot : heartSlot = Make("HUD Heart Slot", HeartSize, HeartSize, PaintHeart(true));
        public static Sprite OrbBack => orbBack != null ? orbBack : orbBack = Make("HUD Orb Back", OrbSize, OrbSize, PaintOrb(OrbPart.Back));
        public static Sprite OrbFill => orbFill != null ? orbFill : orbFill = Make("HUD Orb Fill", OrbSize, OrbSize, PaintOrb(OrbPart.Fill));
        public static Sprite OrbRim => orbRim != null ? orbRim : orbRim = Make("HUD Orb Rim", OrbSize, OrbSize, PaintOrb(OrbPart.Rim));
        public static Sprite HealRing => healRing != null ? healRing : healRing = Make("HUD Heal Ring", RingSize, RingSize, PaintHealRing());

        public const int HeartSize = 15, OrbSize = 13, RingSize = 17;

        // Shards: small (worth 1) and big (worth 5) pickups at the game's 32 pixels per unit, and the HUD icon
        public const int ShardW = 7, ShardH = 9, BigShardW = 9, BigShardH = 13;
        static Sprite shard, bigShard, shardIcon;
        public static Sprite Shard => shard != null ? shard : shard = Make("Shard", ShardW, ShardH, PaintShard(ShardW, ShardH), ZoneArt.PPU);
        public static Sprite BigShard => bigShard != null ? bigShard : bigShard = Make("Big Shard", BigShardW, BigShardH, PaintShard(BigShardW, BigShardH), ZoneArt.PPU);
        public static Sprite ShardIcon => shardIcon != null ? shardIcon : shardIcon = Make("HUD Shard", ShardW, ShardH, PaintShard(ShardW, ShardH));

        static Sprite Make(string name, int w, int h, Color[] topDown, float ppu = 100f)
        {
            var tex = ZoneArt.MakeTexture(w, h, topDown);
            tex.name = name;
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
            s.name = name;
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return s;
        }

        static Color Grey(float v, float a = 1f) => new Color(v, v, v, a);

        // ================================================================ hearts

        // The heart pickup's reds (ObjectArt.Heart), so the HUD hearts match the hearts you collect
        static Color Rgb(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1f);
        static readonly Color HeartLine = Rgb(0x3a0a18);
        static readonly Color HeartShade = Rgb(0xa51d3a);
        static readonly Color HeartFace = Rgb(0xe0354f);
        static readonly Color HeartLit = Rgb(0xff7f93);
        static readonly Color HeartShine = Rgb(0xffe3e8);

        // A chunky pixel heart, 15 x 15 with a row of space above and below (rows top to bottom)
        static readonly string[] HeartMask =
        {
            "...............",
            "...###...###...",
            "..#####.#####..",
            ".#############.",
            ".#############.",
            ".#############.",
            ".#############.",
            "..###########..",
            "...#########...",
            "....#######....",
            ".....#####.....",
            "......###......",
            ".......#.......",
            "...............",
            "...............",
        };

        /// <summary>slot = the empty heart: a light outline round a dark, see-through inside.</summary>
        public static Color[] PaintHeart(bool slot)
        {
            int n = HeartSize;
            var c = new Color[n * n];
            bool In(int x, int y) => x >= 0 && y >= 0 && x < n && y < n && HeartMask[y][x] == '#';
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    if (!In(x, y)) continue;
                    bool edge = !In(x - 1, y) || !In(x + 1, y) || !In(x, y - 1) || !In(x, y + 1);
                    if (slot)
                    {
                        c[x + y * n] = edge ? Grey(1f) : Grey(0.12f, 0.55f);
                        continue;
                    }
                    if (edge) { c[x + y * n] = HeartLine; continue; }
                    // light from the top left: a bright face, a shaded lower right
                    float shade = (x - 7f) * 0.6f + (y - 5f);                // grows down and to the right
                    c[x + y * n] = shade > 3.5f ? HeartShade : shade > -4f ? HeartFace : HeartLit;   // mostly the main red, like the pickup
                }
            if (!slot)
            {
                // a shine on the left lobe, and a small one on the right
                c[3 + 3 * n] = c[4 + 3 * n] = c[3 + 4 * n] = HeartShine;
                c[10 + 3 * n] = HeartShine;
            }
            return c;
        }

        // ================================================================ Essence orbs

        enum OrbPart { Back, Fill, Rim }

        static float OrbDist(int x, int y, int n) => new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude;

        /// <summary>All three parts share one 13 x 13 grid, so they line up pixel for pixel when stacked.</summary>
        static Color[] PaintOrb(OrbPart part)
        {
            int n = OrbSize;
            var c = new Color[n * n];
            float outer = n / 2f, inner = outer - 1.3f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = OrbDist(x, y, n);
                    if (d > outer) continue;
                    bool rim = d > inner;
                    int i = x + y * n;
                    switch (part)
                    {
                        case OrbPart.Back:
                            if (!rim) c[i] = Grey(1f);
                            break;
                        case OrbPart.Rim:
                            if (rim)
                            {
                                // lit on the top left, darker at the bottom right
                                float lit = (x - n / 2f) + (y - n / 2f);
                                c[i] = Grey(lit < -3f ? 1f : lit > 3f ? 0.55f : 0.8f);
                            }
                            break;
                        case OrbPart.Fill:
                            if (rim) break;
                            // a glowing liquid: brighter in the middle, a darker band along the bottom
                            float v = y >= n - 4 ? 0.72f : d < 2.6f ? 1f : 0.88f;
                            c[i] = Grey(v);
                            break;
                    }
                }
            if (part == OrbPart.Fill)
            {
                // the glint of the glass over it
                c[4 + 3 * n] = c[3 + 4 * n] = Color.white;
                c[4 + 4 * n] = Grey(1f, 0.9f);
            }
            return c;
        }

        /// <summary>The ring that fills round an orb while you heal: 17 x 17, two pixels thick.</summary>
        public static Color[] PaintHealRing()
        {
            int n = RingSize;
            var c = new Color[n * n];
            float outer = n / 2f, inner = outer - 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = OrbDist(x, y, n);
                    if (d > outer || d <= inner) continue;
                    c[x + y * n] = Grey(d > outer - 1f ? 0.8f : 1f);
                }
            return c;
        }

        // ================================================================ Shards

        // Crystal outlines, rows top to bottom: a six-sided gem standing up
        static readonly string[] ShardMask =
        {
            "...#...",
            "..###..",
            ".#####.",
            ".#####.",
            ".#####.",
            ".#####.",
            ".#####.",
            "..###..",
            "...#...",
        };
        static readonly string[] BigShardMask =
        {
            "....#....",
            "...###...",
            "..#####..",
            ".#######.",
            ".#######.",
            ".#######.",
            ".#######.",
            ".#######.",
            ".#######.",
            ".#######.",
            "..#####..",
            "...###...",
            "....#....",
        };

        /// <summary>
        /// A faceted crystal: a lit left face, a shaded right face, a bright top facet, a dark outline and a glint.
        /// Greys, so ShardPickup's and GameHUD's golds tint it.
        /// </summary>
        public static Color[] PaintShard(int w, int h)
        {
            var mask = w == BigShardW && h == BigShardH ? BigShardMask : ShardMask;
            w = mask[0].Length; h = mask.Length;
            var c = new Color[w * h];
            bool In(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && mask[y][x] == '#';
            int mid = w / 2;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!In(x, y)) continue;
                    bool edge = !In(x - 1, y) || !In(x + 1, y) || !In(x, y - 1) || !In(x, y + 1);
                    float v;
                    if (edge) v = 0.3f;
                    else if (y <= 2) v = 1f;                         // the top facet catches the light
                    else if (x < mid) v = 0.92f;                     // lit left face
                    else if (x == mid) v = 0.8f;                     // the edge between the faces
                    else v = 0.62f;                                  // shaded right face
                    c[x + y * w] = Grey(v);
                }
            // a glint on the lit face
            c[(mid - 1) + 3 * w] = Color.white;
            if (h > 9) c[(mid - 2) + 4 * w] = Color.white;
            return c;
        }
    }
}
