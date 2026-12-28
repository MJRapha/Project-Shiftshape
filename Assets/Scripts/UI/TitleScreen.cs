using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Shiftshape
{
    /// <summary>
    /// The title screen, shown when the game starts: Continue (only with a save), New Game, Training Area (hidden
    /// unless Show Training Area is ticked), Settings, Quit.
    /// - Continue: back to the last bench, with everything saved.
    /// - New Game: starts in the Dewfall Glade. If there is a save, it asks first, then erases it.
    /// - Training Area: the Level1 test area with all three donor enemies, from scratch. Nothing is saved there.
    /// The game is stopped while it is open; GameSession waits for the choice.
    /// Built from code; put it on the UI object that survives room loads (UIForNow), next to PauseMenu.
    /// </summary>
    public class TitleScreen : MonoBehaviour
    {
        /// <summary>True from the first frame until a choice is made.</summary>
        public static bool IsOpen { get; private set; }

        [SerializeField] string gameTitle = "SHIFTSHAPE";
        [SerializeField] string kicker = "PROJECT";
        [SerializeField] string tagline = "Every power you have, you took from something else.";
        [Tooltip("Show Training Area (the Level1 test area) in the menu. Hidden for now; tick it to bring it back.")]
        [SerializeField] bool showTrainingArea = false;
        [SerializeField] Color backColor = new Color(0.02f, 0.04f, 0.05f, 1f);
        [SerializeField] Color accentColor = new Color(0.45f, 0.95f, 0.85f, 1f);
        [SerializeField] Color selectedColor = Color.white;
        [SerializeField] Color itemColor = new Color(0.62f, 0.66f, 0.72f, 1f);

        enum Item { Continue, NewGame, Training, Settings, Quit }

        const int MaxItems = 5;
        const float ItemHeight = 70f;

        Canvas canvas;
        SettingsMenu settings;
        RectTransform menu, confirmPanel, highlight, confirmHighlight;
        readonly RectTransform[] itemRects = new RectTransform[MaxItems];
        readonly Text[] itemTexts = new Text[MaxItems];
        readonly RectTransform[] confirmRects = new RectTransform[2];
        readonly Text[] confirmTexts = new Text[2];
        Text noteText;
        readonly List<Item> items = new List<Item>();
        readonly List<RectTransform> drops = new List<RectTransform>();

        int selected, confirmSelected;
        bool confirming;
        int stickDir;
        bool owner;   // this copy opened the title (only it closes it)

        void Awake()
        {
            owner = true;
            IsOpen = true;   // set before GameSession.Start, so it waits for the choice
            Time.timeScale = 0f;
            AudioListener.pause = true;
            Music.Play("title", 1f);
            Build();
        }

        void Start()
        {
            var session = GameSession.Instance;
            items.Clear();
            if (session != null && session.HasSave) items.Add(Item.Continue);
            items.Add(Item.NewGame);
            if (showTrainingArea) items.Add(Item.Training);
            items.Add(Item.Settings);
            items.Add(Item.Quit);

            for (int i = 0; i < MaxItems; i++)
            {
                bool used = i < items.Count;
                itemRects[i].gameObject.SetActive(used);
                if (used) itemTexts[i].text = Label(items[i]);
            }
            selected = 0;
            ShowConfirm(false);
            Refresh();
        }

        void OnDestroy()
        {
            if (owner && IsOpen) Close();
        }

        static string Label(Item item)
        {
            switch (item)
            {
                case Item.Continue: return "Continue";
                case Item.NewGame: return "New Game";
                case Item.Training: return "Training Area";
                case Item.Settings: return "Settings";
                default: return "Quit";
            }
        }

        static string Note(Item item)
        {
            switch (item)
            {
                case Item.Continue: return "Back to your last bench.";
                case Item.NewGame: return "Wake up in the Dewfall Glade.";
                case Item.Training: return "Every donor enemy in one place, from scratch. Nothing here is saved.";
                case Item.Settings: return "Music and sound volume, fullscreen, screen shake.";
                default: return "Close the game.";
            }
        }

        // ================================================================ building

        void Build()
        {
            canvas = UIKit.CreateCanvas(transform, "Title Canvas", 200);
            UIKit.AddImage(UIKit.Stretch(canvas.transform, "Back"), UIKit.Square, backColor);

            // Falling dew drops behind the title
            for (int i = 0; i < 26; i++)
            {
                float size = Random.Range(6f, 16f);
                var drop = UIKit.Node(canvas.transform, "Drop", new Vector2(Random.value, Random.value), Vector2.zero, new Vector2(size, size * 1.4f));
                UIKit.AddImage(drop, UIKit.Circle, new Color(accentColor.r, accentColor.g, accentColor.b, Random.Range(0.05f, 0.18f)));
                drops.Add(drop);
            }

            var top = new Vector2(0.5f, 1f);
            // Jersey 10's capitals sit in the middle of each text box, so the line goes clearly below the title's box centre
            UIKit.AddText(canvas.transform, "Kicker", top, new Vector2(0f, -175f), new Vector2(1200f, 50f),
                          kicker, 34, TextAnchor.MiddleCenter, accentColor);
            UIKit.AddText(canvas.transform, "Title", top, new Vector2(0f, -200f), new Vector2(1600f, 180f),
                          gameTitle, 130, TextAnchor.MiddleCenter, Color.white);
            UIKit.AddImage(canvas.transform, "Line", top, new Vector2(0f, -360f), new Vector2(620f, 3f), UIKit.Square,
                           new Color(accentColor.r, accentColor.g, accentColor.b, 0.8f));
            UIKit.AddText(canvas.transform, "Tagline", top, new Vector2(0f, -372f), new Vector2(1400f, 44f),
                          tagline, 28, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.6f));

            // ---- menu
            menu = UIKit.Node(canvas.transform, "Menu", new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(520f, MaxItems * ItemHeight));
            highlight = Highlight(menu);
            for (int i = 0; i < MaxItems; i++)
            {
                itemRects[i] = UIKit.Node(menu, "Item " + i, top, new Vector2(0f, -i * ItemHeight), new Vector2(460f, 60f));
                itemTexts[i] = UIKit.AddText(itemRects[i], "Item", 38, TextAnchor.MiddleCenter, itemColor);
            }
            noteText = UIKit.AddText(canvas.transform, "Note", new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(1400f, 40f),
                                     "", 26, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.7f));
            UIKit.AddText(canvas.transform, "Hint", new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(1400f, 30f),
                          "W/S, arrows or D-pad to choose  -  Enter / Space / A to select", 20, TextAnchor.MiddleCenter,
                          new Color(1f, 1f, 1f, 0.45f));

            // ---- "erase your save?" card
            confirmPanel = UIKit.Node(canvas.transform, "Confirm", new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(900f, 300f));
            var card = UIKit.Stretch(confirmPanel, "Card");
            card.offsetMin = new Vector2(-30f, -30f);
            card.offsetMax = new Vector2(30f, 20f);
            UIKit.AddImage(card, UIKit.Square, new Color(0.03f, 0.04f, 0.07f, 0.97f));
            UIKit.AddText(confirmPanel, "Question", top, new Vector2(0f, 0f), new Vector2(880f, 70f),
                          "Start a new game?", 44, TextAnchor.MiddleCenter, Color.white);
            UIKit.AddText(confirmPanel, "Warning", top, new Vector2(0f, -70f), new Vector2(880f, 40f),
                          "Your saved game will be erased.", 26, TextAnchor.MiddleCenter, new Color(1f, 0.55f, 0.5f, 1f));
            var row = UIKit.Node(confirmPanel, "Choices", top, new Vector2(0f, -150f), new Vector2(460f, 2f * ItemHeight));
            confirmHighlight = Highlight(row);
            string[] labels = { "No, go back", "Yes, start over" };
            for (int i = 0; i < 2; i++)
            {
                confirmRects[i] = UIKit.Node(row, labels[i], top, new Vector2(0f, -i * ItemHeight), new Vector2(460f, 60f));
                confirmTexts[i] = UIKit.AddText(confirmRects[i], labels[i], 34, TextAnchor.MiddleCenter, itemColor);
            }

            settings = SettingsMenu.Create(canvas.transform, -120f);   // below the game's name
        }

        RectTransform Highlight(RectTransform parent)
        {
            var h = UIKit.Node(parent, "Highlight", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(460f, 60f));
            UIKit.AddImage(h, UIKit.Square, new Color(1f, 1f, 1f, 0.08f));
            UIKit.AddImage(h, "Bar", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 60f), UIKit.Square, accentColor);
            return h;
        }

        // ================================================================ input

        void Update()
        {
            if (!IsOpen) return;
            AnimateDrops();

            // The Settings page handles its own keys; hide the menu behind it
            if (settings.Busy)
            {
                menu.gameObject.SetActive(!settings.IsOpen);
                noteText.enabled = !settings.IsOpen;
                return;
            }

            if (confirming)
            {
                int wasConfirm = confirmSelected;
                int step = MenuInput.Step(ref stickDir);
                if (step != 0) confirmSelected = 1 - confirmSelected;
                int over = MenuInput.MouseOver(confirmRects, 2, out bool moved, out bool clicked);
                if (over >= 0 && (moved || clicked)) confirmSelected = over;
                if (confirmSelected != wasConfirm) Sfx.Play("ui_move", 1f, 0f, ui: true);
                bool pick = MenuInput.Confirm() || (over >= 0 && clicked);

                if (MenuInput.Back())
                {
                    Sfx.Play("ui_back", 1f, 0f, ui: true);
                    ShowConfirm(false);
                }
                else if (pick)
                {
                    Sfx.Play("ui_confirm", 1f, 0f, ui: true);
                    if (confirmSelected == 1) Begin(GameSession.StartMode.NewGame);
                    else ShowConfirm(false);
                }
                Refresh();
                return;
            }

            int was = selected;
            int move = MenuInput.Step(ref stickDir);
            if (move != 0) selected = (selected + move + items.Count) % items.Count;
            int hovered = MenuInput.MouseOver(itemRects, items.Count, out bool mMoved, out bool mClicked);
            if (hovered >= 0 && (mMoved || mClicked)) selected = hovered;
            if (selected != was) Sfx.Play("ui_move", 1f, 0f, ui: true);

            if (MenuInput.Confirm() || (hovered >= 0 && mClicked))
            {
                Sfx.Play("ui_confirm", 1f, 0f, ui: true);
                Choose(items[selected]);
            }
            if (IsOpen) Refresh();
        }

        void Choose(Item item)
        {
            var session = GameSession.Instance;
            switch (item)
            {
                case Item.Continue:
                    Begin(GameSession.StartMode.Continue);
                    break;
                case Item.NewGame:
                    if (session != null && session.HasSave) ShowConfirm(true);
                    else Begin(GameSession.StartMode.NewGame);
                    break;
                case Item.Training:
                    Begin(GameSession.StartMode.Training);
                    break;
                case Item.Settings:
                    settings.Open();
                    break;
                case Item.Quit:
                    MenuInput.QuitGame();
                    break;
            }
        }

        void Begin(GameSession.StartMode mode)
        {
            Close();
            var session = GameSession.Instance;
            if (session != null) session.Begin(mode);
        }

        void Close()
        {
            IsOpen = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (canvas != null) canvas.gameObject.SetActive(false);
            PlayerInputReader.SuppressPresses();   // the key that chose must not also jump
        }

        void ShowConfirm(bool show)
        {
            confirming = show;
            confirmSelected = 0;   // "No" first: erasing a save takes a deliberate choice
            menu.gameObject.SetActive(!show);
            noteText.gameObject.SetActive(!show);
            confirmPanel.gameObject.SetActive(show);
        }

        void Refresh()
        {
            if (confirming)
            {
                for (int i = 0; i < 2; i++) confirmTexts[i].color = i == confirmSelected ? selectedColor : itemColor;
                confirmHighlight.anchoredPosition = confirmRects[confirmSelected].anchoredPosition;
                return;
            }
            for (int i = 0; i < items.Count; i++) itemTexts[i].color = i == selected ? selectedColor : itemColor;
            highlight.anchoredPosition = itemRects[selected].anchoredPosition;
            noteText.text = Note(items[selected]);
        }

        void AnimateDrops()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < drops.Count; i++)
            {
                var d = drops[i];
                var a = d.anchorMin;
                a.y -= dt * (0.02f + 0.012f * (i % 5));
                if (a.y < -0.05f) a = new Vector2(Random.value, 1.05f);
                d.anchorMin = d.anchorMax = a;
            }
        }
    }
}
