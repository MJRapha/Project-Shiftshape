using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Plays the player's pixel-art frames (the Shifter) on the player's own SpriteRenderer.
    /// Frames are PNGs in Assets/Resources/Characters/Shifter named shifter_[clip]_[index].png
    /// (clips: idle, run, jump, fall, wall, dash, hurt, attack, attackup, attackdown, heal, absorb). Replace a PNG with one of the same name to change the art;
    /// a clip with more or fewer frames just works. 32 px = 1 unit, frame pivot in the middle (feet on the bottom row).
    /// Without the PNGs nothing changes (the old placeholder stays). PlayerController adds this component by itself.
    /// </summary>
    public class PlayerSpriteAnimator : MonoBehaviour
    {
        const string Folder = "Characters/Shifter";

        readonly Dictionary<string, Sprite[]> clips = new Dictionary<string, Sprite[]>();
        SpriteRenderer sr;
        PlayerController player;
        PlayerHealth health;
        PlayerMeleeAttack melee;
        PlayerHeal heal;
        AbsorbInteractor absorb;

        const float AttackTime = 0.22f;   // the body's attack frames play over this long
        string current;
        float time;

        void Awake()
        {
            Load();
            if (clips.Count == 0 || !clips.ContainsKey("idle"))
            {
                enabled = false;   // no art: keep the placeholder
                return;
            }

            sr = GetComponent<SpriteRenderer>();
            if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 2;
            sr.sprite = clips["idle"][0];

            // The old placeholder shape (a child called "Capsule") goes away
            var placeholder = transform.Find("Capsule");
            if (placeholder != null) placeholder.gameObject.SetActive(false);

            player = GetComponent<PlayerController>();
            health = GetComponent<PlayerHealth>();
            melee = GetComponent<PlayerMeleeAttack>();
            heal = GetComponent<PlayerHeal>();
            absorb = GetComponent<AbsorbInteractor>();
        }

        void Load()
        {
            var lists = new Dictionary<string, SortedDictionary<int, Sprite>>();
            foreach (var s in Resources.LoadAll<Sprite>(Folder))
            {
                // shifter_run_3 -> clip "run", frame 3
                var parts = s.name.Split('_');
                if (parts.Length < 3 || !int.TryParse(parts[parts.Length - 1], out int index)) continue;
                string clip = parts[parts.Length - 2];
                if (!lists.TryGetValue(clip, out var list)) lists[clip] = list = new SortedDictionary<int, Sprite>();
                list[index] = s;
            }
            foreach (var pair in lists) clips[pair.Key] = new List<Sprite>(pair.Value.Values).ToArray();
        }

        void LateUpdate()
        {
            if (player == null || player.Context == null) return;
            var ctx = player.Context;
            Vector2 v = ctx.Velocity;

            string clip;
            float fps;
            bool loop = true;
            bool wall = false;   // true = show the sprite mirrored (looking away from Facing)
            float sinceSwing = melee != null ? Time.time - melee.LastSwingTime : 99f;
            if (health != null && health.RecentlyHurt) { clip = "hurt"; fps = 1f; }
            else if (sinceSwing < AttackTime)
            {
                clip = melee.LastDirection == PlayerMeleeAttack.Direction.Up ? "attackup"
                     : melee.LastDirection == PlayerMeleeAttack.Direction.Down ? "attackdown" : "attack";
                fps = Count(clip) / AttackTime;
                loop = false;
            }
            else if (ctx.IsDashing) { clip = "dash"; fps = 1f; }
            else if (heal != null && heal.IsHealing) { clip = "heal"; fps = 8f; }
            else if (absorb != null && absorb.IsAbsorbing) { clip = "absorb"; fps = 10f; }
            else if (!ctx.IsGrounded && ctx.TouchingWall && v.y < 0f && ctx.WallDirection == ctx.Facing)
            {
                // Pressed against the wall, but looking out at where the jump will go
                clip = "wall"; fps = 1f; wall = true;
            }
            else if (!ctx.IsGrounded)
            {
                clip = v.y > 0.5f ? "jump" : "fall"; fps = 8f;
                // In the air, look where the body is flying. After a wall jump the player usually still holds toward
                // the wall (which turns Facing back to it), but the jump carries them away from it.
                if (Mathf.Abs(v.x) > 2f && Mathf.Sign(v.x) != ctx.Facing) wall = true;   // flipped, like on the wall
            }
            else if (Mathf.Abs(v.x) > 0.5f) { clip = "run"; fps = Mathf.Lerp(7f, 13f, Mathf.Abs(v.x) / 8f); }
            else { clip = "idle"; fps = 5f; }

            if (!clips.ContainsKey(clip)) clip = clip.StartsWith("attack") && clips.ContainsKey("attack") ? "attack"
                                              : clip == "wall" || clip == "hurt" || clip == "dash" ? "fall" : "idle";
            if (!clips.ContainsKey(clip)) clip = "idle";
            sr.flipX = wall;

            if (clip != current)
            {
                current = clip;
                time = 0f;
            }
            time += Time.deltaTime;

            var frames = clips[clip];
            int i = (int)(time * fps);
            sr.sprite = frames[loop ? i % frames.Length : Mathf.Min(i, frames.Length - 1)];
        }

        int Count(string clip) => clips.TryGetValue(clip, out var f) ? f.Length : 1;
    }
}
