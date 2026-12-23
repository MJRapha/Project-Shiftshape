using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Shiftshape
{
    /// <summary>
    /// Pause menu: Esc or P / gamepad Start. Resume, Settings (SettingsMenu: volumes, fullscreen, screen shake),
    /// Controls (the key list), Main Menu (back to the title screen), Quit Game.
    /// Keyboard (W/S or arrows, Enter or Space), gamepad (stick or D-pad, A to choose, B to go back) and mouse all work.
    /// The game stops while it is open. Built from code; put it on the UI object that survives room loads (UIForNow).
    /// Progress is saved at benches only, so Main Menu and Quit Game lose what happened since the last bench.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        [SerializeField] Color selectedColor = Color.white;
        [SerializeField] Color itemColor = new Color(0.62f, 0.66f, 0.72f, 1f);
        [Tooltip("Scene with the title screen (and the Player, camera and UI): Main Menu reloads it.")]
        [SerializeField] string titleScene = "Shiftshape-Level1";

        static readonly string[] Items = { "Resume", "Settings", "Controls", "Main Menu", "Quit Game" };

        static readonly string[,] ControlsList =
        {
            { "Move",            "A / D  or  arrows",  "Left stick" },
            { "Aim up / down",   "W / S  or  arrows",  "Left stick / D-pad" },
            { "Jump",            "Space",             "A" },
            { "Attack",          "J",                 "X" },
            { "Heal (hold)",     "K",                 "LB" },
            { "Absorb (hold)",   "E",                 "B" },
            { "Dash",            "Left Shift  or  L", "RB" },
            { "Shift Form (tap / hold: wheel)", "Q",   "LT" },
            { "Rest / Enter",    "F",                 "Y" },
            { "Map",             "Tab",               "View / Select" },
            { "Pause",           "Esc  or  P",        "Start / Menu" },
        };

        Canvas canvas;
        SettingsMenu settings;
        RectTransform mainPanel, controlsPanel;
        RectTransform highlight;
        readonly Text[] itemTexts = new Text[Items.Length];
        readonly RectTransform[] itemRects = new RectTransform[Items.Length];

        int selected;
        bool showingControls;
        float savedTimeScale = 1f;
        float openRequestedAt = -10f;
        int stickDir;   // -1, 0, 1: last stick direction, so holding the stick moves one step

        void Awake()
        {
            Build();
            canvas.gameObject.SetActive(false);
        }

        void OnDisable()
        {
            if (IsOpen) Close();
        }

        // ================================================================ building

        void Build()
        {
            canvas = UIKit.CreateCanvas(transform, "Pause Canvas", 100);

            UIKit.AddImage(UIKit.Stretch(canvas.transform, "Dim"), UIKit.Square, new Color(0.01f, 0.02f, 0.04f, 0.6f));

            // ---- main list
            mainPanel = UIKit.Node(canvas.transform, "Main", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 620f));
            Panel(mainPanel);
            UIKit.AddText(mainPanel, "Title", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(900f, 90f),
                          "Paused", 64, TextAnchor.MiddleCenter, Color.white);

            highlight = UIKit.Node(mainPanel, "Highlight", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(380f, 64f));
            UIKit.AddImage(highlight, UIKit.Square, new Color(1f, 1f, 1f, 0.1f));
            UIKit.AddImage(highlight, "Bar", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 64f), UIKit.Square,
                           new Color(0.45f, 0.95f, 0.85f, 1f));

            for (int i = 0; i < Items.Length; i++)
            {
                itemRects[i] = UIKit.Node(mainPanel, Items[i], new Vector2(0.5f, 1f), new Vector2(0f, -150f - i * 80f), new Vector2(380f, 64f));
                itemTexts[i] = UIKit.AddText(itemRects[i], Items[i], 36, TextAnchor.MiddleCenter, itemColor);
            }

            UIKit.AddText(mainPanel, "Hint", new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(860f, 30f),
                          "W/S, arrows or D-pad to choose  -  Enter / Space / A to select  -  Esc / B to resume",
                          20, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.55f));

            settings = SettingsMenu.Create(canvas.transform);

            // ---- controls page
            int rows = ControlsList.GetLength(0);
            controlsPanel = UIKit.Node(canvas.transform, "Controls", new Vector2(0.5f, 0.5f), Vector2.zero,
                                       new Vector2(1100f, 170f + rows * 52f));
            Panel(controlsPanel);
            UIKit.AddText(controlsPanel, "Title", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1100f, 80f),
                          "Controls", 54, TextAnchor.MiddleCenter, Color.white);

            var header = new Color(0.45f, 0.95f, 0.85f, 1f);
            UIKit.AddText(controlsPanel, "Keyboard", new Vector2(0f, 1f), new Vector2(380f, -90f), new Vector2(360f, 40f),
                          "Keyboard", 26, TextAnchor.MiddleLeft, header);
            UIKit.AddText(controlsPanel, "Gamepad", new Vector2(0f, 1f), new Vector2(760f, -90f), new Vector2(340f, 40f),
                          "Gamepad", 26, TextAnchor.MiddleLeft, header);

            for (int r = 0; r < rows; r++)
            {
                float y = -140f - r * 52f;
                if (r % 2 == 0)
                    UIKit.AddImage(controlsPanel, "Row " + r, new Vector2(0.5f, 1f), new Vector2(0f, y + 4f), new Vector2(1060f, 50f),
                                   UIKit.Square, new Color(1f, 1f, 1f, 0.04f));
                UIKit.AddText(controlsPanel, "Action", new Vector2(0f, 1f), new Vector2(40f, y), new Vector2(330f, 42f),
                              ControlsList[r, 0], 26, TextAnchor.MiddleLeft, Color.white);
                UIKit.AddText(controlsPanel, "Key", new Vector2(0f, 1f), new Vector2(380f, y), new Vector2(370f, 42f),
                              ControlsList[r, 1], 26, TextAnchor.MiddleLeft, itemColor);
                UIKit.AddText(controlsPanel, "Pad", new Vector2(0f, 1f), new Vector2(760f, y), new Vector2(330f, 42f),
                              ControlsList[r, 2], 26, TextAnchor.MiddleLeft, itemColor);
            }

            UIKit.AddText(controlsPanel, "Back", new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(900f, 40f),
                          "Esc / B / Enter: back", 22, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.55f));
        }

        /// <summary>A solid dark card behind a page, so the level behind never makes the text hard to read.</summary>
        static void Panel(RectTransform page)
        {
            var back = UIKit.Stretch(page, "Panel");
            back.offsetMin = new Vector2(-30f, -30f);
            back.offsetMax = new Vector2(30f, 20f);
            UIKit.AddImage(back, UIKit.Square, new Color(0.03f, 0.04f, 0.07f, 0.95f));
            var line = UIKit.Stretch(back, "Top Line");   // accent line along the top edge
            line.anchorMin = new Vector2(0f, 1f);
            line.pivot = new Vector2(0.5f, 1f);
            line.sizeDelta = new Vector2(0f, 3f);
            UIKit.AddImage(line, UIKit.Square, new Color(0.45f, 0.95f, 0.85f, 0.8f));
        }

        // ================================================================ open / close

        void Open()
        {
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            IsOpen = true;
            selected = 0;
            Sfx.Play("pause", 1f, 0f, ui: true);
            if (settings.IsOpen) settings.Close();
            ShowControls(false);
            canvas.gameObject.SetActive(true);
        }

        void Close()
        {
            Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
            AudioListener.pause = false;
            IsOpen = false;
            canvas.gameObject.SetActive(false);
            PlayerInputReader.SuppressPresses();   // the key that closed the menu must not also jump or attack
        }

        void ShowControls(bool show)
        {
            showingControls = show;
            mainPanel.gameObject.SetActive(!show && !settings.IsOpen);
            controlsPanel.gameObject.SetActive(show);
        }

        bool CanOpen()
        {
            if (MapScreen.IsOpen || TitleScreen.IsOpen) return false;
            var transition = RoomTransition.Instance;
            if (transition != null && transition.IsBusy) return false;
            return Time.timeScale > 0f;   // 0 = a hit stop: open right after it
        }

        // ================================================================ input

        void Update()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;

            bool pausePressed = (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)) || (pad != null && pad.startButton.wasPressedThisFrame);

            if (!IsOpen)
            {
                // The Esc / B that closes the travel menu must not open this one too
                if (pausePressed && !TravelMenu.JustUsed) openRequestedAt = Time.unscaledTime;
                // A press during a hit stop waits for it to end (hit stops last a few hundredths of a second)
                if (Time.unscaledTime - openRequestedAt < 0.25f && CanOpen())
                {
                    openRequestedAt = -10f;
                    Open();
                }
                return;
            }

            // The Settings page handles its own keys; its Esc must not close this menu too
            if (settings.Busy)
            {
                mainPanel.gameObject.SetActive(!settings.IsOpen);
                return;
            }

            bool back = pausePressed || (pad != null && pad.buttonEast.wasPressedThisFrame);
            bool confirm = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) ||
                           (pad != null && pad.buttonSouth.wasPressedThisFrame);

            if (showingControls)
            {
                if (back || confirm || ClickedAnywhere())
                {
                    Sfx.Play("ui_back", 1f, 0f, ui: true);
                    ShowControls(false);
                }
                return;
            }

            if (back)
            {
                Sfx.Play("ui_back", 1f, 0f, ui: true);
                Close();
                return;
            }

            int was = selected;
            int move = NavigationStep(kb, pad);
            if (move != 0) selected = (selected + move + Items.Length) % Items.Length;

            // The mouse only takes over when it moves or clicks, so a resting cursor doesn't fight the keys
            int hovered = MouseItem(out bool moved, out bool clicked);
            if (hovered >= 0 && (moved || clicked)) selected = hovered;
            if (hovered >= 0 && clicked) confirm = true;
            if (selected != was) Sfx.Play("ui_move", 1f, 0f, ui: true);

            if (confirm)
            {
                Sfx.Play("ui_confirm", 1f, 0f, ui: true);
                Choose(selected);
            }
            if (IsOpen && !showingControls) RefreshSelection();
        }

        void Choose(int index)
        {
            switch (index)
            {
                case 0: Close(); break;
                case 1: mainPanel.gameObject.SetActive(false); settings.Open(); break;
                case 2: ShowControls(true); break;
                case 3: ReturnToTitle(); break;
                case 4: Quit(); break;
            }
        }

        static void Quit() => MenuInput.QuitGame();

        /// <summary>Back to the title screen: drop the kept objects and reload the first scene fresh.</summary>
        void ReturnToTitle()
        {
            Close();
            Time.timeScale = 1f;
            PersistentObject.DestroyAll();
            UnityEngine.SceneManagement.SceneManager.LoadScene(titleScene);
        }

        void RefreshSelection()
        {
            for (int i = 0; i < Items.Length; i++)
                itemTexts[i].color = i == selected ? selectedColor : itemColor;
            highlight.anchoredPosition = itemRects[selected].anchoredPosition;
        }

        int NavigationStep(Keyboard kb, Gamepad pad)
        {
            int step = 0;
            if (kb != null)
            {
                if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) step = -1;
                if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) step = 1;
            }
            if (pad != null)
            {
                if (pad.dpad.up.wasPressedThisFrame) step = -1;
                if (pad.dpad.down.wasPressedThisFrame) step = 1;

                float y = pad.leftStick.y.ReadValue();
                int dir = y > 0.6f ? -1 : y < -0.6f ? 1 : 0;
                if (dir != 0 && dir != stickDir) step = dir;
                if (Mathf.Abs(y) < 0.3f || dir != 0) stickDir = dir;
            }
            return step;
        }

        int MouseItem(out bool moved, out bool clicked)
        {
            moved = clicked = false;
            var mouse = Mouse.current;
            if (mouse == null) return -1;
            moved = mouse.delta.ReadValue().sqrMagnitude > 0f;
            clicked = mouse.leftButton.wasPressedThisFrame;
            Vector2 pos = mouse.position.ReadValue();
            for (int i = 0; i < itemRects.Length; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(itemRects[i], pos, null)) return i;
            return -1;
        }

        static bool ClickedAnywhere()
        {
            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame;
        }
    }
}
