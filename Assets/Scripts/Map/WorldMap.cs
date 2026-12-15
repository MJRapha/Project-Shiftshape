using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shiftshape
{
    /// <summary>
    /// The shape of every room, in one shared map space (room world position + the Room's Map Offset).
    /// Filled by Shiftshape > Rebuild World Map, which reads every scene in the build scene list.
    /// Run it again after changing a level's walls, adding a room or moving a room on the map.
    /// </summary>
    [CreateAssetMenu(menuName = "Shiftshape/World Map")]
    public class WorldMap : ScriptableObject
    {
        public List<MapZone> zones = new List<MapZone>();
        public List<MapRoom> rooms = new List<MapRoom>();

        public MapRoom FindRoom(string id)
        {
            for (int i = 0; i < rooms.Count; i++)
                if (rooms[i] != null && rooms[i].id == id) return rooms[i];
            return null;
        }

        public string ZoneName(string zoneId)
        {
            for (int i = 0; i < zones.Count; i++)
                if (zones[i] != null && zones[i].id == zoneId && !string.IsNullOrEmpty(zones[i].displayName))
                    return zones[i].displayName;
            return zoneId;
        }
    }

    [Serializable]
    public class MapZone
    {
        public string id;
        public string displayName;
    }

    [Serializable]
    public class MapRoom
    {
        public string id;
        public string zoneId;
        public string scene;
        [Tooltip("The room's area (its Camera Bounds) in map space.")]
        public Rect bounds;
        [Tooltip("Walls, floors and platforms (Ground layer) in map space.")]
        public List<Rect> solids = new List<Rect>();
        [Tooltip("Cracked walls: hidden on the map once broken.")]
        public List<MapBreakable> breakables = new List<MapBreakable>();
        public List<Vector2> benches = new List<Vector2>();
    }

    [Serializable]
    public class MapBreakable
    {
        public string id;
        public Rect rect;
    }
}
