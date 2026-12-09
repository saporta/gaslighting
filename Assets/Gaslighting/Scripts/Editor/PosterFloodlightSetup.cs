using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Set Up bigposter Floodlight And Switch (open scene)
    /// Hangs a strip of floodlights over the poster named "bigposter" and puts a switch on a post at the dead end
    /// of the walkway "Walk_Street_x". The poster stays dark until the player flips it. Running it again
    /// rebuilds both. Undoable; save the scene to keep it.
    /// </summary>
    static class PosterFloodlightSetup
    {
        const string PosterName = "bigposter";
        const string WalkName = "Walk_Street_x";
        const string MatDir = "Assets/Gaslighting/Materials";

        [MenuItem("Tools/Gaslighting/Set Up bigposter Floodlight And Switch (open scene)")]
        static void Run()
        {
            Poster poster = null;
            foreach (var p in Object.FindObjectsByType<Poster>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (p.name == PosterName) { poster = p; break; }
            WalkableSurface walk = null;
            foreach (var w in Object.FindObjectsByType<WalkableSurface>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (w.name == WalkName) { walk = w; break; }
            if (!poster || !walk)
            {
                Debug.LogWarning($"Gaslighting: need a poster named '{PosterName}' and a walkway named '{WalkName}' in the open scene " +
                                 $"(found poster: {(bool)poster}, walkway: {(bool)walk}).");
                return;
            }

            var flood = BuildFloodlight(poster);
            var sw = BuildSwitch(walk, flood);
            SetUpSaturation(poster, walk, flood);

            EditorSceneManager.MarkSceneDirty(poster.gameObject.scene);
            Selection.activeGameObject = sw.gameObject;
            Debug.Log($"Gaslighting: floodlight strip hung over '{PosterName}' ({flood.lights.Length} lights) and a switch placed at the end " +
                      $"of '{WalkName}'. Once lit, the poster brings colour back within {poster.innerRadius:0} m (fading out by " +
                      $"{poster.outerRadius:0} m). Save the scene.", sw);
        }

        // ------------------------------------------------------------------ floodlight strip

        static PosterFloodlight BuildFloodlight(Poster poster)
        {
            var old = poster.transform.Find("Floodlight");
            if (old) Undo.DestroyObjectImmediate(old.gameObject);
            var oldComp = poster.GetComponent<PosterFloodlight>();
            if (oldComp) Undo.DestroyObjectImmediate(oldComp);

            float w = poster.width, h = poster.Height;
            float top = h * 0.5f;
            var root = new GameObject("Floodlight").transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Poster floodlight");
            root.SetParent(poster.transform, false);

            var metal = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/LampMetal.mat");
            var concrete = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/ConcreteDark.mat");
            var tubeMat = EmissiveMaterial("FloodlightTube", Color.black, new Color(0.95f, 0.97f, 1f));

            // Local space of the poster: +Z out of the wall, +Y up, wall at z = 0.
            float outZ = Mathf.Clamp(w * 0.12f, 1.6f, 3f);
            float barY = top + 1.0f;
            Box(root, "Housing", new Vector3(0f, barY, outZ), new Vector3(w * 1.05f, 0.55f, 0.85f), metal);
            Box(root, "Visor", new Vector3(0f, barY - 0.32f, outZ + 0.38f), new Vector3(w * 1.05f, 0.1f, 0.5f), metal, new Vector3(-25f, 0f, 0f));
            int brackets = Mathf.Clamp(Mathf.RoundToInt(w / 5f) + 1, 2, 6);
            for (int i = 0; i < brackets; i++)
            {
                float x = Mathf.Lerp(-w * 0.45f, w * 0.45f, brackets == 1 ? 0.5f : i / (float)(brackets - 1));
                Box(root, $"Bracket_{i}", new Vector3(x, barY, outZ * 0.5f), new Vector3(0.4f, 0.4f, outZ), concrete);
                Box(root, $"Strut_{i}", new Vector3(x, barY - 0.9f, outZ * 0.45f), new Vector3(0.18f, 0.18f, Mathf.Sqrt(outZ * outZ + 3.2f)), concrete,
                    new Vector3(-Mathf.Atan2(1.8f, outZ) * Mathf.Rad2Deg, 0f, 0f));
            }
            var tube = Box(root, "Tube", new Vector3(0f, barY - 0.36f, outZ - 0.05f), new Vector3(w * 1.0f, 0.13f, 0.13f), tubeMat);

            int count = Mathf.Clamp(Mathf.RoundToInt(w / 4.5f), 2, 6);
            var lights = new Light[count];
            var intensities = new float[count];
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(-w * 0.4f, w * 0.4f, i / (float)(count - 1));
                var lp = new Vector3(x, barY - 0.5f, outZ);
                var aim = new Vector3(x * 0.9f, -h * 0.05f, 0f);
                var go = new GameObject($"FloodLight_{i}");
                go.transform.SetParent(root, false);
                go.transform.localPosition = lp;
                go.transform.localRotation = Quaternion.LookRotation(aim - lp, Vector3.up);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                float d = Vector3.Distance(lp, aim);
                float far = Vector3.Distance(lp, new Vector3(x, -top, 0f));
                l.range = far * 1.35f;
                l.spotAngle = 105f;
                l.innerSpotAngle = 55f;
                l.color = new Color(0.93f, 0.95f, 1f);
                // Like the city's lamps: intensity scales with distance squared so the print gets ~this much light.
                intensities[i] = 1.4f * d * d / count * 2f;
                l.intensity = intensities[i];
                l.shadows = LightShadows.None;
                lights[i] = l;
            }

            var flood = Undo.AddComponent<PosterFloodlight>(poster.gameObject);
            flood.poster = poster;
            flood.lights = lights;
            flood.lightIntensity = intensities;
            flood.tubes = new[] { tube.GetComponent<Renderer>() };
            return flood;
        }

        /// <summary>
        /// Once its lights are on, the huge poster brings colour back from far away: full colour anywhere on the
        /// walkway with the switch, fading out a good way beyond it.
        /// </summary>
        static void SetUpSaturation(Poster poster, WalkableSurface walk, PosterFloodlight flood)
        {
            Undo.RecordObject(poster, "Poster colour");
            Rect r = walk.WorldRectXZ();
            Vector2 p = new(poster.transform.position.x, poster.transform.position.z);
            float far = 0f;
            foreach (var c in new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax) })
                far = Mathf.Max(far, Vector2.Distance(p, c));
            poster.saturatesScreen = true;
            poster.saturation = 0.35f;
            poster.innerRadius = far + 2f;
            poster.outerRadius = far + 18f;
            poster.verticalRange = 1000f; // it towers over everything; height doesn't matter
            poster.litBy = flood;
            PrefabUtility.RecordPrefabInstancePropertyModifications(poster);
        }

        // ------------------------------------------------------------------ switch

        static LightSwitch BuildSwitch(WalkableSurface walk, PosterFloodlight target)
        {
            var scene = walk.gameObject.scene;
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "PosterSwitch") Undo.DestroyObjectImmediate(go);

            // The walkway's long axis, and which end is the dead end (furthest from any other walkway).
            Transform t = walk.transform;
            Vector3 sx = t.TransformVector(new Vector3(walk.size.x, 0f, 0f));
            Vector3 sz = t.TransformVector(new Vector3(0f, 0f, walk.size.y));
            Vector3 axis = (sx.magnitude >= sz.magnitude ? sx : sz);
            float halfLen = axis.magnitude * 0.5f;
            axis.y = 0f;
            axis.Normalize();
            Vector3 center = t.position;
            Vector3 endA = center + axis * halfLen, endB = center - axis * halfLen;
            Vector3 end = Gap(endA, walk) >= Gap(endB, walk) ? endA : endB;
            Vector3 outward = (end - center); outward.y = 0f; outward.Normalize();

            var root = new GameObject("PosterSwitch");
            Undo.RegisterCreatedObjectUndo(root, "Poster switch");
            root.transform.SetPositionAndRotation(end - outward * 0.7f, Quaternion.LookRotation(-outward, Vector3.up));

            var concrete = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/ConcreteDark.mat");
            var metal = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/LampMetal.mat");
            var lampMat = EmissiveMaterial("SwitchIndicator", new Color(0.2f, 0.18f, 0.15f), new Color(1f, 0.85f, 0.6f));

            Box(root.transform, "Post", new Vector3(0f, 0.6f, 0f), new Vector3(0.2f, 1.2f, 0.2f), concrete);
            Box(root.transform, "Base", new Vector3(0f, 0.05f, 0f), new Vector3(0.42f, 0.1f, 0.42f), concrete);
            Box(root.transform, "SwitchBox", new Vector3(0f, 1.32f, 0.02f), new Vector3(0.42f, 0.5f, 0.24f), metal);
            Box(root.transform, "Conduit", new Vector3(0f, 1.85f, -0.02f), new Vector3(0.06f, 0.6f, 0.06f), metal);
            var lever = new GameObject("Lever").transform;
            lever.SetParent(root.transform, false);
            lever.localPosition = new Vector3(-0.05f, 1.3f, 0.16f);
            Box(lever, "Handle", new Vector3(0f, 0.13f, 0f), new Vector3(0.05f, 0.26f, 0.05f), metal);
            Box(lever, "Knob", new Vector3(0f, 0.27f, 0f), new Vector3(0.09f, 0.07f, 0.09f), concrete);
            var ind = Box(root.transform, "Indicator", new Vector3(0.13f, 1.48f, 0.145f), new Vector3(0.07f, 0.07f, 0.03f), lampMat);

            var sw = root.AddComponent<LightSwitch>();
            sw.target = target;
            sw.lever = lever;
            sw.indicator = ind.GetComponent<Renderer>();
            return sw;
        }

        static float Gap(Vector3 p, WalkableSurface self)
        {
            float best = float.MaxValue;
            foreach (var w in Object.FindObjectsByType<WalkableSurface>(FindObjectsSortMode.None))
            {
                if (w == self) continue;
                if (Mathf.Abs(w.transform.position.y - p.y) > 3f) continue;
                Rect r = w.WorldRectXZ();
                float dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax);
                float dz = Mathf.Max(r.yMin - p.z, 0f, p.z - r.yMax);
                best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz));
            }
            return best;
        }

        // ------------------------------------------------------------------ helpers

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            if (mat) r.sharedMaterial = mat;
            return go;
        }

        static Material EmissiveMaterial(string name, Color baseColor, Color emission)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_EmissionColor", emission);
            mat.SetFloat("_Smoothness", 0.4f);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
