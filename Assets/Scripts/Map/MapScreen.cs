using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Shiftshape
{
    /// <summary>
    /// The map. Press Tab (gamepad Select) to open or close it; the game pauses while it is open.
    /// GDD rule: the map is not revealed automatically. A zone appears only once its map has been found (MapPiece).
    /// Then all its rooms show, brighter where you have been, with benches, cracked walls and your position.
    /// A side panel lists your maps, your stolen abilities (with the ability's icon if it has one) and a legend.
    /// Built from code in the same style as the HUD (which hides while the map is open).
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

        // map space -> mapArea pixels
        Rect all;
        float scale;
        Vector2 origin;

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

            if (IsOpen) UpdatePlayerDot();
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
        }

        void Close()
        {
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
            UIKit.AddImage(UIKit.Stretch(canvas.transform, "Background"), UIKit.Square, new Color(0.02f, 0.03f, 0.05f, 1f));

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

            emptyText = UIKit.AddText(UIKit.Stretch(frame, "Empty"), "You don't have a map of this place yet.\nMaps are found in the world.",
                                      32, TextAnchor.MiddleCenter, Muted);
            whereText = UIKit.AddText(frame, "Where", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1200f, 34f),
                                      "You are somewhere that isn't on your maps.", 24, TextAnchor.MiddleCenter, Muted);

            sidePanel = UIKit.Node(canvas.transform, "Side Panel", new Vector2(1f, 1f), new Vector2(-60f, -140f), new Vector2(420f, FrameSize.y));

            UIKit.AddText(canvas.transform, "Close Hint", new Vector2(0f, 0f), new Vector2(60f, 30f), new Vector2(600f, 34f),
                          "Tab / Select: close", 22, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.55f));
        }

        // ================================================================ filling (each time the map opens)

        void Fill()
        {
            if (content != null) Destroy(content.gameObject);
            content = UIKit.Stretch(mapArea, "Rooms");

            var session = GameSession.Instance;
            bool any = shown.Count > 0;
            emptyText.gameObject.SetActive(!any);

            string zone = currentRoom != null ? currentRoom.ZoneId : null;
            titleText.text = !string.IsNullOrEmpty(zone) && MapData.Asset != null && session != null && session.HasMap(zone)
                ? MapData.Asset.ZoneName(zone)
                : "";

            playerDot = null;
            bool here = false;
            if (any)
            {
                FitRooms();
                foreach (var r in shown) DrawRoom(r, session != null && session.HasVisited(r.id), session);

                here = player != null && currentRoom != null && shown.Exists(r => r.id == currentRoom.Id);
                if (here) BuildPlayerDot();
            }
            whereText.gameObject.SetActive(any && !here);

            FillSidePanel(session);
        }

        void FitRooms()
        {
            all = shown[0].bounds;
            foreach (var r in shown) all = Union(all, r.bounds);
            all = new Rect(all.x - 2f, all.y - 2f, all.width + 4f, all.height + 4f);

            // The frame has a fixed size, so the area does too (no need to wait for the layout)
            Vector2 size = FrameSize - new Vector2(2f * FramePadding, 2f * FramePadding);
            scale = Mathf.Min(size.x / all.width, size.y / all.height);
            origin = new Vector2((size.x - all.width * scale) / 2f, (size.y - all.height * scale) / 2f);
        }

        /// <summary>Map space (y up) to pixels from the area's bottom-left corner (also y up).</summary>
        Vector2 ToArea(Vector2 p) => origin + (p - all.min) * scale;

        void Box(Rect r, Color c, string name)
        {
            var rt = UIKit.Node(content, name, Vector2.zero, ToArea(r.min),
                                new Vector2(Mathf.Max(1f, r.width * scale), Mathf.Max(1f, r.height * scale)));
            UIKit.AddImage(rt, UIKit.Square, c);
        }

        void DrawRoom(MapRoom r, bool visited, GameSession session)
        {
            // A thin border so rooms read as rooms
            var b = r.bounds;
            float pad = 3f / Mathf.Max(0.0001f, scale);
            Box(new Rect(b.x - pad, b.y - pad, b.width + 2f * pad, b.height + 2f * pad),
                visited ? new Color(0.35f, 0.45f, 0.6f, 1f) : new Color(0.2f, 0.23f, 0.3f, 1f), r.id + " Border");
            Box(b, visited ? roomVisited : roomUnvisited, r.id);

            Color solid = visited ? solidVisited : solidUnvisited;
            foreach (var s in r.solids) Box(s, solid, "Wall");
            foreach (var w in r.breakables)
                if (session == null || !session.IsBroken(w.id)) Box(w.rect, CrackedColor(solid), "Cracked Wall");

            foreach (var bench in r.benches)
            {
                var rt = UIKit.Node(content, "Bench", Vector2.zero, ToArea(bench), new Vector2(BenchSize, BenchSize));
                rt.pivot = new Vector2(0.5f, 0.5f);
                UIKit.AddImage(rt, UIKit.Square, benchColor);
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

        static Rect Union(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
    }
}
