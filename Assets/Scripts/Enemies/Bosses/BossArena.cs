using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Runs a boss fight. Put it on a trigger covering the fighting area.
    /// When the player walks in: the gates close, the boss drops in, its name shows and the boss bar appears.
    /// When the boss is beaten: the gates open, the reward appears, and that is saved (the boss stays gone).
    /// Dying in the fight sends you back to your bench, and the fight starts over next time you come in.
    /// Setup: a BoxCollider2D (Is Trigger) on the Ignore Raycast layer + this script; the gates are
    /// inactive wall objects on the Ground layer; the reward is an inactive pickup (e.g. HeartUpgrade).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class BossArena : MonoBehaviour
    {
        [Tooltip("Saved when the boss is beaten. Don't change it after release.")]
        [SerializeField] string bossId = "dew_mantis";
        [SerializeField] BossBase boss;
        [SerializeField] string bossName = "Dew Mantis";
        [SerializeField] string bossTitle = "Warden of the Dew Fields";

        [Header("Arena")]
        [Tooltip("Walls that close while the fight is on (inactive in the scene).")]
        [SerializeField] GameObject[] gates;
        [Tooltip("Ledges the boss passes through (they are there for the player).")]
        [SerializeField] Collider2D[] bossPassesThrough;
        [Tooltip("Appears when the boss is beaten (inactive in the scene).")]
        [SerializeField] GameObject reward;
        [Tooltip("Seconds after the gates close before the boss drops in.")]
        [SerializeField] float introDelay = 0.8f;

        enum Phase { Waiting, Intro, Fighting, Won }
        Phase phase = Phase.Waiting;
        float timer;
        AbsorbTarget bossTarget;

        string Flag => "boss:" + bossId;

        /// <summary>The boss arena in the room loaded now, if any (for the music).</summary>
        public static BossArena Current { get; private set; }
        public bool Fighting => phase == Phase.Fighting;
        public bool Won => phase == Phase.Won;

        void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        void Start()
        {
            Current = this;
            SetGates(false);
            if (boss != null)
            {
                bossTarget = boss.GetComponent<AbsorbTarget>();
                boss.Defeated += OnBossDefeated;
            }

            var session = GameSession.Instance;
            if (session != null && session.HasFlag(Flag))
            {
                // Already beaten in this save
                phase = Phase.Won;
                if (boss != null) boss.HideForGood();
                if (reward != null) reward.SetActive(true);   // the pickup hides itself if it was taken
            }
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (boss != null) boss.Defeated -= OnBossDefeated;
            if (phase == Phase.Fighting && GameHUD.Instance != null) GameHUD.Instance.HideBossBar();   // left mid-fight (died)
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (phase != Phase.Waiting || boss == null) return;
            if (other.GetComponentInParent<PlayerHealth>() == null) return;

            phase = Phase.Intro;
            timer = introDelay;
            SetGates(true);
            CameraFollow2D.Shake(0.2f, 0.3f);
        }

        void Update()
        {
            if (phase != Phase.Intro) return;

            timer -= Time.deltaTime;
            if (timer > 0f) return;

            phase = Phase.Fighting;
            boss.BeginFight(bossPassesThrough);
            Music.Play("boss", 0.5f);
            var hud = GameHUD.Instance;
            if (hud != null)
            {
                hud.Banner(bossName, bossTitle, 3f);
                hud.ShowBossBar(bossName, bossTarget);
            }
        }

        void OnBossDefeated()
        {
            phase = Phase.Won;
            SetGates(false);
            if (reward != null) reward.SetActive(true);
            Music.Play(null, 2.5f);   // a moment of quiet after the win; the zone's music returns on leaving the room

            var hud = GameHUD.Instance;
            if (hud != null)
            {
                hud.HideBossBar();
                hud.Message($"{bossName} defeated", 3f);
            }

            var session = GameSession.Instance;
            if (session != null) session.SetFlag(Flag);
        }

        void SetGates(bool closed)
        {
            if (gates == null) return;
            foreach (var g in gates)
                if (g != null) g.SetActive(closed);
        }
    }
}
