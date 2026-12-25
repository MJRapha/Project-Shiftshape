using System.Collections.Generic;
using UnityEngine;
using static Shiftshape.ArtLayers;

namespace Shiftshape
{
    /// <summary>
    /// Zone 3 art: pale porcelain stone cut into blocks, with cobalt-blue veins, a dusty top scattered with broken shards
    /// and chips; behind it the stepped walls of the quarry, wooden mine scaffolding hung with warm lanterns, heaps of
    /// broken shards along the floor, drifting dust and the screen's edges in shadow. No doors (the quarry has none).
    /// </summary>
    public class PorcelainQuarryStyle : ZoneArt.IStyle
    {
        static readonly Color Stone = ArtNoise.Hex("#d9d1c3"), StoneDark = ArtNoise.Hex("#c4baa9"), StoneLight = ArtNoise.Hex("#ebe5d9");
        static readonly Color Joint = ArtNoise.Hex("#a39885"), Crack = ArtNoise.Hex("#6b6170"), Outline = ArtNoise.Hex("#2b2630");
        static readonly Color TopLight = ArtNoise.Hex("#f8f4ec"), Dust = ArtNoise.Hex("#b5aa98"), Under = ArtNoise.Hex("#8f8576");
        static readonly Color Glaze = ArtNoise.Hex("#2f4f9e"), GlazeLight = ArtNoise.Hex("#5a7fd0"), GlazePale = ArtNoise.Hex("#a9bff0");
        static readonly Color Wood = ArtNoise.Hex("#7a5233"), WoodDark = ArtNoise.Hex("#553823"), WoodLight = ArtNoise.Hex("#9c6c43");
        static readonly Color Iron = ArtNoise.Hex("#4a4650"), IronLight = ArtNoise.Hex("#77737f");
        static readonly Color Ember = ArtNoise.Hex("#ff9a3c"), EmberHot = ArtNoise.Hex("#ffd27a"), EmberDeep = ArtNoise.Hex("#c4501e");

        public float HazardSink => 0f;   // the shard spikes stand on the floor

        // ================================================================ ground

        /// <summary>The stone at a pixel: big cut blocks with soft joints, gentle mottling and a few cobalt veins.</summary>
        Color StoneAt(int x, int y, int edge, int seed)
        {
            const int rowH = 18;
            int row = Mathf.FloorToInt(y / (float)rowH);
            int off = (int)(ArtNoise.Hash(row, 0, seed + 1) * 60f);
            int bx = x + off, blockW = 36 + (int)(ArtNoise.Hash(row, 1, seed + 2) * 30f);
            int block = Mathf.FloorToInt(bx / (float)blockW);
            int inX = bx - block * blockW, inY = y - row * rowH;
            float shade = ArtNoise.Hash(block, row, seed + 3);
            Color c = Color.Lerp(StoneDark, StoneLight, 0.25f + shade * 0.5f);
            float n = ArtNoise.Fbm(x, y, 10f, seed + 4, 2);
            c = Color.Lerp(c, n > 0.5f ? StoneLight : StoneDark, Mathf.Abs(n - 0.5f) * 0.8f);
            // light on the top and left of each block, a soft joint between them
            if (inY == 1 || inX == 1) c = Color.Lerp(c, TopLight, 0.5f);
            if (inY == 0 || inX == 0) c = Color.Lerp(c, Joint, 0.75f);
            if (inY == rowH - 1 || inX == blockW - 1) c = Color.Lerp(c, StoneDark, 0.4f);
            if (edge > 3)
            {
                // cobalt veins: only where a broad mask lets them through, so they come in a few long streaks
                if (ArtNoise.Value(x, y, 70f, seed + 8) > 0.62f)
                {
                    float v = Mathf.Abs(ArtNoise.Fbm(x, y * 1.6f, 48f, seed + 9, 2) - 0.5f);
                    if (v < 0.006f) c = Color.Lerp(c, Glaze, 0.85f);
                    else if (v < 0.014f) c = Color.Lerp(c, GlazeLight, 0.4f);
                }
                // a few hairline cracks, only in some blocks
                if (shade > 0.7f && Mathf.Abs(ArtNoise.Fbm(x, y, 22f, seed + 33, 2) - 0.5f) < 0.004f) c = Color.Lerp(c, Crack, 0.55f);
            }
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
                    if (!m.solid[i]) continue;
                    int edge = m.Edge(i);
                    Color col = StoneAt(x, y, edge, seed);
                    int top = m.top[i], bottom = m.bottom[i];
                    if (top <= 3) col = top <= 1 ? TopLight : Color.Lerp(col, Dust, 0.45f);   // a dusty, worn top
                    if (bottom <= 2) col = Color.Lerp(col, Under, 0.6f);                   // shade underneath
                    if (edge == 0) col = Outline;
                    c[i] = col;
                }

