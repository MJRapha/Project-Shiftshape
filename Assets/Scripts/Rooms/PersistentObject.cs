using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Keeps this object alive when another room (scene) loads: the Player, the camera, GameSession and the UI.
    /// If a loaded scene contains a second copy (e.g. going back to the first scene), the copy removes itself
    /// before any of its other scripts start, so the original keeps its state.
    /// Put it on root objects only (objects with no parent).
    /// </summary>
    [DefaultExecutionOrder(-10000)]   // before every other script's Awake
    [DisallowMultipleComponent]
    public class PersistentObject : MonoBehaviour
    {
        [Tooltip("Objects with the same key are the same object. Empty = the GameObject's name.")]
        [SerializeField] string key;

        static readonly Dictionary<string, PersistentObject> alive = new Dictionary<string, PersistentObject>();
        string resolvedKey;

        void Awake()
        {
            resolvedKey = string.IsNullOrEmpty(key) ? gameObject.name : key;

            if (alive.TryGetValue(resolvedKey, out var existing) && existing != null && existing != this)
            {
                // A copy from the scene that just loaded: switch it off at once (its other scripts won't run), then remove it
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            alive[resolvedKey] = this;
            if (transform.parent != null) transform.SetParent(null);   // only root objects can survive a load
            DontDestroyOnLoad(gameObject);
        }

        /// <summary>
        /// Removes every kept object (Player, camera, GameSession, UI), e.g. before reloading the first scene to show
        /// the title screen again. The reloaded scene then brings fresh copies.
        /// </summary>
        public static void DestroyAll()
        {
            var all = new List<PersistentObject>(alive.Values);
            alive.Clear();   // right away: the reloaded scene's copies must not see these as alive
            foreach (var p in all)
            {
                if (p == null) continue;
                p.resolvedKey = null;
                p.gameObject.SetActive(false);
                Destroy(p.gameObject);
            }
        }

        void OnDestroy()
        {
            if (resolvedKey != null && alive.TryGetValue(resolvedKey, out var current) && current == this)
                alive.Remove(resolvedKey);
        }
    }
}
