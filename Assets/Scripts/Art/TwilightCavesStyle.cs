using System.Collections.Generic;
using UnityEngine;
using static Shiftshape.ArtLayers;

namespace Shiftshape
{
    /// <summary>
    /// Zone 2 art: layered purple rock with glowing teal lichen on its edges, violet crystals growing from floors and
    /// hanging under ledges, small drips under ceilings; behind it dark cave walls, rock columns, a fringe of
    /// stalactites, stalagmites and glowworm lights, with the edges of the screen in shadow.
    /// Mossy (the "dew_hollow" art, for Dew Fields rooms next to the caves): the same rock under Dew moss, grass and
    /// vines, with Dew water in its pools and fewer crystals.
    /// </summary>
    public class TwilightCavesStyle : ZoneArt.IStyle
    {
        readonly bool mossy;
        readonly DewFieldsStyle dew = new DewFieldsStyle();

        public TwilightCavesStyle(bool mossy) { this.mossy = mossy; }

        static readonly Color RockDark = ArtNoise.Hex("#221c38"), Rock = ArtNoise.Hex("#2d2549"), RockLight = ArtNoise.Hex("#3a305c");
        static readonly Color RockCrack = ArtNoise.Hex("#141026"), Outline = ArtNoise.Hex("#0c0a18");
        static readonly Color RockTop = ArtNoise.Hex("#5a4c8c"), RockTopLight = ArtNoise.Hex("#6b5fa8"), RockUnder = ArtNoise.Hex("#191430");
        static readonly Color Lichen = ArtNoise.Hex("#7ff5d9"), Rubble = ArtNoise.Hex("#4b3f75");
        static readonly Color CrystalLight = ArtNoise.Hex("#efe6ff"), Crystal = ArtNoise.Hex("#c8b4ff"), CrystalDark = ArtNoise.Hex("#8d6fe0");
        static readonly Color CrystalGlow = ArtNoise.Hex("#9d7bff");
        static readonly Color Moss = ArtNoise.Hex("#5fa043"), MossTop = ArtNoise.Hex("#8fd15b");

        public float HazardSink => mossy ? 0.5f : 0f;   // Dew pools sink in; crystal spikes stand on the floor

        // ================================================================ ground

        Color RockAt(int x, int y, int top, int bottom, int edge, int seed)
        {
            // horizontal strata a few pixels thick with wobbly seams, each layer its own shade, with lighter flecks
            float warp = ArtNoise.Fbm(x, y * 0.5f, 40f, seed, 2) * 10f;
            int band = Mathf.FloorToInt((y + warp) / 7f);
            float layer = ArtNoise.Hash(band, 0, seed + 5);
            float n = ArtNoise.Value(x, y, 5f, seed + 6);
            Color c = layer < 0.3f ? RockDark : layer < 0.75f ? Rock : RockLight;
            if (n > 0.8f) c = Color.Lerp(c, RockLight, 0.5f);
            float seam = (y + warp) / 7f - band;
            if (seam < 0.12f) c = Color.Lerp(c, RockDark, 0.6f);
            if (edge > 2 && Mathf.Abs(ArtNoise.Fbm(x, y, 12f, seed + 33, 2) - 0.5f) < 0.012f) c = RockCrack;
            if (edge == 0) return Outline;
            if (bottom <= 1) c = RockUnder;
            if (mossy)
            {
                int moss = 2 + (int)(ArtNoise.Value(x, 0, 6f, seed + 4) * 4f);
                if (top <= moss) c = top <= 1 ? MossTop : Moss;
            }
            else
            {
                if (top <= 2) c = ArtNoise.Over(c, RockTop, 0.9f);
                if (top == 0) c = ArtNoise.Over(c, RockTopLight, 0.6f);
                if (top <= 2 && ArtNoise.Value(x, y, 5f, seed + 40) > 0.62f) c = ArtNoise.Over(c, Lichen, 0.7f);
            }
            // lichen also creeps up the sides
            if (!mossy && edge <= 1 && top > 2 && ArtNoise.Value(x, y, 4f, seed + 41) > 0.78f) c = ArtNoise.Over(c, Lichen, 0.5f);
            return c;
        }

