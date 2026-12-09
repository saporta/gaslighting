using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Set Up Zoom Sequence (open scene)
    ///   Start: Fully In.
    ///   DoorPair_firstzoom:  Door 1 -> 2 zooms to Mid, Door 2 -> 1 back to Fully In.
    ///   PosterSwitch:        switching it on zooms Fully Out.
    ///   DoorPair_secondzoom: Door 1 -> 2 zooms to Mid, Door 2 -> 1 back to Fully Out.
    /// A door's zoom happens when the player goes through that door. Undoable; save the scene.
    /// </summary>
    static class ZoomSetup
    {
        const float Seconds = 1.6f;

        [MenuItem("Tools/Gaslighting/Set Up Zoom Sequence (open scene)")]
        static void Run()
        {
            var report = new System.Text.StringBuilder();

            var cam = Object.FindFirstObjectByType<IsometricCameraFollow>();
            if (cam)
            {
                Undo.RecordObject(cam, "Zoom sequence");
                cam.startZoom = ZoomLevel.FullyIn;
                Record(cam);
                report.Append($"start Fully In ({cam.fullyInSize}); ");
            }
            else report.Append("NO camera rig; ");

            report.Append(SetPair("DoorPair_firstzoom", ZoomLevel.Mid, ZoomLevel.FullyIn));
            report.Append(SetPair("DoorPair_secondzoom", ZoomLevel.Mid, ZoomLevel.FullyOut));

            LightSwitch sw = null;
            foreach (var s in Object.FindObjectsByType<LightSwitch>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (Same(s.name, "PosterSwitch")) { sw = s; break; }
            if (sw)
            {
                Undo.RecordObject(sw, "Zoom sequence");
                sw.cameraZoom.Set(ZoomLevel.FullyOut, Seconds);
                Record(sw);
                report.Append("PosterSwitch -> Fully Out.");
            }
            else report.Append("NO PosterSwitch found.");

            if (cam) EditorSceneManager.MarkSceneDirty(cam.gameObject.scene);
            Debug.Log("Gaslighting zoom sequence: " + report + " Sizes are on the camera rig (Fully In / Mid / Fully Out). Save the scene.");
        }

        static string SetPair(string name, ZoomLevel goingIn, ZoomLevel comingBack)
        {
            DoorPair pair = null;
            foreach (var p in Object.FindObjectsByType<DoorPair>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (Same(p.name, name)) { pair = p; break; }
            if (!pair || !pair.doorA || !pair.doorB) return $"NO {name} (or its doors) found; ";

            Undo.RecordObject(pair.doorA, "Zoom sequence");
            Undo.RecordObject(pair.doorB, "Zoom sequence");
            pair.doorA.cameraZoom.Set(goingIn, Seconds);
            pair.doorB.cameraZoom.Set(comingBack, Seconds);
            Record(pair.doorA);
            Record(pair.doorB);
            return $"{name}: '{pair.doorA.name}' -> {goingIn}, '{pair.doorB.name}' -> {comingBack}; ";
        }

        static void Record(Object o)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
            EditorUtility.SetDirty(o);
        }

        static bool Same(string a, string b) =>
            string.Equals(a.Replace("_", "").Replace(" ", ""), b.Replace("_", "").Replace(" ", ""), System.StringComparison.OrdinalIgnoreCase);
    }
}
