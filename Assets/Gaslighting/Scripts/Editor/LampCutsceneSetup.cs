using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Set Up Lamp Cutscenes (open scene): adds a LampCutscene to the lamps named
    /// "garden_light" and "final_light" (framing the garden / shifting down-right onto the road).
    /// Marks the scene dirty; save to keep it. Tweak the framing on each LampCutscene afterwards.
    /// </summary>
    static class LampCutsceneSetup
    {
        [MenuItem("Tools/Gaslighting/Set Up Lamp Cutscenes (open scene)")]
        static void Run()
        {
            int done = 0;
            done += Setup("garden_light", LampCutscene.Framing.LitArea, Vector2.zero);
            done += Setup("final_light", LampCutscene.Framing.LitArea, Vector2.zero); // searchlight: centre where the beam lands
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i));
            Debug.Log($"Gaslighting: lamp cutscenes set up on {done} lamp(s). Save the scene to keep them.");
        }

        static int Setup(string name, LampCutscene.Framing framing, Vector2 shift)
        {
            GameObject go = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == name) { go = t.gameObject; break; }
            if (!go)
            {
                Debug.LogWarning($"Gaslighting: no object named '{name}' in the open scene.");
                return 0;
            }
            var lamp = go.GetComponentInParent<StreetLamp>();
            if (!lamp) lamp = go.GetComponentInChildren<StreetLamp>(true);
            if (!lamp)
            {
                Debug.LogWarning($"Gaslighting: '{name}' has no StreetLamp.", go);
                return 0;
            }
            var cs = lamp.GetComponent<LampCutscene>();
            if (!cs) cs = Undo.AddComponent<LampCutscene>(lamp.gameObject);
            Undo.RecordObject(cs, "Set up lamp cutscene");
            cs.lamp = lamp;
            cs.framing = framing;
            cs.screenShift = shift;
            cs.duration = 15f;
            if (name == "final_light") cs.loadSceneAfter = "MainMenu"; // the game ends here
            PrefabUtility.RecordPrefabInstancePropertyModifications(cs);
            Debug.Log($"Gaslighting: '{name}' -> LampCutscene ({framing}, shift {shift}).", lamp);
            return 1;
        }
    }
}
