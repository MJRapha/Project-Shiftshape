using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Shiftshape
{
    /// <summary>
    /// The map. Press Tab (gamepad Select) to open or close it; the game pauses while it is open.
    /// GDD rule: the map is not revealed automatically. A zone appears only once its map has been found (MapPiece) or bought (MapSeller).
    /// Then all its rooms show, brighter where you have been, with benches, cracked walls and your position.
    /// A side panel lists your maps, your stolen abilities (with the ability's icon if it has one) and a legend.
    /// Built from code in the same style as the HUD (which hides while the map is open).
    /// It opens on the zone you are in (if you have its map). Q / gamepad Y switches to the whole map and back.
    /// Zoom: mouse wheel, + / -, gamepad LB / RB. Move: WASD / arrows, left stick / d-pad, or drag with the mouse.
    /// C / gamepad right stick click centres on you.
    /// Put it on a UI object that survives room loads (UIForNow), with the World Map asset assigned.
    /// </summary>
    public class MapScreen : MonoBehaviour
    {
        [SerializeField] WorldMap worldMap;
        [Tooltip("Also show rooms you have been in whose zone map you don't have. Off = the GDD rule: nothing without a map.")]
        [SerializeField] bool showVisitedWithoutMap = false;

        [Header("Colors")]
        [SerializeField] Color roomVisited = new Color(0.18f, 0.24f, 0.34f, 1f);
        [SerializeField] Color roomUnvisited = new Color(0.10f, 0.12f, 0.17f, 1f);
        [SerializeField] Color solidVisited = new Color(0.85f, 0.85f, 0.80f, 1f);
        [SerializeField] Color solidUnvisited = new Color(0.42f, 0.44f, 0.48f, 1f);
        [SerializeField] Color benchColor = new Color(1f, 0.82f, 0.30f, 1f);
        [SerializeField] Color playerColor = new Color(1f, 0.30f, 0.30f, 1f);
        [Tooltip("How much rooms of other zones fade into the background in the zone view (0 = hidden, 1 = normal).")]
        [SerializeField, Range(0f, 1f)] float otherZoneStrength = 0.35f;

        [Header("Zoom and move")]
        [SerializeField] float maxZoom = 6f;
        [Tooltip("Each zoom step multiplies or divides the zoom by this.")]
        [SerializeField] float zoomStep = 1.35f;
        [Tooltip("Pixels per second when moving the map with keys or stick.")]
        [SerializeField] float panSpeed = 900f;

        public static bool IsOpen { get; private set; }

        /// <summary>Short message at the top of the screen (e.g. "Found the map of ...").</summary>
        public static void Notify(string text)
        {
            if (GameHUD.Instance != null) GameHUD.Instance.Message(text);
            else Debug.Log(text);
        }

        static readonly Color Accent = new Color(0.45f, 0.95f, 0.85f, 1f);
        static readonly Color Muted = new Color(0.62f, 0.66f, 0.72f, 1f);
        static readonly Color PanelColor = new Color(1f, 1f, 1f, 0.04f);
        static readonly Color Background = new Color(0.02f, 0.03f, 0.05f, 1f);

        // Layout, in pixels at 1920x1080
        static readonly Vector2 FrameSize = new Vector2(1340f, 860f);
        const float FramePadding = 24f;
        const float BenchSize = 14f;
        const float PlayerSize = 16f;

        PlayerInputReader input;
        PlayerController player;
        AbilityController abilities;
        Room currentRoom;
        float savedTimeScale = 1f;
        readonly List<MapRoom> shown = new List<MapRoom>();

        // UI
        Canvas canvas;
        RectTransform mapArea;      // the rooms are drawn in here
        RectTransform content;      // rebuilt every time the map opens
        RectTransform sidePanel;    // rebuilt every time the map opens
        Text titleText;
        Text emptyText;
        Text whereText;
        RectTransform playerDot;
        Image playerRing;

        enum View { Zone, World }
        View view;
        string zoneHere;            // the zone of the room you are in, if you have its map
        float zoom = 1f;
        Vector2 focus;              // the map point at the centre of the frame
        Vector2 drawnFocus;         // the focus the rooms were last drawn around (moving only shifts them)

        // map space -> mapArea pixels
        Rect all;                   // every room you have a map of
        Rect fit;                   // what zoom 1 shows: the zone, or everything
        float scale;
        static Vector2 AreaSize => FrameSize - new Vector2(2f * FramePadding, 2f * FramePadding);

        void Awake()
        {
            if (worldMap != null) MapData.Asset = worldMap;
            Build();
            canvas.gameObject.SetActive(false);
        }

        void Update()
        {
            if (input == null)
            {
                player = FindFirstObjectByType<PlayerController>();
                if (player != null)
                {
                    input = player.GetComponent<PlayerInputReader>();
                    abilities = player.GetComponent<AbilityController>();
                }
                if (input == null) return;
            }

            if (input.ConsumeMap())
            {
                if (IsOpen) Close();
                else TryOpen();
            }

            if (IsOpen)
            {
                HandleControls();
                UpdatePlayerDot();
            }
        }

        void TryOpen()
        {
            if (Time.timeScale == 0f) return;   // already paused, or a hit stop
            var transition = RoomTransition.Instance;
            if (transition != null && transition.IsBusy) return;

            currentRoom = Room.Current;
            CollectShownRooms();
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            IsOpen = true;

            Fill();
            canvas.gameObject.SetActive(true);
            Sfx.Play("map_open", 1f, 0.05f, ui: true);
        }

        void Close()
        {
            if (IsOpen) Sfx.Play("map_open", 0.7f, 0.05f, ui: true);
            Time.timeScale = savedTimeScale;
            IsOpen = false;
            canvas.gameObject.SetActive(false);
            PlayerInputReader.SuppressPresses();
        }

        void OnDisable()
        {
            if (IsOpen) Close();
        }

        void CollectShownRooms()
        {
            shown.Clear();
            var session = GameSession.Instance;
            if (session == null) return;

            foreach (var r in MapData.AllRooms())
                if (session.HasMap(r.zoneId) || (showVisitedWithoutMap && session.HasVisited(r.id)))
                    shown.Add(r);
        }

        // ================================================================ building (once)

        void Build()
        {
            canvas = UIKit.CreateCanvas(transform, "Map Canvas", 50);
            UIKit.AddImage(UIKit.Stretch(canvas.transform, "Background"), UIKit.Square, Background);

            var topLeft = new Vector2(0f, 1f);
            UIKit.AddText(canvas.transform, "Label", topLeft, new Vector2(60f, -34f), new Vector2(600f, 30f),
                          "MAP", 24, TextAnchor.MiddleLeft, Accent);
            titleText = UIKit.AddText(canvas.transform, "Title", topLeft, new Vector2(60f, -62f), new Vector2(1300f, 64f),
                                      "", 52, TextAnchor.MiddleLeft, Color.white);

            // Map frame
            var frame = UIKit.Node(canvas.transform, "Map Frame", topLeft, new Vector2(60f, -140f), FrameSize);
            UIKit.AddImage(UIKit.Stretch(frame, "Back"), UIKit.Square, PanelColor);
            mapArea = UIKit.Stretch(frame, "Area");
            mapArea.offsetMin = new Vector2(FramePadding, FramePadding);
            mapArea.offsetMax = new Vector2(-FramePadding, -FramePadding);
            mapArea.gameObject.AddComponent<RectMask2D>();   // zoomed in, rooms outside the frame are cut off

            emptyText = UIKit.AddText(UIKit.Stretch(frame, "Empty"), "You don't have a map of this place yet.\nMaps are found in the world.",
                                      32, TextAnchor.MiddleCenter, Muted);
            whereText = UIKit.AddText(frame, "Where", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1200f, 34f),
                                      "You are somewhere that isn't on your maps.", 24, TextAnchor.MiddleCenter, Muted);

            sidePanel = UIKit.Node(canvas.transform, "Side Panel", new Vector2(1f, 1f), new Vector2(-60f, -140f), new Vector2(420f, FrameSize.y));

            UIKit.AddText(canvas.transform, "Controls Hint", new Vector2(0f, 0f), new Vector2(60f, 30f), new Vector2(1800f, 34f),
                          "Tab / Select: close      Q / Y: whole map      Scroll, + / -, LB / RB: zoom      " +
                          "WASD / stick / drag: move      C / R3: find me",
                          22, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.55f));
        }

        // ================================================================ filling (each time the map opens)

        void Fill()
        {
            var session = GameSession.Instance;
            string zone = currentRoom != null ? currentRoom.ZoneId : null;
            zoneHere = !string.IsNullOrEmpty(zone) && session != null && session.HasMap(zone) &&
                       shown.Exists(r => r.zoneId == zone) ? zone : null;

            if (shown.Count > 0)
            {
                all = shown[0].bounds;
                foreach (var r in shown) all = Union(all, r.bounds);
                all = Grow(all, 2f);
            }

            // Opens on the zone you are in; without its map, on everything you have
            SetView(zoneHere != null ? View.Zone : View.World);
            FillSidePanel(session);
        }

        void SetView(View v)
        {
            view = v;
            zoom = 1f;
            fit = all;
            if (view == View.Zone && zoneHere != null)
            {
                bool first = true;
                foreach (var r in shown)
                {
                    if (r.zoneId != zoneHere) continue;
                    fit = first ? r.bounds : Union(fit, r.bounds);
                    first = false;
                }
                fit = Grow(fit, 2f);
            }
            focus = fit.center;
            Redraw();
        }

        /// <summary>Draws every room again at the current zoom, around the current focus.</summary>
        void Redraw()
        {
            if (content != null) Destroy(content.gameObject);
            content = UIKit.Stretch(mapArea, "Rooms");

            var session = GameSession.Instance;
            bool any = shown.Count > 0;
            emptyText.gameObject.SetActive(!any);
            titleText.text = view == View.Zone && zoneHere != null && MapData.Asset != null ? MapData.Asset.ZoneName(zoneHere)
                           : any ? "Whole map" : "";

            playerDot = null;
            bool here = false;
            if (any)
            {
                scale = Mathf.Min(AreaSize.x / fit.width, AreaSize.y / fit.height) * zoom;
                ClampFocus();
                drawnFocus = focus;

                foreach (var r in shown)
                {
                    bool faded = view == View.Zone && r.zoneId != zoneHere;
                    DrawRoom(r, session != null && session.HasVisited(r.id), session, faded ? otherZoneStrength : 1f);
                }
                if (view == View.World) DrawZoneNames();

                here = player != null && currentRoom != null && shown.Exists(r => r.id == currentRoom.Id);
                if (here) BuildPlayerDot();
            }
            whereText.gameObject.SetActive(any && !here);
        }

        /// <summary>Map space (y up) to pixels from the area's bottom-left corner (also y up).</summary>
        Vector2 ToArea(Vector2 p) => AreaSize / 2f + (p - drawnFocus) * scale;

        // ================================================================ zoom and move

        void HandleControls()
        {
            if (shown.Count == 0) return;
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            var mouse = Mouse.current;

            // Whole map <-> this zone
            if ((kb != null && kb.qKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame))
            {
                if (zoneHere != null) SetView(view == View.Zone ? View.World : View.Zone);   // without this zone's map it is always the whole map
                return;
            }

            // Zoom
            int steps = 0;
            if (kb != null)
            {
                if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame) steps++;
                if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) steps--;
            }
            if (pad != null)
            {
                if (pad.rightShoulder.wasPressedThisFrame) steps++;
                if (pad.leftShoulder.wasPressedThisFrame) steps--;
            }
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel > 0.01f) steps++;
                else if (wheel < -0.01f) steps--;
            }
            if (steps != 0)
            {
                float z = Mathf.Clamp(zoom * Mathf.Pow(zoomStep, steps), 1f, maxZoom);
                if (Mathf.Abs(z - zoom) > 0.001f)
                {
                    zoom = z;
                    Redraw();
                }
            }

            // Find me
            if ((kb != null && kb.cKey.wasPressedThisFrame) || (pad != null && pad.rightStickButton.wasPressedThisFrame))
            {
                if (player != null && currentRoom != null && shown.Exists(r => r.id == currentRoom.Id))
                {
                    focus = (Vector2)player.transform.position + currentRoom.MapOffset;
                    Redraw();
                }
                return;
            }

            // Move: keys / stick in pixels per second, mouse drag follows the pointer
            Vector2 dir = Vector2.zero;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dir.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir.x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) dir.y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) dir.y += 1f;
            }
            if (pad != null)
            {
                Vector2 stick = pad.leftStick.ReadValue();
                if (stick.magnitude > 0.2f) dir += stick;
                dir += pad.dpad.ReadValue();
            }
            Vector2 pixels = Vector2.ClampMagnitude(dir, 1f) * panSpeed * Time.unscaledDeltaTime;
            if (mouse != null && mouse.leftButton.isPressed)
                pixels -= mouse.delta.ReadValue() / CanvasScale();   // drag: the map moves with the pointer
            if (pixels.sqrMagnitude > 0f) Pan(pixels);
        }

        void Pan(Vector2 pixels)
        {
            focus += pixels / scale;
            ClampFocus();
            content.anchoredPosition = (drawnFocus - focus) * scale;   // no need to rebuild, just shift
        }

        /// <summary>Keeps the frame over the map: at zoom 1 centred on what it fits, zoomed in never past the map's edges.</summary>
        void ClampFocus()
        {
            Vector2 half = AreaSize / 2f / scale;
            Rect limit = Union(all, fit);
            focus.x = limit.width <= 2f * half.x ? Mathf.Clamp(focus.x, Mathf.Min(fit.center.x, limit.center.x), Mathf.Max(fit.center.x, limit.center.x))
                                                  : Mathf.Clamp(focus.x, limit.xMin + half.x, limit.xMax - half.x);
            focus.y = limit.height <= 2f * half.y ? Mathf.Clamp(focus.y, Mathf.Min(fit.center.y, limit.center.y), Mathf.Max(fit.center.y, limit.center.y))
                                                   : Mathf.Clamp(focus.y, limit.yMin + half.y, limit.yMax - half.y);
        }

        float CanvasScale() => canvas != null ? Mathf.Max(0.0001f, canvas.transform.lossyScale.x) : 1f;

        // ================================================================ drawing

        void Box(Rect r, Color c, string name)
        {
            var rt = UIKit.Node(content, name, Vector2.zero, ToArea(r.min),
                                new Vector2(Mathf.Max(1f, r.width * scale), Mathf.Max(1f, r.height * scale)));
            UIKit.AddImage(rt, UIKit.Square, c);
        }

        Color Fade(Color c, float strength) => Color.Lerp(Background, c, strength);

        void DrawRoom(MapRoom r, bool visited, GameSession session, float strength)
        {
            // A thin border so rooms read as rooms
            var b = r.bounds;
            float pad = 3f / Mathf.Max(0.0001f, scale);
            Box(new Rect(b.x - pad, b.y - pad, b.width + 2f * pad, b.height + 2f * pad),
                Fade(visited ? new Color(0.35f, 0.45f, 0.6f, 1f) : new Color(0.2f, 0.23f, 0.3f, 1f), strength), r.id + " Border");
            Box(b, Fade(visited ? roomVisited : roomUnvisited, strength), r.id);

            Color solid = Fade(visited ? solidVisited : solidUnvisited, strength);
            foreach (var s in r.solids) Box(s, solid, "Wall");
            foreach (var w in r.breakables)
                if (session == null || !session.IsBroken(w.id)) Box(w.rect, CrackedColor(solid), "Cracked Wall");

            float benchSize = BenchSize * Mathf.Lerp(1f, 1.6f, (zoom - 1f) / Mathf.Max(0.01f, maxZoom - 1f));
            foreach (var bench in r.benches)
            {
                var rt = UIKit.Node(content, "Bench", Vector2.zero, ToArea(bench), new Vector2(benchSize, benchSize));
                rt.pivot = new Vector2(0.5f, 0.5f);
                UIKit.AddImage(rt, UIKit.Square, Fade(benchColor, strength));
            }
        }

        /// <summary>In the whole-map view, each zone's name above its rooms.</summary>
        void DrawZoneNames()
        {
            var done = new List<string>();
            foreach (var r in shown)
            {
                if (done.Contains(r.zoneId)) continue;
                done.Add(r.zoneId);
                Rect z = r.bounds;
                foreach (var o in shown) if (o.zoneId == r.zoneId) z = Union(z, o.bounds);
                string name = MapData.Asset != null ? MapData.Asset.ZoneName(r.zoneId) : r.zoneId;
                var rt = UIKit.Node(content, name + " Label", Vector2.zero, ToArea(new Vector2(z.center.x, z.yMax)) + new Vector2(0f, 22f),
                                    new Vector2(500f, 36f));
                rt.pivot = new Vector2(0.5f, 0.5f);
                UIKit.AddText(rt, name.ToUpperInvariant(), 24, TextAnchor.MiddleCenter, Accent);
            }
        }

        static Color CrackedColor(Color solid) => solid * new Color(1f, 0.8f, 0.6f, 1f);

        void BuildPlayerDot()
        {
            playerDot = UIKit.Node(content, "You", Vector2.zero, Vector2.zero, new Vector2(PlayerSize, PlayerSize));
            playerDot.pivot = new Vector2(0.5f, 0.5f);
            playerRing = UIKit.AddImage(UIKit.Stretch(playerDot, "Ring"), UIKit.Ring, playerColor);
            UIKit.AddImage(UIKit.Stretch(playerDot, "Dot"), UIKit.Circle, playerColor);
            UpdatePlayerDot();
        }

        void UpdatePlayerDot()
        {
            if (playerDot == null || player == null || currentRoom == null) return;
            playerDot.anchoredPosition = ToArea((Vector2)player.transform.position + currentRoom.MapOffset);

            // A ring that grows and fades, so you can find yourself at a glance
            float t = (Time.unscaledTime * 1.2f) % 1f;
            playerRing.rectTransform.localScale = Vector3.one * (1f + 2.2f * t);
            var c = playerColor;
            c.a = 1f - t;
            playerRing.color = c;
        }

        // ================================================================ side panel

        void FillSidePanel(GameSession session)
        {
            for (int i = sidePanel.childCount - 1; i >= 0; i--) Destroy(sidePanel.GetChild(i).gameObject);
            UIKit.AddImage(UIKit.Stretch(sidePanel, "Back"), UIKit.Square, PanelColor);

            float y = -28f;
            Header("Maps", ref y);
            if (session == null || session.MapZones.Count == 0) Line("none yet", Muted, ref y);
            else
                foreach (var zone in session.MapZones)
                    Line(MapData.Asset != null ? MapData.Asset.ZoneName(zone) : zone, Color.white, ref y);

            y -= 24f;
            Header("Stolen abilities", ref y);
            bool any = false;
            if (abilities != null)
            {
                foreach (var data in abilities.UnlockedAbilities)
                {
                    any = true;
                    string title = string.IsNullOrEmpty(data.displayName) ? data.name : data.displayName;
                    var cell = UIKit.Node(sidePanel, title, new Vector2(0f, 1f), new Vector2(28f, y), new Vector2(52f, 52f));
                    UIKit.AddImage(UIKit.Stretch(cell, "Back"), UIKit.Circle, new Color(0.05f, 0.08f, 0.1f, 1f));
                    UIKit.AddImage(UIKit.Stretch(cell, "Edge"), UIKit.Ring, new Color(0.7f, 0.75f, 0.8f, 0.9f));
                    if (data.icon != null)
                    {
                        var iconRt = UIKit.Stretch(cell, "Icon");
                        iconRt.offsetMin = new Vector2(9f, 9f);
                        iconRt.offsetMax = new Vector2(-9f, -9f);
                        UIKit.AddImage(iconRt, data.icon, Color.white).preserveAspect = true;
                    }
                    else
                    {
                        UIKit.AddText(UIKit.Stretch(cell, "Letter"), title.Substring(0, 1).ToUpperInvariant(), 26,
                                      TextAnchor.MiddleCenter, Color.white);
                    }
                    UIKit.AddText(sidePanel, "Name", new Vector2(0f, 1f), new Vector2(96f, y), new Vector2(300f, 52f),
                                  title, 26, TextAnchor.MiddleLeft, Color.white);
                    y -= 64f;
                }
            }
            if (!any) Line("none yet", Muted, ref y);

            y -= 24f;
            Header("Legend", ref y);
            LegendRow(true, playerColor, "You", ref y);
            LegendRow(false, benchColor, "Bench", ref y);
            LegendRow(false, CrackedColor(solidVisited), "Cracked wall", ref y);
            LegendRow(false, roomVisited, "Visited room", ref y);
            LegendRow(false, roomUnvisited, "Not visited yet", ref y);
        }

        void Header(string text, ref float y)
        {
            UIKit.AddText(sidePanel, text, new Vector2(0f, 1f), new Vector2(28f, y), new Vector2(370f, 36f),
                          text.ToUpperInvariant(), 22, TextAnchor.MiddleLeft, Accent);
            y -= 44f;
        }

        void Line(string text, Color color, ref float y)
        {
            UIKit.AddText(sidePanel, text, new Vector2(0f, 1f), new Vector2(28f, y), new Vector2(370f, 36f),
                          text, 26, TextAnchor.MiddleLeft, color);
            y -= 38f;
        }

        void LegendRow(bool round, Color color, string text, ref float y)
        {
            var swatch = UIKit.Node(sidePanel, text + " Swatch", new Vector2(0f, 1f), new Vector2(34f, y - 8f), new Vector2(20f, 20f));
            if (round)
            {
                UIKit.AddImage(swatch, UIKit.Circle, color);
            }
            else
            {
                // squares get a light edge so dark swatches still show
                UIKit.AddImage(swatch, UIKit.Square, new Color(1f, 1f, 1f, 0.25f));
                var inner = UIKit.Stretch(swatch, "Fill");
                inner.offsetMin = new Vector2(2f, 2f);
                inner.offsetMax = new Vector2(-2f, -2f);
                UIKit.AddImage(inner, UIKit.Square, color);
            }
            UIKit.AddText(sidePanel, text, new Vector2(0f, 1f), new Vector2(70f, y), new Vector2(330f, 36f),
                          text, 24, TextAnchor.MiddleLeft, Muted);
            y -= 38f;
        }

        static Rect Grow(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + 2f * by, r.height + 2f * by);

        static Rect Union(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
    }
}
