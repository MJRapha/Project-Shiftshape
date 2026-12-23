using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Shiftshape
{
    /// <summary>
    /// The Settings page, opened from the title screen and the pause menu: Music volume, Sound volume, Fullscreen,
    /// Screen Shake, Back. Every change applies at once and is remembered (PlayerPrefs) for next time.
    /// Keyboard: W/S or arrows to choose, A/D or arrows to change, Enter / Space to toggle, Esc to go back.
    /// Gamepad: stick or D-pad, A, B. Mouse: click a bar to set it, click a toggle to flip it.
    /// Built by the menu that owns it (SettingsMenu.Create) inside that menu's canvas.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        public bool IsOpen => panel != null && panel.gameObject.activeSelf;
        /// <summary>Open, or closed this frame or the last: the owner must not also act on the key that closed it.</summary>
        public bool Busy => IsOpen || Time.frameCount <= closedFrame + 1;

        enum Row { Music, Sound, Fullscreen, Shake, Back }
        static readonly string[] Labels = { "Music", "Sound Effects", "Fullscreen", "Screen Shake", "Back" };
        const int Rows = 5;
        const float RowHeight = 80f;
        const int BarSteps = 10;
        static readonly Color Accent = new Color(0.45f, 0.95f, 0.85f, 1f);
        static readonly Color ItemColor = new Color(0.62f, 0.66f, 0.72f, 1f);

        RectTransform panel, highlight;
        readonly RectTransform[] rows = new RectTransform[Rows];
        readonly Text[] labels = new Text[Rows];
        readonly Text[] values = new Text[Rows];
        readonly RectTransform[] bars = new RectTransform[2];
        readonly Image[][] barCells = new Image[2][];
        int selected, stickY, stickX, closedFrame = -10;

        /// <summary>Builds the page (hidden) inside `parent` (the owner's canvas), `y` pixels from the screen's centre.</summary>
        public static SettingsMenu Create(Transform parent, float y = 0f)
        {
            var go = new GameObject("Settings", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var menu = go.AddComponent<SettingsMenu>();
            menu.Build((RectTransform)go.transform);
            menu.panel.anchoredPosition = new Vector2(0f, y);
            menu.panel.gameObject.SetActive(false);
            return menu;
        }

        public void Open()
        {
            selected = 0;
            panel.gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            panel.gameObject.SetActive(false);
            closedFrame = Time.frameCount;
        }

        // ================================================================ building

        void Build(RectTransform root)
        {
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;

            panel = UIKit.Node(root, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 190f + Rows * RowHeight));
            var back = UIKit.Stretch(panel, "Card");
            back.offsetMin = new Vector2(-30f, -30f);
            back.offsetMax = new Vector2(30f, 20f);
            UIKit.AddImage(back, UIKit.Square, new Color(0.03f, 0.04f, 0.07f, 0.97f));
            var line = UIKit.Stretch(back, "Top Line");
            line.anchorMin = new Vector2(0f, 1f);
            line.pivot = new Vector2(0.5f, 1f);
            line.sizeDelta = new Vector2(0f, 3f);
            UIKit.AddImage(line, UIKit.Square, new Color(Accent.r, Accent.g, Accent.b, 0.8f));

            var top = new Vector2(0.5f, 1f);
            UIKit.AddText(panel, "Title", top, Vector2.zero, new Vector2(1000f, 90f), "Settings", 60, TextAnchor.MiddleCenter, Color.white);

            highlight = UIKit.Node(panel, "Highlight", top, Vector2.zero, new Vector2(900f, 64f));
            UIKit.AddImage(highlight, UIKit.Square, new Color(1f, 1f, 1f, 0.08f));
            UIKit.AddImage(highlight, "Bar", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 64f), UIKit.Square, Accent);

            for (int i = 0; i < Rows; i++)
            {
                rows[i] = UIKit.Node(panel, Labels[i], top, new Vector2(0f, -120f - i * RowHeight), new Vector2(900f, 64f));
                bool isBack = i == (int)Row.Back;
                labels[i] = UIKit.AddText(rows[i], "Label", isBack ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 0.5f),
                                          isBack ? Vector2.zero : new Vector2(30f, 0f), new Vector2(isBack ? 400f : 360f, 60f),
                                          Labels[i], 34, isBack ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft, ItemColor);
                if (isBack) continue;

                values[i] = UIKit.AddText(rows[i], "Value", new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(120f, 60f),
                                          "", 30, TextAnchor.MiddleRight, Color.white);
                if (i <= (int)Row.Sound)
                {
                    // a bar of cells for the volume
                    var bar = UIKit.Node(rows[i], "Bar", new Vector2(0f, 0.5f), new Vector2(400f, 0f), new Vector2(BarSteps * 34f, 28f));
                    bar.pivot = new Vector2(0f, 0.5f);
                    bars[i] = bar;
                    barCells[i] = new Image[BarSteps];
                    for (int c = 0; c < BarSteps; c++)
                        barCells[i][c] = UIKit.AddImage(bar, "Cell " + c, new Vector2(0f, 0.5f), new Vector2(c * 34f + 15f, 0f),
                                                        new Vector2(28f, 28f), UIKit.Square, Color.white);
                }
            }

            UIKit.AddText(panel, "Hint", new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(960f, 30f),
                          "W/S to choose  -  A/D or arrows to change  -  Enter / A to toggle  -  Esc / B to go back",
                          20, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.55f));
        }

        // ================================================================ input

        void Update()
        {
            if (!IsOpen) return;

            if (MenuInput.Back())
            {
                Sfx.Play("ui_back", 1f, 0f, ui: true);
                Close();
                return;
            }

            int was = selected;
            int move = MenuInput.Step(ref stickY);
            if (move != 0) selected = (selected + move + Rows) % Rows;
            int hovered = MenuInput.MouseOver(rows, Rows, out bool moved, out bool clicked);
            if (hovered >= 0 && (moved || clicked)) selected = hovered;
            if (selected != was) Sfx.Play("ui_move", 1f, 0f, ui: true);

            var row = (Row)selected;
            int side = SideStep();
            bool confirm = MenuInput.Confirm() || (hovered >= 0 && clicked);

            switch (row)
            {
                case Row.Music:
                case Row.Sound:
                    int i = (int)row;
                    float v = Get(row);
                    if (side != 0) v = Mathf.Clamp01(Mathf.Round(v * BarSteps + side) / BarSteps);
                    else if (clicked && hovered == i) v = BarValueUnderMouse(i, v);
                    if (!Mathf.Approximately(v, Get(row)))
                    {
                        Set(row, v);
                        // a sample at the new level (music needs no sample: it is playing)
                        if (row == Row.Sound) Sfx.Play("ui_confirm", 1f, 0f, ui: true);
                        else Sfx.Play("ui_move", 1f, 0f, ui: true);
                    }
                    break;
                case Row.Fullscreen:
                case Row.Shake:
                    if (side != 0 || confirm)
                    {
                        Toggle(row);
                        Sfx.Play("ui_confirm", 1f, 0f, ui: true);
                    }
                    break;
                case Row.Back:
                    if (confirm)
                    {
                        Sfx.Play("ui_back", 1f, 0f, ui: true);
                        Close();
                        return;
                    }
                    break;
            }
            Refresh();
        }

        /// <summary>-1 left, 1 right, 0 none (A/D, arrows, D-pad, stick: one step per push).</summary>
        int SideStep()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            int step = 0;
            if (kb != null)
            {
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) step = -1;
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) step = 1;
            }
            if (pad != null)
            {
                if (pad.dpad.left.wasPressedThisFrame) step = -1;
                if (pad.dpad.right.wasPressedThisFrame) step = 1;
                float x = pad.leftStick.x.ReadValue();
                int dir = x > 0.6f ? 1 : x < -0.6f ? -1 : 0;
                if (dir != 0 && dir != stickX) step = dir;
                if (Mathf.Abs(x) < 0.3f || dir != 0) stickX = dir;
            }
            return step;
        }

        float BarValueUnderMouse(int i, float fallback)
        {
            var mouse = Mouse.current;
            if (mouse == null || bars[i] == null) return fallback;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(bars[i], mouse.position.ReadValue(), null, out Vector2 local))
                return fallback;
            if (local.x < -20f) return fallback;   // clicked the label, not the bar
            return Mathf.Clamp01(Mathf.Ceil(local.x / (BarSteps * 34f) * BarSteps) / BarSteps);
        }

        // ================================================================ values

        static float Get(Row row) => row == Row.Music ? Music.Volume : Sfx.Volume;

        static void Set(Row row, float v)
        {
            if (row == Row.Music) Music.Volume = v;
            else Sfx.Volume = v;
            PlayerPrefs.Save();
        }

        static void Toggle(Row row)
        {
            if (row == Row.Fullscreen) Screen.fullScreen = !Screen.fullScreen;   // no effect inside the Editor's Game view
            else GameSettings.ScreenShake = !GameSettings.ScreenShake;
            PlayerPrefs.Save();
        }

        void Refresh()
        {
            for (int i = 0; i < Rows; i++)
                labels[i].color = i == selected ? Color.white : ItemColor;
            highlight.anchoredPosition = rows[selected].anchoredPosition;

            for (int i = 0; i < 2; i++)
            {
                float v = Get((Row)i);
                int lit = Mathf.RoundToInt(v * BarSteps);
                for (int c = 0; c < BarSteps; c++)
                    barCells[i][c].color = c < lit ? Accent : new Color(1f, 1f, 1f, 0.12f);
                values[i].text = Mathf.RoundToInt(v * 100f) + "%";
            }
            values[(int)Row.Fullscreen].text = Screen.fullScreen ? "On" : "Off";
            values[(int)Row.Shake].text = GameSettings.ScreenShake ? "On" : "Off";
        }
    }

    /// <summary>Settings other than volume, remembered in PlayerPrefs.</summary>
    public static class GameSettings
    {
        static int shake = -1;

        /// <summary>Camera shake on hits, slams and the like. On by default.</summary>
        public static bool ScreenShake
        {
            get
            {
                if (shake < 0) shake = PlayerPrefs.GetInt("screen_shake", 1);
                return shake == 1;
            }
            set
            {
                shake = value ? 1 : 0;
                PlayerPrefs.SetInt("screen_shake", shake);
            }
        }
    }
}
