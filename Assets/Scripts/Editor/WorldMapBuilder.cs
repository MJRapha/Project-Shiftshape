using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shiftshape.EditorTools
{
    /// <summary>
    /// Shiftshape > Rebuild World Map: opens every scene in the build scene list, reads its Room
    /// (walls, floors, benches, cracked walls, Zone Id, Map Offset) and writes it into the World Map asset.
    /// Run it after changing a level, adding a room or moving a room's Map Offset.
    /// </summary>
    public static class WorldMapBuilder
    {
        [MenuItem("Shiftshape/Rebuild World Map")]
        public static void Rebuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Rebuild World Map", "Stop Play mode first.", "OK");
                return;
            }

            var guids = AssetDatabase.FindAssets("t:WorldMap");
            if (guids.Length == 0)
            {
                EditorUtility.DisplayDialog("Rebuild World Map",
                    "No World Map asset found. Create one with Assets > Create > Shiftshape > World Map.", "OK");
                return;
            }
            string mapPath = AssetDatabase.GUIDToAssetPath(guids[0]);

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // Open one scene at a time (each room has its own Global Light 2D, and URP complains
            // when two are loaded together), then put back whatever scenes were open before.
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var rooms = new List<MapRoom>();
            var problems = new List<string>();

            foreach (var entry in EditorBuildSettings.scenes)
            {
                if (!entry.enabled) continue;

                Scene scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);

                Room room = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    room = root.GetComponentInChildren<Room>();
                    if (room != null) break;
                }

                if (room == null) problems.Add($"{entry.path}: no Room object, skipped");
                else rooms.Add(MapCapture.Capture(room));
            }

            if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);

            // Load the asset only now: opening scenes in Single mode unloads unused assets,
            // which would destroy a copy loaded before the loop.
            var map = AssetDatabase.LoadAssetAtPath<WorldMap>(mapPath);
            if (map == null)
            {
                Debug.LogError("World Map: could not load " + mapPath);
                return;
            }

            Undo.RecordObject(map, "Rebuild World Map");
            map.rooms = rooms;
            foreach (var r in rooms)
            {
                if (string.IsNullOrEmpty(r.zoneId) || map.zones.Exists(z => z.id == r.zoneId)) continue;
                map.zones.Add(new MapZone { id = r.zoneId, displayName = r.zoneId });
            }
            EditorUtility.SetDirty(map);
            AssetDatabase.SaveAssets();

            foreach (var p in problems) Debug.LogWarning("World Map: " + p);
            Debug.Log($"World Map rebuilt: {rooms.Count} room(s).", map);
        }
    }
}
