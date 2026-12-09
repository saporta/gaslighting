using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Add Fleeing Runners To final_light (open scene)
    /// Adds a <see cref="CutsceneRunners"/> crowd to the final_light cutscene. The run path goes along the road the
    /// searchlight hits, from screen-right to screen-left, centred on the beam. Move the "RunPathStart" /
    /// "RunPathEnd" children of final_light to change it. Marks the scene dirty; save to keep it.
    /// </summary>
    static class CutsceneRunnersSetup
    {
        const string SheetPath = "Assets/Gaslighting/Sprites/Runner/Runner_Run_DownRight.png";
        const string MaterialPath = "Assets/Gaslighting/Materials/PlayerSprite.mat";

        [MenuItem("Tools/Gaslighting/Add Fleeing Runners To final_light (open scene)")]
        static void Run()
        {
            GameObject go = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == "final_light") { go = t.gameObject; break; }
            var cutscene = go ? go.GetComponentInParent<LampCutscene>() : null;
            if (!cutscene)
            {
                Debug.LogWarning("Gaslighting: no 'final_light' with a LampCutscene in the open scene.");
                return;
            }
            var lamp = cutscene.lamp ? cutscene.lamp : cutscene.GetComponent<StreetLamp>();
            var root = cutscene.transform;

            var frames = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>()
                .OrderBy(s => s.name.Length).ThenBy(s => s.name).ToArray();
            if (frames.Length == 0)
            {
                Debug.LogWarning($"Gaslighting: no sprites in {SheetPath} (still importing?).");
                return;
            }

            // Path along the road under the beam, running toward screen-left.
            Vector3 center = lamp ? lamp.LitAreaCenter : root.position;
            Vector3 axis = Vector3.right;
            float halfWidth = 2.5f;
            var road = FindRoadUnder(center);
            if (road.HasValue)
            {
                var b = road.Value;
                axis = b.size.x >= b.size.z ? Vector3.right : Vector3.forward;
                halfWidth = Mathf.Clamp(Mathf.Min(b.size.x, b.size.z) * 0.4f, 0.5f, 3f);
                center.y = b.max.y;
            }
            var cam = Camera.main;
            Vector3 screenRight = cam ? Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized : Vector3.right;
            if (Vector3.Dot(axis, screenRight) > 0f) axis = -axis; // run toward screen-left
            const float halfLength = 11f;

            var start = EnsureChild(root, "RunPathStart");
            var end = EnsureChild(root, "RunPathEnd");
            Undo.RecordObject(start, "Runner path");
            Undo.RecordObject(end, "Runner path");
            start.position = center - axis * halfLength;
            end.position = center + axis * halfLength;

            var runners = root.GetComponent<CutsceneRunners>();
            if (!runners) runners = Undo.AddComponent<CutsceneRunners>(root.gameObject);
            Undo.RecordObject(runners, "Fleeing runners");
            runners.cutscene = cutscene;
            runners.litBy = lamp;
            runners.startPoint = start;
            runners.endPoint = end;
            runners.streetHalfWidth = halfWidth;
            runners.runFrames = frames;
            runners.material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);

            // Room for "half the cutscene" of runners before the tank.
            if (cutscene.duration < 12f)
            {
                Undo.RecordObject(cutscene, "Cutscene duration");
                cutscene.duration = 15f;
            }

            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Selection.activeGameObject = root.gameObject;
            Debug.Log($"Gaslighting: {runners.count} runners added to final_light ({frames.Length} frames), running " +
                      $"{halfLength * 2f:0} m along the road through the beam. Move RunPathStart/RunPathEnd to adjust; save the scene.", runners);
        }

        static Transform EnsureChild(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t) return t;
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Runner path");
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>Bounds of the road/asphalt renderer under a point, if any.</summary>
        static Bounds? FindRoadUnder(Vector3 p)
        {
            Bounds? best = null;
            float bestDy = float.MaxValue;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var m = r.sharedMaterial;
                if (!m || !(m.name.Contains("Road") || m.name.Contains("Asphalt"))) continue;
                var b = r.bounds;
                if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z) continue;
                float dy = Mathf.Abs(b.max.y - p.y);
                if (dy < bestDy) { bestDy = dy; best = b; }
            }
            return best;
        }
    }
}
