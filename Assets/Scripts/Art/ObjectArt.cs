using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Pixel art for the world's objects (hearts, essence vessels, benches, map sellers, map pieces), the same in every
    /// zone. An object calls <see cref="Dress"/> when it starts: its flat sprite is hidden and the art is shown in an
    /// unscaled child, sized from the flat sprite's box (bottom-aligned for things that stand on the floor). Nothing to
    /// set up and nothing saved in the scenes. The art is drawn once and shared.
    /// </summary>
    public static class ObjectArt
    {
        public enum Kind { Heart, EssenceVessel, Bench, MapSeller, MapPiece }

        const int PPU = ZoneArt.PPU;
        static readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();

        /// <summary>
        /// Hides the flat sprite and shows the art in its place. Returns the art's renderer (scripts that fade or hide
        /// their sprite use this one), or the flat sprite if there is nothing to draw.
        /// </summary>
        public static SpriteRenderer Dress(SpriteRenderer flat, Kind kind)
        {
            if (flat == null || !flat.enabled) return flat;
            Bounds b = flat.bounds;
            int boxW = Mathf.Max(4, Mathf.RoundToInt(b.size.x * PPU)), boxH = Mathf.Max(4, Mathf.RoundToInt(b.size.y * PPU));
            bool standing = kind == Kind.Bench || kind == Kind.MapSeller;

            string key = kind + ":" + boxW + "x" + boxH;
            if (!cache.TryGetValue(key, out var frames))
            {
                int count = FrameCount(kind);
                frames = new Sprite[count];
                for (int f = 0; f < count; f++)
                {
                    var px = Paint(kind, boxW, boxH, f, out int w, out int h);
                    var tex = ZoneArt.MakeTexture(w, h, px);
                    tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    frames[f] = Sprite.Create(tex, new Rect(0, 0, w, h), standing ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f), PPU);
                    frames[f].hideFlags = HideFlags.DontUnloadUnusedAsset;
                }
                cache[key] = frames;
            }

            var go = new GameObject("Art");
            go.layer = flat.gameObject.layer;
            go.transform.SetParent(flat.transform, true);
            go.transform.position = standing ? new Vector3(b.center.x, b.min.y, flat.transform.position.z)
                                             : new Vector3(b.center.x, b.center.y, flat.transform.position.z);
            go.transform.rotation = Quaternion.identity;
            Vector3 ls = flat.transform.lossyScale;
            go.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(ls.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(ls.y)), 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            sr.sortingLayerID = flat.sortingLayerID;
            sr.sortingOrder = flat.sortingOrder;
            sr.sharedMaterial = flat.sharedMaterial;
            flat.enabled = false;

            if (frames.Length > 1)
            {
                var order = FrameOrder(kind, frames);
                go.AddComponent<SpriteFlipbook>().Play(order, FrameRate(kind));
            }
            return sr;
        }

        static int FrameCount(Kind kind) => kind == Kind.EssenceVessel ? 4 : kind == Kind.MapSeller ? 3 : 1;
        static float FrameRate(Kind kind) => kind == Kind.EssenceVessel ? 6f : 2.5f;

        /// <summary>The map seller breathes and now and then blinks.</summary>
        static Sprite[] FrameOrder(Kind kind, Sprite[] f)
        {
            if (kind == Kind.MapSeller) return new[] { f[0], f[1], f[0], f[1], f[0], f[1], f[0], f[2] };
            return f;
        }

        /// <summary>Paints one frame (y = 0 at the top). w, h: the canvas, which may be larger than the box (glow).</summary>
        public static Color[] Paint(Kind kind, int boxW, int boxH, int frame, out int w, out int h)
        {
            switch (kind)
            {
                case Kind.Heart: return Heart(boxW, out w, out h);
                case Kind.EssenceVessel: return Vessel(boxW, frame, out w, out h);
                case Kind.Bench: return Bench(boxW, out w, out h);
                case Kind.MapSeller: return Seller(frame, out w, out h);
                default: return Scroll(out w, out h);
            }
        }

        static Color Hex(string s) => ArtNoise.Hex(s);

        /// <summary>Soft round glow behind a canvas's empty pixels.</summary>
        static void Glow(Color[] c, int w, int h, float cx, float cy, float r, Color col, float strength)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = x + y * w;
                    if (c[i].a > 0f) continue;
                    float d = new Vector2(x + 0.5f - cx, y + 0.5f - cy).magnitude / r;
                    if (d >= 1f) continue;
                    c[i] = new Color(col.r, col.g, col.b, (1f - d) * (1f - d) * strength);
                }
        }

        /// <summary>Draws a dark outline around everything solid (alpha 1) on the canvas.</summary>
        static void Outline(Color[] c, int w, int h, Color line)
        {
            var solid = new bool[w * h];
            for (int i = 0; i < c.Length; i++) solid[i] = c[i].a >= 0.99f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = x + y * w;
                    if (solid[i]) continue;
                    bool near = (x > 0 && solid[i - 1]) || (x < w - 1 && solid[i + 1]) || (y > 0 && solid[i - w]) || (y < h - 1 && solid[i + w]);
                    if (near) c[i] = line;
                }
        }

        // ================================================================ heart

        static Color[] Heart(int box, out int w, out int h)
        {
            int n = Mathf.Max(15, box), pad = 9;
            w = h = n + pad * 2;
            var c = new Color[w * h];
            Color red = Hex("#e0354f"), dark = Hex("#a51d3a"), deep = Hex("#74122b"), light = Hex("#ff7f93"), glint = Hex("#ffe3e8");
            float cx = w / 2f, cy = h / 2f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // the classic heart curve, (u² + v² - 1)³ - u²v³ <= 0
                    float u = (x + 0.5f - cx) / (n * 0.5f) * 1.25f, v = -(y + 0.5f - cy) / (n * 0.5f) * 1.25f + 0.15f;
                    float a = u * u + v * v - 1f;
                    if (a * a * a - u * u * v * v * v > 0f) continue;
                    Color col = red;
                    float shade = u * 0.6f - v * 0.8f;          // light from the top left
                    if (shade > 0.55f) col = deep;
                    else if (shade > 0.15f) col = dark;
                    else if (shade < -0.75f) col = light;
                    c[x + y * w] = col;
                }
            // a glint on the left lobe
            int gx = Mathf.RoundToInt(cx - n * 0.27f), gy = Mathf.RoundToInt(cy - n * 0.22f);
            c[gx + gy * w] = glint; c[gx + 1 + gy * w] = glint; c[gx + (gy + 1) * w] = glint;
            Outline(c, w, h, Hex("#3a0a18"));
            Glow(c, w, h, cx, cy, n * 0.5f + pad, Hex("#ff6f8a"), 0.5f);
            return c;
        }

        // ================================================================ essence vessel

        static Color[] Vessel(int box, int frame, out int w, out int h)
        {
            int n = Mathf.Max(15, box), pad = 9;
            w = n + pad * 2; h = n + 6 + pad * 2;
            var c = new Color[w * h];
            Color glass = new Color(0.78f, 0.93f, 1f, 0.35f), shine = new Color(1f, 1f, 1f, 0.85f);
            Color liquid = Hex("#4fd8c0"), liquidDark = Hex("#25a08f"), liquidLight = Hex("#b9fff0");
            Color cork = Hex("#9c6c43"), corkDark = Hex("#6b4529"), line = Hex("#183a42");
            float r = n * 0.5f - 0.5f;
            float cx = w / 2f, cy = pad + 6 + r + 0.5f;            // the round body, under a neck
            float level = cy - r * 0.15f;                          // liquid surface (fills ~60%)
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    bool body = dx * dx + dy * dy <= r * r;
                    bool neck = Mathf.Abs(dx) <= 2.5f && y >= pad + 2 && y < cy - r + 2;
                    if (!body && !neck) continue;
                    Color col = glass;
                    float surface = level + Mathf.Sin(x * 0.7f + frame * Mathf.PI * 0.5f) * 0.9f;
                    if (body && y + 0.5f > surface)
                    {
                        col = dx > r * 0.35f ? liquidDark : liquid;
                        if (y + 0.5f - surface < 1.2f) col = liquidLight;   // the bright surface line
                    }
                    if (neck && y < pad + 5) col = y == pad + 2 ? cork : corkDark;   // cork
                    c[x + y * w] = col;
                }
            // a highlight streak on the glass, and bubbles rising through the liquid
            for (int k = 0; k < 4; k++)
            {
                int sx = Mathf.RoundToInt(cx - r * 0.55f), sy = Mathf.RoundToInt(cy - r * 0.45f) + k;
                if (sx >= 0 && sy < h) c[sx + sy * w] = shine;
            }
            for (int k = 0; k < 2; k++)
            {
                int bx = Mathf.RoundToInt(cx + (k == 0 ? -2 : 3));
                int by = Mathf.RoundToInt(cy + r * 0.7f - ((frame * 2 + k * 5) % 7));
                if (by > level + 1 && by < h) c[bx + by * w] = liquidLight;
            }
            // outline the vessel (glass and cork count as solid for this)
            var solid = new bool[w * h];
            for (int i = 0; i < c.Length; i++) solid[i] = c[i].a > 0f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = x + y * w;
                    if (solid[i]) continue;
                    if ((x > 0 && solid[i - 1]) || (x < w - 1 && solid[i + 1]) || (y > 0 && solid[i - w]) || (y < h - 1 && solid[i + w])) c[i] = line;
                }
            Glow(c, w, h, cx, cy, r + pad, Hex("#5ff0d4"), 0.45f);
            return c;
        }

        // ================================================================ bench

        static Color[] Bench(int box, out int w, out int h)
        {
            w = Mathf.Max(40, box); h = 30;
            return BenchPixels(w, h);
        }

        static Color[] BenchPixels(int w, int h)
        {
            var c = new Color[w * h];
            Color wood = Hex("#8a5a35"), dark = Hex("#5c3a22"), light = Hex("#b07a4a"), line = Hex("#2a1a10");
            Color stone = Hex("#8f8a9a"), stoneDark = Hex("#5f5a6c");
            void Rect(int x0, int y0, int x1, int y1, Color col)
            {
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y1); y++)
                    for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x1); x++) c[x + y * w] = col;
            }
            void Plank(int x0, int y0, int x1, int y1)
            {
                Rect(x0, y0, x1, y1, wood);
                Rect(x0, y0, x1, y0 + 1, light);
                Rect(x0, y1 - 1, x1, y1, dark);
                for (int x = x0 + 3; x < x1 - 2; x += 7) c[x + (y0 + (y1 - y0) / 2) * w] = dark;   // grain
            }
            // stone feet, carved posts, a backrest of two rails and a thick seat
            Rect(2, h - 4, 9, h, stone); Rect(w - 9, h - 4, w - 2, h, stone);
            Rect(2, h - 1, 9, h, stoneDark); Rect(w - 9, h - 1, w - 2, h, stoneDark);
            Rect(4, 2, 7, h - 4, dark); Rect(4, 2, 5, h - 4, light);
            Rect(w - 7, 2, w - 4, h - 4, dark); Rect(w - 7, 2, w - 6, h - 4, light);
            Plank(2, 4, w - 2, 8);
            Plank(2, 10, w - 2, 13);
            Plank(0, 16, w, 21);
            Rect(2, 21, w - 2, 22, line);
            // round post caps
            Rect(3, 0, 8, 2, light); Rect(w - 8, 0, w - 3, 2, light);
            // a little rune carved in the middle of the backrest: the rest spot
            int mx = w / 2;
            Color rune = Hex("#ffd27a");
            foreach (var (dx, dy) in new[] { (0, 5), (0, 6), (-1, 6), (1, 6), (0, 7) }) c[mx + dx + dy * w] = rune;
            Outline(c, w, h, line);
            return c;
        }

        // ================================================================ map seller

        static Color[] Seller(int frame, out int w, out int h)
        {
            w = 34; h = 48;
            int W = w, H = h;
            var c = new Color[w * h];
            int bob = frame == 1 ? 1 : 0;   // breathing: everything but the feet sinks a pixel
            bool blink = frame == 2;
            Color cloak = Hex("#6a5a96"), cloakDark = Hex("#4a3d70"), cloakLight = Hex("#8c7cba"), line = Hex("#1e1830");
            Color face = Hex("#120e1c"), eye = Hex("#ffd86b"), paper = Hex("#e9d8a6"), paperDark = Hex("#c9b27a"), ink = Hex("#7a5a3a");
            Color strap = Hex("#5a3a22"), hand = Hex("#c9b8e8");
            void Set(int x, int y, Color col) { if (x >= 0 && x < W && y >= 0 && y < H) c[x + y * W] = col; }
            void Disc(float cx, float cy, float r, Color col)
            {
                for (int y = (int)(cy - r - 1); y <= cy + r + 1; y++)
                    for (int x = (int)(cx - r - 1); x <= cx + r + 1; x++)
                        if (new Vector2(x + 0.5f - cx, y + 0.5f - cy).sqrMagnitude <= r * r) Set(x, y, col);
            }

            // rolled maps in a pack on the back (left: the seller faces right)
            for (int k = 0; k < 3; k++)
            {
                int x0 = 3 + k * 3, top = 4 + k * 3 + bob, len = 18 - k * 2;
                for (int y = top; y < top + len; y++)
                    for (int x = x0; x < x0 + 3; x++) Set(x, y, x == x0 ? paper : paperDark);
                Set(x0 + 1, top, Hex("#fff3cf"));
                Set(x0, top + len / 2, Hex("#c0392b")); Set(x0 + 1, top + len / 2, Hex("#c0392b")); Set(x0 + 2, top + len / 2, Hex("#c0392b"));
            }
            for (int y = 18 + bob; y < 31 + bob; y++)
                for (int x = 2; x < 12; x++) Set(x, y, y == 18 + bob ? Hex("#8a5a35") : strap);

            // the cloak: widening down to a ragged hem
            int cx = 18;
            for (int y = 15 + bob; y < 44; y++)
            {
                float t = (y - 15f) / 29f;
                int half = Mathf.RoundToInt(7 + t * 5);
                for (int x = cx - half; x <= cx + half; x++)
                {
                    if (y >= 42 && ((x + 1) % 4 == 0)) continue;   // ragged hem
                    Color col = x < cx - half + 3 ? cloakLight : x > cx + half - 3 ? cloakDark : cloak;
                    if ((x - cx) % 6 == 0 && y > 24) col = cloakDark;   // folds
                    Set(x, y, col);
                }
            }
            // the hood, with a pointed tip falling back
            Disc(cx + 1, 14 + bob, 9f, cloak);
            Disc(cx - 1, 12 + bob, 6f, cloakLight);
            Disc(cx + 1, 14 + bob, 9f - 0.01f, cloak);
            for (int k = 0; k < 6; k++) { Set(cx - 8 - k, 9 + k / 2 + bob, cloak); Set(cx - 8 - k, 10 + k / 2 + bob, cloakDark); }
            // the dark face inside the hood, and two glowing eyes
            Disc(cx + 4, 15 + bob, 5f, face);
            if (blink) { Set(cx + 3, 15 + bob, Hex("#7a6a40")); Set(cx + 6, 15 + bob, Hex("#7a6a40")); }
            else
            {
                Set(cx + 3, 14 + bob, eye); Set(cx + 3, 15 + bob, eye);
                Set(cx + 6, 14 + bob, eye); Set(cx + 6, 15 + bob, eye);
            }
            // an open map held out in front
            for (int y = 27 + bob; y < 35 + bob; y++)
                for (int x = cx + 2; x < cx + 13; x++)
                {
                    Color col = (x - cx) % 5 == 0 ? paperDark : paper;
                    Set(x, y, col);
                }
            Set(cx + 4, 30 + bob, ink); Set(cx + 5, 31 + bob, ink); Set(cx + 7, 31 + bob, ink); Set(cx + 8, 30 + bob, ink);
            Set(cx + 10, 31 + bob, Hex("#c0392b")); Set(cx + 11, 32 + bob, Hex("#c0392b"));
            Set(cx + 11, 30 + bob, Hex("#c0392b")); Set(cx + 10, 32 + bob, Hex("#c0392b"));
            Disc(cx + 2.5f, 31.5f + bob, 1.6f, hand); Disc(cx + 12.5f, 31.5f + bob, 1.6f, hand);
            // feet
            for (int x = cx - 5; x < cx - 1; x++) { Set(x, 44, cloakDark); Set(x, 45, cloakDark); }
            for (int x = cx + 2; x < cx + 6; x++) { Set(x, 44, cloakDark); Set(x, 45, cloakDark); }

            Outline(c, w, h, line);
            return c;
        }

        // ================================================================ map piece

        static Color[] Scroll(out int w, out int h)
        {
            int sw = 24, sh = 14, pad = 7;
            w = sw + pad * 2; h = sh + pad * 2;
            var c = new Color[w * h];
            Color paper = Hex("#e9d8a6"), paperDark = Hex("#c9b27a"), paperLight = Hex("#fff3cf"), ink = Hex("#7a5a3a");
            Color ribbon = Hex("#c0392b"), ribbonDark = Hex("#82241b"), line = Hex("#4a3520");
            int x0 = pad, y0 = pad;
            for (int y = 0; y < sh; y++)
                for (int x = 0; x < sw; x++)
                {
                    bool end = x < 4 || x >= sw - 4;
                    if (end && (y == 0 || y == sh - 1) && (x == 0 || x == sw - 1)) continue;   // rounded rolls
                    Color col = paper;
                    if (end) col = (x == 1 || x == sw - 3) ? paperLight : (x == 3 || x == sw - 1) ? paperDark : paper;
                    else if (y == 1) col = paperLight;
                    else if (y >= sh - 2) col = paperDark;
                    c[x0 + x + (y0 + y) * w] = col;
                }
            // a dotted path and a red cross on the open middle
            foreach (var (x, y) in new[] { (6, 9), (8, 8), (10, 9), (12, 7), (14, 6) }) c[x0 + x + (y0 + y) * w] = ink;
            foreach (var (x, y) in new[] { (17, 4), (19, 4), (18, 5), (17, 6), (19, 6) }) c[x0 + x + (y0 + y) * w] = ribbon;
            // a ribbon tied round it
            for (int y = 0; y < sh; y++) { c[x0 + 11 + (y0 + y) * w] = ribbon; c[x0 + 12 + (y0 + y) * w] = ribbonDark; }
            c[x0 + 10 + (y0 + sh) * w] = ribbon; c[x0 + 13 + (y0 + sh) * w] = ribbonDark;
            Outline(c, w, h, line);
            Glow(c, w, h, w / 2f, h / 2f, sw * 0.5f + pad, Hex("#ffd27a"), 0.4f);
            return c;
        }
    }
}
