using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Freezes the game for a moment when a hit lands, so hits feel strong (GDD: 0.05 s).
    /// Call HitStop.Trigger(seconds) from anywhere; a helper object is created on first use.
    /// Overlapping calls extend the freeze instead of stacking.
    /// </summary>
    public static class HitStop
    {
        static HitStopRunner runner;

        public static void Trigger(float seconds)
        {
            if (seconds <= 0f) return;
            if (runner == null)
            {
                var go = new GameObject("HitStop (runtime)");
                Object.DontDestroyOnLoad(go);
                runner = go.AddComponent<HitStopRunner>();
            }
            runner.Freeze(seconds);
        }
    }

    public class HitStopRunner : MonoBehaviour
    {
        float until;
        bool frozen;
        float savedScale = 1f;

        public void Freeze(float seconds)
        {
            if (!frozen)
            {
                if (Time.timeScale == 0f) return;   // game already paused (e.g. a menu): leave it alone
                savedScale = Time.timeScale;
                Time.timeScale = 0f;
                frozen = true;
            }
            until = Mathf.Max(until, Time.unscaledTime + seconds);
        }

        void Update()
        {
            if (frozen && Time.unscaledTime >= until) Release();
        }

        void OnDisable()
        {
            if (frozen) Release();   // never leave the game frozen
        }

        void Release()
        {
            Time.timeScale = savedScale;
            frozen = false;
        }
    }
}
