using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Smooth 2D follow camera with look-ahead in the facing direction and optional level bounds.
    /// Add to the Main Camera (must be Orthographic), drag the player into "Target".
    /// For a bigger game you can switch to Cinemachine later; this needs no packages.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] Transform target;

        [Header("Follow")]
        [SerializeField] Vector2 offset = new Vector2(0f, 1f);
        [Tooltip("Higher = lazier camera.")]
        [SerializeField] float smoothTime = 0.15f;

        [Header("Look-ahead")]
        [SerializeField] float lookAheadDistance = 2f;
        [SerializeField] float lookAheadSpeed = 6f;

        [Header("Level bounds (optional)")]
        [Tooltip("A BoxCollider2D (can be a trigger, on no layer that matters) that covers the whole level. The camera never shows outside it.")]
        [SerializeField] Collider2D levelBounds;

        Camera cam;
        Vector3 velocity;
        float lookAhead;

        void Awake()
        {
            cam = GetComponent<Camera>();
        }

        void Start()
        {
            if (target == null)
            {
                var p = FindFirstObjectByType<PlayerController>();
                if (p != null) target = p.transform;
            }

            // Start exactly on the player, no swoop at the beginning
            if (target != null) transform.position = Clamp(Desired());
        }

        void LateUpdate()
        {
            if (target == null) return;

            // Facing is encoded in the sign of localScale.x (set by PlayerController)
            float facing = Mathf.Sign(target.localScale.x);
            lookAhead = Mathf.MoveTowards(lookAhead, facing * lookAheadDistance, lookAheadSpeed * Time.deltaTime);

            Vector3 goal = Clamp(Desired());
            transform.position = Vector3.SmoothDamp(transform.position, goal, ref velocity, smoothTime);
        }

        /// <summary>Called by RoomTransition when a room loads. Null = no limits.</summary>
        public void SetBounds(Collider2D bounds) => levelBounds = bounds;

        /// <summary>Jump straight to the player, no smoothing (after a room change).</summary>
        public void SnapToTarget()
        {
            if (target == null) return;
            lookAhead = Mathf.Sign(target.localScale.x) * lookAheadDistance;
            velocity = Vector3.zero;
            transform.position = Clamp(Desired());
        }

        Vector3 Desired()
        {
            return new Vector3(
                target.position.x + offset.x + lookAhead,
                target.position.y + offset.y,
                transform.position.z);
        }

        Vector3 Clamp(Vector3 pos)
        {
            if (levelBounds == null || !cam.orthographic) return pos;

            Bounds b = levelBounds.bounds;
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;

            // If the level is smaller than the view, just centre on it
            pos.x = b.size.x <= halfW * 2f ? b.center.x : Mathf.Clamp(pos.x, b.min.x + halfW, b.max.x - halfW);
            pos.y = b.size.y <= halfH * 2f ? b.center.y : Mathf.Clamp(pos.y, b.min.y + halfH, b.max.y - halfH);
            return pos;
        }
    }
}
