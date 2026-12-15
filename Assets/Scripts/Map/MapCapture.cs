using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// Reads a room's shape from its scene: used by the editor's Rebuild World Map, and at runtime for rooms
    /// missing from the World Map asset (so a forgotten rebuild still shows visited rooms).
    /// </summary>
    public static class MapCapture
    {
        public static MapRoom Capture(Room room)
        {
            Vector2 offset = room.MapOffset;
            int ground = LayerMask.NameToLayer("Ground");

            var data = new MapRoom
            {
                id = room.Id,
                zoneId = room.ZoneId,
                scene = room.gameObject.scene.name,
                bounds = room.CameraBounds != null ? Offset(WorldRect(room.CameraBounds), offset) : new Rect(offset, Vector2.zero)
            };

            foreach (var root in room.gameObject.scene.GetRootGameObjects())
            {
                foreach (var col in root.GetComponentsInChildren<Collider2D>())
                {
                    if (col.isTrigger || !col.enabled) continue;

                    var wall = col.GetComponentInParent<BreakableWall>();
                    if (wall != null)
                        data.breakables.Add(new MapBreakable { id = wall.Id, rect = Offset(WorldRect(col), offset) });
                    else if (col.gameObject.layer == ground)
                        data.solids.Add(Offset(WorldRect(col), offset));
                }
                foreach (var bench in root.GetComponentsInChildren<Bench>())
                    data.benches.Add((Vector2)bench.transform.position + offset);
            }
            return data;
        }

        /// <summary>World-space rectangle of a collider. Works in the editor too (no physics needed for boxes).</summary>
        public static Rect WorldRect(Collider2D col)
        {
            if (col is BoxCollider2D box)
            {
                Vector2 half = box.size * 0.5f;
                Vector2 a = box.transform.TransformPoint(box.offset - half);
                Vector2 b = box.transform.TransformPoint(box.offset + half);
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            }
            Bounds bb = col.bounds;
            return Rect.MinMaxRect(bb.min.x, bb.min.y, bb.max.x, bb.max.y);
        }

        static Rect Offset(Rect r, Vector2 offset) => new Rect(r.position + offset, r.size);
    }

    /// <summary>The World Map asset in use, plus rooms captured at runtime that the asset is missing.</summary>
    public static class MapData
    {
        public static WorldMap Asset;
        static readonly Dictionary<string, MapRoom> runtimeRooms = new Dictionary<string, MapRoom>();

        public static MapRoom Find(string id)
        {
            var r = Asset != null ? Asset.FindRoom(id) : null;
            if (r != null) return r;
            runtimeRooms.TryGetValue(id, out r);
            return r;
        }

        /// <summary>Every known room: the asset's, then any captured at runtime.</summary>
        public static IEnumerable<MapRoom> AllRooms()
        {
            if (Asset != null) foreach (var r in Asset.rooms) if (r != null) yield return r;
            foreach (var r in runtimeRooms.Values) yield return r;
        }

        /// <summary>Called by Room when its scene loads.</summary>
        public static void RememberIfMissing(Room room)
        {
            if (Asset != null && Asset.FindRoom(room.Id) != null) return;
            if (runtimeRooms.ContainsKey(room.Id)) return;

            runtimeRooms[room.Id] = MapCapture.Capture(room);
            Debug.LogWarning($"World Map: room '{room.Id}' is not in the World Map asset, so it only shows once visited. " +
                             "Run Shiftshape > Rebuild World Map.");
        }
    }
}
