using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Set Up Lift: finds the objects named "lift" and "lift_plane" in the open scene, makes
    /// lift_plane a WalkableSurface (if it isn't already) and adds a <see cref="Lift"/> to lift wired to it.
    /// Marks the scene dirty but doesn't save it.
    /// </summary>
    static class LiftSetup
    {
        [MenuItem("Tools/Gaslighting/Set Up Lift (lift + lift_plane)")]
        static void SetUp()
        {
            var lift = FindByName("lift");
            var plane = FindByName("lift_plane");
            if (!lift || !plane)
            {
                EditorUtility.DisplayDialog("Set Up Lift",
                    $"Couldn't find {(lift ? "" : "\"lift\" ")}{(plane ? "" : "\"lift_plane\"")} in the open scene.", "OK");
                return;
            }

            var surface = plane.GetComponent<WalkableSurface>();
            if (!surface) surface = Undo.AddComponent<WalkableSurface>(plane);

            var liftComp = lift.GetComponent<Lift>();
            if (!liftComp) liftComp = Undo.AddComponent<Lift>(lift);
            Undo.RecordObject(liftComp, "Set Up Lift");
            liftComp.walkSurface = surface;
            PrefabUtility.RecordPrefabInstancePropertyModifications(liftComp);

            string height = liftComp.TryFindFloorAbove(out float h)
                ? $"floor above found {h:0.##} m up"
                : $"no floor found above, using travelHeight {liftComp.travelHeight} m";
            EditorSceneManager.MarkSceneDirty(lift.scene);
            Selection.activeGameObject = lift;
            Debug.Log($"Gaslighting: lift set up on '{lift.name}' with surface '{plane.name}' ({height}). Save the scene to keep it.", lift);
        }

        static GameObject FindByName(string name)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (string.Equals(t.name, name, System.StringComparison.OrdinalIgnoreCase)) return t.gameObject;
            return null;
        }
    }
}
