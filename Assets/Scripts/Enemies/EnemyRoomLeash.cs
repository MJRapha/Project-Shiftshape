using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Keeps an ordinary enemy inside its room: it can't leap, fly or get knocked out through a doorway (the doors
    /// sit in the 1-unit-thick outer walls). Uses the room's camera bounds shrunk by the wall thickness.
    /// AbsorbTarget adds this by itself to every enemy that isn't a boss.
    /// </summary>
    public class EnemyRoomLeash : MonoBehaviour
    {
        const float WallThickness = 1f;

        Rigidbody2D body;
        Collider2D col;
        bool hasBounds;
        float minX, maxX;

        void Start()
        {
            body = GetComponent<Rigidbody2D>();
            col = GetComponent<Collider2D>();
            var room = Room.Current;
            if (body == null || col == null || room == null || room.CameraBounds == null) { enabled = false; return; }

            Bounds b = room.CameraBounds.bounds;
            minX = b.min.x + WallThickness;
            maxX = b.max.x - WallThickness;
            hasBounds = maxX - minX > 1f;
        }

        void FixedUpdate()
        {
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
