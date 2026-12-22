using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Plays the game's sound effects: Sfx.Play("jump"), or Sfx.PlayAt("enemy_die", position) for sounds that come
    /// from somewhere in the room (quieter the further they are from the middle of the screen, silent far off it).
    /// Clips are loaded by name from Assets/Resources/Audio/SFX ([name].wav), made by Tools/Audio/sfx.py.
    /// A missing clip is simply silent. Nothing to set up: the player object (a small pool of AudioSources)
    /// makes itself the first time a sound plays, and survives room loads.
    /// The pause menu pauses the AudioListener; menu sounds pass ui: true so they still play.
    /// </summary>
    public static class Sfx
    {
        /// <summary>Master volume for sound effects, 0..1. Saved in PlayerPrefs ("sfx_volume").</summary>
        public static float Volume
        {
            get
            {
                if (volume < 0f) volume = PlayerPrefs.GetFloat("sfx_volume", 1f);
                return volume;
            }
            set
            {
                volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat("sfx_volume", volume);
            }
        }
        static float volume = -1f;

        /// <summary>Within this distance of the screen's centre a sound plays at full volume...</summary>
        const float NearDistance = 11f;
        /// <summary>...and at this distance it is silent.</summary>
        const float FarDistance = 22f;
        /// <summary>The same sound restarting quicker than this is skipped (many hits in one frame).</summary>
        const float MinRepeat = 0.04f;

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        static SfxPlayer player;

        /// <summary>True if a clip with this name exists.</summary>
        public static bool Has(string name) => Clip(name) != null;

        /// <summary>A sound with no place (the player's own, menus). pitchSpread: random pitch +- this, so repeats vary.</summary>
        public static void Play(string name, float vol = 1f, float pitchSpread = 0.05f, bool ui = false)
        {
            PlayClip(name, vol, pitchSpread, ui);
        }

        /// <summary>A sound from a place in the room: fades out with distance from the screen's centre.</summary>
        public static bool PlayAt(string name, Vector2 position, float vol = 1f, float pitchSpread = 0.06f)
        {
            var cam = Camera.main;
            if (cam != null)
            {
                float d = Vector2.Distance(position, cam.transform.position);
                float far = FarDistance + Mathf.Max(0f, cam.orthographicSize - 7f);   // zoomed-out boss rooms hear further
                if (d >= far) return false;
                vol *= 1f - Mathf.Clamp01((d - NearDistance) / (far - NearDistance));
            }
            return PlayClip(name, vol, pitchSpread, false);
        }

        static bool PlayClip(string name, float vol, float pitchSpread, bool ui)
        {
            var clip = Clip(name);
            if (clip == null || vol <= 0.001f || Volume <= 0f) return false;

            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(name, out float last) && now - last < MinRepeat) return false;
            lastPlayed[name] = now;

            if (player == null)
            {
                var go = new GameObject("Sfx Player");
                Object.DontDestroyOnLoad(go);
                player = go.AddComponent<SfxPlayer>();
            }
            float pitch = 1f + (pitchSpread > 0f ? Random.Range(-pitchSpread, pitchSpread) : 0f);
            player.Play(clip, vol * Volume, pitch, ui);
            return true;
        }

        /// <summary>Stops every copy of this sound that is playing (a charge-up that was let go).</summary>
        public static void Stop(string name)
        {
            var clip = Clip(name);
            if (clip != null && player != null) player.Stop(clip);
        }

        static AudioClip Clip(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!clips.TryGetValue(name, out var clip))
            {
                clip = Resources.Load<AudioClip>("Audio/SFX/" + name);
                clips[name] = clip;   // remembered even when missing, so it is looked up once
            }
            return clip;
        }
    }

    /// <summary>The pool of AudioSources behind Sfx. Made by Sfx itself; don't add it by hand.</summary>
    public class SfxPlayer : MonoBehaviour
    {
        const int PoolSize = 16;
        readonly List<AudioSource> sources = new List<AudioSource>();
        int next;

        void Awake()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;   // 2D: Sfx.PlayAt handles distance itself
                sources.Add(s);
            }
        }

        public void Stop(AudioClip clip)
        {
            foreach (var s in sources)
                if (s.clip == clip && s.isPlaying) s.Stop();
        }

        public void Play(AudioClip clip, float volume, float pitch, bool ui)
        {
            // A free source, else the oldest one
            AudioSource s = null;
            for (int i = 0; i < sources.Count; i++)
            {
                var c = sources[(next + i) % sources.Count];
                if (!c.isPlaying) { s = c; break; }
            }
            if (s == null) s = sources[next];
            next = (sources.IndexOf(s) + 1) % sources.Count;

            s.Stop();
            s.clip = clip;
            s.volume = volume;
            s.pitch = pitch;
            s.ignoreListenerPause = ui;
            s.Play();
        }
    }
}
