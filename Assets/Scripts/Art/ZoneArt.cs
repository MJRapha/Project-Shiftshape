using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Dresses a room in its zone's art when the room loads: paints the room's ground from its own colliders and adds a
    /// parallax background. Nothing to set up and nothing saved in the scenes: the shapes come from the colliders, so
    /// the art follows any change to a room's layout, and collision is never touched.
    ///
    /// What gets painted: enabled, non-trigger colliders on the Ground layer that have a visible SpriteRenderer and no
    /// script on them or their parents (plain blocks). Their flat sprites are hidden. Breakable walls get their own
    /// cracked block (so they vanish with the wall). Anything with a script (gates, moving parts) keeps its look.
    /// A zone with no style (see <see cref="StyleFor"/>) keeps the flat blocks.
    /// </summary>
    public static class ZoneArt
    {
        public const int PPU = 32;

        public interface IStyle
        {
            /// <summary>Paints the ground. solid[x, y] with y = 0 at the TOP row; returns colours in the same layout.</summary>
            Color[] PaintGround(GroundMask mask, int seed);
            /// <summary>Paints a breakable block (w x h pixels, y = 0 at the top).</summary>
            Color[] PaintBreakable(int w, int h, int seed);
            /// <summary>Paints one frame of a hazard pool (w x h pixels, y = 0 at the top). Null = keep the flat look.</summary>
            Color[] PaintHazard(int w, int h, int frame, int seed);
            /// <summary>Paints a block that a script opens or closes (boss gates, shortcut barriers). Null = keep the flat look.</summary>
            Color[] PaintGate(int w, int h, int seed);
            /// <summary>Paints a doorway into another room (w x h pixels). Null = keep the flat look.</summary>
            Color[] PaintDoor(int w, int h, int seed);
            /// <summary>Paints a lever, closed or pulled. Returns null to keep the flat look.</summary>
            Color[] PaintLever(bool pulled, out int w, out int h);
            /// <summary>How far hazards reach down into the ground (pools sink in, spikes don't), in units.</summary>
            float HazardSink { get; }
            /// <summary>
            /// Paints a decoration (a sprite with no script and no solid collider, e.g. "Crystals (1)", "Stalactite"), w x h
            /// pixels plus `pad` on every side for glow. hanging: something solid sits right above it. Null = keep it flat.
            /// </summary>
            Color[] PaintDecoration(string name, int w, int h, bool hanging, int seed, out int pad);
            /// <summary>
            /// Builds the background behind the room. area: everything that gets painted (the room plus a margin the
            /// camera may see when it shows more than the room); room: the room's camera bounds.
            /// </summary>
            void BuildBackground(Transform parent, Rect area, Rect room);
        }

        static IStyle dew, caves, dewHollow, quarry;

        /// <summary>The art style for a zone id, or for a Room's Art Style override (e.g. "dew_hollow").</summary>
        public static IStyle StyleFor(string id)
        {
            switch (id)
            {
                case "dew_fields": return dew ??= new DewFieldsStyle();
                case "twilight_caves": return caves ??= new TwilightCavesStyle(false);
                case "dew_hollow": return dewHollow ??= new TwilightCavesStyle(true);   // cave rock under Dew moss
                case "porcelain_quarry": return quarry ??= new PorcelainQuarryStyle();
                default: return null;
            }
        }

        public static void Dress(Room room)
        {
            var style = StyleFor(string.IsNullOrEmpty(room.ArtStyle) ? room.ZoneId : room.ArtStyle);
            if (style == null) return;

            int ground = LayerMask.NameToLayer("Ground");
            var solids = new List<Rect>();
            var hide = new List<SpriteRenderer>();
            var breakables = new List<(BreakableWall wall, Rect rect, SpriteRenderer sr)>();
            var hazards = new List<(KillZone zone, Rect rect, SpriteRenderer sr)>();
            var gates = new List<(GameObject go, Rect rect, SpriteRenderer sr)>();
            var doors = new List<(RoomDoor door, Rect rect, SpriteRenderer sr)>();
            var levers = new List<(ShortcutGate gate, Rect rect, SpriteRenderer sr)>();
            var toggled = ToggledObjects(room.gameObject.scene);
            var decorations = new List<(SpriteRenderer sr, Rect rect)>();

            foreach (var root in room.gameObject.scene.GetRootGameObjects())
            {
                // inactive ones too: a boss gate starts switched off and appears when the fight begins
                foreach (var col in root.GetComponentsInChildren<Collider2D>(true))
                {
                    if (!col.enabled) continue;
                    var sr = col.GetComponent<SpriteRenderer>();
                    if (sr == null || !sr.enabled) continue;
                    bool switchable = IsToggled(col.gameObject, toggled) || col.GetComponentInParent<ShortcutGate>() != null;
                    if (!col.gameObject.activeInHierarchy && !switchable) continue;

                    if (col.isTrigger)
                    {
                        var zone = col.GetComponentInParent<KillZone>();
                        if (zone != null) { hazards.Add((zone, MapCapture.WorldRect(col), sr)); continue; }   // pools
                        var lever = col.GetComponent<ShortcutGate>();
                        if (lever != null && lever.HasLever) { levers.Add((lever, MapCapture.WorldRect(col), sr)); continue; }
                        var door = col.GetComponent<RoomDoor>();
                        if (door != null) doors.Add((door, MapCapture.WorldRect(col), sr));
                        continue;
                    }

                    var wall = col.GetComponentInParent<BreakableWall>();
                    if (wall != null)
                    {
                        breakables.Add((wall, MapCapture.WorldRect(col), sr));
                        continue;
                    }
                    if (col.gameObject.layer != ground) continue;
                    if (switchable)
                    {
                        // opened or closed by a script: its own art, switched on and off with it
                        gates.Add((col.gameObject, MapCapture.WorldRect(col), sr));
                        continue;
                    }
                    if (col.GetComponentInParent<MonoBehaviour>() != null) continue;   // moving platforms and the like
                    if (col.GetComponentInParent<Rigidbody2D>() != null) continue;
                    solids.Add(MapCapture.WorldRect(col));
                    hide.Add(sr);
                }
            }

            // decorations: plain sprites with no script and no solid collider (crystals, stalactites, glowworms...)
            foreach (var root in room.gameObject.scene.GetRootGameObjects())
                foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>())
                {
                    if (!sr.enabled || sr.sprite == null) continue;
                    if (sr.GetComponentInParent<MonoBehaviour>() != null) continue;
                    var dc = sr.GetComponent<Collider2D>();
                    if (dc != null && !dc.isTrigger) continue;   // solid: a block, not a decoration
                    var b = sr.bounds;
                    decorations.Add((sr, Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y)));
                }

            Rect area = room.CameraBounds != null ? MapCapture.WorldRect(room.CameraBounds) : Union(solids);
            if (area.width <= 0f || area.height <= 0f) return;
            // snap to the pixel grid and add a pixel border so outer walls are painted to the edge
            float px = 1f / PPU;
            Rect roomRect = area;
            // a room smaller than the view, or a zoomed-out boss room, shows what is around it: paint a margin there,
            // the room's edges carried straight out (walls go on, openings stay open)
            float halfH = room.CameraSize > 0f ? room.CameraSize : 5f;
            ArtLayers.SetView(halfH);
            float mx = Mathf.Ceil(Mathf.Max(0f, halfH * ArtLayers.MaxAspect - area.width * 0.5f)) + 1f;
            float my = Mathf.Ceil(Mathf.Max(0f, halfH - area.height * 0.5f)) + 1f;
            area = Rect.MinMaxRect(Mathf.Floor(area.xMin / px) * px - mx, Mathf.Floor(area.yMin / px) * px - my,
                                   Mathf.Ceil(area.xMax / px) * px + mx, Mathf.Ceil(area.yMax / px) * px + my);

            int seed = Hash(room.Id);
            var rootGo = new GameObject("Zone Art");

            // ---- ground
            var mask = new GroundMask(area, solids, roomRect);
            // hazard pools sink half a unit into the ground; keep grass and flowers out of them
            float sink = style.HazardSink;
            foreach (var hz in hazards)
                mask.AddPool(Rect.MinMaxRect(hz.rect.xMin, hz.rect.yMin - sink, hz.rect.xMax, hz.rect.yMax), area);
            var tex = MakeTexture(mask.W, mask.H, style.PaintGround(mask, seed));
            var g = new GameObject("Ground");
            g.transform.SetParent(rootGo.transform, false);
            g.transform.position = new Vector3(area.xMin, area.yMin, 0f);
            var gsr = g.AddComponent<SpriteRenderer>();
            gsr.sprite = Sprite.Create(tex, new Rect(0, 0, mask.W, mask.H), Vector2.zero, PPU);
            gsr.sortingOrder = 0;
            foreach (var sr in hide) sr.enabled = false;

            // ---- breakable walls: their own block, a child of the wall so it goes when the wall goes
            foreach (var (wall, rect, sr) in breakables)
            {
                int w = Mathf.Max(1, Mathf.RoundToInt(rect.width * PPU)), h = Mathf.Max(1, Mathf.RoundToInt(rect.height * PPU));
                var btex = MakeTexture(w, h, style.PaintBreakable(w, h, seed ^ Hash(wall.name)));
                var b = new GameObject("Wall Art");
                b.transform.SetParent(wall.transform, true);
                b.transform.position = new Vector3(rect.xMin, rect.yMin, 0f);
                b.transform.rotation = Quaternion.identity;
                Vector3 ls = wall.transform.lossyScale;
                b.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(ls.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(ls.y)), 1f);
                var bsr = b.AddComponent<SpriteRenderer>();
                bsr.sprite = Sprite.Create(btex, new Rect(0, 0, w, h), Vector2.zero, PPU);
                bsr.sortingOrder = sr.sortingOrder;
                sr.enabled = false;
                b.AddComponent<ArtTextureOwner>().Own(btex);
            }

            // ---- gates and barriers: a child of the block, so it shows exactly when the block is there
            foreach (var (go, rect, sr) in gates)
            {
                int w = Mathf.Max(1, Mathf.RoundToInt(rect.width * PPU)), h = Mathf.Max(1, Mathf.RoundToInt(rect.height * PPU));
                var gpx = style.PaintGate(w, h, seed ^ Hash(go.name));
                if (gpx == null) continue;
                AttachArt(go.transform, "Gate Art", rect, MakeTexture(w, h, gpx), sr);
            }

            // ---- doorways into other rooms
            foreach (var (door, rect, sr) in doors)
            {
                int w = Mathf.Max(1, Mathf.RoundToInt(rect.width * PPU)), h = Mathf.Max(1, Mathf.RoundToInt(rect.height * PPU));
                var dpx = style.PaintDoor(w, h, seed ^ Hash(door.name));
                if (dpx == null) continue;
                AttachArt(door.transform, "Door Art", rect, MakeTexture(w, h, dpx), sr);
            }

            // ---- levers: their own object (the lever tips over when pulled, the art shouldn't skew with it)
            foreach (var (gate, rect, sr) in levers)
            {
                var up = style.PaintLever(false, out int lw, out int lh);
                if (up == null) continue;
                var down = style.PaintLever(true, out _, out _);
                var t0 = MakeTexture(lw, lh, up);
                var t1 = MakeTexture(lw, lh, down);
                var go = new GameObject("Lever Art");
                go.transform.SetParent(rootGo.transform, false);
                go.transform.position = new Vector3(rect.center.x, rect.yMin, 0f);
                var lsr = go.AddComponent<SpriteRenderer>();
                lsr.sortingOrder = sr.sortingOrder;
                var art = go.AddComponent<LeverArt>();
                art.Init(gate, Sprite.Create(t0, new Rect(0, 0, lw, lh), new Vector2(0.5f, 0f), PPU),
                               Sprite.Create(t1, new Rect(0, 0, lw, lh), new Vector2(0.5f, 0f), PPU));
                var owner = go.AddComponent<ArtTextureOwner>();
                owner.Own(t0); owner.Own(t1);
                sr.enabled = false;
            }

            // ---- decorations: an unscaled child each, glow included
            foreach (var (sr, rect) in decorations)
            {
                int w = Mathf.Max(1, Mathf.RoundToInt(rect.width * PPU)), h = Mathf.Max(1, Mathf.RoundToInt(rect.height * PPU));
                bool hanging = false;
                foreach (var s in solids)
                    if (Mathf.Abs(s.yMin - rect.yMax) < 0.3f && s.xMin < rect.xMax && s.xMax > rect.xMin) { hanging = true; break; }
                var dpx = style.PaintDecoration(sr.gameObject.name, w, h, hanging, seed ^ Hash(sr.gameObject.name), out int pad);
                if (dpx == null) continue;
                float p = pad / (float)PPU;
                var padded = Rect.MinMaxRect(rect.xMin - p, rect.yMin - p, rect.xMax + p, rect.yMax + p);
                AttachArt(sr.transform, "Decoration Art", padded, MakeTexture(w + pad * 2, h + pad * 2, dpx), sr);
            }

            // ---- hazard pools: animated, a child of the zone so they share its fate
            foreach (var (zone, rect, sr) in hazards)
            {
                var r = Rect.MinMaxRect(rect.xMin, rect.yMin - sink, rect.xMax, rect.yMax);
                int w = Mathf.Max(1, Mathf.RoundToInt(r.width * PPU)), h = Mathf.Max(1, Mathf.RoundToInt(r.height * PPU));
                int hseed = seed ^ Hash(zone.name);
                if (style.PaintHazard(w, h, 0, hseed) == null) continue;
                var frames = new Sprite[4];
                var owner = new GameObject("Pool Art");
                owner.transform.SetParent(zone.transform, true);
                owner.transform.position = new Vector3(r.xMin, r.yMin, 0f);
                owner.transform.rotation = Quaternion.identity;
                Vector3 ls = zone.transform.lossyScale;
                owner.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(ls.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(ls.y)), 1f);
                var texOwner = owner.AddComponent<ArtTextureOwner>();
                for (int f = 0; f < frames.Length; f++)
                {
                    var ft = MakeTexture(w, h, style.PaintHazard(w, h, f, hseed));
                    texOwner.Own(ft);
                    frames[f] = Sprite.Create(ft, new Rect(0, 0, w, h), Vector2.zero, PPU);
                }
                var psr = owner.AddComponent<SpriteRenderer>();
                psr.sprite = frames[0];
                psr.sortingOrder = sr.sortingOrder;
                owner.AddComponent<SpriteFlipbook>().Play(frames, 5f);
                sr.enabled = false;
            }

            // ---- background
            style.BuildBackground(rootGo.transform, area, roomRect);
            rootGo.AddComponent<ArtTextureOwner>().Own(tex);
        }

        /// <summary>Puts a painted sprite over `rect` as an unscaled child of `parent` and hides the flat sprite.</summary>
        static void AttachArt(Transform parent, string name, Rect rect, Texture2D tex, SpriteRenderer flat)
        {
            var b = new GameObject(name);
            b.transform.SetParent(parent, true);
            b.transform.position = new Vector3(rect.xMin, rect.yMin, 0f);
            b.transform.rotation = Quaternion.identity;
            Vector3 ls = parent.lossyScale;
            b.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(ls.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(ls.y)), 1f);
            var bsr = b.AddComponent<SpriteRenderer>();
            bsr.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.zero, PPU);
            bsr.sortingOrder = flat.sortingOrder;
            flat.enabled = false;
            b.AddComponent<ArtTextureOwner>().Own(tex);
        }

        /// <summary>
        /// GameObjects that a script in the scene holds in a GameObject field (BossArena's gates, a ShortcutGate's
        /// barrier...): a script may switch them on or off, so they are never baked into the room's ground.
        /// </summary>
        static HashSet<GameObject> ToggledObjects(UnityEngine.SceneManagement.Scene scene)
        {
            var set = new HashSet<GameObject>();
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    for (var t = mb.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                        foreach (var f in t.GetFields(flags | System.Reflection.BindingFlags.DeclaredOnly))
                        {
                            if (!f.IsPublic && !System.Attribute.IsDefined(f, typeof(SerializeField))) continue;
                            if (f.FieldType == typeof(GameObject))
                            {
                                var g = f.GetValue(mb) as GameObject;
                                if (g != null) set.Add(g);
                            }
                            else if (f.FieldType == typeof(GameObject[]) && f.GetValue(mb) is GameObject[] arr)
                                foreach (var g in arr) if (g != null) set.Add(g);
                        }
                }
            return set;
        }

        static bool IsToggled(GameObject g, HashSet<GameObject> set)
        {
            for (var t = g.transform; t != null; t = t.parent)
                if (set.Contains(t.gameObject)) return true;
            return false;
        }

        public static Texture2D MakeTexture(int w, int h, Color[] topDown, bool smooth = false)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = smooth ? FilterMode.Bilinear : FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                System.Array.Copy(topDown, y * w, px, (h - 1 - y) * w, w);   // texture rows go bottom-up
            tex.SetPixels(px);
            tex.Apply(false, true);   // no CPU copy kept
            return tex;
        }

        static Rect Union(List<Rect> rects)
        {
            if (rects.Count == 0) return new Rect();
            Rect u = rects[0];
            foreach (var r in rects) u = Rect.MinMaxRect(Mathf.Min(u.xMin, r.xMin), Mathf.Min(u.yMin, r.yMin), Mathf.Max(u.xMax, r.xMax), Mathf.Max(u.yMax, r.yMax));
            return u;
        }

        public static int Hash(string s)
        {
            unchecked
            {
                int h = (int)2166136261;
                foreach (char c in s ?? "") h = (h ^ c) * 16777619;
                return h;
            }
        }
    }

    /// <summary>
    /// A room's solid pixels plus, for each, how far it is from open air in each direction (so styles can put grass on
    /// tops, drips under ledges and outlines on edges). Outside the room counts as solid, so outer walls get no outline.
    /// Arrays are [x + y * W] with y = 0 at the top.
    /// </summary>
    public class GroundMask
    {
        public const int Far = 99;
        public readonly int W, H;
        public readonly bool[] solid;
        public readonly byte[] top, bottom, left, right;   // solid pixels between this one and air in that direction (capped)
        /// <summary>Pixel areas of hazard pools (x0, y0 = top-left, x1, y1 exclusive), drawn over by the pool's own art.</summary>
        public readonly List<RectInt> pools = new List<RectInt>();

        /// <param name="room">Pixels outside this rect copy the nearest pixel inside it (the room's edges carried out).</param>
        public GroundMask(Rect area, List<Rect> rects, Rect room)
        {
            W = Mathf.RoundToInt(area.width * ZoneArt.PPU);
            H = Mathf.RoundToInt(area.height * ZoneArt.PPU);
            solid = new bool[W * H];
            foreach (var r in rects)
            {
                int x0 = Mathf.Clamp(Mathf.RoundToInt((r.xMin - area.xMin) * ZoneArt.PPU), 0, W);
                int x1 = Mathf.Clamp(Mathf.RoundToInt((r.xMax - area.xMin) * ZoneArt.PPU), 0, W);
                int y0 = Mathf.Clamp(Mathf.RoundToInt((area.yMax - r.yMax) * ZoneArt.PPU), 0, H);
                int y1 = Mathf.Clamp(Mathf.RoundToInt((area.yMax - r.yMin) * ZoneArt.PPU), 0, H);
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++) solid[x + y * W] = true;
            }
            {
                int rx0 = Mathf.Clamp(Mathf.CeilToInt((room.xMin - area.xMin) * ZoneArt.PPU - 0.01f), 0, W - 1);
                int rx1 = Mathf.Clamp(Mathf.FloorToInt((room.xMax - area.xMin) * ZoneArt.PPU + 0.01f) - 1, rx0, W - 1);
                int ry0 = Mathf.Clamp(Mathf.CeilToInt((area.yMax - room.yMax) * ZoneArt.PPU - 0.01f), 0, H - 1);
                int ry1 = Mathf.Clamp(Mathf.FloorToInt((area.yMax - room.yMin) * ZoneArt.PPU + 0.01f) - 1, ry0, H - 1);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        if (x >= rx0 && x <= rx1 && y >= ry0 && y <= ry1) continue;
                        int cx = Mathf.Clamp(x, rx0, rx1), cy = Mathf.Clamp(y, ry0, ry1);
                        solid[x + y * W] = solid[cx + cy * W];
                    }
            }
            // the area's 1-pixel border is outside the room: a block touching it gets no top, edge or outline there
            top = new byte[W * H]; bottom = new byte[W * H]; left = new byte[W * H]; right = new byte[W * H];
            for (int x = 0; x < W; x++)
            {
                int run = Far;
                for (int y = 0; y < H; y++) { int i = x + y * W; if (!solid[i]) { run = y == 0 ? Far : -1; continue; } if (y > 1 && !solid[i - W]) run = 0; top[i] = (byte)Mathf.Min(run, Far); run = Mathf.Min(run + 1, Far); }
                run = Far;
                for (int y = H - 1; y >= 0; y--) { int i = x + y * W; if (!solid[i]) { run = y == H - 1 ? Far : -1; continue; } if (y < H - 2 && !solid[i + W]) run = 0; bottom[i] = (byte)Mathf.Min(run, Far); run = Mathf.Min(run + 1, Far); }
            }
            for (int y = 0; y < H; y++)
            {
                int run = Far;
                for (int x = 0; x < W; x++) { int i = x + y * W; if (!solid[i]) { run = x == 0 ? Far : -1; continue; } if (x > 1 && !solid[i - 1]) run = 0; left[i] = (byte)Mathf.Min(run, Far); run = Mathf.Min(run + 1, Far); }
                run = Far;
                for (int x = W - 1; x >= 0; x--) { int i = x + y * W; if (!solid[i]) { run = x == W - 1 ? Far : -1; continue; } if (x < W - 2 && !solid[i + 1]) run = 0; right[i] = (byte)Mathf.Min(run, Far); run = Mathf.Min(run + 1, Far); }
            }
        }

        public void AddPool(Rect r, Rect area)
        {
            int x0 = Mathf.RoundToInt((r.xMin - area.xMin) * ZoneArt.PPU), x1 = Mathf.RoundToInt((r.xMax - area.xMin) * ZoneArt.PPU);
            int y0 = Mathf.RoundToInt((area.yMax - r.yMax) * ZoneArt.PPU), y1 = Mathf.RoundToInt((area.yMax - r.yMin) * ZoneArt.PPU);
            pools.Add(new RectInt(x0, y0, x1 - x0, y1 - y0));
        }

        /// <summary>Inside a pool (grass and flowers stay out).</summary>
        public bool InPool(int x, int y)
        {
            foreach (var p in pools) if (x >= p.xMin && x < p.xMax && y >= p.yMin && y < p.yMax) return true;
            return false;
        }

        public bool Solid(int x, int y) => x < 0 || y < 0 || x >= W || y >= H || solid[x + y * W];

        /// <summary>Distance to the nearest open air along the four directions.</summary>
        public int Edge(int i) => Mathf.Min(Mathf.Min(top[i], bottom[i]), Mathf.Min(left[i], right[i]));
    }

    /// <summary>Small helpers for painting: deterministic noise, random numbers and colour blending.</summary>
    public static class ArtNoise
    {
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>Smooth value noise in [0,1], features about `scale` pixels wide.</summary>
        public static float Value(float x, float y, float scale, int seed)
        {
            x /= scale; y /= scale;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(x0, y0, seed), b = Hash(x0 + 1, y0, seed), c = Hash(x0, y0 + 1, seed), d = Hash(x0 + 1, y0 + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        public static float Fbm(float x, float y, float scale, int seed, int octaves = 3)
        {
            float sum = 0f, amp = 1f, tot = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += Value(x, y, scale, seed + o * 101) * amp;
                tot += amp; amp *= 0.5f; scale *= 0.5f;
            }
            return sum / tot;
        }

        public static Color Hex(string hex, float a = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            c.a = a;
            return c;
        }

        /// <summary>Paints `c` over `dst` with the given strength (times c's own alpha).</summary>
        public static Color Over(Color dst, Color c, float strength = 1f)
        {
            float a = Mathf.Clamp01(c.a * strength);
            return new Color(dst.r + (c.r - dst.r) * a, dst.g + (c.g - dst.g) * a, dst.b + (c.b - dst.b) * a, Mathf.Max(dst.a, a));
        }
    }

    /// <summary>A small deterministic random generator (so a room always looks the same).</summary>
    public class ArtRandom
    {
        uint state;
        public ArtRandom(int seed) { state = (uint)seed ^ 0x9E3779B9u; if (state == 0) state = 1; }
        public float Value { get { state ^= state << 13; state ^= state >> 17; state ^= state << 5; return (state & 0xFFFFFF) / 16777216f; } }
        public float Range(float a, float b) => a + (b - a) * Value;
        public int Range(int a, int b) => a + Mathf.Min(b - a - 1, (int)(Value * (b - a)));
    }

    /// <summary>Shows a lever's art up or pulled, following its ShortcutGate.</summary>
    public class LeverArt : MonoBehaviour
    {
        ShortcutGate gate;
        Sprite up, down;
        SpriteRenderer sr;

        public void Init(ShortcutGate g, Sprite closed, Sprite pulled)
        {
            gate = g; up = closed; down = pulled;
            sr = GetComponent<SpriteRenderer>();
            sr.sprite = up;
        }

        void LateUpdate()
        {
            if (gate == null) return;
            sr.sprite = gate.IsOpen ? down : up;
        }
    }

    /// <summary>Cycles through sprites (animated pools).</summary>
    public class SpriteFlipbook : MonoBehaviour
    {
        Sprite[] frames;
        float fps, t;
        SpriteRenderer sr;
        public void Play(Sprite[] f, float framesPerSecond) { frames = f; fps = framesPerSecond; sr = GetComponent<SpriteRenderer>(); }
        void Update()
        {
            if (frames == null || frames.Length == 0 || sr == null) return;
            t += Time.deltaTime * fps;
            sr.sprite = frames[(int)t % frames.Length];
        }
    }

    /// <summary>Destroys runtime textures with the object that shows them (rooms load fresh every time).</summary>
    public class ArtTextureOwner : MonoBehaviour
    {
        readonly List<Texture2D> owned = new List<Texture2D>();
        public void Own(Texture2D t) { if (t != null) owned.Add(t); }
        void OnDestroy() { foreach (var t in owned) if (t != null) Destroy(t); }
    }

    /// <summary>
    /// Moves a background layer with the camera: factor 0 = stays put like the room, 1 = fixed to the screen.
    /// Snapped to the pixel grid so the art doesn't shimmer.
    /// </summary>
    [DefaultExecutionOrder(1000)]   // after the camera has moved
    public class ParallaxLayer : MonoBehaviour
    {
        public Vector2 anchor;       // where the layer sits when the camera is at the room's centre
        public Vector2 roomCenter;
        public Vector2 factor;
        public bool stretchToView;   // scale to cover the camera's view (sky)
        Camera cam;

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            Vector2 c = cam.transform.position;
            Vector2 p = anchor + Vector2.Scale(c - roomCenter, factor);
            const float px = 1f / ZoneArt.PPU;
            p = new Vector2(Mathf.Round(p.x / px) * px, Mathf.Round(p.y / px) * px);
            transform.position = new Vector3(p.x, p.y, 0f);
            if (stretchToView)
            {
                var sr = GetComponent<SpriteRenderer>();
                if (sr == null || sr.sprite == null) return;
                Vector2 size = sr.sprite.bounds.size;
                float h = cam.orthographicSize * 2f + 1f;
                transform.localScale = new Vector3((h * cam.aspect + 1f) / size.x, h / size.y, 1f);
            }
        }
    }
}
