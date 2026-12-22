using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Shiftshape
{
    /// <summary>
    /// Fast travel between benches. A Bench opens it after resting, once two or more benches are known:
    /// a list of every bench rested at (with its zone), the one you sit at marked "You are here".
    /// Choosing another bench takes you to its room, sets it as your respawn point and saves.
    /// Keyboard (W/S or arrows, Enter or Space, Esc to stay), gamepad (stick or D-pad, A, B) and mouse.
    /// The game stops while it is open. Built from code each time it opens; nothing to set up in a scene.
    /// </summary>
    public class TravelMenu : MonoBehaviour
    {
        public static bool IsOpen => instance != null;

        /// <summary>True while open and on the frame it closed, so the Esc that closes it doesn't also pause.</summary>
        public static bool JustUsed => IsOpen || Time.frameCount <= closedFrame + 1;

        static TravelMenu instance;
        static int closedFrame = -10;

        const float RowHeight = 72f;
        static readonly Color Accent = new Color(0.45f, 0.95f, 0.85f, 1f);
        static readonly Color ItemColor = new Color(0.62f, 0.66f, 0.72f, 1f);
        static readonly Color ZoneColor = new Color(1f, 0.82f, 0.30f, 0.85f);

        readonly List<BenchSpot> spots = new List<BenchSpot>();
        RectTransform[] rows;
        Text[] names;
        RectTransform highlight;
        int selected, here, stickDir;
        float savedTimeScale = 1f;
        PlayerHealth player;

        /// <summary>Opens the list. hereScene / herePoint: the bench the player sits at.</summary>
        public static void Show(IReadOnlyList<BenchSpot> benches, string hereScene, Vector2 herePoint, PlayerHealth player)
        {
            if (IsOpen || benches == null || benches.Count == 0) return;
            var go = new GameObject("Travel Menu");
            instance = go.AddComponent<TravelMenu>();
            instance.Open(benches, hereScene, herePoint, player);
        }

        /// <summary>"Shiftshape-MossyWell" -> "Mossy Well", "Shiftshape-Room02" -> "Room 02".</summary>
        public static string PrettyName(string scene)
        {
            if (string.IsNullOrEmpty(scene)) return "Bench";
            string s = scene.StartsWith("Shiftshape-") ? scene.Substring("Shiftshape-".Length) : scene;
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (i > 0)
                {
                    char p = s[i - 1];
                    bool upper = char.IsUpper(c) && !char.IsUpper(p);
                    bool digit = char.IsDigit(c) && !char.IsDigit(p);
                    if ((upper || digit) && p != ' ') sb.Append(' ');
                }
                sb.Append(c == '_' || c == '-' ? ' ' : c);
            }
            return sb.ToString();
        }

        void Open(IReadOnlyList<BenchSpot> benches, string hereScene, Vector2 herePoint, PlayerHealth who)
        {
            player = who;
            here = -1;
            float best = float.MaxValue;
            foreach (var b in benches)
            {
                if (b == null || string.IsNullOrEmpty(b.scene)) continue;
                if (b.scene == hereScene)
                {
                    float d = (new Vector2(b.x, b.y) - herePoint).sqrMagnitude;
                    if (d < best) { best = d; here = spots.Count; }
                }
                spots.Add(b);
            }
            selected = Mathf.Max(0, here);

            Build();
            savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            RefreshSelection();
        }

        void Close()
        {
            if (instance != this) return;
            instance = null;
            closedFrame = Time.frameCount;
            Time.timeScale = savedTimeScale;
            PlayerInputReader.SuppressPresses();   // the key that closed the menu must not also jump or attack
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (instance == this)   // removed some other way (scene change): don't leave the game stopped
            {
                instance = null;
                closedFrame = Time.frameCount;
                Time.timeScale = savedTimeScale;
            }
        }

        // ================================================================ building

        void Build()
        {
            var canvas = UIKit.CreateCanvas(transform, "Travel Canvas", 110);
            UIKit.AddImage(UIKit.Stretch(canvas.transform, "Dim"), UIKit.Square, new Color(0.01f, 0.02f, 0.04f, 0.6f));

            float height = 190f + spots.Count * RowHeight;
            var panel = UIKit.Node(canvas.transform, "Travel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, height));
            var back = UIKit.Stretch(panel, "Panel");
            back.offsetMin = new Vector2(-30f, -30f);
            back.offsetMax = new Vector2(30f, 20f);
            UIKit.AddImage(back, UIKit.Square, new Color(0.03f, 0.04f, 0.07f, 0.95f));
            var line = UIKit.Stretch(back, "Top Line");
            line.anchorMin = new Vector2(0f, 1f);
            line.pivot = new Vector2(0.5f, 1f);
            line.sizeDelta = new Vector2(0f, 3f);
            UIKit.AddImage(line, UIKit.Square, new Color(Accent.r, Accent.g, Accent.b, 0.8f));

            UIKit.AddText(panel, "Title", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(900f, 90f),
                          "Travel", 64, TextAnchor.MiddleCenter, Color.white);

            highlight = UIKit.Node(panel, "Highlight", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(780f, 64f));
            UIKit.AddImage(highlight, UIKit.Square, new Color(1f, 1f, 1f, 0.1f));
            UIKit.AddImage(highlight, "Bar", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 64f), UIKit.Square, Accent);

            var zones = MapData.Asset;
            rows = new RectTransform[spots.Count];
            names = new Text[spots.Count];
            for (int i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                rows[i] = UIKit.Node(panel, "Bench " + i, new Vector2(0.5f, 1f), new Vector2(0f, -130f - i * RowHeight), new Vector2(780f, 64f));
                string label = string.IsNullOrEmpty(s.name) ? PrettyName(s.scene) : s.name;
                names[i] = UIKit.AddText(rows[i], "Name", new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(440f, 60f),
                                         label, 34, TextAnchor.MiddleLeft, ItemColor);
                string zone = i == here ? "You are here"
                            : zones != null && !string.IsNullOrEmpty(s.zoneId) ? zones.ZoneName(s.zoneId) : s.zoneId ?? "";
                UIKit.AddText(rows[i], "Zone", new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(300f, 60f),
                              zone, 24, TextAnchor.MiddleRight, i == here ? Accent : ZoneColor);
            }

            UIKit.AddText(panel, "Hint", new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(860f, 30f),
                          "W/S, arrows or D-pad to choose  -  Enter / Space / A to travel  -  Esc / B to stay",
                          20, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.55f));
        }

        // ================================================================ input

        void Update()
        {
            if (MenuInput.Back())
            {
                Sfx.Play("ui_back", 1f, 0f, ui: true);
                Close();
                return;
            }

            int was = selected;
            int move = MenuInput.Step(ref stickDir);
            if (move != 0) selected = (selected + move + spots.Count) % spots.Count;

            bool confirm = MenuInput.Confirm();
            int hovered = MenuInput.MouseOver(rows, rows.Length, out bool moved, out bool clicked);
            if (hovered >= 0 && (moved || clicked)) selected = hovered;
            if (hovered >= 0 && clicked) confirm = true;
            if (selected != was) Sfx.Play("ui_move", 1f, 0f, ui: true);

            if (confirm)
            {
                Sfx.Play(selected == here ? "ui_back" : "ui_confirm", 1f, 0f, ui: true);
                Choose(selected);
                return;
            }
            RefreshSelection();
        }

        void Choose(int index)
        {
            var spot = spots[index];
            Close();
            if (index == here || player == null) return;

            var transition = RoomTransition.Instance;
            if (transition == null || !Application.CanStreamedLevelBeLoaded(spot.scene))
            {
                Debug.LogWarning($"TravelMenu: can't travel to '{spot.scene}' (no RoomTransition, or the scene isn't in the build list).");
                return;
            }

            var point = new Vector3(spot.x, spot.y, player.transform.position.z);
            player.SetSpawnPoint(point, spot.scene);   // you rest at the bench you travel to
            player.RestoreFull();
            if (GameSession.Instance != null) GameSession.Instance.SaveNow();
            transition.LoadAt(spot.scene, point);
        }

        void RefreshSelection()
        {
            for (int i = 0; i < names.Length; i++)
                names[i].color = i == selected ? Color.white : ItemColor;
            highlight.anchoredPosition = rows[selected].anchoredPosition;
        }
    }
}
