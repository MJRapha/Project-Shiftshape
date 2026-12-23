using System;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// A wall that breaks only when the player dashes into it. This is the "door" for the Dash ability.
    /// Setup: a block on the Ground layer with a BoxCollider2D (NOT a trigger) + this script.
    /// Once broken (and saved at a bench / ability steal) it stays broken after loading.
    ///
    /// Each wall needs its own unique id (generated automatically). If you duplicate a wall,
    /// right-click this component's header > "Regenerate Id" on the copy.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class BreakableWall : MonoBehaviour
    {
        [SerializeField] string id;

        bool broken;

        public string Id => id;

        void Start()
        {
            var session = GameSession.Instance;
            if (session != null && session.IsBroken(id)) gameObject.SetActive(false);
        }

        void OnCollisionEnter2D(Collision2D other) => TryBreak(other);
        void OnCollisionStay2D(Collision2D other) => TryBreak(other);

        void TryBreak(Collision2D other)
        {
            var player = other.collider.GetComponentInParent<PlayerController>();
            if (player == null || player.Context == null || !player.Context.IsDashing) return;

            Break();
        }

        /// <summary>Breaks the wall (called by the Dash ability). Returns false if it was already broken.</summary>
        public bool Break()
        {
            if (broken) return false;
            broken = true;

            var session = GameSession.Instance;
            if (session != null) session.MarkBroken(id);

            Sfx.PlayAt("wall_break", transform.position, 1f, 0f);
            var sr = GetComponent<SpriteRenderer>();
            var c = GetComponent<Collider2D>();
            Fx.Debris(c != null ? c.bounds : new Bounds(transform.position, Vector3.one), sr != null ? sr.color : Color.gray, 36);
            CameraFollow2D.Shake(0.25f, 0.3f);
            gameObject.SetActive(false);
            return true;
        }

        void OnValidate()
        {
            if (string.IsNullOrEmpty(id)) id = Guid.NewGuid().ToString("N");
        }

        [ContextMenu("Regenerate Id")]
        void RegenerateId() => id = Guid.NewGuid().ToString("N");
    }
}
