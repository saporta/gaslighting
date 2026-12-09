using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Create Wall Light Prefab
    ///   Builds Prefabs/WallLight.prefab: a small toggleable wall lamp. Its pivot is the mounting point on the wall;
    ///   place it on a wall face with the blue (Z) arrow pointing out of the wall. It finds the floor below itself.
    ///
    /// Tools > Gaslighting > Replace final_light With Searchlight (open scene)
    ///   Swaps the lamp post named "final_light" for a big searchlight aimed down at the road (its "AimTarget"
    ///   child: move it to re-aim). The final_light cutscene camera centres on where the beam lands.
    /// </summary>
    static class LightFixturesBuilder
    {
        const string PrefabDir = "Assets/Gaslighting/Prefabs";
        const string MatDir = "Assets/Gaslighting/Materials";

        static Material Metal => AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/LampMetal.mat");
        static Material Bulb => AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/LampBulb.mat");

        // ------------------------------------------------------------------ wall light

        [MenuItem("Tools/Gaslighting/Create Wall Light Prefab")]
        static void CreateWallLightPrefab()
        {
            var root = new GameObject("WallLight");
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            // Pivot = mounting point on the wall surface, +Z points out of the wall.
            Prim(PrimitiveType.Cube, "Backplate", visual, new Vector3(0f, 0f, 0.02f), new Vector3(0.16f, 0.24f, 0.04f), Metal);
            Prim(PrimitiveType.Cube, "Arm", visual, new Vector3(0f, 0.04f, 0.15f), new Vector3(0.04f, 0.04f, 0.24f), Metal);
            Prim(PrimitiveType.Cylinder, "Shade", visual, new Vector3(0f, 0.04f, 0.3f), new Vector3(0.26f, 0.04f, 0.26f), Metal);
            Prim(PrimitiveType.Cube, "CageBarL", visual, new Vector3(-0.09f, -0.06f, 0.3f), new Vector3(0.015f, 0.16f, 0.015f), Metal);
            Prim(PrimitiveType.Cube, "CageBarR", visual, new Vector3(0.09f, -0.06f, 0.3f), new Vector3(0.015f, 0.16f, 0.015f), Metal);
            Prim(PrimitiveType.Cube, "CageBarF", visual, new Vector3(0f, -0.06f, 0.39f), new Vector3(0.015f, 0.16f, 0.015f), Metal);
            var bulb = Prim(PrimitiveType.Sphere, "Bulb", visual, new Vector3(0f, -0.05f, 0.3f), Vector3.one * 0.13f, Bulb);

            var lightGo = new GameObject("LampLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, -0.15f, 0.3f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Spot;
            light.shadows = LightShadows.Soft;
            var revealer = lightGo.AddComponent<FogRevealer>();

            var lamp = root.AddComponent<StreetLamp>();
            lamp.lampLight = light;
            lamp.fogRevealer = revealer;
            lamp.bulbRenderer = bulb.GetComponent<Renderer>();
            lamp.startOn = false;
            lamp.lightRadius = 3f;
            lamp.intensity = 7f;
            lamp.lightColor = new Color(1f, 0.78f, 0.5f);
            lamp.fogClearMultiplier = 1.3f;
            lamp.findGroundBelow = true;
            lamp.promptHeight = 0.5f;
            lamp.promptText = "[E] Toggle light";
            lamp.interactDistance = 2.2f;
            lamp.flickerDuration = 0.7f;
            lamp.warmUpDuration = 1f;
            lamp.bounceStrength = 0.06f;
            lamp.shaftStrength = 0.45f;
            lamp.glowStrength = 0.7f;
            lamp.glowSize = 0.8f;
            lamp.bulbEmissionIntensity = 6f;

            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            lamp.audioSource = audio;

            string path = $"{PrefabDir}/WallLight.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
            Debug.Log($"Gaslighting: created {path}. Drag it onto a wall (blue arrow out of the wall), about 2.2 m up.");
        }

        // ------------------------------------------------------------------ searchlight

        [MenuItem("Tools/Gaslighting/Replace final_light With Searchlight (open scene)")]
        static void ReplaceFinalLight()
        {
            GameObject old = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == "final_light") { old = t.gameObject; break; }
            if (!old)
            {
                Debug.LogWarning("Gaslighting: no object named 'final_light' in the open scene.");
                return;
            }
            var oldLamp = old.GetComponentInParent<StreetLamp>();
            if (!oldLamp) oldLamp = old.GetComponentInChildren<StreetLamp>(true);
            var oldRoot = oldLamp ? oldLamp.gameObject : old;
            if (oldLamp && oldLamp.aimTarget)
            {
                Debug.Log("Gaslighting: final_light is already a searchlight. Move its AimTarget to re-aim it.", oldLamp);
                return;
            }
            var oldCutscene = oldRoot.GetComponent<LampCutscene>();
            float duration = oldCutscene ? oldCutscene.duration : 15f;
            float saturation = oldCutscene ? oldCutscene.saturation : 0.35f;

            Vector3 basePos = oldRoot.transform.position;
            Vector3 target = FindRoadTarget(basePos);

            var root = new GameObject("final_light");
            Undo.RegisterCreatedObjectUndo(root, "Replace final_light with searchlight");
            root.transform.SetParent(oldRoot.transform.parent, false);
            root.transform.position = basePos;
            Vector3 flat = target - basePos; flat.y = 0f;
            root.transform.rotation = flat.sqrMagnitude > 0.01f ? Quaternion.LookRotation(flat) : Quaternion.identity;
            root.transform.SetSiblingIndex(oldRoot.transform.GetSiblingIndex());

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            // Pedestal and yoke.
            Prim(PrimitiveType.Cylinder, "Base", visual, new Vector3(0f, 0.12f, 0f), new Vector3(1.3f, 0.12f, 1.3f), Metal, collider: true);
            Prim(PrimitiveType.Cylinder, "Column", visual, new Vector3(0f, 0.55f, 0f), new Vector3(0.35f, 0.35f, 0.35f), Metal, collider: true);
            Prim(PrimitiveType.Cube, "YokeBase", visual, new Vector3(0f, 0.95f, 0f), new Vector3(1.6f, 0.12f, 0.35f), Metal);
            Prim(PrimitiveType.Cube, "YokeL", visual, new Vector3(-0.75f, 1.35f, 0f), new Vector3(0.1f, 0.8f, 0.3f), Metal);
            Prim(PrimitiveType.Cube, "YokeR", visual, new Vector3(0.75f, 1.35f, 0f), new Vector3(0.1f, 0.8f, 0.3f), Metal);

            // Drum, pitched toward the target.
            var pivot = new GameObject("DrumPivot").transform;
            pivot.SetParent(visual, false);
            pivot.localPosition = new Vector3(0f, 1.55f, 0f);
            pivot.rotation = Quaternion.LookRotation(target - pivot.position, Vector3.up);
            Prim(PrimitiveType.Cylinder, "Trunnion", pivot, Vector3.zero, new Vector3(0.18f, 0.78f, 0.18f), Metal, rot: Quaternion.Euler(0f, 0f, 90f));
            Prim(PrimitiveType.Cylinder, "Drum", pivot, new Vector3(0f, 0f, 0.1f), new Vector3(1.2f, 0.55f, 1.2f), Metal, rot: Quaternion.Euler(90f, 0f, 0f));
            Prim(PrimitiveType.Cylinder, "Rim", pivot, new Vector3(0f, 0f, 0.66f), new Vector3(1.32f, 0.04f, 1.32f), Metal, rot: Quaternion.Euler(90f, 0f, 0f));
            Prim(PrimitiveType.Cylinder, "BackCap", pivot, new Vector3(0f, 0f, -0.5f), new Vector3(0.9f, 0.08f, 0.9f), Metal, rot: Quaternion.Euler(90f, 0f, 0f));
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cube, $"Fin{i}", pivot, new Vector3(0f, 0f, -0.25f + i * 0.14f), new Vector3(1.3f, 1.3f, 0.025f), Metal);
            var lens = Prim(PrimitiveType.Cylinder, "Lens", pivot, new Vector3(0f, 0f, 0.665f), new Vector3(1.12f, 0.02f, 1.12f), Bulb, rot: Quaternion.Euler(90f, 0f, 0f));
            var lensFront = new GameObject("BeamOrigin").transform;
            lensFront.SetParent(pivot, false);
            lensFront.localPosition = new Vector3(0f, 0f, 0.75f);

            // Where the beam lands (also clears the fog there and is the cutscene focus).
            var aim = new GameObject("AimTarget");
            aim.transform.SetParent(root.transform, false);
            aim.transform.position = target;
            var revealer = aim.AddComponent<FogRevealer>();

            var lightGo = new GameObject("LampLight");
            lightGo.transform.SetParent(root.transform, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Spot;
            light.shadows = LightShadows.Soft;

            var lamp = root.AddComponent<StreetLamp>();
            lamp.lampLight = light;
            lamp.fogRevealer = revealer;
            lamp.bulbRenderer = lens.GetComponent<Renderer>();
            lamp.aimTarget = aim.transform;
            lamp.beamOrigin = lensFront;
            lamp.beamRadius = 3.5f;
            lamp.startOn = oldLamp ? oldLamp.startOn : false;
            lamp.lightRadius = 3.5f;
            lamp.intensity = 14f;
            lamp.lightColor = new Color(0.88f, 0.93f, 1f);
            lamp.warmUpColor = new Color(0.55f, 0.7f, 1f);
            lamp.fogClearMultiplier = 1.4f;
            lamp.edgeSoftness = 0.3f;
            lamp.cookieVariant = -2;
            lamp.bounceStrength = 0.08f;
            lamp.shaftStrength = 1.4f;
            lamp.glowStrength = 1.4f;
            lamp.glowSize = 2.6f;
            lamp.bulbEmissionColor = new Color(0.9f, 0.95f, 1f);
            lamp.bulbEmissionIntensity = 10f;
            lamp.flickerDuration = 1.2f;
            lamp.warmUpDuration = 2.5f;
            lamp.idleFlicker = false;
            lamp.interactDistance = 3f;
            lamp.promptHeight = 2.6f;
            lamp.promptText = "[E] Switch on searchlight";
            if (oldLamp) lamp.flickerClip = oldLamp.flickerClip;

            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            lamp.audioSource = audio;

            var cs = root.AddComponent<LampCutscene>();
            cs.lamp = lamp;
            cs.framing = LampCutscene.Framing.LitArea;
            cs.screenShift = Vector2.zero;
            cs.duration = duration;
            cs.saturation = saturation;
            cs.loadSceneAfter = oldCutscene ? oldCutscene.loadSceneAfter : "MainMenu";

            // A lamp that is a prefab instance is unpacked first so it can be removed.
            var instanceRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(oldRoot);
            if (instanceRoot && instanceRoot != oldRoot)
                PrefabUtility.UnpackPrefabInstance(instanceRoot, PrefabUnpackMode.OutermostRoot, InteractionMode.UserAction);
            Undo.DestroyObjectImmediate(oldRoot);
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"Gaslighting: final_light is now a searchlight aimed at {target}. Move 'final_light/AimTarget' to re-aim; save the scene to keep it.", root);
        }

        /// <summary>A point on the road below and in front of the lamp: the nearest lower road surface, a bit past its edge.</summary>
        static Vector3 FindRoadTarget(Vector3 from)
        {
            Bounds best = default;
            float bestDist = float.MaxValue;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var m = r.sharedMaterial;
                if (!m) continue;
                string n = m.name;
                if (!n.Contains("Road") && !n.Contains("Asphalt")) continue;
                var b = r.bounds;
                if (b.max.y > from.y - 1f) continue; // must be below the lamp
                Vector3 c = b.ClosestPoint(new Vector3(from.x, b.max.y, from.z));
                float d = new Vector2(c.x - from.x, c.z - from.z).magnitude;
                if (d < bestDist) { bestDist = d; best = b; }
            }
            if (bestDist == float.MaxValue)
            {
                Debug.LogWarning("Gaslighting: no road below final_light found; aiming 10 m ahead and 6 m down. Move AimTarget.");
                return from + new Vector3(7f, -6f, 7f);
            }
            Vector3 edge = best.ClosestPoint(new Vector3(from.x, best.max.y, from.z));
            Vector3 dir = new Vector3(best.center.x - edge.x, 0f, best.center.z - edge.z);
            // Land a few metres onto the road (toward its middle), not on its edge.
            Vector3 p = edge + (dir.sqrMagnitude > 0.01f ? dir.normalized * Mathf.Min(4f, dir.magnitude) : Vector3.zero);
            p.y = best.max.y;
            return p;
        }

        // ------------------------------------------------------------------ helpers

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale,
            Material mat, bool collider = false, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
    }
}
