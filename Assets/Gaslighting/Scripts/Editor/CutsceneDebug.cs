using UnityEditor;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Debug > Play garden_light / final_light Cutscene
    /// In Play mode: puts the player next to the lamp, switches it on and plays its cutscene, so you can check a
    /// cutscene without walking there. (final_light ends by loading the main menu, as in the game.)
    /// </summary>
    static class CutsceneDebug
    {
        [MenuItem("Tools/Gaslighting/Debug/Play garden_light Cutscene (Play mode)")]
        static void Garden() => Play("garden_light");

        [MenuItem("Tools/Gaslighting/Debug/Play final_light Cutscene (Play mode)")]
        static void Final() => Play("final_light");

        [MenuItem("Tools/Gaslighting/Debug/Play garden_light Cutscene (Play mode)", true)]
        [MenuItem("Tools/Gaslighting/Debug/Play final_light Cutscene (Play mode)", true)]
        static bool CanPlay() => Application.isPlaying;

        static void Play(string name)
        {
            LampCutscene cs = null;
            foreach (var c in Object.FindObjectsByType<LampCutscene>(FindObjectsSortMode.None))
                if (c.name == name) { cs = c; break; }
            if (!cs)
            {
                Debug.LogWarning($"Gaslighting: no '{name}' cutscene in the scene.");
                return;
            }
            var lamp = cs.lamp ? cs.lamp : cs.GetComponent<StreetLamp>();
            var player = IsometricPlayerController.Instance;
            if (player && lamp)
            {
                var cam = Object.FindFirstObjectByType<IsometricCameraFollow>();
                // Stand a step in front of the lamp, on the camera's side.
                Vector3 toCam = cam ? Vector3.ProjectOnPlane(-cam.transform.forward, Vector3.up).normalized : Vector3.back;
                player.Teleport(lamp.transform.position + toCam * 1.2f, player.transform.rotation);
                if (cam) cam.SnapToTarget();
            }
            if (lamp && !lamp.IsOn) lamp.SetOn(true);
            cs.StartCoroutine(cs.Play());
            Debug.Log($"Gaslighting debug: playing the {name} cutscene.");
        }
    }
}