            var rng = new ArtRandom(seed);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = x + y * W;
                    if (!m.solid[i]) continue;
                    if (m.top[i] == 0 && y > 0 && !m.InPool(x, y - 1))
                    {
                        float r = rng.Value;
                        if (r < 0.018f) Shard(c, m, x, y - 1, rng.Range(2, 6), rng);           // a broken shard
                        else if (r < 0.06f) Put(c, m, x, y - 1, rng.Value < 0.5f ? Dust : StoneDark);   // grit
                        else if (r < 0.065f) Chip(c, m, x, y - 1);                                // a blue-glazed chip
                    }
                    if (m.bottom[i] == 0 && y < H - 1 && rng.Value < 0.025f)
                    {
                        // dust trickling from underneath
                        int len = rng.Range(1, 4);
                        for (int j = 1; j <= len; j++)
                            if (!m.Solid(x, y + j)) c[x + (y + j) * W] = new Color(Dust.r, Dust.g, Dust.b, 1f - j * 0.25f);
                    }
                }
            return c;
        }

        /// <summary>A pointed porcelain shard sticking up from the floor, glazed blue on one face.</summary>
        static void Shard(Color[] c, GroundMask m, int x, int y, int h, ArtRandom rng)
        {
            int lean = rng.Value < 0.5f ? -1 : 1;
            for (int j = 0; j < h; j++)
            {
                int half = j < h - 1 ? 1 : 0;
                int cx = x + (j * lean) / 3;
                for (int dx = -half; dx <= half; dx++)
                    if (!m.Solid(cx + dx, y - j))
                        c[cx + dx + (y - j) * m.W] = dx < 0 ? TopLight : (dx == 0 ? StoneLight : GlazeLight);
            }
        }

        static void Chip(Color[] c, GroundMask m, int x, int y)
        {
            Put(c, m, x, y, Glaze);
            Put(c, m, x + 1, y, GlazePale);
        }

        static void Put(Color[] c, GroundMask m, int x, int y, Color col)
        {
            if (!m.Solid(x, y)) c[x + y * m.W] = col;
        }

        /// <summary>Porcelain plates cracked into a web: it should read as "this breaks".</summary>
        public Color[] PaintBreakable(int w, int h, int seed)
        {
            var c = new Color[w * h];
            var rng = new ArtRandom(seed);
            var pts = new List<Vector2>();
            for (int k = 0; k < Mathf.Max(3, w * h / 80); k++) pts.Add(new Vector2(rng.Range(0f, w), rng.Range(0f, h)));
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
                    Color col = near % 3 == 0 ? StoneLight : near % 3 == 1 ? Stone : TopLight;
                    // a painted blue band across the plates, broken up by the cracks
                    float band = Mathf.Abs(y - h * 0.5f - Mathf.Sin(x * 0.4f) * 2f);
                    if (band < 2.5f) col = band < 1.2f ? Glaze : GlazeLight;
                    if (gap < 2.2f) col = Color.Lerp(col, StoneDark, 0.5f);
                    if (gap < 1.1f) col = Crack;
                    int edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    if (edge == 0) col = Outline;
                    c[x + y * w] = col;
                }
            return c;
        }

        // ================================================================ hazards, gates, levers

        /// <summary>A bed of broken porcelain: jagged white shards, some glazed blue, on a dusty base.</summary>
        public Color[] PaintHazard(int w, int h, int frame, int seed)
        {
            var c = new Color[w * h];
            var rng = new ArtRandom(seed);
            int x0 = 0;
            while (x0 < w)
            {
                int sw = rng.Range(6, 13);
                int sh = Mathf.Max(4, (int)(h * rng.Range(0.6f, 1f)));
                float tip = x0 + sw * rng.Range(0.3f, 0.7f);   // off-centre points: broken, not cut
                bool glazed = rng.Value < 0.4f;
                for (int x = x0; x < Mathf.Min(w, x0 + sw); x++)
                {
                    float t = x < tip ? (x - x0 + 1f) / (tip - x0 + 1f) : (x0 + sw - x) / (x0 + sw - tip);
                    int top = h - Mathf.Max(1, Mathf.RoundToInt(sh * Mathf.Clamp01(t)));
                    for (int y = Mathf.Max(0, top); y < h; y++)
                    {
                        Color col = x < tip ? TopLight : StoneDark;
                        if (glazed && y > top + 2 && y < top + 5) col = x < tip ? GlazeLight : Glaze;
                        if (y == top) col = x < tip ? Color.white : Stone;
                        // a glint runs along the edges
                        if (y == top && Mathf.Sin(x * 0.15f - frame * Mathf.PI * 0.5f) > 0.9f) col = Color.white;
                        c[x + y * w] = col;
                    }
                }
                x0 += sw - 2;
            }
            for (int y = h - 2; y < h; y++)
                for (int x = 0; x < w; x++) c[x + y * w] = y == h - 1 ? Dust : Under;
            return c;
        }

        /// <summary>Mine timbers with iron bands (hatches, barricades): planks along the long side.</summary>
        public Color[] PaintGate(int w, int h, int seed)
        {
            var c = new Color[w * h];
            bool upright = h > w;
            int across = upright ? w : h, along = upright ? h : w;
            int planks = Mathf.Max(1, across / 10);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int a = upright ? x : y, l = upright ? y : x;   // across / along the planks
                    int plank = a * planks / across;
                    int inA = a - plank * across / planks;
                    float grain = ArtNoise.Value(upright ? x * 3 : x, upright ? y : y * 3, 6f, seed + plank);
                    Color col = grain > 0.6f ? WoodLight : grain < 0.3f ? WoodDark : Wood;
                    if (inA == 0) col = Color.Lerp(WoodDark, Outline, 0.6f);   // seams between the planks
                    if (inA == 1) col = Color.Lerp(col, WoodLight, 0.5f);
                    // iron bands every two units along, with rivets
                    int bandEvery = 64, band = l % bandEvery;
                    if (band >= 8 && band < 13)
                    {
                        col = band == 8 ? IronLight : Iron;
                        if (band == 10 && inA == across / planks / 2) col = IronLight;
                    }
                    int edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    if (edge == 0) col = Outline;
                    c[x + y * w] = col;
                }
            return c;
        }

        public Color[] PaintDoor(int w, int h, int seed) => null;   // the quarry has no doors

        /// <summary>An iron mine lever with a red knob on a timber block; tips over when pulled.</summary>
        public Color[] PaintLever(bool pulled, out int w, out int h)
        {
            w = 52; h = 44;
            int W = w, H = h;
            var c = new Color[w * h];
            void Set(int x, int y, Color col) { if (x >= 0 && x < W && y >= 0 && y < H) c[x + y * W] = col; }

            int pivotX = w / 2, pivotY = h - 9;
            float ang = (pulled ? 55f : -18f) * Mathf.Deg2Rad;
            const int len = 26;
            var dir = new Vector2(Mathf.Sin(ang), -Mathf.Cos(ang));
            for (float t = 0; t <= len; t += 0.5f)
            {
                int x = Mathf.RoundToInt(pivotX + dir.x * t), y = Mathf.RoundToInt(pivotY + dir.y * t);
                Set(x - 1, y, Outline); Set(x, y, IronLight); Set(x + 1, y, Iron); Set(x + 2, y, Outline);
            }
            // a round red knob
            int kx = Mathf.RoundToInt(pivotX + dir.x * len), ky = Mathf.RoundToInt(pivotY + dir.y * len);
            Color red = ArtNoise.Hex("#c8423a"), redLight = ArtNoise.Hex("#ef7a6a"), redDark = ArtNoise.Hex("#7e2420");
            for (int y = -4; y <= 4; y++)
                for (int x = -4; x <= 4; x++)
                {
                    float d = new Vector2(x, y).magnitude;
                    if (d > 4.2f) continue;
                    Color col = d > 3.4f ? Outline : (x + y < -2 ? redLight : (x + y > 2 ? redDark : red));
                    Set(kx + x, ky + y, col);
                }
            // a timber block base with an iron cap
            int bx0 = w / 2 - 11, bx1 = w / 2 + 11;
            for (int y = h - 10; y < h; y++)
                for (int x = bx0; x <= bx1; x++)
                {
                    float grain = ArtNoise.Value(x * 3, y, 5f, 71);
                    Color col = grain > 0.6f ? WoodLight : grain < 0.3f ? WoodDark : Wood;
                    if (y <= h - 9) col = y == h - 10 ? IronLight : Iron;
                    if (x == bx0 || x == bx1 || y == h - 1) col = Outline;
                    c[x + y * w] = col;
                }
            Set(pivotX, pivotY, IronLight);
            Set(pivotX + 1, pivotY, Outline);
            return c;
        }

        // ================================================================ decorations

        public Color[] PaintDecoration(string name, int w, int h, bool hanging, int seed, out int pad)
        {
            pad = 0;
            string n = name.ToLowerInvariant();
            if (n.Contains("prop") || n.Contains("timber") || n.Contains("beam")) return Prop(w, h, seed);
            if (n.Contains("ember")) { pad = 14; return Embers(w, h, seed, pad); }
            return null;
        }

        /// <summary>A timber pit prop: a squared post with grain, iron bands and a cap block on top.</summary>
        static Color[] Prop(int w, int h, int seed)
        {
            var c = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float grain = ArtNoise.Value(x * 4, y, 7f, seed);
                    Color col = grain > 0.62f ? WoodLight : grain < 0.3f ? WoodDark : Wood;
                    if (x == 1) col = Color.Lerp(col, WoodLight, 0.6f);   // lit edge
                    if (x >= w - 3) col = Color.Lerp(col, WoodDark, 0.6f);
                    int fromTop = y;
                    if (fromTop < 5) col = fromTop == 0 ? WoodLight : Wood;          // cap block
                    if (fromTop == 5) col = WoodDark;
                    int band = (h - y) % 48;
                    if (band >= 20 && band < 24) col = band == 23 ? IronLight : Iron;
                    if (x == 0 || x == w - 1) col = Outline;
                    c[x + y * w] = col;
                }
            return c;
        }

        /// <summary>A pile of glowing coals and cinders with a warm light above it.</summary>
        static Color[] Embers(int w, int h, int seed, int pad)
        {
            int W = w + pad * 2, H = h + pad * 2;
            var c = new Color[W * H];
            var rng = new ArtRandom(seed);
            // the glow first
            float gcx = W / 2f, gcy = pad + h * 0.5f, gr = w * 0.5f + pad;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float d = new Vector2((x - gcx) / gr, (y - gcy) / (gr * 0.8f)).magnitude;
                    if (d >= 1f) continue;
                    c[x + y * W] = new Color(Ember.r, Ember.g, Ember.b, (1f - d) * (1f - d) * 0.45f);
                }
            // a low mound of coals along the bottom of the box
            for (int x = pad; x < pad + w; x++)
            {
                float t = (x - pad + 0.5f) / w;
                int mound = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sin(t * Mathf.PI) * h * 0.95f));
                for (int j = 0; j < mound; j++)
                {
                    int y = pad + h - 1 - j;
                    float r = ArtNoise.Value(x, y, 2.5f, seed);
                    Color col = r > 0.7f ? EmberHot : r > 0.45f ? Ember : r > 0.25f ? EmberDeep : ArtNoise.Hex("#2a1d1d");
                    c[x + y * W] = col;
                }
            }
            // a few sparks above
            for (int k = 0; k < 6; k++)
            {
                int x = rng.Range(pad, pad + w), y = rng.Range(2, pad);
                c[x + y * W] = EmberHot;
            }
            return c;
        }

        // ================================================================ background

        static Sprite sky, terraces, scaffold, heaps, dust, shadow;
        static readonly Color TerraceCol = ArtNoise.Hex("#3b3140"), HeapCol = ArtNoise.Hex("#33293a");

        public void BuildBackground(Transform parent, Rect room, Rect roomBounds)
        {
            MakeTiles();
            Vector2 center = room.center;

            var s = Layer(parent, "Quarry Dark", sky, -100, center, center, Vector2.one);
            s.GetComponent<ParallaxLayer>().stretchToView = true;
            // how far the camera moves up and down from the middle of the room (tall shafts)
            float travel = Mathf.Max(0f, roomBounds.height * 0.5f - HalfH);
            // the quarry walls stand on the room's floor: in a tall shaft they stay at the bottom and the scaffolding
            // carries on above them, instead of a ridge drifting across the middle of the shaft
            const float terraceFy = 0.5f;
            float terraceY = 1f - travel * (1f - terraceFy);
            Tiled(parent, "Terraces", terraces, -99, center + new Vector2(0f, terraceY), center, new Vector2(0.9f, terraceFy), room, TerraceCol);
            Tiled(parent, "Scaffolding", scaffold, -98, center, center, new Vector2(0.8f, 0.8f), room, null, tileDown: true);
            Tiled(parent, "Dust", dust, -97, center, center, new Vector2(0.9f, 0.9f), room, null, tileDown: true);

            // heaps of broken shards near the room's floor (out of sight in the middle of a tall shaft)
            const float fy = 0.3f;
            float floorY = -(travel * (1f - fy) + HalfH - 1.7f);
            Tiled(parent, "Shard Heaps", heaps, -96, center + new Vector2(0f, floorY), center, new Vector2(0.7f, fy), room, HeapCol);

            var v = Layer(parent, "Shadow", shadow, 40, center, center, Vector2.one);
            v.GetComponent<ParallaxLayer>().stretchToView = true;
        }

        static void MakeTiles()
        {
            if (sky != null) return;
            {
                int h = 64;
                var px = new Color[h];
                for (int y = 0; y < h; y++) px[y] = Color.Lerp(ArtNoise.Hex("#1d1822"), ArtNoise.Hex("#4b3c40"), y / (h - 1f));
                sky = Keep(ZoneArt.MakeTexture(1, h, px, smooth: true), new Vector2(0.5f, 0.5f), 1f);
            }
            terraces = Keep(Terraces(512, 224), new Vector2(0.5f, 0.5f), ZoneArt.PPU, tiled: true);
            scaffold = Keep(Scaffold(384, 384), new Vector2(0.5f, 0.5f), ZoneArt.PPU, tiled: true);
            heaps = Keep(Heaps(512, 128), new Vector2(0.5f, 0.5f), ZoneArt.PPU, tiled: true);
            dust = Keep(DustSpecks(256, 256), new Vector2(0.5f, 0.5f), ZoneArt.PPU, tiled: true);
            {
                const int n = 64;
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f).magnitude;
                        px[x + y * n] = new Color(0.05f, 0.03f, 0.04f, Mathf.Clamp01((d - 0.6f) * 1.1f) * 0.5f);
                    }
                shadow = Keep(ZoneArt.MakeTexture(n, n, px, smooth: true), new Vector2(0.5f, 0.5f), n);
            }
        }

        /// <summary>The stepped, cut walls of the quarry: wide ledges joined by short slopes, with strata lines.</summary>
        static Texture2D Terraces(int w, int h)
        {
            var px = new Color[w * h];
            var height = new float[w];
            var rng = new ArtRandom(31);
            int x0 = 0; float level = 3;
            while (x0 < w)
            {
                int flat = rng.Range(50, 120), slope = rng.Range(10, 26);
                float next = Mathf.Clamp(level + (rng.Value < 0.5f ? -1 : 1) * rng.Range(1, 3), 0f, 6f);
                if (x0 + flat + slope >= w) next = 3;   // meet the start
                for (int x = x0; x < Mathf.Min(w, x0 + flat); x++) height[x] = 40 + level * 22;
                for (int k = 0; k < slope && x0 + flat + k < w; k++)
                    height[x0 + flat + k] = 40 + Mathf.Lerp(level, next, (k + 1f) / slope) * 22;
                x0 += flat + slope;
                level = next;
            }
            Color face = TerraceCol, ledge = ArtNoise.Hex("#5a4b5c"), strata = ArtNoise.Hex("#352c3a"), lit = ArtNoise.Hex("#45394a");
            for (int x = 0; x < w; x++)
            {
                int top = h - Mathf.RoundToInt(height[x]);
                bool sloped = x > 0 && Mathf.Abs(height[x] - height[x - 1]) > 0.1f;
                for (int y = top; y < h; y++)
                {
                    int fromTop = y - top;
                    Color col = face;
                    if (((y + (int)(ArtNoise.Value(x, 0, 30f, 5) * 6f)) % 22) == 0) col = strata;   // layers of the rock
                    if (fromTop < 2) col = sloped ? lit : ledge;
                    px[x + y * w] = col;
                }
            }
            return ZoneArt.MakeTexture(w, h, px);
        }

        /// <summary>Wooden mine scaffolding (posts, braces, walkways) with hanging lanterns; repeats both ways.</summary>
        static Texture2D Scaffold(int w, int h)
        {
            var px = new Color[w * h];
            Color beam = ArtNoise.Hex("#2b2128"), beamLight = ArtNoise.Hex("#3a2d33");
            void Rect(int x0, int y0, int x1, int y1, Color col)
            {
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++) px[((x % w) + w) % w + ((y % h) + h) % h * w] = col;
            }
            void Line(float ax, float ay, float bx, float by, int thick)
            {
                int steps = (int)(new Vector2(bx - ax, by - ay).magnitude);
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    int x = Mathf.RoundToInt(Mathf.Lerp(ax, bx, t)), y = Mathf.RoundToInt(Mathf.Lerp(ay, by, t));
                    Rect(x, y, x + thick, y + thick, beam);
                }
            }
            // one tower: two posts, walkways every 128 px, X braces between them
            int left = 60, right = 160;
            Rect(left, 0, left + 8, h, beam); Rect(left, 0, left + 2, h, beamLight);
            Rect(right, 0, right + 8, h, beam); Rect(right, 0, right + 2, h, beamLight);
            for (int y = 0; y < h; y += 128)
            {
                Rect(left - 24, y, right + 40, y + 6, beam);
                Rect(left - 24, y, right + 40, y + 1, beamLight);
                Line(left + 8, y + 6, right, y + 128, 3);
                Line(right, y + 6, left + 8, y + 128, 3);
            }
            // a lone post with a lamp arm further along
            int post = 300;
            Rect(post, 0, post + 6, h, beam);
            Rect(post, 0, post + 1, h, beamLight);

            // lanterns: warm glows hanging from the walkways and the lamp arm
            var lamps = new List<Vector2Int> { new Vector2Int(110, 40), new Vector2Int(206, 168), new Vector2Int(330, 292) };
            Color glow = ArtNoise.Hex("#ffb35a"), flame = ArtNoise.Hex("#ffe6a8");
            foreach (var l in lamps)
            {
                // hook and cord from above
                for (int y = l.y - 14; y < l.y - 3; y++) px[l.x + ((y % h) + h) % h * w] = beam;
                const int R = 26;
                for (int y = -R; y <= R; y++)
                    for (int x = -R; x <= R; x++)
                    {
                        float d = new Vector2(x, y).magnitude / R;
                        if (d >= 1f) continue;
                        int xx = ((l.x + x) % w + w) % w, yy = ((l.y + y) % h + h) % h;
                        Color under = px[xx + yy * w];
                        float a = (1f - d) * 0.45f + (1f - d) * (1f - d) * 0.35f;
                        px[xx + yy * w] = under.a > 0f ? ArtNoise.Over(under, glow, a) : new Color(glow.r, glow.g, glow.b, a);
                    }
                Rect(l.x - 3, l.y - 4, l.x + 4, l.y + 5, beam);   // the lantern frame
                Rect(l.x - 2, l.y - 2, l.x + 3, l.y + 4, flame);
                Rect(l.x - 3, l.y - 5, l.x + 4, l.y - 4, beamLight);
            }
            return ZoneArt.MakeTexture(w, h, px);
        }

        /// <summary>Low heaps of broken porcelain along the floor, a few shards poking out.</summary>
        static Texture2D Heaps(int w, int h)
        {
            var px = new Color[w * h];
            var depth = new float[w];
            for (int x = 0; x < w; x++) depth[x] = 14f;
            var rng = new ArtRandom(41);
            int sx = 0;
            while (sx < w)
            {
                int sw = rng.Range(40, 110), hh = rng.Range(16, 60);
                for (int x = sx; x < sx + sw; x++)
                {
                    float t = (x - sx + 0.5f) / sw;
                    float mound = Mathf.Sin(t * Mathf.PI);
                    float jag = (ArtNoise.Hash(x, 0, 43) - 0.5f) * 6f;   // broken pieces make a ragged edge
                    depth[x % w] = Mathf.Max(depth[x % w], 14f + hh * mound + jag * mound);
                }
                // a shard sticking out of the heap
                int at = (sx + sw / 2 + rng.Range(-10, 10)) % w, len = rng.Range(6, 16);
                for (int j = 0; j < len; j++)
                {
                    int x = (at + j / 3) % w;
                    depth[x] = Mathf.Max(depth[x], 14f + hh + len - j);
                }
                sx += sw + rng.Range(-20, 30);
            }
            Color rim = ArtNoise.Hex("#4a3d4c");
            for (int x = 0; x < w; x++)
                for (int j = 0; j < Mathf.Min(h, (int)depth[x]); j++)
                {
                    int y = h - 1 - j;
                    bool lit = j >= (int)depth[x] - 2;
                    px[x + y * w] = lit ? rim : HeapCol;
                }
            return ZoneArt.MakeTexture(w, h, px);
        }

        /// <summary>Drifting specks of porcelain dust, faint and warm.</summary>
        static Texture2D DustSpecks(int w, int h)
        {
            var px = new Color[w * h];
            var rng = new ArtRandom(53);
            for (int k = 0; k < 60; k++)
            {
                int x = rng.Range(0, w), y = rng.Range(0, h);
                px[x + y * w] = new Color(1f, 0.92f, 0.8f, rng.Range(0.15f, 0.45f));
            }
            return ZoneArt.MakeTexture(w, h, px);
        }
    }
}
