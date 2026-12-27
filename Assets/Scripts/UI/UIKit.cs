using UnityEngine;
using UnityEngine.UI;

namespace Shiftshape
{
    /// <summary>
    /// Small helpers for building screen UI from code (GameHUD, PauseMenu): canvases, images, text,
    /// and simple shapes (heart, circle, ring) drawn into textures so the UI works before there is any art.
    /// Every place that uses a generated shape also has a Sprite field in the Inspector to replace it with art.
    /// </summary>
    public static class UIKit
    {
        public static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

        static Font font;
        static Sprite heart, heartOutline, circle, ring, square, diamond;

        /// <summary>
        /// The game's font: Jersey 10, a pixel font (Resources/Fonts, SIL Open Font Licence in Jersey10-OFL.txt).
        /// Falls back to Unity's built-in font if the file is missing. Every text made with AddText uses it.
        /// </summary>
        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.Load<Font>("Fonts/Jersey10-Regular");
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>
        /// Jersey 10's letters are smaller than the built-in font's at the same size, so sizes given to AddText are
        /// scaled by this to keep text as tall as it was laid out.
        /// </summary>
        public const float FontScale = 1.3f;

        /// <summary>A screen-space canvas that scales with the screen (designed at 1920x1080).</summary>
        public static Canvas CreateCanvas(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        /// <summary>An empty RectTransform anchored at `anchor` (0..1 on each axis), with its pivot there too.</summary>
        public static RectTransform Node(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Stretches to fill its parent.</summary>
        public static RectTransform Stretch(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image AddImage(RectTransform rt, Sprite sprite, Color color)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Image AddImage(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Sprite sprite, Color color) =>
            AddImage(Node(parent, name, anchor, position, size), sprite, color);

        public static Text AddText(RectTransform rt, string text, int size, TextAnchor alignment, Color color, bool shadow = true)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = Mathf.RoundToInt(size * FontScale);
            t.alignment = alignment;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            if (shadow)
            {
                var s = rt.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.8f);
                s.effectDistance = new Vector2(2f, -2f);
            }
            return t;
        }

        public static Text AddText(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
                                string text, int fontSize, TextAnchor alignment, Color color, bool shadow = true) =>
            AddText(Node(parent, name, anchor, position, size), text, fontSize, alignment, color, shadow);

        // ------------------------------------------------------------ generated shapes

        public static Sprite Heart => heart != null ? heart : heart = Shape("Heart", 64, (x, y) => InHeart(x, y, 1f));
        public static Sprite HeartOutline => heartOutline != null ? heartOutline : heartOutline =
            Shape("Heart Outline", 64, (x, y) => InHeart(x, y, 1f) && !InHeart(x, y, 0.72f));
        public static Sprite Circle => circle != null ? circle : circle = Shape("Circle", 64, (x, y) => x * x + y * y <= 1f);
        public static Sprite Ring => ring != null ? ring : ring = Shape("Ring", 64, (x, y) =>
        {
            float d = x * x + y * y;
            return d <= 1f && d >= 0.78f * 0.78f;
        });
        /// <summary>A diamond, for Shards (money).</summary>
        public static Sprite Diamond => diamond != null ? diamond : diamond = Shape("Diamond", 64, (x, y) => Mathf.Abs(x) * 1.35f + Mathf.Abs(y) <= 1f);
        /// <summary>A plain white square, for bars and panels.</summary>
        public static Sprite Square => square != null ? square : square = Shape("Square", 8, (x, y) => true);

        /// <summary>Classic heart curve, scaled so it fills the -1..1 box. `size` &lt; 1 gives a smaller heart in the middle.</summary>
        static bool InHeart(float x, float y, float size)
        {
            x = x * 1.18f / size;
            y = (y + 0.08f) * 1.18f / size + 0.12f;
            float a = x * x + y * y - 1f;
            return a * a * a - x * x * y * y * y <= 0f;
        }

        /// <summary>White shape with soft edges (4x4 samples per pixel). Coordinates are -1..1, y up.</summary>
        static Sprite Shape(string name, int size, System.Func<float, float, bool> inside)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            const int ss = 4;
            var pixels = new Color32[size * size];
            for (int py = 0; py < size; py++)
            for (int px = 0; px < size; px++)
            {
                int hits = 0;
                for (int sy = 0; sy < ss; sy++)
                for (int sx = 0; sx < ss; sx++)
                {
                    float x = ((px + (sx + 0.5f) / ss) / size) * 2f - 1f;
                    float y = ((py + (sy + 0.5f) / ss) / size) * 2f - 1f;
                    if (inside(x, y)) hits++;
                }
                pixels[py * size + px] = new Color32(255, 255, 255, (byte)(255 * hits / (ss * ss)));
            }
            tex.SetPixels32(pixels);
            tex.Apply();

            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            return sprite;
        }
    }
}