        public Color[] PaintGround(GroundMask m, int seed)
        {
            int W = m.W, H = m.H;
            var c = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = x + y * W;
                    if (m.solid[i]) c[i] = RockAt(x, y, m.top[i], m.bottom[i], m.Edge(i), seed);
                }

            var rng = new ArtRandom(seed);
            var glows = new List<Vector3>();   // x, y, radius
            float floorCrystals = mossy ? 0.002f : 0.008f, hangingCrystals = mossy ? 0.001f : 0.004f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = x + y * W;
                    if (!m.solid[i]) continue;
                    if (m.top[i] == 0 && y > 0 && !m.InPool(x, y - 1))
                    {
                        if (mossy) dew.Grass(c, m, x, y, rng);
                        else if (rng.Value < 0.05f) Put(c, m, x, y - 1, Rubble);   // grit on the floor
                        else if (ArtNoise.Value(x, y, 5f, seed + 40) > 0.7f && rng.Value < 0.5f)
                            Put(c, m, x, y - 1, new Color(Lichen.r, Lichen.g, Lichen.b, 0.8f));   // lichen tufts
                        if (rng.Value < floorCrystals) glows.Add(Cluster(c, m, x, y - 1, true, rng.Range(10, 24), rng));
                    }
                    if (m.bottom[i] == 0 && y < H - 1)
                    {
                        if (mossy) dew.Hang(c, m, x, y, rng);
                        else if (rng.Value < 0.03f) Drip(c, m, x, y + 1, rng.Range(2, 7));
                        if (rng.Value < hangingCrystals) glows.Add(Cluster(c, m, x, y + 1, false, rng.Range(6, 14), rng));
                    }
                }

