using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Designer-facing data asset for one ability. Create concrete assets from the subclasses
    /// (Assets > Create > Shiftshape > Abilities > ...). CreateAbility() builds the runtime logic object.
    /// </summary>
    public abstract class AbilityData : ScriptableObject
    {
        [Tooltip("Unique, stable ID used for saving. Do not rename after release.")]
        public string id;
        public string displayName;
        public Sprite icon;
        [TextArea] public string description;

        [Tooltip("Higher runs first when several abilities want the same jump press.")]
        public int priority;

        [Header("Shift Form")]
        [Tooltip("Name of the boosted form, e.g. Grasshopper Form. Empty = this ability has no form.")]
        public string formName;
        [TextArea] public string formDescription;
        [Tooltip("The player is tinted this colour while the form is on.")]
        public Color formColor = Color.white;
        [Tooltip("Saved flag that upgrades the form, e.g. boss:dew_mantis.")]
        public string formUpgradeFlag;
        [TextArea] public string formUpgradeDescription;

        public bool HasForm => !string.IsNullOrEmpty(formName);

        public abstract PlayerAbility CreateAbility();

        protected virtual void OnValidate()
        {
            if (string.IsNullOrEmpty(id)) id = name.ToLowerInvariant().Replace(' ', '_');
        }
    }
}
