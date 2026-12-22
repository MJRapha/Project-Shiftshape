using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Implemented by enemy and boss scripts that have pixel art: which art set they use and which clip to play now.
    /// </summary>
    public interface IEnemyArt
    {
        /// <summary>Folder (and file prefix) under Resources/Characters/Enemies, e.g. "slug".</summary>
        string ArtSet { get; }
        /// <summary>The clip for the current state, e.g. "walk". A missing clip falls back to "idle".</summary>
        string ArtClip { get; }
    }

    /// <summary>
    /// Plays an enemy's pixel-art frames on a child "Art" renderer, in place of its placeholder shape.
    /// Frames: Assets/Resources/Characters/Enemies/[set]/[set]_[clip]_[n].png (32 px = 1 unit, centred on the enemy),
    /// drawn by Tools/Art/enemies.py. AbsorbTarget adds this by itself to every enemy whose script implements IEnemyArt.
    /// The placeholder keeps working underneath (its colour, size and sprite are still used by the scripts) but is
    /// no longer drawn; its colour changes (telegraphs, the cyan Shift Window, hit flashes) are copied onto the art.
    /// Without the PNGs nothing changes.
    /// </summary>
    public class EnemySpriteAnimator : MonoBehaviour
    {
        const string Folder = "Characters/Enemies/";

        static readonly Dictionary<string, Dictionary<string, Sprite[]>> cache = new Dictionary<string, Dictionary<string, Sprite[]>>();
        static Material flashMaterial;

        static readonly Dictionary<string, float> fpsByClip = new Dictionary<string, float>
        {
            { "idle", 3f }, { "walk", 8f }, { "crawl", 6f }, { "fly", 12f }, { "charge", 14f }, { "dash", 12f },
            { "windup", 10f }, { "crouch", 10f }, { "tired", 4f }, { "stagger", 3f }, { "dazed", 4f }, { "stunned", 3f },
            { "roar", 8f }, { "shriek", 10f }, { "cast", 6f }, { "swoop", 8f }, { "raise", 6f },
        };

        IEnemyArt source;
        AbsorbTarget target;
        SpriteRenderer body;        // the placeholder: still drives colour and visibility
        SpriteRenderer art, flash;
        Dictionary<string, Sprite[]> clips;
        Color baseColor;
        int knownChildren = -1;
        readonly List<SpriteRenderer> hidden = new List<SpriteRenderer>();

        string current;
        float time;

        void Awake()
        {
            source = GetComponent<IEnemyArt>();
            target = GetComponent<AbsorbTarget>();
            body = GetComponent<SpriteRenderer>();
            if (source == null || body == null) { enabled = false; return; }
            baseColor = body.color;
        }

        void Start()
        {
            clips = Load(source.ArtSet);
            if (clips == null || clips.Count == 0) { enabled = false; return; }   // no art: keep the placeholder

            // The art is drawn at its own pixel size: undo the placeholder's scale (its sign still flips the art)
            Vector3 s = transform.localScale;
            var go = new GameObject("Art");
            go.transform.SetParent(transform, false);
            go.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, Mathf.Abs(s.x)), 1f / Mathf.Max(0.01f, Mathf.Abs(s.y)), 1f);
            art = go.AddComponent<SpriteRenderer>();
            art.sortingLayerID = body.sortingLayerID;
            art.sortingOrder = body.sortingOrder;

            // A white silhouette over the art for hit flashes (multiplying the art by white would show nothing)
            if (flashMaterial == null)
            {
                var shader = Shader.Find("GUI/Text Shader");
                if (shader != null) flashMaterial = new Material(shader);
            }
            if (flashMaterial != null)
            {
                var fgo = new GameObject("Art Flash");
                fgo.transform.SetParent(go.transform, false);
                flash = fgo.AddComponent<SpriteRenderer>();
                flash.sharedMaterial = flashMaterial;
                flash.sortingLayerID = body.sortingLayerID;
                flash.sortingOrder = body.sortingOrder + 1;
                flash.enabled = false;
            }

            body.forceRenderingOff = true;
            Play(Pick());
        }

        static Dictionary<string, Sprite[]> Load(string set)
        {
            if (string.IsNullOrEmpty(set)) return null;
            if (cache.TryGetValue(set, out var found)) return found;

            var lists = new Dictionary<string, SortedDictionary<int, Sprite>>();
            string prefix = set + "_";
            foreach (var sp in Resources.LoadAll<Sprite>(Folder + set))
            {
                // golem_armor_walk_2 -> clip "armor_walk", frame 2
                if (!sp.name.StartsWith(prefix)) continue;
                string rest = sp.name.Substring(prefix.Length);
                int cut = rest.LastIndexOf('_');
                if (cut <= 0 || !int.TryParse(rest.Substring(cut + 1), out int index)) continue;
                string clip = rest.Substring(0, cut);
                if (!lists.TryGetValue(clip, out var list)) lists[clip] = list = new SortedDictionary<int, Sprite>();
                list[index] = sp;
            }
            var result = new Dictionary<string, Sprite[]>();
            foreach (var pair in lists) result[pair.Key] = new List<Sprite>(pair.Value.Values).ToArray();
            cache[set] = result;
            return result;
        }

        string Pick()
        {
            string want = target != null && target.CanBeAbsorbed ? "stagger" : source.ArtClip;
            if (want != null && clips.ContainsKey(want)) return want;
            // armor_walk -> walk, then idle, then anything
            if (want != null && want.StartsWith("armor_") && clips.ContainsKey(want.Substring(6))) return want.Substring(6);
            if (want == "stagger" && clips.ContainsKey(source.ArtClip ?? "")) return source.ArtClip;
            if (clips.ContainsKey("idle")) return "idle";
            foreach (var k in clips.Keys) return k;
            return null;
        }

        void Play(string clip)
        {
            if (clip == current) return;
            bool first = current == null;
            current = clip;
            time = 0f;
            if (!first) PlayClipSound(clip);
        }

        /// <summary>
        /// A sound when an animation starts: "[set]_[clip]" (e.g. "bull_charge", "mantis_roar"), else for a few
        /// big moves the shared "[clip]" (roar, charge). Clips are in Resources/Audio/SFX (Tools/Audio/sfx.py).
        /// </summary>
        void PlayClipSound(string clip)
        {
            if (clip == null || clip == "stagger") return;   // AbsorbTarget plays the stagger sound
            string key = clip.StartsWith("armor_") ? clip.Substring(6) : clip;
            Vector2 at = transform.position;
            if (Sfx.PlayAt(source.ArtSet + "_" + key, at)) return;
            if ((key == "roar" || key == "charge") && Sfx.Has(key)) Sfx.PlayAt(key, at);
        }

        void LateUpdate()
        {
            Play(Pick());
            if (current == null) return;

            // Frame
            var frames = clips[current];
            string key = current.StartsWith("armor_") ? current.Substring(6) : current;
            float fps = fpsByClip.TryGetValue(key, out var f) ? f : 8f;
            time += Time.deltaTime;
            art.sprite = frames[(int)(time * fps) % frames.Length];

            // Visibility follows the placeholder (bosses hide themselves until the fight)
            art.enabled = body.enabled;
            body.forceRenderingOff = true;

            // Colour: the placeholder's colour relative to its normal colour. White (a hit flash) needs the overlay.
            Color c = body.color;
            float diff = Mathf.Max(Mathf.Abs(c.r - baseColor.r), Mathf.Max(Mathf.Abs(c.g - baseColor.g), Mathf.Abs(c.b - baseColor.b)));
            bool white = diff > 0.02f && c.r > 0.93f && c.g > 0.93f && c.b > 0.93f;
            Color tint = diff <= 0.02f || white ? Color.white : Color.Lerp(Color.white, c, Mathf.Clamp01(diff * 4f));
            tint.a = c.a;
            art.color = tint;
            if (flash != null)
            {
                flash.enabled = art.enabled && white;
                flash.sprite = art.sprite;
                flash.color = new Color(1f, 1f, 1f, 0.8f * c.a);
            }

            // Placeholder parts the bosses build from squares (head, blades, wings, fists): not drawn any more
            if (transform.childCount != knownChildren)
            {
                knownChildren = transform.childCount;
                hidden.Clear();
                foreach (var r in GetComponentsInChildren<SpriteRenderer>(true))
                    if (r != body && r != art && r != flash) hidden.Add(r);
            }
            foreach (var r in hidden)
                if (r != null) r.forceRenderingOff = true;
        }

        void OnDestroy()
        {
            if (body != null) body.forceRenderingOff = false;
        }
    }
}
