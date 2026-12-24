using UnityEngine;

namespace Shiftshape
{
    /// <summary>Building blocks for zone backgrounds: parallax layers, tiling strips and shared sprites.</summary>
    public static class ArtLayers
    {
        /// <summary>The widest screen the layers are sized for (21:9 and a bit).</summary>
        public const float MaxAspect = 2.4f;

        /// <summary>A generous camera view for the room being dressed, used to size the layers (set by ZoneArt).</summary>
        public static float ViewW { get; private set; } = 34f;
        public static float ViewH { get; private set; } = 20f;
        /// <summary>Half the camera's view height in the room being dressed (its orthographic size).</summary>
        public static float HalfH { get; private set; } = 5f;

        public static void SetView(float halfHeight)
        {
            HalfH = halfHeight;
            ViewH = Mathf.Max(20f, halfHeight * 2f + 4f);
            ViewW = Mathf.Max(34f, halfHeight * 2f * MaxAspect + 4f);
        }

        static Sprite white;

        /// <summary>A plain white 1x1-unit square, tinted for fills.</summary>
        public static Sprite White
        {
            get
            {
                if (white != null) return white;
                var px = new Color[16];
                for (int i = 0; i < 16; i++) px[i] = Color.white;
                return white = Keep(ZoneArt.MakeTexture(4, 4, px), new Vector2(0.5f, 0.5f), 4f);
            }
        }

        public static GameObject Layer(Transform parent, string name, Sprite sprite, int order, Vector2 anchor, Vector2 center, Vector2 factor)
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

        /// <summary>
        /// A strip that tiles left to right, wide enough for the room's parallax travel, with an optional plain fill
        /// below it (hills) or above it (a cave ceiling). tileDown: the strip also repeats downwards to cover the view.
        /// </summary>
        public static GameObject Tiled(Transform parent, string name, Sprite sprite, int order, Vector2 anchor, Vector2 center, Vector2 factor,
                                       Rect room, Color? fillBelow, bool bottomAnchored = false, Color? fillAbove = null, bool tileDown = false)
        {
            var go = Layer(parent, name, sprite, order, anchor, center, factor);
            var sr = go.GetComponent<SpriteRenderer>();
            float width = ViewW + room.width * (1f - factor.x) + 4f;
            sr.drawMode = SpriteDrawMode.Tiled;
            float height = tileDown ? Mathf.Ceil((ViewH + room.height * (1f - factor.y) + 4f) / sprite.bounds.size.y) * sprite.bounds.size.y
                                    : sprite.bounds.size.y;
            sr.size = new Vector2(width, height);

            float depth = ViewH + room.height + 4f;
            float pivotY = sprite.pivot.y / sprite.rect.height;
            float bottom = -height * pivotY, top = height * (1f - pivotY);
            if (fillBelow.HasValue) Fill(go.transform, order, fillBelow.Value, width, bottom - depth * 0.5f + 1f / ZoneArt.PPU, depth);
            if (fillAbove.HasValue) Fill(go.transform, order, fillAbove.Value, width, top + depth * 0.5f - 1f / ZoneArt.PPU, depth);
            return go;
        }

        static void Fill(Transform parent, int order, Color color, float width, float y, float depth)
        {
            var fill = new GameObject("Fill");
            fill.transform.SetParent(parent, false);
            var fsr = fill.AddComponent<SpriteRenderer>();
            fsr.sprite = White;
            fsr.color = color;
            fsr.sortingOrder = order;
            fill.transform.localPosition = new Vector3(0f, y, 0f);
            fill.transform.localScale = new Vector3(width, depth, 1f);
        }

        /// <summary>A sprite for a texture that every room of a zone shares (kept for the whole game).</summary>
        public static Sprite Keep(Texture2D tex, Vector2 pivot, float ppu, bool tiled = false)
        {
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu, 0,
                                  tiled ? SpriteMeshType.FullRect : SpriteMeshType.Tight);
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return s;
        }

        /// <summary>A soft round glow (for suns and crystal light), bright in the middle.</summary>
        public static Texture2D Glow(int n, Color color)
        {
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f);
                    float a = Mathf.Clamp01(1f - d); a *= a;
                    px[x + y * n] = new Color(color.r, color.g, color.b, a * color.a);
                }
            return ZoneArt.MakeTexture(n, n, px, smooth: true);
        }
    }
}
