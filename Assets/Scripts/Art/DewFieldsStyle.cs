using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Zone 1 art: dark soil with pebbles under a mossy top, grass with dew drops and little flowers, vines and moss
    /// hanging from ledges; behind it a morning sky, two rows of hills and giant grass stalks, with soft light shafts.
    /// The background tiles are made once and shared by every Dew Fields room.
    /// </summary>
    public class DewFieldsStyle : ZoneArt.IStyle
    {
        static readonly Color SoilDark = ArtNoise.Hex("#2a241b"), Soil = ArtNoise.Hex("#3b3326"), SoilLight = ArtNoise.Hex("#4d4331");
        static readonly Color Pebble = ArtNoise.Hex("#6b5d47"), PebbleTop = ArtNoise.Hex("#857559");
        static readonly Color Outline = ArtNoise.Hex("#1c1812"), Rim = ArtNoise.Hex("#5a4a33");
        static readonly Color Moss = ArtNoise.Hex("#5fa043"), MossTop = ArtNoise.Hex("#8fd15b");
        static readonly Color Blade = ArtNoise.Hex("#79c04e"), BladeDark = ArtNoise.Hex("#64a845"), Dew = ArtNoise.Hex("#d8fbff");
        static readonly Color Vine = ArtNoise.Hex("#4f8a46"), VineLeaf = ArtNoise.Hex("#5fa043");
        static readonly Color Crack = ArtNoise.Hex("#120f0b");

        // ================================================================ ground

        Color SoilAt(int x, int y, int top, int edge, int seed)
        {
            float n = ArtNoise.Fbm(x, y, 24f, seed, 2);
            Color c = n < 0.36f ? SoilDark : n < 0.64f ? Soil : SoilLight;
            if (top > 8 && IsPebble(x, y, seed))
                c = IsPebble(x, y - 1, seed) ? Pebble : PebbleTop;   // pebbles lit from above
            if (edge == 0) c = Outline;
            else if (edge == 1 && top > 2) c = ArtNoise.Over(c, Rim, 0.6f);
            int moss = 3 + (int)(ArtNoise.Value(x, 0, 6f, seed + 4) * 4f);
            if (top <= moss) c = top <= 1 ? MossTop : Moss;
            return c;
        }

        static bool IsPebble(int x, int y, int seed) => ArtNoise.Value(x, y, 3f, seed + 9) > 0.72f;

        public Color[] PaintGround(GroundMask m, int seed)
        {
            int W = m.W, H = m.H;
            var c = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = x + y * W;
                    if (m.solid[i]) c[i] = SoilAt(x, y, m.top[i], m.Edge(i), seed);
                }

            var rng = new ArtRandom(seed);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = x + y * W;
                    if (!m.solid[i]) continue;
                    if (m.top[i] == 0 && y > 0 && !m.InPool(x, y - 1)) Grass(c, m, x, y, rng);
                    if (m.bottom[i] == 0 && y < H - 1) Hang(c, m, x, y, rng);
                }
            foreach (var p in m.pools)
            {
                Reeds(c, m, p.xMin - 2, p.yMin, -1, rng);
                Reeds(c, m, p.xMax + 1, p.yMin, 1, rng);
            }
            return c;
        }

        /// <summary>A clump of reeds and a cattail on a pool's bank (x = the water's edge, y = its surface row).</summary>
        void Reeds(Color[] c, GroundMask m, int x, int surface, int away, ArtRandom rng)
        {
            // find the ground beside the pool
            int y = surface;
            while (y < m.H - 1 && !m.Solid(x, y + 1)) y++;
            int n = rng.Range(3, 6);
            for (int k = 0; k < n; k++)
            {
                int bx = x + away * k * 2;
                int len = rng.Range(14, 28);
                bool tail = k == 1;
                for (int j = 1; j <= len; j++)
                {
                    int xx = bx + (j > len * 2 / 3 ? -away : 0), yy = y - j + 1;
                    if (m.Solid(xx, yy)) break;
                    c[xx + yy * m.W] = j > len - 2 && !tail ? Blade : BladeDark;
                    if (tail && j > len - 7 && j < len - 1)
                    {
                        // the brown head of a cattail
                        c[xx + yy * m.W] = ArtNoise.Hex("#7a5232");
                        Put(c, m, xx + 1, yy, ArtNoise.Hex("#5e3d24"));
                    }
                }
            }
        }

        void Grass(Color[] c, GroundMask m, int x, int y, ArtRandom rng)
        {
            if (rng.Value < 0.55f)
            {
                int len = rng.Range(2, 7);
                int lean = rng.Value < 0.25f ? -1 : rng.Value < 0.33f ? 1 : 0;
                Color col = rng.Value < 0.3f ? BladeDark : Blade;
                for (int k = 1; k <= len; k++)
                {
                    int yy = y - k, xx = x + (k > len / 2 ? lean : 0);
                    if (m.Solid(xx, yy)) break;
                    c[xx + yy * m.W] = (k == len && rng.Value < 0.12f) ? Dew : col;
                }
            }
            if (rng.Value < 0.012f && y > 6)
            {
                // a little flower: four petals round a yellow middle
                string[] petals = { "#f2f0a0", "#ffd0e0", "#ffffff" };
                Color p = ArtNoise.Hex(petals[rng.Range(0, 3)]);
                Put(c, m, x, y - 1, BladeDark); Put(c, m, x, y - 2, BladeDark);
                Put(c, m, x, y - 3, p); Put(c, m, x - 1, y - 4, p); Put(c, m, x + 1, y - 4, p); Put(c, m, x, y - 5, p);
                Put(c, m, x, y - 4, ArtNoise.Hex("#f0b040"));
            }
        }

        void Hang(Color[] c, GroundMask m, int x, int y, ArtRandom rng)
        {
            int gap = 0;
            while (gap < 200 && !m.Solid(x, y + 1 + gap)) gap++;
            if (gap < 3) return;

            int len;
            if (x % 3 == 0 && rng.Value < 0.12f && gap > 48) len = Mathf.Min(rng.Range(10, 60), gap / 2);   // a vine
            else if (rng.Value < 0.3f) len = rng.Range(1, 4);                                             // moss drip
            else return;

            for (int k = 1; k <= len; k++)
            {
                int yy = y + k;
                c[x + yy * m.W] = Vine;
                if (len > 8 && k % 7 == 3) Put(c, m, x + ((k / 7) % 2 == 0 ? 1 : -1), yy, VineLeaf);
            }
        }

        static void Put(Color[] c, GroundMask m, int x, int y, Color col)
        {
            if (!m.Solid(x, y)) c[x + y * m.W] = col;
        }

        /// <summary>
        /// A dew pool: clear water with a bright, rippling surface line and glints that drift between frames,
        /// over a dark bed with pebbles.
        /// </summary>
        public Color[] PaintHazard(int w, int h, int frame, int seed)
        {
            var c = new Color[w * h];
            Color surf = ArtNoise.Hex("#d6f4fb"), light = ArtNoise.Hex("#8fd3ea"), deep = ArtNoise.Hex("#2f6f9e"), mid = ArtNoise.Hex("#4f9ccc");
            float phase = frame * Mathf.PI * 0.5f;
            for (int x = 0; x < w; x++)
            {
                // the surface bobs a pixel up and down along a slow wave
                int top = Mathf.RoundToInt(1f + Mathf.Sin(x * 0.35f + phase));
                for (int y = 0; y < h; y++)
                {
                    int i = x + y * w;
                    if (y < top) continue;
                    float t = (float)(y - top) / Mathf.Max(1, h - top);
                    Color col = Color.Lerp(mid, deep, t);
                    col.a = 0.95f;
                    if (y == top) col = surf;
                    else if (y == top + 1) col = light;
                    else if (y == top + 3 && ArtNoise.Value(x + frame * 3, 0, 4f, seed) > 0.62f) col = Color.Lerp(col, light, 0.7f);   // glints
                    if (y >= h - 3 && ArtNoise.Value(x, y, 3f, seed + 5) > 0.6f) col = ArtNoise.Hex("#3c4a3f");                       // pebbles on the bed
                    if (x == 0 || x == w - 1) col = Color.Lerp(col, deep, 0.5f);
                    c[i] = col;
                }
            }
            return c;
        }

        // ================================================================ gates, doors, levers

        static readonly Color Bark = ArtNoise.Hex("#6b4a2b"), BarkLight = ArtNoise.Hex("#8a6238"), BarkDark = ArtNoise.Hex("#47301c");
        static readonly Color EndGrain = ArtNoise.Hex("#c29a6a"), EndRing = ArtNoise.Hex("#9b7448");

        /// <summary>Logs lashed together with vines, laid along the block's long side.</summary>
        public Color[] PaintGate(int w, int h, int seed)
        {
            var c = new Color[w * h];
            bool upright = h >= w;
            int across = upright ? w : h, along = upright ? h : w;
            int logs = Mathf.Max(1, Mathf.RoundToInt(across / 10f));
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int a = upright ? x : y, l = upright ? y : x;        // across / along the logs
                    float fa = a * logs / (float)across;
                    int log = Mathf.Min(logs - 1, (int)fa);
                    float inLog = fa - log;                              // 0..1 across this log
                    Color col = Bark;
                    if (inLog < 0.2f) col = BarkLight;
                    else if (inLog > 0.8f) col = BarkDark;
                    // bark grain running along the log, and a knot here and there
                    if (Mathf.Abs(ArtNoise.Value(a * 3f, l * 0.25f, 3f, seed + log) - 0.5f) < 0.06f) col = BarkDark;
                    if (ArtNoise.Value(a, l, 5f, seed + 31 + log) > 0.86f) col = BarkDark;
                    // cut ends of the logs
                    int end = Mathf.Min(l, along - 1 - l);
                    if (end < 3) col = (inLog > 0.3f && inLog < 0.7f && end == 1) ? EndRing : EndGrain;
                    // vine lashings a quarter of the way in from each end
                    int band = Mathf.Min(Mathf.Abs(l - along / 4), Mathf.Abs(l - along * 3 / 4));
                    if (band <= 1 && along > 20) col = (band == 0) ? Vine : VineLeaf;
                    if (inLog < 0.07f && log > 0 || a == 0 || a == across - 1 || l == 0 || l == along - 1) col = Outline;   // seams and outline
                    c[x + y * w] = col;
                }
            return c;
        }

        /// <summary>A plank door with iron bands in a mossy stone arch.</summary>
        public Color[] PaintDoor(int w, int h, int seed)
        {
            var c = new Color[w * h];
            Color stone = ArtNoise.Hex("#7d7a6c"), stoneDark = ArtNoise.Hex("#5c5a4f"), stoneLight = ArtNoise.Hex("#9a9786");
            Color plank = ArtNoise.Hex("#5a3c22"), plankLight = ArtNoise.Hex("#6e4b2c"), seam = ArtNoise.Hex("#3a2614"), iron = ArtNoise.Hex("#3d3d42"), rivet = ArtNoise.Hex("#8c8c94");
            float r = w / 2f;                       // the arch is a half circle across the top
            float cx = (w - 1) / 2f, cy = r;        // its centre, in rows from the top
            int frame = Mathf.Max(3, w / 9);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float d = y < cy ? new Vector2(x - cx, y - cy).magnitude : Mathf.Abs(x - cx);
                    if (d > r) continue;                                   // outside the arch: see-through
                    Color col;
                    if (d > r - frame)
                    {
                        // arch stones: blocks with dark joints, moss on the upper ones
                        int ring = (int)((y < cy ? Mathf.Atan2(cy - y, x - cx) * 6f : -(y - cy) / 5f) + 50);
                        col = ring % 2 == 0 ? stone : stoneLight;
                        if (d > r - 1f || d < r - frame + 1f) col = stoneDark;
                        if (y < cy && ArtNoise.Value(x, y, 3f, seed) > 0.55f) col = d > r - 2f ? MossTop : Moss;
                    }
                    else
                    {
                        // planks, banded with iron and riveted
                        int px = x - frame;
                        col = (px / 6) % 2 == 0 ? plank : plankLight;
                        if (px % 6 == 0) col = seam;
                        int b1 = (int)(h * 0.38f), b2 = (int)(h * 0.78f);
                        if (Mathf.Abs(y - b1) <= 1 || Mathf.Abs(y - b2) <= 1)
                        {
                            col = iron;
                            if ((y == b1 || y == b2) && px % 6 == 3) col = rivet;
                        }
                    }
                    if (d > r - 0.8f) col = Outline;
                    c[x + y * w] = col;
                }
            // a ring handle
            int hx = Mathf.RoundToInt(w * 0.68f), hy = (int)(h * 0.58f);
            foreach (var (dx, dy) in new[] { (0, -1), (-1, 0), (1, 0), (0, 1), (-1, 1), (1, 1) })
                if (hx + dx >= 0 && hx + dx < w && hy + dy < h) c[hx + dx + (hy + dy) * w] = ArtNoise.Hex("#b9a25a");
            return c;
        }

        /// <summary>A wooden lever with a brass knob on a mossy stone base; pulled = tipped over to the right.</summary>
        public Color[] PaintLever(bool pulled, out int w, out int h)
        {
            w = 52; h = 44;   // wide enough for the handle tipped over
            int W = w, H = h;
            var c = new Color[w * h];
            Color stone = ArtNoise.Hex("#6b5d47"), stoneLight = ArtNoise.Hex("#857559");
            Color brass = pulled ? ArtNoise.Hex("#b9a25a") : ArtNoise.Hex("#e0b040"), shine = ArtNoise.Hex("#ffe07a");

            void Put(int x, int y, Color col) { if (x >= 0 && x < W && y >= 0 && y < H) c[x + y * W] = col; }

            // handle: from the pivot on top of the base, leaning left when up, tipped right when pulled
            int pivotX = w / 2, pivotY = h - 9;
            float ang = (pulled ? 55f : -18f) * Mathf.Deg2Rad;
            const int len = 26;
            Vector2 dir = new Vector2(Mathf.Sin(ang), -Mathf.Cos(ang));
            for (float t = 0; t <= len; t += 0.5f)
            {
                int x = Mathf.RoundToInt(pivotX + dir.x * t), y = Mathf.RoundToInt(pivotY + dir.y * t);
                Put(x, y, BarkLight); Put(x + 1, y, Bark); Put(x - 1, y, BarkDark);
            }
            int kx = Mathf.RoundToInt(pivotX + dir.x * len), ky = Mathf.RoundToInt(pivotY + dir.y * len);
            for (int y = -2; y <= 2; y++)
                for (int x = -2; x <= 2; x++)
                    if (x * x + y * y <= 5) Put(kx + x, ky + y, (x < 0 && y < 0) ? shine : brass);
            Put(kx - 3, ky, Outline); Put(kx + 3, ky, Outline); Put(kx, ky - 3, Outline); Put(kx, ky + 3, Outline);

            // the base: a squat stone block with moss on top
            int bx0 = w / 2 - 11, bx1 = w / 2 + 11;
            for (int y = h - 10; y < h; y++)
                for (int x = bx0; x <= bx1; x++)
                {
                    // two rows of stones with dark joints
                    int row = (y - (h - 10)) / 5, off = row % 2 == 0 ? 0 : 4;
                    Color col = ArtNoise.Value(x, y, 4f, 77) > 0.5f ? stone : stoneLight;
                    if ((x + off - bx0) % 8 == 0 || y == h - 5) col = ArtNoise.Hex("#4a4033");
                    if (y == h - 10) col = MossTop;
                    else if (y == h - 9) col = Moss;
                    if (x == bx0 || x == bx1 || y == h - 1) col = Outline;
                    c[x + y * w] = col;
                }
            // the pivot pin
            Put(pivotX, pivotY - 1, ArtNoise.Hex("#3d3d42"));
            return c;
        }

        public Color[] PaintBreakable(int w, int h, int seed)
        {
            var c = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int top = y, edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    Color col = SoilAt(x, y, top, edge, seed);
                    // cracks so it reads as breakable
                    if (edge > 1 && top > 4 && Mathf.Abs(ArtNoise.Value(x, y, 9f, seed + 77) - 0.5f) < 0.035f) col = Crack;
                    c[x + y * w] = col;
                }
            return c;
        }

        // ================================================================ background

        static Sprite sky, sun, farHills, midHills, stalks, stalkBase, shafts, white;
        const float ViewW = 34f, ViewH = 20f;   // a generous camera view (bosses zoom out)

        public void BuildBackground(Transform parent, Rect room)
        {
            MakeTiles();
            Vector2 center = room.center;

            var s = Layer(parent, "Sky", sky, -100, center, center, Vector2.one);
            s.GetComponent<ParallaxLayer>().stretchToView = true;
            Layer(parent, "Sun", sun, -99, center + new Vector2(5.5f, 3f), center, new Vector2(0.97f, 0.97f));

            Tiled(parent, "Far Hills", farHills, -98, center + new Vector2(0f, -0.5f), center, new Vector2(0.88f, 0.9f), room, ArtNoise.Hex("#9fcdb8"));
            Tiled(parent, "Near Hills", midHills, -97, center + new Vector2(0f, -2.5f), center, new Vector2(0.78f, 0.82f), room, ArtNoise.Hex("#86bba0"));
            var st = Tiled(parent, "Grass Stalks", stalks, -96, center + new Vector2(0f, -ViewH * 0.5f), center, new Vector2(0.6f, 0.65f), room, null, bottomAnchored: true);
            // the stalks carry on straight down below the strip, however tall the room is
            var down = new GameObject("Stalk Bases");
            down.transform.SetParent(st.transform, false);
            var dsr = down.AddComponent<SpriteRenderer>();
            dsr.sprite = stalkBase;
            dsr.sortingOrder = -96;
            dsr.drawMode = SpriteDrawMode.Tiled;
            float depth = ViewH + room.height + 4f;
            dsr.size = new Vector2(st.GetComponent<SpriteRenderer>().size.x, depth);
            down.transform.localPosition = new Vector3(0f, -depth * 0.5f, 0f);
            Tiled(parent, "Light", shafts, -95, center + new Vector2(0f, ViewH * 0.5f), center, new Vector2(0.95f, 1f), room, null);
        }

        static GameObject Layer(Transform parent, string name, Sprite sprite, int order, Vector2 anchor, Vector2 center, Vector2 factor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            var p = go.AddComponent<ParallaxLayer>();
            p.anchor = anchor; p.roomCenter = center; p.factor = factor;
            go.transform.position = anchor;
            return go;
        }

        /// <summary>A tiling strip wide enough for the room's parallax travel, with a plain fill below it if needed.</summary>
        static GameObject Tiled(Transform parent, string name, Sprite sprite, int order, Vector2 anchor, Vector2 center, Vector2 factor,
                          Rect room, Color? fillBelow, bool bottomAnchored = false)
        {
            var go = Layer(parent, name, sprite, order, anchor, center, factor);
            var sr = go.GetComponent<SpriteRenderer>();
            float width = ViewW + room.width * (1f - factor.x) + 4f;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(width, sprite.bounds.size.y);

            if (fillBelow.HasValue)
            {
                var fill = new GameObject("Fill");
                fill.transform.SetParent(go.transform, false);
                var fsr = fill.AddComponent<SpriteRenderer>();
                fsr.sprite = white;
                fsr.color = fillBelow.Value;
                fsr.sortingOrder = order;
                float depth = ViewH + room.height + 4f;
                // the strip's sprite is centred on the layer (pivot 0.5, 0.5 for strips, bottom for stalks)
                float bottomOfStrip = bottomAnchored ? 0f : -sprite.bounds.size.y * 0.5f;
                fill.transform.localPosition = new Vector3(0f, bottomOfStrip - depth * 0.5f + 1f / ZoneArt.PPU, 0f);
                fill.transform.localScale = new Vector3(width, depth, 1f);
            }
            return go;
        }

        // ---------------------------------------------------------------- the shared tiles

        static void MakeTiles()
        {
            if (sky != null) return;

            // sky: a smooth vertical gradient, stretched over the view
            {
                int h = 64;
                var px = new Color[h];
                for (int y = 0; y < h; y++) px[y] = Color.Lerp(ArtNoise.Hex("#a9dcd9"), ArtNoise.Hex("#f6e7bd"), y / (h - 1f));
                sky = Keep(ZoneArt.MakeTexture(1, h, px, smooth: true), new Vector2(0.5f, 0.5f), 1f);
            }
            // sun: a soft round glow
            {
                int n = 64;
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f);
                        float a = Mathf.Clamp01(1f - d); a *= a;
                        px[x + y * n] = new Color(1f, 0.97f, 0.85f, a * 0.9f);
                    }
                sun = Keep(ZoneArt.MakeTexture(n, n, px, smooth: true), new Vector2(0.5f, 0.5f), n / 14f);
            }
            farHills = Keep(Hills(512, 160, 56, 14f, 1, ArtNoise.Hex("#9fcdb8")), new Vector2(0.5f, 0.5f), ZoneArt.PPU, tiled: true);
            midHills = Keep(Hills(512, 128, 40, 10f, 2, ArtNoise.Hex("#86bba0")), new Vector2(0.5f, 0.5f), ZoneArt.PPU, tiled: true);
            var stalkTex = Stalks(448, 512, out var bottomRow);
            stalks = Keep(stalkTex, new Vector2(0.5f, 0f), ZoneArt.PPU, tiled: true);
            {
                // the strip's bottom row repeated: tiles straight down under the strip
                var px = new Color[448 * 32];
                for (int y = 0; y < 32; y++) System.Array.Copy(bottomRow, 0, px, y * 448, 448);
                stalkBase = Keep(ZoneArt.MakeTexture(448, 32, px), new Vector2(0.5f, 0.5f), ZoneArt.PPU, tiled: true);
            }
            shafts = Keep(Shafts(256, 384), new Vector2(0.5f, 1f), ZoneArt.PPU, tiled: true);
            {
                var px = new Color[16];
                for (int i = 0; i < 16; i++) px[i] = Color.white;
                white = Keep(ZoneArt.MakeTexture(4, 4, px), new Vector2(0.5f, 0.5f), 4f);
            }
        }

        static Sprite Keep(Texture2D tex, Vector2 pivot, float ppu, bool tiled = false)
        {
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;   // shared by every room in the zone
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu, 0,
                                  tiled ? SpriteMeshType.FullRect : SpriteMeshType.Tight);
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return s;
        }

        /// <summary>A strip of rolling hills that tiles left to right; solid colour below the crest.</summary>
        static Texture2D Hills(int w, int h, int crest, float amp, int seed, Color color)
        {
            var px = new Color[w * h];
            float tau = Mathf.PI * 2f / w;
            float p1 = seed * 1.7f, p2 = seed * 4.1f;
            for (int x = 0; x < w; x++)
            {
                // whole numbers of waves across the tile, so it repeats without a seam
                float y = crest + amp * Mathf.Sin(x * tau * 2f + p1) + amp * 0.5f * Mathf.Sin(x * tau * 5f + p2) + amp * 0.2f * Mathf.Sin(x * tau * 11f);
                int top = Mathf.RoundToInt(y);
                for (int yy = Mathf.Max(0, top); yy < h; yy++) px[x + yy * w] = color;
            }
            return ZoneArt.MakeTexture(w, h, px);
        }

        /// <summary>Giant grass stalks with a leaf each, rising from the bottom of the tile.</summary>
        static Texture2D Stalks(int w, int h, out Color[] bottomRow)
        {
            var px = new Color[w * h];
            var col = ArtNoise.Hex("#6fa58c", 0.85f);
            var rng = new ArtRandom(31);
            for (int k = 0; k < 5; k++)
            {
                float x0 = (k + rng.Range(0.1f, 0.9f)) * w / 5f;
                int wd = rng.Range(5, 10), top = rng.Range(h / 10, h / 2);
                float lean = rng.Range(-0.12f, 0.12f);
                // sideways offset: none at the bottom (so the stalk carries on straight down), most at the top
                System.Func<int, float> off = yy => lean * (h - yy) * (h - yy) / (float)(h - top) * 0.6f;
                for (int y = top; y < h; y++)
                {
                    int x = Mathf.RoundToInt(x0 + off(y));
                    // the stalk narrows to a point over its top few units
                    int taper = Mathf.Min(wd, 1 + (y - top) / 6);
                    int inset = (wd - taper) / 2;
                    for (int dx = inset; dx < inset + taper; dx++) px[Wrap(x + dx, w) + y * w] = col;
                }
                // a long blade leaf peeling off to one side
                int side = k % 2 == 0 ? 1 : -1;
                int ly = top + rng.Range(20, 60);
                // a broad blade: rises out of the stalk, arcs over and droops at the tip
                int len = rng.Range(60, 100);
                for (int i = 0; i < len; i++)
                {
                    float t = (float)i / len;
                    int x = Mathf.RoundToInt(x0 + off(ly) + (side > 0 ? wd : 0) + side * i * 0.8f);
                    int yy = Mathf.RoundToInt(ly - 26f * Mathf.Sin(t * Mathf.PI * 0.8f) + t * t * 30f);
                    int thick = Mathf.Max(1, Mathf.RoundToInt(7f * Mathf.Sin(Mathf.Min(1f, t * 1.3f + 0.15f) * Mathf.PI)));
                    for (int j = 0; j < thick; j++)
                    {
                        int y2 = yy + j;
                        if (y2 >= 0 && y2 < h) px[Wrap(x, w) + y2 * w] = col;
                    }
                }
            }
            bottomRow = new Color[w];
            System.Array.Copy(px, (h - 1) * w, bottomRow, 0, w);
            return ZoneArt.MakeTexture(w, h, px);
        }

        /// <summary>Soft diagonal light shafts that fade out towards the bottom.</summary>
        static Texture2D Shafts(int w, int h)
        {
            var px = new Color[w * h];
            float tau = Mathf.PI * 2f / w;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float band = Mathf.Sin((x + y * 0.55f) * tau * 2f) + 0.4f * Mathf.Sin((x + y * 0.55f) * tau * 3f + 1f);
                    float t = (float)y / h;
                    float a = band > 1.05f ? 0.22f * (1f - t) * Mathf.Clamp01(t / 0.2f) : 0f;   // fades in at the top, out at the bottom
                    px[x + y * w] = new Color(1f, 0.98f, 0.9f, a);
                }
            return ZoneArt.MakeTexture(w, h, px);
        }

        static int Wrap(int x, int w) => ((x % w) + w) % w;
    }
}
