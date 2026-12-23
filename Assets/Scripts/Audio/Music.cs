using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Background music: one looping track at a time, cross-faded when it changes.
    /// Tracks are loaded by name from Assets/Resources/Audio/Music ([name].ogg), made by Tools/Audio/music.py.
    ///
    /// Which track plays:
    /// - Every room arrival (RoomTransition) calls ForRoom: the room's own Music field if set ("none" = silence),
    ///   else its zone's track (ZoneTracks below).
    /// - A boss arena is silent until the fight starts, plays "boss" during it, and goes back to the zone's track once won.
    /// - The title screen plays "title".
    /// A track that stops and comes back later carries on where it was, so walking between rooms of a zone never restarts it.
    /// The pause menu turns the music down instead of stopping it. Nothing to set up in a scene.
    /// </summary>
    public static class Music
    {
        /// <summary>Music volume, 0..1. Saved in PlayerPrefs ("music_volume").</summary>
        public static float Volume
        {
            get
            {
                if (volume < 0f) volume = PlayerPrefs.GetFloat("music_volume", 0.7f);
                return volume;
            }
            set
            {
                volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat("music_volume", volume);
            }
        }
        static float volume = -1f;

        /// <summary>Zone id -> track. A zone missing here keeps whatever is playing.</summary>
        static readonly Dictionary<string, string> ZoneTracks = new Dictionary<string, string>
        {
            { "dew_fields", "dew_fields" },
            { "training", "dew_fields" },
            { "twilight_caves", "twilight_caves" },
            { "porcelain_quarry", "porcelain_quarry" },
        };

        public const string None = "none";
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static MusicPlayer player;

        /// <summary>The track playing (or fading in) now; null when silent.</summary>
        public static string Current => player != null ? player.CurrentName : null;

        /// <summary>Cross-fades to a track. Null or "none" fades to silence. The same track again does nothing.</summary>
        public static void Play(string track, float fade = 1.5f)
        {
            if (track == None) track = null;
            AudioClip clip = null;
            if (!string.IsNullOrEmpty(track))
            {
                if (!clips.TryGetValue(track, out clip))
                {
                    clip = Resources.Load<AudioClip>("Audio/Music/" + track);
                    clips[track] = clip;
                    if (clip == null) Debug.LogWarning($"Music: no track '{track}' in Resources/Audio/Music.");
                }
                if (clip == null) return;   // keep what plays rather than going silent over a typo
            }
            if (player == null)
            {
                if (clip == null) return;
                var go = new GameObject("Music Player");
                Object.DontDestroyOnLoad(go);
                player = go.AddComponent<MusicPlayer>();
            }
            player.CrossFade(track, clip, fade);
        }

        /// <summary>The right music for a room. Called by RoomTransition on every arrival.</summary>
        public static void ForRoom(Room room)
        {
            if (TitleScreen.IsOpen) return;   // the title keeps its own track until a run begins

            var arena = BossArena.Current;
            if (arena != null && !arena.Won)
            {
                Play(arena.Fighting ? "boss" : null, 2f);   // silent before the fight: the boss's entrance is louder for it
                return;
            }

            if (room == null) return;
            if (!string.IsNullOrEmpty(room.MusicTrack))
            {
                Play(room.MusicTrack);
                return;
            }
            if (room.ZoneId != null && ZoneTracks.TryGetValue(room.ZoneId, out var track)) Play(track);
        }
    }

    /// <summary>Two AudioSources that cross-fade. Made by Music itself; don't add it by hand.</summary>
    public class MusicPlayer : MonoBehaviour
    {
        const float PausedLevel = 0.35f;   // turned down, not stopped, while the pause menu is open

        AudioSource a, b;          // a = the current track, b = the one fading out
        float aLevel, bLevel;      // 0..1 fade levels
        float fadeTime = 1.5f;
        float duck = 1f;
        readonly Dictionary<AudioClip, float> resumeAt = new Dictionary<AudioClip, float>();

        public string CurrentName { get; private set; }

        void Awake()
        {
            a = MakeSource();
            b = MakeSource();
        }

        AudioSource MakeSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.spatialBlend = 0f;
            s.ignoreListenerPause = true;   // the pause menu pauses the game's sounds, not the music
            s.volume = 0f;
            return s;
        }

        public void CrossFade(string name, AudioClip clip, float fade)
        {
            if (clip != null && a.clip == clip && a.isPlaying) return;
            if (clip == null && (a.clip == null || !a.isPlaying)) { CurrentName = null; return; }
            fadeTime = Mathf.Max(0.05f, fade);
            CurrentName = clip != null ? name : null;

            // The current track starts fading out (remembering where it was); the new one fades in
            Remember(b);
            b.Stop();
            (a, b) = (b, a);
            bLevel = aLevel;
            aLevel = 0f;

            a.clip = clip;
            if (clip != null)
            {
                a.time = resumeAt.TryGetValue(clip, out float t) && t < clip.length ? t : 0f;
                a.volume = 0f;
                a.Play();
            }
        }

        void Remember(AudioSource s)
        {
            if (s.clip != null && s.isPlaying) resumeAt[s.clip] = s.time;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float step = dt / fadeTime;
            if (a.clip != null) aLevel = Mathf.MoveTowards(aLevel, 1f, step);
            else aLevel = 0f;
            bLevel = Mathf.MoveTowards(bLevel, 0f, step);
            if (bLevel <= 0f && b.isPlaying)
            {
                Remember(b);
                b.Stop();
            }

            duck = Mathf.MoveTowards(duck, PauseMenu.IsOpen ? PausedLevel : 1f, dt * 2f);
            float master = Music.Volume * duck;
            // Equal-power curves, so a cross-fade doesn't dip in the middle
            a.volume = Mathf.Sin(aLevel * Mathf.PI * 0.5f) * master;
            b.volume = Mathf.Sin(bLevel * Mathf.PI * 0.5f) * master;
        }
    }
}
