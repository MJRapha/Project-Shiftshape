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
            var guids = AssetDatabase.FindAssets("t:WorldMap");
            if (guids.Length == 0)
            {
                EditorUtility.DisplayDialog("Rebuild World Map",
                    "No World Map asset found. Create one with Assets > Create > Shiftshape > World Map.", "OK");
                return;
            }
            var map = AssetDatabase.LoadAssetAtPath<WorldMap>(AssetDatabase.GUIDToAssetPath(guids[0]));

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var rooms = new List<MapRoom>();
            var problems = new List<string>();

            foreach (var entry in EditorBuildSettings.scenes)
            {
                if (!entry.enabled) continue;

                Scene scene = SceneManager.GetSceneByPath(entry.path);
                bool openedHere = !scene.isLoaded;
                if (openedHere) scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Additive);

                Room room = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    room = root.GetComponentInChildren<Room>();
                    if (room != null) break;
                }

                if (room == null) problems.Add($"{entry.path}: no Room object, skipped");
                else rooms.Add(MapCapture.Capture(room));

                if (openedHere) EditorSceneManager.CloseScene(scene, true);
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
