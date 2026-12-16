using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// The map. Press Tab (gamepad Select) to open or close it; the game pauses while it is open.
    /// GDD rule: the map is not revealed automatically. A zone appears only once its map has been found (MapPiece).
    /// Then all its rooms show, brighter where you have been, with benches and your position.
    /// A side panel lists your maps and stolen abilities (with the ability's icon if it has one).
    /// Drawn with IMGUI (on top of the HUD, which hides while the map is open).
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

        static string toast;
        static float toastUntil;

        /// <summary>Short message at the top of the screen (e.g. "Found the map of ...").</summary>
        public static void Notify(string text)
        {
            if (GameHUD.Instance != null)
            {
                GameHUD.Instance.Message(text);
                return;
            }
            toast = text;
            toastUntil = Time.unscaledTime + 3f;
        }

        PlayerInputReader input;
        PlayerController player;
        AbilityController abilities;
        Room currentRoom;
        float savedTimeScale = 1f;
        readonly List<MapRoom> shown = new List<MapRoom>();
        GUIStyle titleStyle, headerStyle, centerStyle;

        void Awake()
        {
            if (worldMap != null) MapData.Asset = worldMap;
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

            if (!input.ConsumeMap()) return;
            if (IsOpen) Close();
            else TryOpen();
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
        }

        void Close()
        {
            Time.timeScale = savedTimeScale;
            IsOpen = false;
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

        // ---------------------------------------------------------------- drawing

        void OnGUI()
        {
            GUI.depth = -500;   // above the other temporary UI, below the room fade
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
                headerStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
                centerStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            }

            if (!IsOpen && !PauseMenu.IsOpen && toast != null && Time.unscaledTime < toastUntil)
            {
                float w = 520f;
                Fill(new Rect((Screen.width - w) / 2f, 20f, w, 32f), new Color(0f, 0f, 0f, 0.7f));
                GUI.Label(new Rect((Screen.width - w) / 2f, 20f, w, 32f), toast, centerStyle);
            }
            if (!IsOpen) return;

            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.02f, 0.03f, 0.05f, 1f));
            GUI.Label(new Rect(30f, 14f, 400f, 32f), "Map", titleStyle);
            GUI.Label(new Rect(30f, Screen.height - 34f, 400f, 24f), "Tab / Select: close");

            const float side = 260f;
            var area = new Rect(30f, 56f, Screen.width - side - 90f, Screen.height - 110f);
            DrawRooms(area);
            DrawSidePanel(new Rect(Screen.width - side - 30f, 56f, side, Screen.height - 110f));
        }

        void DrawRooms(Rect area)
        {
            var session = GameSession.Instance;
            if (shown.Count == 0)
            {
                GUI.Label(area, "You don't have a map of this place yet.\nMaps are found in the world.", centerStyle);
                return;
            }

            // Fit every shown room into the area, keeping proportions
            Rect all = shown[0].bounds;
            foreach (var r in shown) all = Union(all, r.bounds);
            all = new Rect(all.x - 2f, all.y - 2f, all.width + 4f, all.height + 4f);
            float scale = Mathf.Min(area.width / all.width, area.height / all.height);
            var origin = new Vector2(area.x + (area.width - all.width * scale) / 2f, area.y + (area.height - all.height * scale) / 2f);

            Rect ToScreen(Rect r) => new Rect(origin.x + (r.xMin - all.xMin) * scale, origin.y + (all.yMax - r.yMax) * scale,
                                              Mathf.Max(1f, r.width * scale), Mathf.Max(1f, r.height * scale));
            Vector2 PointToScreen(Vector2 p) => new Vector2(origin.x + (p.x - all.xMin) * scale, origin.y + (all.yMax - p.y) * scale);

            foreach (var r in shown)
            {
                bool visited = session != null && session.HasVisited(r.id);
                Fill(ToScreen(r.bounds), visited ? roomVisited : roomUnvisited);

                Color solid = visited ? solidVisited : solidUnvisited;
                foreach (var s in r.solids) Fill(ToScreen(s), solid);
                foreach (var b in r.breakables)
                    if (session == null || !session.IsBroken(b.id)) Fill(ToScreen(b.rect), solid * new Color(1f, 0.8f, 0.6f, 1f));

                foreach (var bench in r.benches)
                {
                    Vector2 p = PointToScreen(bench);
                    Fill(new Rect(p.x - 4f, p.y - 4f, 8f, 8f), benchColor);
                }
            }

            // You are here (blinks)
            if (player != null && currentRoom != null && shown.Exists(r => r.id == currentRoom.Id))
            {
                if ((int)(Time.unscaledTime * 3f) % 2 == 0)
                {
                    Vector2 p = PointToScreen((Vector2)player.transform.position + currentRoom.MapOffset);
                    Fill(new Rect(p.x - 5f, p.y - 5f, 10f, 10f), playerColor);
                }
            }
            else
            {
                GUI.Label(new Rect(area.x, area.yMax - 24f, area.width, 24f), "You are somewhere that isn't on your maps.");
            }
        }

        void DrawSidePanel(Rect panel)
        {
            var session = GameSession.Instance;
            float y = panel.y;

            GUI.Label(new Rect(panel.x, y, panel.width, 24f), "Maps", headerStyle);
            y += 24f;
            if (session == null || session.MapZones.Count == 0)
            {
                GUI.Label(new Rect(panel.x, y, panel.width, 22f), "none yet");
                y += 22f;
            }
            else
            {
                foreach (var zone in session.MapZones)
                {
                    GUI.Label(new Rect(panel.x, y, panel.width, 22f), MapData.Asset != null ? MapData.Asset.ZoneName(zone) : zone);
                    y += 22f;
                }
            }

            y += 16f;
            GUI.Label(new Rect(panel.x, y, panel.width, 24f), "Stolen abilities", headerStyle);
            y += 26f;
            bool any = false;
            if (abilities != null)
            {
                foreach (var data in abilities.UnlockedAbilities)
                {
                    any = true;
                    var iconRect = new Rect(panel.x, y, 28f, 28f);
                    if (data.icon != null) DrawSprite(iconRect, data.icon);
                    else Fill(iconRect, new Color(0.6f, 0.6f, 0.65f, 1f));
                    GUI.Label(new Rect(panel.x + 36f, y + 4f, panel.width - 36f, 24f),
                              string.IsNullOrEmpty(data.displayName) ? data.name : data.displayName);
                    y += 34f;
                }
            }
            if (!any) GUI.Label(new Rect(panel.x, y, panel.width, 22f), "none yet");
        }

        static Rect Union(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void DrawSprite(Rect r, Sprite sprite)
        {
            var tex = sprite.texture;
            var tr = sprite.textureRect;
            GUI.DrawTextureWithTexCoords(r, tex, new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height));
        }
    }
}
