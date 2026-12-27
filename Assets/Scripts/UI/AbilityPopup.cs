using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Shows "New ability: X" for a few seconds when the player steals an ability.
    /// Add to any GameObject in the scene. Fill Display Name and Description in each ability asset.
    /// Uses the GameHUD banner; falls back to a plain box when there is no HUD.
    /// </summary>
    public class AbilityPopup : MonoBehaviour
    {
        [SerializeField] float duration = 4f;

        AbilityController abilities;
        AbilityData current;
        float timer;
        GUIStyle style;

        void Start()
        {
            abilities = FindFirstObjectByType<AbilityController>();
            if (abilities != null) abilities.Unlocked += OnUnlocked;
        }

        void OnDestroy()
        {
            if (abilities != null) abilities.Unlocked -= OnUnlocked;
        }

        void OnUnlocked(AbilityData data)
        {
            if (abilities.IsRestoring) return;   // loading a save is not a new discovery

            string title = string.IsNullOrEmpty(data.displayName) ? data.name : data.displayName;
            if (GameHUD.Instance != null)
            {
                GameHUD.Instance.Banner("New ability: " + title, data.description, duration);
                return;
            }

            current = data;
            timer = duration;
        }

        void Update()
        {
            if (timer > 0f) timer -= Time.deltaTime;
        }

        void OnGUI()
        {
            if (timer <= 0f || current == null) return;

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    font = UIKit.Font,
                    fontSize = Mathf.RoundToInt(18 * UIKit.FontScale),
                    wordWrap = true
                };
            }

            string title = string.IsNullOrEmpty(current.displayName) ? current.name : current.displayName;
            string text = $"New ability: {title}";
            if (!string.IsNullOrEmpty(current.description)) text += "\n" + current.description;

            float w = 460f, h = 100f;
            GUI.Box(new Rect((Screen.width - w) / 2f, Screen.height * 0.18f, w, h), text, style);
        }
    }
}
