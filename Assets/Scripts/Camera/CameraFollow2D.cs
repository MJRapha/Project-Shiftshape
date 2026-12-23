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
        Vector3 smoothPos;      // where the camera is without shake
        float defaultSize;      // orthographic size set in the scene
        float targetSize;
        float shakeAmount, shakeTime, shakeTimer;

        static CameraFollow2D instance;

        void Awake()
        {
            cam = GetComponent<Camera>();
            instance = this;
            defaultSize = targetSize = cam.orthographicSize;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Shakes the camera (landings, big hits). Overlapping shakes keep the stronger one.</summary>
        public static void Shake(float amount, float seconds)
        {
            if (instance == null || seconds <= 0f || !GameSettings.ScreenShake) return;
            if (instance.shakeTimer > 0f && instance.shakeAmount * (instance.shakeTimer / instance.shakeTime) > amount) return;
            instance.shakeAmount = amount;
            instance.shakeTime = instance.shakeTimer = seconds;
        }

        /// <summary>Zoom for this room (orthographic size). 0 = the size set in the scene.</summary>
        public void SetSize(float size, bool instant)
        {
            targetSize = size > 0f ? size : defaultSize;
            if (instant) cam.orthographicSize = targetSize;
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
            smoothPos = transform.position;
        }

        void LateUpdate()
        {
            if (target == null) return;

            // Facing is encoded in the sign of localScale.x (set by PlayerController)
            float facing = Mathf.Sign(target.localScale.x);
            lookAhead = Mathf.MoveTowards(lookAhead, facing * lookAheadDistance, lookAheadSpeed * Time.deltaTime);

            if (!Mathf.Approximately(cam.orthographicSize, targetSize))
                cam.orthographicSize = Mathf.MoveTowards(cam.orthographicSize, targetSize, 6f * Time.unscaledDeltaTime);

            Vector3 goal = Clamp(Desired());
            smoothPos = Vector3.SmoothDamp(smoothPos, goal, ref velocity, smoothTime);

            Vector3 shake = Vector3.zero;
            if (shakeTimer > 0f)
            {
                shakeTimer -= Time.unscaledDeltaTime;
                float k = shakeAmount * Mathf.Max(0f, shakeTimer) / shakeTime;
                shake = new Vector3(Random.Range(-k, k), Random.Range(-k, k), 0f);
            }
            transform.position = smoothPos + shake;
        }

        /// <summary>Called by RoomTransition when a room loads. Null = no limits.</summary>
        public void SetBounds(Collider2D bounds) => levelBounds = bounds;

        /// <summary>Jump straight to the player, no smoothing (after a room change).</summary>
        public void SnapToTarget()
        {
            if (target == null) return;
            lookAhead = Mathf.Sign(target.localScale.x) * lookAheadDistance;
            velocity = Vector3.zero;
            transform.position = smoothPos = Clamp(Desired());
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