            // soft violet light around the crystals, in the open air only
            foreach (var g in glows)
            {
                int r = (int)g.z;
                for (int y = (int)g.y - r; y <= g.y + r; y++)
                    for (int x = (int)g.x - r; x <= g.x + r; x++)
                    {
                        if (x < 0 || y < 0 || x >= W || y >= H || m.solid[x + y * W]) continue;
                        float d = new Vector2(x - g.x, y - g.y).magnitude / r;
                        if (d >= 1f) continue;
                        float a = (1f - d) * (1f - d) * 0.35f;
                        int i = x + y * W;
                        Color under = c[i];
                        if (under.a <= 0f) c[i] = new Color(CrystalGlow.r, CrystalGlow.g, CrystalGlow.b, Mathf.Min(1f, a));
                        else c[i] = ArtNoise.Over(under, CrystalGlow, a);
                    }
            }
            return c;
        }

        /// <summary>A cluster of three crystals growing up (or hanging down) from (x, y). Returns its glow (x, y, radius).</summary>
        static Vector3 Cluster(Color[] c, GroundMask m, int x, int y, bool up, int size, ArtRandom rng)
        {
            for (int k = 0; k < 3; k++)
            {
                int h = Mathf.Max(3, (int)(size * rng.Range(0.6f, 1.2f) * (k == 1 ? 1f : 0.7f)));
                int w = Mathf.Max(2, h / 3);
                int ox = x + (k - 1) * w;
                float lean = (k - 1) * 0.25f;
                for (int j = 0; j < h; j++)
                {
                    int half = Mathf.Max(0, Mathf.RoundToInt(w * (1f - (float)j / h)));
                    int yy = up ? y - j : y + j;
                    int cx = ox + Mathf.RoundToInt(lean * j);
                    for (int dx = -half; dx <= half; dx++)
                    {
                        int xx = cx + dx;
                        if (m.Solid(xx, yy)) continue;
                        Color col = dx < 0 ? Crystal : CrystalDark;
                        if (dx == -half) col = CrystalLight;
                        c[xx + yy * m.W] = col;
                    }
                }
            }
            return new Vector3(x, up ? y - size / 2 : y + size / 2, size + 6);
        }

        /// <summary>A little pointed drip of rock under a ceiling.</summary>
        static void Drip(Color[] c, GroundMask m, int x, int y, int len)
        {
            for (int j = 0; j < len; j++)
            {
                int half = j < len - 2 ? 1 : 0;
                for (int dx = -half; dx <= half; dx++)
                    if (!m.Solid(x + dx, y + j)) c[x + dx + (y + j) * m.W] = dx < 0 ? RockLight : Rock;
            }
        }

        static void Put(Color[] c, GroundMask m, int x, int y, Color col)
        {
            if (!m.Solid(x, y)) c[x + y * m.W] = col;
        }

        /// <summary>Loose, paler stones stacked in the gap, with dark cracks: it should read as "this breaks".</summary>
        public Color[] PaintBreakable(int w, int h, int seed)
        {
            var c = new Color[w * h];
            var rng = new ArtRandom(seed);
            // stones: random cells (nearest of a few points), each its own shade, dark seams between them
            var pts = new List<Vector2>();
            for (int k = 0; k < Mathf.Max(3, w * h / 90); k++) pts.Add(new Vector2(rng.Range(0f, w), rng.Range(0f, h)));
            Color pale = ArtNoise.Hex("#4a3f78"), paler = ArtNoise.Hex("#5d5190");
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float d1 = float.MaxValue, d2 = float.MaxValue; int near = 0;
                    for (int k = 0; k < pts.Count; k++)
                    {
                        float d = (pts[k] - new Vector2(x, y)).sqrMagnitude;
                        if (d < d1) { d2 = d1; d1 = d; near = k; } else if (d < d2) d2 = d;
                    }
                    float gap = Mathf.Sqrt(d2) - Mathf.Sqrt(d1);
                    Color col = near % 3 == 0 ? paler : near % 3 == 1 ? pale : RockLight;
                    if (ArtNoise.Value(x, y, 3f, seed + near) > 0.75f) col = Color.Lerp(col, RockDark, 0.4f);
                    // lit from the top left
                    if (gap < 2.2f) col = Color.Lerp(col, RockTopLight, 0.35f);
                    if (gap < 1.2f) col = RockCrack;
                    int edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    if (edge == 0) col = Outline;
                    c[x + y * w] = col;
                }
            // crystal grit in a few seams
            for (int k = 0; k < w * h / 150; k++)
            {
                int x = rng.Range(2, w - 2), y = rng.Range(2, h - 2);
                if (c[x + y * w].r < 0.1f) { c[x + y * w] = Crystal; c[x + 1 + y * w] = CrystalDark; }
            }
            return c;
        }

        // ================================================================ hazards, gates, doors, levers

        public Color[] PaintHazard(int w, int h, int frame, int seed)
        {
            if (mossy) return dew.PaintHazard(w, h, frame, seed);

            // a bed of crystal spikes; a slow shimmer runs along them
            var c = new Color[w * h];
            var rng = new ArtRandom(seed);
            int x0 = 0;
            while (x0 < w)
            {
                int sw = rng.Range(7, 14);
                int sh = Mathf.Max(3, (int)(h * rng.Range(0.55f, 1f)));
                float mid = x0 + sw / 2f;
                for (int x = x0; x < Mathf.Min(w, x0 + sw); x++)
                {
                    float t = 1f - Mathf.Abs(x - mid) / (sw / 2f);         // 0 at the sides, 1 in the middle
                    int top = h - Mathf.Max(1, Mathf.RoundToInt(sh * t));
                    for (int y = Mathf.Max(0, top); y < h; y++)
                    {
                        Color col = x < mid ? Crystal : CrystalDark;
                        if (y == top) col = CrystalLight;
                        float shimmer = Mathf.Sin(x * 0.2f - frame * Mathf.PI * 0.5f);
                        if (shimmer > 0.85f && y < top + 3) col = Color.white;
                        c[x + y * w] = col;
                    }
                }
                x0 += sw - 1;
            }
            // the base the spikes grow from
            for (int y = h - 2; y < h; y++)
                for (int x = 0; x < w; x++) c[x + y * w] = Rock;
            return c;
        }

        /// <summary>A stone slab sealed with a crystal seam and a glowing rune.</summary>
        public Color[] PaintGate(int w, int h, int seed)
        {
            if (mossy) return dew.PaintGate(w, h, seed);
            var c = new Color[w * h];
            float mid = (w - 1) / 2f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    // stone blocks with dark joints
                    int row = y / 12, off = row % 2 == 0 ? 0 : 8;
                    Color col = ArtNoise.Value(x, y, 5f, seed) > 0.5f ? Rock : RockLight;
                    if (y % 12 == 0 || (x + off) % 16 == 0) col = RockDark;
                    // a crystal seam down (or across) the middle
                    bool upright = h >= w;
                    float d = upright ? Mathf.Abs(x - mid + Mathf.Sin(y * 0.3f) * 1.5f) : Mathf.Abs(y - (h - 1) / 2f + Mathf.Sin(x * 0.3f) * 1.5f);
                    if (d < 1.5f) col = d < 0.6f ? CrystalLight : Crystal;
                    if (edge == 0) col = Outline;
                    c[x + y * w] = col;
                }
            // a rune in the middle
            int cx = w / 2, cy = h / 2;
            foreach (var (dx, dy) in new[] { (0, -4), (0, -3), (0, -2), (0, -1), (0, 0), (0, 1), (0, 2), (0, 3), (0, 4), (-2, -2), (2, -2), (-3, -1), (3, -1), (-2, 2), (2, 2), (-3, 3), (3, 3) })
            {
                int x = cx + dx, y = cy + dy;
                if (x > 0 && x < w - 1 && y > 0 && y < h - 1) c[x + y * w] = Lichen;
            }
            return c;
        }

        /// <summary>The caves have no doors between rooms.</summary>
        public Color[] PaintDoor(int w, int h, int seed) => null;

        public Color[] PaintLever(bool pulled, out int w, out int h)
        {
            if (mossy) return dew.PaintLever(pulled, out w, out h);
            w = 52; h = 44;
            int W = w, H = h;
            var c = new Color[w * h];
            void Set(int x, int y, Color col) { if (x >= 0 && x < W && y >= 0 && y < H) c[x + y * W] = col; }

            int pivotX = w / 2, pivotY = h - 9;
            float ang = (pulled ? 55f : -18f) * Mathf.Deg2Rad;
            const int len = 26;
            var dir = new Vector2(Mathf.Sin(ang), -Mathf.Cos(ang));
            Color shaft = ArtNoise.Hex("#4b4466"), shaftLight = ArtNoise.Hex("#6c648c");
            for (float t = 0; t <= len; t += 0.5f)
            {
                int x = Mathf.RoundToInt(pivotX + dir.x * t), y = Mathf.RoundToInt(pivotY + dir.y * t);
                Set(x, y, shaftLight); Set(x + 1, y, shaft); Set(x - 1, y, Outline);
            }
            // a crystal on the end: violet, teal once pulled
            int kx = Mathf.RoundToInt(pivotX + dir.x * len), ky = Mathf.RoundToInt(pivotY + dir.y * len);
            Color k1 = pulled ? Lichen : Crystal, k2 = pulled ? ArtNoise.Hex("#3fbfa4") : CrystalDark;
            for (int y = -4; y <= 3; y++)
            {
                int half = y < 0 ? 4 + y : 3 - y;
                half = Mathf.Max(0, Mathf.Min(2, half));
                for (int x = -half; x <= half; x++) Set(kx + x, ky + y, x < 0 ? CrystalLight : (x == 0 ? k1 : k2));
            }
            // a rock base with lichen on top
            int bx0 = w / 2 - 11, bx1 = w / 2 + 11;
            for (int y = h - 10; y < h; y++)
                for (int x = bx0; x <= bx1; x++)
                {
                    Color col = ArtNoise.Value(x, y, 4f, 91) > 0.5f ? Rock : RockLight;
                    if (y == h - 10) col = RockTopLight;
                    if (y == h - 10 && ArtNoise.Value(x, 0, 3f, 92) > 0.5f) col = Lichen;
                    if (x == bx0 || x == bx1 || y == h - 1) col = Outline;
                    c[x + y * w] = col;
                }
            Set(pivotX, pivotY - 1, RockCrack);
            return c;
        }

        // ================================================================ decorations

        public Color[] PaintDecoration(string name, int w, int h, bool hanging, int seed, out int pad)
        {
            pad = 0;
            string n = name.ToLowerInvariant();
            if (n.Contains("stalactite")) return Stalactite(w, h, seed);
            if (n.Contains("glowworm")) { pad = 10; return Glowworm(w, h, seed, pad); }
            if (n.Contains("crystal") || n.Contains("geode")) { pad = 12; return Crystals(w, h, hanging, seed, pad); }
            return null;
        }

        /// <summary>A rock spike hanging from the ceiling, lit on its left, lichen where it meets the rock.</summary>
        static Color[] Stalactite(int w, int h, int seed)
        {
            var c = new Color[w * h];
            float mid = (w - 1) / 2f;
            for (int y = 0; y < h; y++)
            {
                float t = (float)y / h;
                float half = (w / 2f) * (1f - t * t * 0.4f - t * 0.6f) + 0.5f;   // narrows to a point
                for (int x = 0; x < w; x++)
                {
                    float d = x - mid;
                    if (Mathf.Abs(d) > half) continue;
                    Color col = d < -half + 2 ? RockLight : (d > half - 2 ? RockDark : Rock);
                    if (ArtNoise.Value(x, y, 4f, seed) > 0.7f) col = RockDark;
                    if (y < 3 && ArtNoise.Value(x, y, 2f, seed + 1) > 0.5f) col = Lichen;
                    if (Mathf.Abs(Mathf.Abs(d) - half) < 0.8f) col = Outline;
                    c[x + y * w] = col;
                }
            }
            return c;
        }

        /// <summary>A silk thread with glowing drops hanging from the ceiling, in a soft green glow.</summary>
        static Color[] Glowworm(int w, int h, int seed, int pad)
        {
            int W = w + pad * 2, H = h + pad * 2;
            var c = new Color[W * H];
            Color silk = new Color(0.8f, 0.95f, 0.9f, 0.7f), drop = ArtNoise.Hex("#e8ffd0"), glow = ArtNoise.Hex("#7cf0a0");
            int x = W / 2;
            var drops = new List<int>();
            for (int y = pad; y < pad + h; y++)
            {
                c[x + y * W] = silk;
                if ((y - pad) > h / 4 && (y - pad) % 9 == 4) drops.Add(y);
            }
            drops.Add(pad + h - 1);
            foreach (int y in drops)
            {
                // glow first, the drop on top
                for (int yy = y - 9; yy <= y + 9; yy++)
                    for (int xx = x - 9; xx <= x + 9; xx++)
                    {
                        if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue;
                        float d = new Vector2(xx - x, yy - y).magnitude / 9f;
                        if (d >= 1f) continue;
                        float a = (1f - d) * (1f - d) * 0.5f;
                        Color under = c[xx + yy * W];
                        c[xx + yy * W] = under.a <= 0f ? new Color(glow.r, glow.g, glow.b, a) : ArtNoise.Over(under, glow, a);
                    }
                // a 2x2-ish bead
                c[x + y * W] = drop;
                if (x + 1 < W) c[x + 1 + y * W] = ArtNoise.Over(drop, glow, 0.4f);
                if (y + 1 < H) c[x + (y + 1) * W] = ArtNoise.Over(drop, glow, 0.5f);
                if (y - 1 >= 0 && x - 1 >= 0) c[x - 1 + y * W] = ArtNoise.Over(drop, glow, 0.6f);
            }
            return c;
        }

        /// <summary>A cluster of crystals filling the area, growing up from its bottom (or down from its top).</summary>
        static Color[] Crystals(int w, int h, bool hanging, int seed, int pad)
        {
            int W = w + pad * 2, H = h + pad * 2;
            var c = new Color[W * H];
            var rng = new ArtRandom(seed);
            int count = Mathf.Max(2, w / 8);
            for (int k = 0; k < count; k++)
            {
                float t = count == 1 ? 0.5f : (float)k / (count - 1);
                float baseX = pad + 3 + t * (w - 6);
                int ch = Mathf.Max(4, (int)(h * (k == count / 2 ? 1f : rng.Range(0.5f, 0.85f))));
                int cw = Mathf.Max(2, Mathf.Min(w / 3, ch / 3));
                float lean = (t - 0.5f) * 0.5f;
                for (int j = 0; j < ch; j++)
                {
                    int half = Mathf.Max(0, Mathf.RoundToInt(cw * (1f - Mathf.Max(0f, (j - ch * 0.7f) / (ch * 0.3f)))));   // straight, then a point
                    int y = hanging ? pad + j : pad + h - 1 - j;
                    int cx = Mathf.RoundToInt(baseX + lean * j);
                    for (int dx = -half; dx <= half; dx++)
                    {
                        int x = cx + dx;
                        if (x < 0 || x >= W) continue;
                        Color col = dx < 0 ? Crystal : CrystalDark;
                        if (dx == -half || (dx == 0 && j > 2)) col = dx == -half ? CrystalLight : Crystal;
                        if (dx == half) col = ArtNoise.Hex("#6a52b8");
                        c[x + y * W] = col;
                    }
                }
            }
            // glow around the whole cluster
            var glowCol = CrystalGlow;
            float gcx = W / 2f, gcy = hanging ? pad + h * 0.4f : pad + h * 0.6f, gr = Mathf.Max(w, h) * 0.5f + pad;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (c[x + y * W].a > 0f) continue;
                    float d = new Vector2((x - gcx) / gr, (y - gcy) / gr).magnitude;
                    if (d >= 1f) continue;
                    c[x + y * W] = new Color(glowCol.r, glowCol.g, glowCol.b, (1f - d) * (1f - d) * 0.3f);
                }
            return c;
        }

        // ================================================================ background

        static Sprite sky, mossySky, columns, ceiling, floorRocks, worms, shadow;
        static readonly Color CeilingCol = ArtNoise.Hex("#2a2250"), FloorCol = ArtNoise.Hex("#18132e");

        public void BuildBackground(Transform parent, Rect room, Rect roomBounds)
        {
            MakeTiles();
            Vector2 center = room.center;

            var s = Layer(parent, "Cave Dark", mossy ? mossySky : sky, -100, center, center, Vector2.one);
            s.GetComponent<ParallaxLayer>().stretchToView = true;
            Tint(Tiled(parent, "Rock Columns", columns, -99, center, center, new Vector2(0.9f, 0.9f), room, null, tileDown: true),
                 mossy ? ArtNoise.Hex("#22363c") : ArtNoise.Hex("#2b2450"));
            Tiled(parent, "Glowworms", worms, -98, center + new Vector2(0f, ViewH * 0.15f), center, new Vector2(0.85f, 0.88f), room, null);
            // a fringe of rock near the room's ceiling and floor: at the top and bottom of the view when the camera is
            // at the top or bottom of the room, sliding out of sight in the middle of a tall shaft
            const float fringeFy = 0.3f;
            float travel = Mathf.Max(0f, roomBounds.height * 0.5f - HalfH);   // how far the camera moves from the middle
            float ceilingY = travel * (1f - fringeFy) + HalfH - 1.9f, floorY = -(travel * (1f - fringeFy) + HalfH - 1.7f);
            Color ceilingCol = mossy ? ArtNoise.Hex("#1f2c36") : CeilingCol, floorCol = mossy ? ArtNoise.Hex("#121c22") : FloorCol;
            Tint(Tiled(parent, "Stalactites", ceiling, -97, center + new Vector2(0f, ceilingY), center, new Vector2(0.8f, fringeFy), room,
                       null, fillAbove: ceilingCol * 0.85f), ceilingCol);
            Tint(Tiled(parent, "Stalagmites", floorRocks, -96, center + new Vector2(0f, floorY), center, new Vector2(0.7f, fringeFy), room,
                       floorCol * 0.85f), floorCol);
            if (!mossy)
            {
                // the edges of the screen fall into shadow (over the room, under the HUD)
                var v = Layer(parent, "Shadow", shadow, 40, center, center, Vector2.one);
                v.GetComponent<ParallaxLayer>().stretchToView = true;
            }
        }

        /// <summary>The layer's shapes are drawn in light greys; the style's colour tints them (the fills keep their own).</summary>
        static void Tint(GameObject layer, Color color)
        {
            var c = color; c.a = 1f;
            layer.GetComponent<SpriteRenderer>().color = c;
        }

        static void MakeTiles()
        {
            if (sky != null) return;
            {
                int h = 64;
                var px = new Color[h];
                for (int y = 0; y < h; y++) px[y] = Color.Lerp(ArtNoise.Hex("#15122b"), ArtNoise.Hex("#2c2450"), y / (h - 1f));
                sky = Keep(ZoneArt.MakeTexture(1, h, px, smooth: true), new Vector2(0.5f, 0.5f), 1f);
                // the cave mouth: a green dusk spilling in from the fields
                for (int y = 0; y < h; y++) px[y] = Color.Lerp(ArtNoise.Hex("#17202e"), ArtNoise.Hex("#2f4a4c"), y / (h - 1f));
                mossySky = Keep(ZoneArt.MakeTexture(1, h, px, smooth: true), new Vector2(0.5f, 0.5f), 1f);
            }
            columns = Keep(Columns(512, 512), new Vector2(0.5f, 0.5f), ZoneArt.PPU, tiled: true);
            ceiling = Keep(Fringe(512, 160, down: true, 3), new Vector2(0.5f, 0.5f), ZoneArt.PPU, tiled: true);
            floorRocks = Keep(Fringe(512, 160, down: false, 4), new Vector2(0.5f, 0.5f), ZoneArt.PPU, tiled: true);
            worms = Keep(Worms(384, 288), new Vector2(0.5f, 0.5f), ZoneArt.PPU, tiled: true);
            {
                const int n = 64;
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f).magnitude;
                        px[x + y * n] = new Color(0.02f, 0.016f, 0.045f, Mathf.Clamp01((d - 0.55f) * 1.1f) * 0.6f);
                    }
                shadow = Keep(ZoneArt.MakeTexture(n, n, px, smooth: true), new Vector2(0.5f, 0.5f), n);
            }
        }

        /// <summary>Wide, wobbly rock columns in the dark; repeats both ways.</summary>
        static Texture2D Columns(int w, int h)
        {
            var px = new Color[w * h];
            Color col = new Color(0.82f, 0.82f, 0.82f), edge = Color.white;
            float tau = Mathf.PI * 2f;
            var rng = new ArtRandom(17);
            for (int k = 0; k < 3; k++)
            {
                float cx = (k + rng.Range(0.2f, 0.8f)) * w / 3f;
                float width = rng.Range(30f, 60f), p1 = rng.Range(0f, 6f), p2 = rng.Range(0f, 6f);
                for (int y = 0; y < h; y++)
                {
                    // whole waves over the tile height, so it repeats without a seam
                    float wob = Mathf.Sin(y * tau / h * 2f + p1) * 8f + Mathf.Sin(y * tau / h * 5f + p2) * 3f;
                    float half = width * (0.75f + 0.25f * Mathf.Sin(y * tau / h * 3f + p2)) / 2f;
                    for (int x = Mathf.RoundToInt(cx + wob - half); x <= cx + wob + half; x++)
                    {
                        int xx = ((x % w) + w) % w;
                        px[xx + y * w] = x < cx + wob - half + 3 ? edge : col;
                    }
                }
            }
            return ZoneArt.MakeTexture(w, h, px);
        }

        /// <summary>A jagged fringe of stalactites (down) or stalagmites (up); solid towards the far edge.</summary>
        static Texture2D Fringe(int w, int h, bool down, int seed)
        {
            var px = new Color[w * h];
            var rng = new ArtRandom(seed);
            var depth = new float[w];
            // a base line with spikes of different lengths
            for (int x = 0; x < w; x++) depth[x] = 24f + 6f * Mathf.Sin(x * Mathf.PI * 2f / w * 3f + seed);
            int sx = 0;
            while (sx < w)
            {
                int sw = rng.Range(14, 40), len = rng.Range(12, 64);
                for (int x = sx; x < sx + sw; x++)
                {
                    float t = 1f - Mathf.Abs(x - sx - sw / 2f) / (sw / 2f);   // a cone, wide at the base
                    depth[x % w] = Mathf.Max(depth[x % w], 24f + len * Mathf.Pow(t, 0.8f));
                }
                sx += sw + rng.Range(-6, 20);
            }
            Color color = new Color(0.85f, 0.85f, 0.85f), rim = Color.white;
            for (int x = 0; x < w; x++)
                for (int j = 0; j < Mathf.Min(h, (int)depth[x]); j++)
                {
                    int y = down ? j : h - 1 - j;
                    // the left face catches a little light
                    bool lit = x > 0 && depth[x - 1] < j + 1;
                    px[x + y * w] = lit ? rim : color;
                }
            return ZoneArt.MakeTexture(w, h, px);
        }

        /// <summary>Glowworm lights on the far ceiling: dots with halos and a little silk.</summary>
        static Texture2D Worms(int w, int h)
        {
            var px = new Color[w * h];
            var rng = new ArtRandom(23);
            Color glow = ArtNoise.Hex("#5cf0d4"), dot = ArtNoise.Hex("#c9fff4");
            for (int k = 0; k < 40; k++)
            {
                int gx = rng.Range(0, w), gy = rng.Range(4, h - 4);
                for (int yy = gy - 10; yy <= gy + 10; yy++)
                    for (int xx = gx - 10; xx <= gx + 10; xx++)
                    {
                        if (yy < 0 || yy >= h) continue;
                        float d = new Vector2(xx - gx, yy - gy).magnitude / 10f;
                        if (d >= 1f) continue;
                        int x = ((xx % w) + w) % w;
                        float a = (1f - d) * (1f - d) * 0.3f;
                        Color under = px[x + yy * w];
                        px[x + yy * w] = new Color(glow.r, glow.g, glow.b, Mathf.Min(0.6f, under.a + a));
                    }
                px[gx + gy * w] = dot;
                for (int t = 1; t < rng.Range(2, 6); t++)
                    if (gy - t >= 0) px[gx + (gy - t) * w] = new Color(0.8f, 0.9f, 0.95f, 0.25f);
            }
            return ZoneArt.MakeTexture(w, h, px);
        }
    }
}
