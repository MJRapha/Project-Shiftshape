using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Shiftshape
{
    /// <summary>
    /// The in-game HUD, built from code at start (no prefab or Canvas to set up):
    /// - hearts (top left): flash and break when you are hit, pop when healed
    /// - Essence orbs under the hearts: one orb = one heal (3 Essence). The orb you are spending fills a ring while you heal.
    /// - stolen abilities (bottom left)
    /// - an Absorb bar above the player
    /// - prompts (bottom centre), short messages (top centre) and a banner for new abilities
    /// Hidden while the map is open. Put it on the UI object that survives room loads (UIForNow).
    /// Replace any generated shape with art by filling the Sprite fields.
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        public static GameHUD Instance { get; private set; }

        [Header("Art (optional: the pixel art in HudArt is used when empty)")]
        [SerializeField] Sprite heartSprite;
        [SerializeField] Sprite heartSlotSprite;
        [SerializeField] Sprite orbSprite;
        [SerializeField] Sprite orbRingSprite;

        [Header("Colors")]
        [Tooltip("Tints the hearts. White = the pixel art's own red.")]
        [SerializeField] Color heartColor = Color.white;
        [SerializeField] Color heartSlotColor = new Color(0.55f, 0.55f, 0.6f, 0.9f);
        [SerializeField] Color essenceColor = new Color(0.45f, 0.95f, 0.85f, 1f);
        [SerializeField] Color orbBackColor = new Color(0.05f, 0.08f, 0.1f, 0.75f);

        [Header("Layout (pixels at 1920x1080)")]
        [SerializeField] float heartSize = 60f;
        [SerializeField] float heartSpacing = 68f;
        [SerializeField] float orbSize = 52f;   // 13-pixel orbs at 4 screen pixels each

        [Tooltip("Show 'Hold K to heal' next to the orbs until the player has healed once.")]
        [SerializeField] bool healHint = true;

        const float AbsorbBarHeight = 1.5f;   // world units above the player's position

        // ---- player
        PlayerHealth health;
        PlayerEssence essence;
        PlayerHeal heal;
        AbsorbInteractor absorb;
        AbilityController abilities;
        ShiftFormController shift;
        PlayerWallet wallet;

        // ---- UI
        Canvas canvas;
        CanvasGroup group;
        RectTransform canvasRect;
        RectTransform heartRow;
        readonly List<HeartSlot> hearts = new List<HeartSlot>();
        readonly List<Orb> orbs = new List<Orb>();
        RectTransform orbRow;
        Text healHintText;
        RectTransform abilityRow;
        RectTransform absorbBar;
        Image absorbFill;
        RectTransform promptBox;
        Text promptText;
        RectTransform messageBox;
        Text messageText;
        CanvasGroup bannerGroup;
        Text bannerTitle, bannerBody;
        RectTransform bossBar;
        Image bossFill, bossTrail;
        Text bossName;
        CanvasGroup bossGroup;
        RectTransform shardRow;
        Text shardText, shardGain;
        float shardGainUntil, shardPop;
        int shardGainSum;

        // ---- Shift Forms: a cell per ability in the bottom-left row, and the wheel
        class AbilityCell
        {
            public AbilityData data;
            public RectTransform root;
            public Image edge;
            public Image timer;     // radial: time left in the form
            public RectTransform badge;   // "Q" over the selected form
        }
        readonly List<AbilityCell> cells = new List<AbilityCell>();
        RectTransform wheel;
        readonly List<RectTransform> wheelSlots = new List<RectTransform>();
        readonly List<Image> wheelEdges = new List<Image>();
        Text wheelTitle, wheelUpgraded, wheelBody;
        static readonly Color CellEdge = new Color(0.7f, 0.75f, 0.8f, 0.9f);

        // ---- state
        int shownHealth = -1;
        float shakeTimer;
        float healProgress, absorbProgress;
        bool hasHealed;
        int lastEssence;
        string prompt;
        int promptFrame = -10;
        float messageUntil, bannerUntil, bannerDuration;
        AbsorbTarget boss;
        bool bossShown;
        float bossTrailDelay;
        int bossLastHealth;

        class HeartSlot
        {
            public RectTransform root;
            public Image fill;
            public float anim;      // > 0 while an animation plays
            public bool breaking;   // true = lost (flash, grow, fade), false = healed (pop)
        }

        class Orb
        {
            public RectTransform root;
            public Image fill;
            public Image ring;      // heal progress
            public float shown;     // smoothed fill 0..1
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            Build();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ================================================================ public API

        /// <summary>Show a prompt at the bottom of the screen this frame (call every frame while it applies).</summary>
        public static void Prompt(string text)
        {
            if (Instance == null) return;
            Instance.prompt = text;
            Instance.promptFrame = Time.frameCount;
        }

        /// <summary>A short message at the top of the screen.</summary>
        public void Message(string text, float seconds = 3f)
        {
            messageText.text = text;
            messageUntil = Time.unscaledTime + seconds;
            // Fit the box to the text: wider for long messages (one line if it fits), taller if it still wraps
            float w = Mathf.Clamp(messageText.preferredWidth + 60f, 720f, 1200f);
            messageBox.sizeDelta = new Vector2(w, messageBox.sizeDelta.y);
            messageBox.sizeDelta = new Vector2(w, Mathf.Max(52f, messageText.preferredHeight + 20f));
        }

        /// <summary>A big banner in the upper middle (new ability).</summary>
        public void Banner(string title, string body, float seconds = 4f)
        {
            bannerTitle.text = title;
            bannerBody.text = body ?? "";
            bannerDuration = Mathf.Max(0.5f, seconds);
            bannerUntil = Time.unscaledTime + bannerDuration;
        }

        /// <summary>Shows a boss's name and health at the bottom of the screen until HideBossBar (or the boss is gone).</summary>
        public void ShowBossBar(string name, AbsorbTarget target)
        {
            boss = target;
            bossShown = target != null;
            bossName.text = name;
            bossLastHealth = target != null ? target.Health : 0;
            float f = target != null && target.MaxHealth > 0 ? target.Health / (float)target.MaxHealth : 0f;
            bossFill.fillAmount = bossTrail.fillAmount = f;
            bossGroup.alpha = 0f;
            bossBar.gameObject.SetActive(bossShown);
        }

        public void HideBossBar()
        {
            bossShown = false;
            boss = null;
            bossBar.gameObject.SetActive(false);
        }

        void UpdateBossBar(float dt)
        {
            if (!bossShown) return;
            if (boss == null)   // boss object gone (room changed)
            {
                HideBossBar();
                return;
            }

            bossGroup.alpha = Mathf.MoveTowards(bossGroup.alpha, 1f, dt * 2f);   // fades in with the intro
            float f = boss.MaxHealth > 0 ? boss.Health / (float)boss.MaxHealth : 0f;
            bossFill.fillAmount = f;

            // The pale trail shows the damage just done, then catches up
            if (boss.Health != bossLastHealth)
            {
                bossLastHealth = boss.Health;
                bossTrailDelay = 0.45f;
            }
            if (bossTrailDelay > 0f) bossTrailDelay -= dt;
            else bossTrail.fillAmount = Mathf.MoveTowards(bossTrail.fillAmount, f, dt * 0.8f);
        }

        // ================================================================ building

        void Build()
        {
            canvas = UIKit.CreateCanvas(transform, "HUD Canvas", 10);
            canvasRect = (RectTransform)canvas.transform;
            group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            var topLeft = new Vector2(0f, 1f);
            heartRow = UIKit.Node(canvas.transform, "Hearts", topLeft, new Vector2(56f, -44f), new Vector2(600f, heartSize));
            orbRow = UIKit.Node(canvas.transform, "Essence", topLeft, new Vector2(60f, -44f - heartSize - 16f), new Vector2(600f, orbSize));
            healHintText = UIKit.AddText(canvas.transform, "Heal Hint", topLeft, new Vector2(0f, 0f), new Vector2(360f, orbSize),
                                         "Hold K to heal", 22, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.8f));
            healHintText.gameObject.SetActive(false);

            // Shards (money), under the Essence orbs: a diamond, the total, and "+N" for a moment after picking some up
            shardRow = UIKit.Node(canvas.transform, "Shards", topLeft, new Vector2(62f, -44f - heartSize - 16f - orbSize - 16f), new Vector2(400f, 34f));
            UIKit.AddImage(shardRow, "Icon", new Vector2(0f, 0.5f), new Vector2(2f, 0f), new Vector2(HudArt.ShardW * 4f, HudArt.ShardH * 4f), HudArt.ShardIcon,
                           new Color(1f, 0.85f, 0.5f, 1f));
            shardText = UIKit.AddText(shardRow, "Total", new Vector2(0f, 0.5f), new Vector2(42f, 0f), new Vector2(70f, 34f),
                                      "0", 26, TextAnchor.MiddleLeft, Color.white);
            shardGain = UIKit.AddText(shardRow, "Gain", new Vector2(0f, 0.5f), new Vector2(114f, 0f), new Vector2(140f, 34f),
                                      "", 22, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.5f, 1f));
            shardRow.gameObject.SetActive(false);

            abilityRow = UIKit.Node(canvas.transform, "Abilities", new Vector2(0f, 0f), new Vector2(56f, 40f), new Vector2(800f, 100f));

            // Absorb bar (follows the player)
            absorbBar = UIKit.Node(canvas.transform, "Absorb Bar", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130f, 14f));
            UIKit.AddImage(UIKit.Stretch(absorbBar, "Back"), UIKit.Square, new Color(0f, 0f, 0f, 0.7f));
            var fillRt = UIKit.Stretch(absorbBar, "Fill");
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(-2f, -2f);
            absorbFill = UIKit.AddImage(fillRt, UIKit.Square, new Color(0.85f, 0.6f, 1f, 1f));
            absorbFill.type = Image.Type.Filled;
            absorbFill.fillMethod = Image.FillMethod.Horizontal;
            absorbFill.fillOrigin = 0;
            UIKit.AddText(absorbBar, "Label", new Vector2(0.5f, 1f), new Vector2(0f, 34f), new Vector2(240f, 30f),
                          "Absorbing", 20, TextAnchor.MiddleCenter, Color.white);
            absorbBar.gameObject.SetActive(false);

            // Prompt (bottom centre)
            promptBox = UIKit.Node(canvas.transform, "Prompt", new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(420f, 50f));
            UIKit.AddImage(UIKit.Stretch(promptBox, "Back"), UIKit.Square, new Color(0f, 0f, 0f, 0.6f));
            promptText = UIKit.AddText(UIKit.Stretch(promptBox, "Text"), "", 24, TextAnchor.MiddleCenter, Color.white);
            promptBox.gameObject.SetActive(false);

            // Message (top centre)
            messageBox = UIKit.Node(canvas.transform, "Message", new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(720f, 52f));
            UIKit.AddImage(UIKit.Stretch(messageBox, "Back"), UIKit.Square, new Color(0f, 0f, 0f, 0.65f));
            var messageRt = UIKit.Stretch(messageBox, "Text");
            messageRt.offsetMin = new Vector2(24f, 0f);
            messageRt.offsetMax = new Vector2(-24f, 0f);
            messageText = UIKit.AddText(messageRt, "", 26, TextAnchor.MiddleCenter, Color.white);
            messageBox.gameObject.SetActive(false);

            // Banner (new ability)
            var banner = UIKit.Node(canvas.transform, "Banner", new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(900f, 170f));
            bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            UIKit.AddImage(UIKit.Stretch(banner, "Back"), UIKit.Square, new Color(0.03f, 0.04f, 0.07f, 0.82f));
            UIKit.AddImage(banner, "Line", new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(520f, 2f), UIKit.Square,
                           new Color(essenceColor.r, essenceColor.g, essenceColor.b, 0.8f));
            bannerTitle = UIKit.AddText(banner, "Title", new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(860f, 56f),
                                        "", 42, TextAnchor.MiddleCenter, Color.white);
            bannerBody = UIKit.AddText(banner, "Body", new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(820f, 70f),
                                       "", 24, TextAnchor.UpperCenter, new Color(0.85f, 0.88f, 0.9f, 1f));
            banner.gameObject.SetActive(false);

            // Boss bar (bottom centre)
            bossBar = UIKit.Node(canvas.transform, "Boss Bar", new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(1000f, 22f));
            bossGroup = bossBar.gameObject.AddComponent<CanvasGroup>();
            UIKit.AddImage(UIKit.Stretch(bossBar, "Back"), UIKit.Square, new Color(0f, 0f, 0f, 0.75f));
            var trailRt = UIKit.Stretch(bossBar, "Trail");
            trailRt.offsetMin = new Vector2(3f, 3f);
            trailRt.offsetMax = new Vector2(-3f, -3f);
            bossTrail = UIKit.AddImage(trailRt, UIKit.Square, new Color(1f, 0.95f, 0.8f, 0.85f));
            bossTrail.type = Image.Type.Filled;
            bossTrail.fillMethod = Image.FillMethod.Horizontal;
            var bossFillRt = UIKit.Stretch(bossBar, "Fill");
            bossFillRt.offsetMin = new Vector2(3f, 3f);
            bossFillRt.offsetMax = new Vector2(-3f, -3f);
            bossFill = UIKit.AddImage(bossFillRt, UIKit.Square, new Color(0.85f, 0.25f, 0.25f, 1f));
            bossFill.type = Image.Type.Filled;
            bossFill.fillMethod = Image.FillMethod.Horizontal;
            bossName = UIKit.AddText(bossBar, "Name", new Vector2(0.5f, 1f), new Vector2(0f, 40f), new Vector2(1000f, 36f),
                                     "", 28, TextAnchor.MiddleCenter, Color.white);
            bossBar.gameObject.SetActive(false);
        }

        void BuildHearts(int max)
        {
            foreach (var h in hearts) Destroy(h.root.gameObject);
            hearts.Clear();

            for (int i = 0; i < max; i++)
            {
                var slot = new HeartSlot();
                slot.root = UIKit.Node(heartRow, "Heart " + (i + 1), new Vector2(0f, 0.5f), new Vector2(i * heartSpacing, 0f),
                                       new Vector2(heartSize, heartSize));
                UIKit.AddImage(UIKit.Stretch(slot.root, "Slot"), heartSlotSprite != null ? heartSlotSprite : HudArt.HeartSlot, heartSlotColor);
                slot.fill = UIKit.AddImage(UIKit.Stretch(slot.root, "Fill"), heartSprite != null ? heartSprite : HudArt.Heart, heartColor);
                hearts.Add(slot);
            }
        }

        void BuildOrbs(int count)
        {
            foreach (var o in orbs) Destroy(o.root.gameObject);
            orbs.Clear();

            // Pixel art (HudArt) unless sprites are set in the Inspector: back, liquid and rim share one pixel grid
            bool custom = orbSprite != null;
            Sprite back = custom ? orbSprite : HudArt.OrbBack;
            Sprite liquid = custom ? orbSprite : HudArt.OrbFill;
            Sprite rim = orbRingSprite != null ? orbRingSprite : custom ? UIKit.Ring : HudArt.OrbRim;
            Sprite ring = orbRingSprite != null ? orbRingSprite : HudArt.HealRing;
            for (int i = 0; i < count; i++)
            {
                var orb = new Orb();
                orb.root = UIKit.Node(orbRow, "Orb " + (i + 1), new Vector2(0f, 0.5f), new Vector2(i * (orbSize + 12f), 0f),
                                      new Vector2(orbSize, orbSize));
                UIKit.AddImage(UIKit.Stretch(orb.root, "Back"), back, orbBackColor);

                var fillRt = UIKit.Stretch(orb.root, "Fill");
                if (custom)
                {
                    fillRt.offsetMin = new Vector2(5f, 5f);
                    fillRt.offsetMax = new Vector2(-5f, -5f);
                }
                orb.fill = UIKit.AddImage(fillRt, liquid, essenceColor);
                orb.fill.type = Image.Type.Filled;
                orb.fill.fillMethod = Image.FillMethod.Vertical;
                orb.fill.fillOrigin = 0;   // bottom
                orb.fill.fillAmount = 0f;

                UIKit.AddImage(UIKit.Stretch(orb.root, "Edge"), rim, new Color(0.7f, 0.75f, 0.8f, 0.9f));

                var progressRt = UIKit.Stretch(orb.root, "Heal Ring");
                progressRt.offsetMin = new Vector2(-8f, -8f);   // 17-pixel ring round a 13-pixel orb, 4 screen pixels each
                progressRt.offsetMax = new Vector2(8f, 8f);
                orb.ring = UIKit.AddImage(progressRt, ring, Color.white);
                orb.ring.type = Image.Type.Filled;
                orb.ring.fillMethod = Image.FillMethod.Radial360;
                orb.ring.fillOrigin = 2;   // top
                orb.ring.fillClockwise = true;
                orb.ring.fillAmount = 0f;
                orbs.Add(orb);
            }

            healHintText.rectTransform.anchoredPosition = new Vector2(60f + count * (orbSize + 12f) + 10f, orbRow.anchoredPosition.y);
        }

        void BuildAbilities()
        {
            for (int i = abilityRow.childCount - 1; i >= 0; i--) Destroy(abilityRow.GetChild(i).gameObject);
            cells.Clear();
            if (abilities == null) return;

            int n = 0;
            foreach (var data in abilities.UnlockedAbilities)
            {
                string title = string.IsNullOrEmpty(data.displayName) ? data.name : data.displayName;
                var cell = UIKit.Node(abilityRow, title, new Vector2(0f, 0f), new Vector2(n * 120f, 30f), new Vector2(64f, 64f));
                UIKit.AddImage(UIKit.Stretch(cell, "Back"), UIKit.Circle, new Color(0.05f, 0.08f, 0.1f, 0.75f));
                var edge = UIKit.AddImage(UIKit.Stretch(cell, "Edge"), UIKit.Ring, CellEdge);

                var timerRt = UIKit.Stretch(cell, "Form Timer");
                timerRt.offsetMin = new Vector2(-8f, -8f);
                timerRt.offsetMax = new Vector2(8f, 8f);
                var timer = UIKit.AddImage(timerRt, UIKit.Ring, data.formColor);
                timer.type = Image.Type.Filled;
                timer.fillMethod = Image.FillMethod.Radial360;
                timer.fillOrigin = 2;   // top
                timer.fillAmount = 0f;

                var badge = UIKit.Node(cell, "Selected", new Vector2(1f, 1f), new Vector2(2f, 2f), new Vector2(28f, 28f));
                UIKit.AddImage(UIKit.Stretch(badge, "Back"), UIKit.Circle, data.formColor);
                UIKit.AddText(UIKit.Stretch(badge, "Key"), "Q", 17, TextAnchor.MiddleCenter, Color.black, false);
                badge.gameObject.SetActive(false);

                cells.Add(new AbilityCell { data = data, root = cell, edge = edge, timer = timer, badge = badge });
                if (data.icon != null)
                {
                    var iconRt = UIKit.Stretch(cell, "Icon");
                    iconRt.offsetMin = new Vector2(10f, 10f);
                    iconRt.offsetMax = new Vector2(-10f, -10f);
                    var icon = UIKit.AddImage(iconRt, data.icon, Color.white);
                    icon.preserveAspect = true;
                }
                else
                {
                    UIKit.AddText(UIKit.Stretch(cell, "Letter"), title.Substring(0, 1).ToUpperInvariant(), 30,
                                  TextAnchor.MiddleCenter, Color.white);
                }
                UIKit.AddText(cell, "Name", new Vector2(0.5f, 0f), new Vector2(0f, -30f), new Vector2(150f, 26f),
                              title, 17, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f));
                n++;
            }
            foreach (var c in cells) c.badge.SetAsLastSibling();   // drawn over the icon
        }

        // ================================================================ player hookup

        void FindPlayer()
        {
            if (health != null) return;
            health = FindFirstObjectByType<PlayerHealth>();
            if (health == null) return;

            essence = health.GetComponent<PlayerEssence>();
            heal = health.GetComponent<PlayerHeal>();
            absorb = health.GetComponent<AbsorbInteractor>();
            abilities = health.GetComponent<AbilityController>();
            shift = health.GetComponent<ShiftFormController>();
            wallet = health.GetComponent<PlayerWallet>();
            if (wallet != null) wallet.Changed += OnShardsChanged;

            BuildHearts(health.Max);
            shownHealth = health.Current;
            health.Changed += OnHealthChanged;

            int cost = heal != null ? heal.EssenceCost : 3;
            BuildOrbs(essence != null ? Mathf.CeilToInt(essence.Max / (float)cost) : 0);
            if (essence != null)
            {
                lastEssence = essence.Current;
                essence.Changed += OnEssenceChanged;
            }

            if (heal != null) heal.ProgressChanged += p => healProgress = p;
            if (absorb != null) absorb.ProgressChanged += p => absorbProgress = p;

            if (abilities != null) abilities.Unlocked += _ => BuildAbilities();
            BuildAbilities();
        }

        void OnDisable()
        {
            if (health != null) health.Changed -= OnHealthChanged;
            if (essence != null) essence.Changed -= OnEssenceChanged;
            if (wallet != null) wallet.Changed -= OnShardsChanged;
            health = null;
        }

        void OnHealthChanged(int current, int max)
        {
            if (max != hearts.Count) BuildHearts(max);

            if (shownHealth >= 0 && current < shownHealth)
            {
                for (int i = current; i < shownHealth && i < hearts.Count; i++) StartAnim(hearts[i], true);
                shakeTimer = 0.3f;
            }
            else if (shownHealth >= 0 && current > shownHealth)
            {
                for (int i = shownHealth; i < current && i < hearts.Count; i++) StartAnim(hearts[i], false);
            }
            shownHealth = current;
        }

        void OnEssenceChanged(int current, int max)
        {
            // Once Essence goes down from healing, the player knows how to heal.
            // (Shift Forms spend it too: only a spend while healing counts.)
            if (current < lastEssence && heal != null && heal.IsHealing) hasHealed = true;
            lastEssence = current;

            // An Essence Vessel adds an orb
            int count = Mathf.CeilToInt(max / (float)HealCost);
            if (count != orbs.Count) BuildOrbs(count);
        }

        static void StartAnim(HeartSlot slot, bool breaking)
        {
            slot.breaking = breaking;
            slot.anim = breaking ? 0.45f : 0.3f;
        }

        // ================================================================ per frame

        void LateUpdate()
        {
            FindPlayer();
            float dt = Time.unscaledDeltaTime;

            bool hidden = MapScreen.IsOpen;
            group.alpha = hidden ? 0f : 1f;

            UpdateHearts(dt);
            UpdateOrbs(dt);
            UpdateAbsorbBar();
            UpdateTexts();
            UpdateBossBar(dt);
            UpdateForms();
            UpdateWheel();
            UpdateShards(dt);
        }

        // ================================================================ Shards

        void OnShardsChanged(int total, int change)
        {
            if (change > 0)
            {
                // Pickups close together add up into one "+N"
                if (Time.unscaledTime > shardGainUntil) shardGainSum = 0;
                shardGainSum += change;
                shardGainUntil = Time.unscaledTime + 1.5f;
                shardPop = 0.15f;
            }
        }

        void UpdateShards(float dt)
        {
            // Shown once you have had some, so a new game's HUD stays clean
            bool show = wallet != null && (wallet.Shards > 0 || shardGainSum > 0);
            if (shardRow.gameObject.activeSelf != show) shardRow.gameObject.SetActive(show);
            if (!show) return;

            shardText.text = wallet.Shards.ToString();
            bool gaining = Time.unscaledTime < shardGainUntil;
            shardGain.text = gaining ? "+" + shardGainSum : "";
            if (shardPop > 0f) shardPop -= dt;
            float s = 1f + Mathf.Max(0f, shardPop) * 1.5f;
            shardText.rectTransform.localScale = new Vector3(s, s, 1f);
        }

        // ================================================================ Shift Forms

        void UpdateForms()
        {
            var selected = shift != null ? shift.Selected : null;
            var active = shift != null ? shift.Active : null;
            foreach (var c in cells)
            {
                bool isSelected = selected != null && selected.Data == c.data;
                bool isActive = active != null && active.Data == c.data;

                if (c.badge.gameObject.activeSelf != isSelected) c.badge.gameObject.SetActive(isSelected);
                c.edge.color = isSelected || isActive ? c.data.formColor : CellEdge;
                float pulse = isActive ? 1.08f + 0.04f * Mathf.Sin(Time.unscaledTime * 8f) : isSelected ? 1.06f : 1f;
                c.root.localScale = new Vector3(pulse, pulse, 1f);
                c.timer.fillAmount = isActive && shift.Duration > 0f ? shift.TimeLeft / shift.Duration : 0f;
            }
        }

        void UpdateWheel()
        {
            bool show = shift != null && shift.WheelOpen && shift.Forms.Count > 0;
            if (!show)
            {
                if (wheel != null && wheel.gameObject.activeSelf) wheel.gameObject.SetActive(false);
                return;
            }

            if (wheel == null || wheelSlots.Count != shift.Forms.Count) BuildWheel();
            if (!wheel.gameObject.activeSelf) wheel.gameObject.SetActive(true);

            for (int i = 0; i < wheelSlots.Count; i++)
            {
                bool hover = i == shift.WheelHover;
                float s = hover ? 1.25f : 1f;
                wheelSlots[i].localScale = new Vector3(s, s, 1f);
                wheelEdges[i].color = hover ? shift.Forms[i].Data.formColor : CellEdge;
            }

            var data = shift.Forms[Mathf.Clamp(shift.WheelHover, 0, shift.Forms.Count - 1)].Data;
            bool upgraded = ShiftFormController.IsUpgraded(data);
            wheelTitle.text = data.formName;
            wheelTitle.color = data.formColor;
            if (wheelUpgraded.gameObject.activeSelf != upgraded) wheelUpgraded.gameObject.SetActive(upgraded);
            wheelBody.text = upgraded && !string.IsNullOrEmpty(data.formUpgradeDescription) ? data.formUpgradeDescription : data.formDescription;
        }

        void BuildWheel()
        {
            if (wheel != null) Destroy(wheel.gameObject);
            wheelSlots.Clear();
            wheelEdges.Clear();

            wheel = UIKit.Stretch(canvas.transform, "Form Wheel");
            UIKit.AddImage(UIKit.Stretch(wheel, "Dim"), UIKit.Square, new Color(0f, 0f, 0f, 0.45f));
            var center = UIKit.Node(wheel, "Center", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 640f));
            // A thin light edge: a slightly bigger disc behind the dark one (the ring sprite gets too thick this big)
            UIKit.AddImage(UIKit.Stretch(center, "Edge"), UIKit.Circle, new Color(0.7f, 0.75f, 0.8f, 0.35f));
            var disc = UIKit.Stretch(center, "Disc");
            disc.offsetMin = new Vector2(4f, 4f);
            disc.offsetMax = new Vector2(-4f, -4f);
            UIKit.AddImage(disc, UIKit.Circle, new Color(0.03f, 0.04f, 0.07f, 0.88f));

            const float radius = 225f;
            int n = shift.Forms.Count;
            for (int i = 0; i < n; i++)
            {
                var data = shift.Forms[i].Data;
                float a = ShiftFormController.SlotAngle(i, n) * Mathf.Deg2Rad;
                var slot = UIKit.Node(center, data.formName, new Vector2(0.5f, 0.5f),
                                      new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, new Vector2(120f, 120f));
                UIKit.AddImage(UIKit.Stretch(slot, "Back"), UIKit.Circle, new Color(data.formColor.r * 0.3f, data.formColor.g * 0.3f, data.formColor.b * 0.3f, 0.95f));
                wheelEdges.Add(UIKit.AddImage(UIKit.Stretch(slot, "Edge"), UIKit.Ring, CellEdge));
                if (data.icon != null)
                {
                    var iconRt = UIKit.Stretch(slot, "Icon");
                    iconRt.offsetMin = new Vector2(20f, 20f);
                    iconRt.offsetMax = new Vector2(-20f, -20f);
                    UIKit.AddImage(iconRt, data.icon, Color.white).preserveAspect = true;
                }
                else
                {
                    // The animal's name (Bat and Beetle share a first letter)
                    string animal = data.formName.Replace(" Form", "");
                    // inside the ring, shrunk to fit if the name is long (Grasshopper)
                    var nameRt = UIKit.Stretch(slot, "Name");
                    nameRt.offsetMin = new Vector2(16f, 0f);
                    nameRt.offsetMax = new Vector2(-16f, 0f);
                    var name = UIKit.AddText(nameRt, animal, 20, TextAnchor.MiddleCenter, data.formColor);
                    name.resizeTextForBestFit = true;
                    name.resizeTextMinSize = 10;
                    name.resizeTextMaxSize = name.fontSize;
                }
                wheelSlots.Add(slot);
            }

            // Centre text: name, an "Upgraded" line, then what it does. Kept inside the ring of slots.
            wheelTitle = UIKit.AddText(center, "Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 100f), new Vector2(300f, 40f),
                                       "", 32, TextAnchor.MiddleCenter, Color.white);
            wheelTitle.horizontalOverflow = HorizontalWrapMode.Overflow;
            wheelUpgraded = UIKit.AddText(center, "Upgraded", new Vector2(0.5f, 0.5f), new Vector2(0f, 66f), new Vector2(300f, 28f),
                                          "Upgraded", 21, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.4f, 1f));
            wheelBody = UIKit.AddText(center, "Body", new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(320f, 130f),
                                      "", 22, TextAnchor.MiddleCenter, new Color(0.85f, 0.88f, 0.9f, 1f));
            UIKit.AddText(wheel, "Hint", new Vector2(0.5f, 0.5f), new Vector2(0f, -360f), new Vector2(1000f, 34f),
                          $"Point with the move keys / stick, let go of Q / LT to choose.   Tap Q / LT to use ({shift.EssenceCost} Essence).",
                          22, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f));
            wheel.gameObject.SetActive(false);
        }

        void UpdateHearts(float dt)
        {
            if (health == null) return;

            // Shake the row when hit
            if (shakeTimer > 0f)
            {
                shakeTimer -= dt;
                float k = Mathf.Max(0f, shakeTimer) / 0.3f;
                heartRow.anchoredPosition = new Vector2(56f + Random.Range(-7f, 7f) * k, -44f + Random.Range(-5f, 5f) * k);
            }
            else
            {
                heartRow.anchoredPosition = new Vector2(56f, -44f);
            }

            for (int i = 0; i < hearts.Count; i++)
            {
                var h = hearts[i];
                bool full = i < health.Current;

                if (h.anim > 0f)
                {
                    h.anim -= dt;
                    if (h.breaking)
                    {
                        // flash white, swell and fade out
                        float t = 1f - Mathf.Max(0f, h.anim) / 0.45f;   // 0 -> 1
                        h.fill.enabled = true;
                        h.fill.color = Color.Lerp(Color.white, new Color(1f, 0.35f, 0.35f, 0f), t);
                        h.fill.rectTransform.localScale = Vector3.one * (1f + 0.5f * t);
                    }
                    else
                    {
                        float t = 1f - Mathf.Max(0f, h.anim) / 0.3f;
                        h.fill.enabled = true;
                        h.fill.color = Color.Lerp(Color.white, heartColor, t);
                        h.fill.rectTransform.localScale = Vector3.one * (1f + 0.4f * Mathf.Sin(t * Mathf.PI));
                    }
                    continue;
                }

                h.fill.enabled = full;
                h.fill.color = heartColor;
                h.fill.rectTransform.localScale = Vector3.one;
            }
        }

        int HealCost => heal != null ? heal.EssenceCost : 3;

        void UpdateOrbs(float dt)
        {
            if (essence == null || orbs.Count == 0) return;

            int cost = heal != null ? heal.EssenceCost : 3;
            int spending = essence.Current / cost - 1;   // the full orb a heal would use
            bool healing = heal != null && heal.IsHealing;

            for (int i = 0; i < orbs.Count; i++)
            {
                var o = orbs[i];
                float target = Mathf.Clamp01((essence.Current - i * cost) / (float)cost);
                o.shown = Mathf.MoveTowards(o.shown, target, dt * 3f);
                o.fill.fillAmount = o.shown;

                bool full = target >= 1f;
                Color c = essenceColor;
                if (!full) c *= new Color(0.75f, 0.75f, 0.75f, 1f);   // part-filled orbs look dimmer: not usable yet
                o.fill.color = c;

                bool active = healing && i == spending;
                o.ring.fillAmount = active ? healProgress : 0f;
                float pulse = active ? 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 18f) : 1f;
                o.root.localScale = Vector3.one * pulse;
            }

            bool showHint = healHint && !hasHealed && health != null && !health.IsFull &&
                            heal != null && essence.Current >= cost && !healing;
            if (healHintText.gameObject.activeSelf != showHint) healHintText.gameObject.SetActive(showHint);
        }

        void UpdateAbsorbBar()
        {
            bool show = absorb != null && absorb.IsAbsorbing && absorbProgress > 0f;
            if (absorbBar.gameObject.activeSelf != show) absorbBar.gameObject.SetActive(show);
            if (!show) return;

            absorbFill.fillAmount = absorbProgress;
            var cam = Camera.main;
            if (cam == null) return;

            Vector3 screen = cam.WorldToScreenPoint(absorb.transform.position + Vector3.up * AbsorbBarHeight);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var local))
                absorbBar.anchoredPosition = local;
        }

        void UpdateTexts()
        {
            bool showPrompt = promptFrame >= Time.frameCount - 1 && !string.IsNullOrEmpty(prompt) && !PauseMenu.IsOpen;
            if (promptBox.gameObject.activeSelf != showPrompt) promptBox.gameObject.SetActive(showPrompt);
            if (showPrompt)
            {
                promptText.text = prompt;
                // Grow the box for longer prompts (a map seller's)
                promptBox.sizeDelta = new Vector2(Mathf.Max(420f, promptText.preferredWidth + 60f), promptBox.sizeDelta.y);
            }

            bool showMessage = Time.unscaledTime < messageUntil;
            if (messageBox.gameObject.activeSelf != showMessage) messageBox.gameObject.SetActive(showMessage);

            float left = bannerUntil - Time.unscaledTime;
            bool showBanner = left > 0f;
            if (bannerGroup.gameObject.activeSelf != showBanner) bannerGroup.gameObject.SetActive(showBanner);
            if (showBanner)
            {
                float shown = bannerDuration - left;
                bannerGroup.alpha = Mathf.Min(1f, shown / 0.25f, left / 0.5f);   // fade in fast, out slower
            }
        }
    }
}
