using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Keeps an ordinary enemy inside its room: it can't leap, fly or get knocked out through a doorway (the doors
    /// sit in the 1-unit-thick outer walls). Uses the room's camera bounds shrunk by the wall thickness.
    /// AbsorbTarget adds this by itself to every enemy that isn't a boss. Enemy scripts ask <see cref="AtEdge"/> and
    /// turn around there as if it were a wall, so they don't keep pushing against it.
    /// </summary>
    public class EnemyRoomLeash : MonoBehaviour
    {
        const float WallThickness = 1f;

        Rigidbody2D body;
        Collider2D col;
        bool hasBounds, initDone;
        float minX, maxX;

        void Init()
        {
            if (initDone) return;
            initDone = true;
            body = GetComponent<Rigidbody2D>();
            col = GetComponent<Collider2D>();
            var room = Room.Current;
            if (body == null || col == null || room == null || room.CameraBounds == null) return;

            Bounds b = room.CameraBounds.bounds;
            minX = b.min.x + WallThickness;
            maxX = b.max.x - WallThickness;
            hasBounds = maxX - minX > 1f;
        }

        /// <summary>True when the enemy is within <paramref name="margin"/> of the room's edge on side dir (-1 / 1).</summary>
        public bool AtEdge(int dir, float margin = 0.15f)
        {
            Init();
            if (!hasBounds || dir == 0) return false;
            Bounds b = col.bounds;
            return dir > 0 ? b.max.x >= maxX - margin : b.min.x <= minX + margin;
        }

        void FixedUpdate()
        {
            Init();
            if (!hasBounds) return;

            Bounds b = col.bounds;
            float push = 0f;
            if (b.min.x < minX) push = minX - b.min.x;
            else if (b.max.x > maxX) push = maxX - b.max.x;
            if (push == 0f) return;

            // Back inside, and stop moving further out (it falls straight down from there)
            body.position += new Vector2(push, 0f);
            var v = body.linearVelocity;
            if (v.x * push < 0f) v.x = 0f;
            body.linearVelocity = v;
        }
    }
}
