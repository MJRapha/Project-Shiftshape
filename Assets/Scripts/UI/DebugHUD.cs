using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Throw-away on-screen debug HUD (health, Essence, heal and absorb progress, unlocked abilities).
    /// Add to any GameObject in the scene. Replace with real UI later.
    /// </summary>
    public class DebugHUD : MonoBehaviour
    {
        PlayerHealth health;
        AbilityController abilities;
        AbsorbInteractor absorb;
        PlayerEssence essence;
        PlayerHeal heal;
        float absorbProgress;
        float healProgress;

        void Start()
        {
            health = FindFirstObjectByType<PlayerHealth>();
            abilities = FindFirstObjectByType<AbilityController>();
            absorb = FindFirstObjectByType<AbsorbInteractor>();

            essence = FindFirstObjectByType<PlayerEssence>();
            heal = FindFirstObjectByType<PlayerHeal>();

            if (absorb != null) absorb.ProgressChanged += p => absorbProgress = p;
            if (heal != null) heal.ProgressChanged += p => healProgress = p;
        }

        void OnGUI()
        {
            if (health != null)
                GUI.Label(new Rect(10, 10, 300, 24), $"HP: {health.Current} / {health.Max}");

            if (essence != null)
                GUI.Label(new Rect(10, 34, 300, 24), $"Essence: {essence.Current} / {essence.Max}   (hold K to heal)");

            if (abilities != null)
            {
                string list = abilities.UnlockedIds.Count == 0 ? "-" : string.Join(", ", abilities.UnlockedIds);
                GUI.Label(new Rect(10, 58, 500, 24), $"Abilities: {list}");
            }

            if (absorbProgress > 0f) ProgressBar(82, "Absorbing...", absorbProgress);
            else if (healProgress > 0f) ProgressBar(82, "Healing...", healProgress);
        }

        static void ProgressBar(float y, string label, float progress)
        {
            GUI.Label(new Rect(10, y, 200, 24), label);
            GUI.Box(new Rect(10, y + 22, 200, 16), GUIContent.none);
            GUI.Box(new Rect(10, y + 22, 200 * progress, 16), GUIContent.none);
        }
    }
}
