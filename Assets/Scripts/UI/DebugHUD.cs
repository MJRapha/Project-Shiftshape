using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Throw-away on-screen debug HUD (health, absorb progress, unlocked abilities).
    /// Add to any GameObject in the scene. Replace with real UI later.
    /// </summary>
    public class DebugHUD : MonoBehaviour
    {
        PlayerHealth health;
        AbilityController abilities;
        AbsorbInteractor absorb;
        float absorbProgress;

        void Start()
        {
            health = FindFirstObjectByType<PlayerHealth>();
            abilities = FindFirstObjectByType<AbilityController>();
            absorb = FindFirstObjectByType<AbsorbInteractor>();

            if (absorb != null) absorb.ProgressChanged += p => absorbProgress = p;
        }

        void OnGUI()
        {
            if (health != null)
                GUI.Label(new Rect(10, 10, 300, 24), $"HP: {health.Current} / {health.Max}");

            if (abilities != null)
            {
                string list = abilities.UnlockedIds.Count == 0 ? "-" : string.Join(", ", abilities.UnlockedIds);
                GUI.Label(new Rect(10, 34, 500, 24), $"Abilities: {list}");
            }

            if (absorbProgress > 0f)
            {
                GUI.Label(new Rect(10, 58, 200, 24), "Absorbing...");
                GUI.Box(new Rect(10, 80, 200, 16), GUIContent.none);
                GUI.Box(new Rect(10, 80, 200 * absorbProgress, 16), GUIContent.none);
            }
        }
    }
}
