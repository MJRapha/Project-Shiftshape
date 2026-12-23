using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Shiftshape
{
    /// <summary>
    /// Shift Forms (GDD): every stolen ability has a short boosted form that costs Essence.
    /// Tap Q (gamepad Left Trigger) to use the selected form: it costs 3 Essence and lasts 6 seconds
    /// (9 once the zone boss that upgrades it is beaten). Hold Q to open the form wheel: time slows down,
    /// point at a form with the move keys / stick and let go to select it.
    /// PlayerController adds this component by itself, so it needs no setup in the scene.
    /// </summary>
    public class ShiftFormController : MonoBehaviour
    {
        [SerializeField] int essenceCost = 3;
        [SerializeField] float duration = 6f;
        [Tooltip("Duration once the form's zone boss is beaten.")]
        [SerializeField] float upgradedDuration = 9f;
        [Tooltip("Hold the button this long to open the wheel instead of using the form.")]
        [SerializeField] float wheelHoldTime = 0.25f;
        [Tooltip("Game speed while the wheel is open.")]
        [SerializeField] float wheelTimeScale = 0.15f;
        [Tooltip("The player blinks during the form's last seconds.")]
        [SerializeField] float warnTime = 1.5f;
        [Tooltip("How strongly the player takes the form's colour.")]
        [SerializeField, Range(0f, 1f)] float tint = 0.65f;

        public int EssenceCost => essenceCost;
        /// <summary>Stolen abilities that have a form, in HUD order.</summary>
        public IReadOnlyList<PlayerAbility> Forms => forms;
        public PlayerAbility Selected => SelectedIndex >= 0 ? forms[SelectedIndex] : null;
        public int SelectedIndex { get; private set; } = -1;
        /// <summary>The form that is on now, or null.</summary>
        public PlayerAbility Active { get; private set; }
        public float TimeLeft { get; private set; }
        public float Duration { get; private set; }
        public bool WheelOpen { get; private set; }
        /// <summary>The wheel slot the player points at.</summary>
        public int WheelHover { get; private set; }

        public event Action<PlayerAbility> Started;
        public event Action<PlayerAbility> Ended;

        readonly List<PlayerAbility> forms = new List<PlayerAbility>();
        AbilityController abilities;
        PlayerController player;
        PlayerEssence essence;
        PlayerHealth health;
        PlayerInputReader input;
        SpriteRenderer sprite;
        Color baseColor = Color.white;

        string selectedId;
        bool held;
        float heldTime;
        bool slowed;   // we set Time.timeScale for the wheel and still have to put it back

        void Awake()
        {
            abilities = GetComponent<AbilityController>();
            player = GetComponent<PlayerController>();
            essence = GetComponent<PlayerEssence>();
            health = GetComponent<PlayerHealth>();
            input = GetComponent<PlayerInputReader>();
            sprite = GetComponentInChildren<SpriteRenderer>();
        }

        void OnEnable()
        {
            if (health != null) health.Died += EndForm;
            if (abilities != null) abilities.Unlocked += OnUnlocked;
        }

        void OnDisable()
        {
            if (health != null) health.Died -= EndForm;
            if (abilities != null) abilities.Unlocked -= OnUnlocked;
            if (WheelOpen) CloseWheel(false);
            RestoreTime();
            EndForm();
        }

        // ================================================================ per frame

        void Update()
        {
            RefreshForms();

            bool menus = MapScreen.IsOpen || PauseMenu.IsOpen || TitleScreen.IsOpen;
            if (menus)
            {
                if (WheelOpen) CloseWheel(false);
                held = false;
            }
            else
            {
                HandleButton();
            }

            // Put the game speed back once the wheel is closed (a menu or a hit stop may have held it meanwhile)
            if (slowed && !WheelOpen)
            {
                if (Mathf.Approximately(Time.timeScale, wheelTimeScale)) RestoreTime();
                else if (Time.timeScale > 0f) slowed = false;   // someone else set it since
            }

            TickForm();
        }

        void HandleButton()
        {
            bool down = ShiftHeld();

            if (down && !held)
            {
                held = true;
                heldTime = 0f;
            }
            else if (down)
            {
                heldTime += Time.unscaledDeltaTime;
                // Not during a hit stop (time 0): it would restore the wrong speed
                if (!WheelOpen && heldTime >= wheelHoldTime && forms.Count > 0 && Mathf.Approximately(Time.timeScale, 1f))
                    OpenWheel();
                if (WheelOpen) UpdateWheel();
            }
            else if (held)
            {
                held = false;
                if (WheelOpen) CloseWheel(true);
                else TryActivate();
            }
        }

        static bool ShiftHeld()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            return (kb != null && kb.qKey.isPressed) || (pad != null && pad.leftTrigger.isPressed);
        }

        void RefreshForms()
        {
            forms.Clear();
            if (abilities != null)
                foreach (var a in abilities.Abilities)
                    if (a.Data != null && a.Data.HasForm) forms.Add(a);

            SelectedIndex = -1;
            for (int i = 0; i < forms.Count; i++)
                if (forms[i].Data.id == selectedId) SelectedIndex = i;
            if (SelectedIndex < 0 && forms.Count > 0)
            {
                SelectedIndex = 0;
                selectedId = forms[0].Data.id;
            }
        }

        // ================================================================ using a form

        void TryActivate()
        {
            var hud = GameHUD.Instance;
            if (Selected == null)
            {
                if (hud != null) hud.Message("No Shift Forms yet: steal an ability first", 2.5f);
                return;
            }
            if (Active != null)
            {
                if (hud != null) hud.Message(Active.Data.formName + " is already on", 1.5f);
                return;
            }
            if (essence == null || !essence.TrySpend(essenceCost))
            {
                if (hud != null) hud.Message($"Not enough Essence ({essenceCost} needed). Hit enemies to gain it.", 2.5f);
                Sfx.Play("no_essence", 1f, 0f);
                return;
            }

            var form = Selected;
            bool upgraded = IsUpgraded(form.Data);
            Duration = upgraded ? upgradedDuration : duration;
            TimeLeft = Duration;
            Active = form;
            if (sprite != null) baseColor = sprite.color;
            form.StartForm(player.Context, upgraded);

            CameraFollow2D.Shake(0.1f, 0.15f);
            Sfx.Play("form_on", 1f, 0f);
            Fx.FormBurst(transform.position, form.Data.formColor);
            if (hud != null) hud.Message(form.Data.formName + (upgraded ? " (upgraded)" : ""), 1.5f);
            Started?.Invoke(form);
        }

        public static bool IsUpgraded(AbilityData data)
        {
            var session = GameSession.Instance;
            return data != null && session != null && session.HasFlag(data.formUpgradeFlag);
        }

        void TickForm()
        {
            if (Active == null) return;

            TimeLeft -= Time.deltaTime;
            if (TimeLeft <= 0f)
            {
                EndForm();
                return;
            }

            if (sprite != null)
            {
                Color formColor = Color.Lerp(baseColor, Active.Data.formColor, tint);
                // Blink back to normal during the last seconds, faster as it runs out
                bool blink = TimeLeft < warnTime && Mathf.Sin(Time.time * Mathf.Lerp(30f, 14f, TimeLeft / warnTime)) > 0f;
                sprite.color = blink ? baseColor : formColor;
            }
        }

        public void EndForm()
        {
            if (Active == null) return;
            var form = Active;
            Active = null;
            TimeLeft = 0f;
            if (sprite != null) sprite.color = baseColor;
            if (player != null) form.EndForm(player.Context);
            Sfx.Play("form_off", 1f, 0f);
            Ended?.Invoke(form);
        }

        // ================================================================ wheel

        void OpenWheel()
        {
            WheelOpen = true;
            WheelHover = Mathf.Max(0, SelectedIndex);
            Time.timeScale = wheelTimeScale;
            slowed = true;
        }

        void UpdateWheel()
        {
            // The move keys / stick point at a slot instead of moving the player
            if (player != null) player.Context.LockControl(0.05f);
            PlayerInputReader.SuppressPresses();

            if (input == null || forms.Count == 0) return;
            var aim = new Vector2(input.Move, input.Vertical);
            if (aim.sqrMagnitude < 0.25f) return;

            // Slots go clockwise from the top
            float angle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
            float best = float.MaxValue;
            for (int i = 0; i < forms.Count; i++)
            {
                float diff = Mathf.Abs(Mathf.DeltaAngle(angle, SlotAngle(i, forms.Count)));
                if (diff < best)
                {
                    best = diff;
                    WheelHover = i;
                }
            }
        }

        /// <summary>Angle (degrees, 0 = right, 90 = up) of wheel slot i.</summary>
        public static float SlotAngle(int i, int count) => 90f - i * 360f / Mathf.Max(1, count);

        void CloseWheel(bool choose)
        {
            WheelOpen = false;
            if (choose && WheelHover >= 0 && WheelHover < forms.Count)
            {
                selectedId = forms[WheelHover].Data.id;
                SelectedIndex = WheelHover;
            }
            if (Mathf.Approximately(Time.timeScale, wheelTimeScale)) RestoreTime();
        }

        void RestoreTime()
        {
            if (!slowed) return;
            if (Mathf.Approximately(Time.timeScale, wheelTimeScale)) Time.timeScale = 1f;
            slowed = false;
        }

        // ================================================================ hints

        void OnUnlocked(AbilityData data)
        {
            if (abilities.IsRestoring || data == null || !data.HasForm) return;
            if (forms.Count == 0) selectedId = data.id;   // the first form is selected at once
            var hud = GameHUD.Instance;
            if (hud != null)
                hud.Message($"New Shift Form: {data.formName}. Tap Q / LT to use it ({essenceCost} Essence), hold to choose a form.", 6f);
        }
    }
}
