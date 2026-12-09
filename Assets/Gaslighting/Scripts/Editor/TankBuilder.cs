using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Add Tank To final_light (open scene)
    /// Builds Prefabs/Tank/Tank.prefab: a slab-sided brutalist tank made of the same blunt concrete masses as the
    /// city (skirt slabs, slit bands, a stepped turret with a long gun and a red star) and gives it to the
    /// final_light cutscene's runners. Its materials dissolve with a film-grain pattern so it can fade in and out
    /// of the searchlight like the crowd. Run "Add Fleeing Runners To final_light" first.
    /// </summary>
    static class TankBuilder
    {
        const string Dir = "Assets/Gaslighting/Prefabs/Tank";
        const string NoisePath = Dir + "/TankDissolveNoise.png";
        const string StarMeshPath = Dir + "/TankStar.asset";
        const string PrefabPath = Dir + "/Tank.prefab";

        [MenuItem("Tools/Gaslighting/Add Tank To final_light (open scene)")]
        static void AddToFinalLight()
        {
            var prefab = BuildPrefab();

            CutsceneRunners runners = null;
            foreach (var r in Object.FindObjectsByType<CutsceneRunners>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var cs = r.GetComponentInParent<LampCutscene>();
                if (r.name == "final_light" || (cs && cs.name == "final_light")) { runners = r; break; }
            }
            if (!runners)
            {
                Debug.LogWarning("Gaslighting: tank prefab built, but final_light has no runners yet. " +
                                 "Run Tools > Gaslighting > Add Fleeing Runners To final_light first, then this again.");
                Selection.activeObject = prefab;
                return;
            }
            Undo.RecordObject(runners, "Add tank");
            runners.tankPrefab = prefab;
            EditorSceneManager.MarkSceneDirty(runners.gameObject.scene);
            Selection.activeGameObject = runners.gameObject;
            Debug.Log($"Gaslighting: tank added to final_light. It rolls in {runners.firstDelay + runners.tankDelay:0.#} s into the " +
                      "cutscene behind the crowd (Tank Delay / Tank Speed on CutsceneRunners). Save the scene.", runners);
        }

        [MenuItem("Tools/Gaslighting/Build Tank Prefab")]
        static void BuildPrefabMenu() => Selection.activeObject = BuildPrefab();

        static GameObject BuildPrefab()
        {
            Directory.CreateDirectory(Dir);
            var noise = MakeNoise();
            var concrete = MakeMaterial("TankConcrete", new Color(0.47f, 0.46f, 0.44f), 0f, 0.08f, noise);
            var dark = MakeMaterial("TankDark", new Color(0.1f, 0.1f, 0.1f), 0f, 0.05f, noise);
            var metal = MakeMaterial("TankMetal", new Color(0.27f, 0.27f, 0.29f), 0.55f, 0.35f, noise);
            var red = MakeMaterial("TankStar", new Color(0.82f, 0.08f, 0.06f), 0f, 0.15f, noise);
            var star = MakeStarMesh();

            var root = new GameObject("Tank");

            // --- running gear: tracks, wheels, armour skirts
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                Box(root.transform, $"Track_{side}", new Vector3(s * 1.5f, 0.52f, 0f), new Vector3(0.85f, 0.95f, 6.4f), dark);
                Box(root.transform, $"TrackFront_{side}", new Vector3(s * 1.5f, 0.5f, 3.2f), new Vector3(0.85f, 0.7f, 0.7f), dark, new Vector3(45f, 0f, 0f));
                Box(root.transform, $"TrackBack_{side}", new Vector3(s * 1.5f, 0.5f, -3.2f), new Vector3(0.85f, 0.7f, 0.7f), dark, new Vector3(45f, 0f, 0f));
                for (int i = 0; i < 6; i++)
                {
                    var w = new GameObject($"Wheel_{side}{i}").transform;
                    w.SetParent(root.transform, false);
                    w.localPosition = new Vector3(s * 1.95f, 0.44f, -2.55f + i * 1.02f);
                    Prim(PrimitiveType.Cylinder, w, "Disc", Vector3.zero, new Vector3(0.84f, 0.05f, 0.84f), metal, new Vector3(0f, 0f, 90f));
                    Box(w, "Hub", Vector3.right * s * 0.04f, new Vector3(0.06f, 0.22f, 0.22f), dark);
                }
                Box(root.transform, $"Skirt_{side}", new Vector3(s * 2.06f, 0.98f, 0f), new Vector3(0.14f, 0.58f, 6.0f), concrete);
                Box(root.transform, $"SkirtSlit_{side}", new Vector3(s * 2.07f, 1.0f, 0f), new Vector3(0.15f, 0.07f, 5.4f), dark);
                Box(root.transform, $"Fender_{side}", new Vector3(s * 1.55f, 1.3f, 0f), new Vector3(1.05f, 0.14f, 6.9f), concrete);
            }

            // --- hull: one heavy slab with a sloped brow and a slit band, like the city blocks
            Box(root.transform, "Hull", new Vector3(0f, 1.62f, -0.15f), new Vector3(2.4f, 0.95f, 5.9f), concrete);
            Box(root.transform, "Glacis", new Vector3(0f, 1.42f, 3.0f), new Vector3(2.45f, 0.62f, 1.5f), concrete, new Vector3(28f, 0f, 0f));
            Box(root.transform, "HullSlit", new Vector3(0f, 1.78f, -0.15f), new Vector3(2.46f, 0.12f, 5.0f), dark);
            Box(root.transform, "DriverSlit", new Vector3(-0.55f, 1.86f, 2.62f), new Vector3(0.6f, 0.1f, 0.12f), dark);
            Box(root.transform, "RearDeck", new Vector3(0f, 1.55f, -3.3f), new Vector3(2.35f, 0.75f, 0.8f), dark);
            for (int i = 0; i < 6; i++)
                Box(root.transform, $"Vent_{i}", new Vector3(-0.95f + i * 0.38f, 2.18f, -2.75f), new Vector3(0.09f, 0.3f, 0.9f), concrete);
            Box(root.transform, "Hatch", new Vector3(0.62f, 2.16f, 1.75f), new Vector3(0.7f, 0.12f, 0.85f), metal);

            // --- turret: stepped concrete mass, slit band, cupola, gun
            var turret = new GameObject("Turret").transform;
            turret.SetParent(root.transform, false);
            turret.localPosition = new Vector3(0f, 2.1f, -0.45f);
            Box(turret, "TurretBody", new Vector3(0f, 0.48f, 0f), new Vector3(2.1f, 0.95f, 2.9f), concrete);
            Box(turret, "TurretBrow", new Vector3(0f, 0.42f, 1.55f), new Vector3(1.95f, 0.82f, 0.9f), concrete, new Vector3(-16f, 0f, 0f));
            Box(turret, "Bustle", new Vector3(0f, 0.55f, -1.85f), new Vector3(1.95f, 0.72f, 0.95f), concrete);
            Box(turret, "TurretSlit", new Vector3(0f, 0.66f, -0.1f), new Vector3(2.16f, 0.11f, 3.6f), dark);
            Box(turret, "TopSlab", new Vector3(0.05f, 1.0f, -0.3f), new Vector3(1.6f, 0.12f, 2.2f), concrete);
            Box(turret, "Cupola", new Vector3(-0.48f, 1.25f, -0.55f), new Vector3(0.72f, 0.45f, 0.72f), concrete);
            Box(turret, "CupolaSlit", new Vector3(-0.48f, 1.3f, -0.55f), new Vector3(0.76f, 0.08f, 0.76f), dark);
            Box(turret, "Mantlet", new Vector3(0f, 0.45f, 2.1f), new Vector3(0.85f, 0.62f, 0.55f), metal);
            Prim(PrimitiveType.Cylinder, turret, "Barrel", new Vector3(0f, 0.45f, 4.35f), new Vector3(0.24f, 2.05f, 0.24f), metal, new Vector3(90f, 0f, 0f));
            Box(turret, "Muzzle", new Vector3(0f, 0.45f, 6.35f), new Vector3(0.38f, 0.38f, 0.55f), metal);
            Box(turret, "Antenna", new Vector3(0.75f, 1.7f, -1.4f), new Vector3(0.03f, 1.6f, 0.03f), metal);
            for (int s = -1; s <= 1; s += 2)
            {
                var st = new GameObject(s < 0 ? "Star_L" : "Star_R");
                st.transform.SetParent(turret, false);
                st.transform.localPosition = new Vector3(s * 1.09f, 0.4f, 0.2f);
                st.transform.localRotation = Quaternion.LookRotation(Vector3.right * s, Vector3.up);
                st.transform.localScale = Vector3.one * 0.75f;
                st.AddComponent<MeshFilter>().sharedMesh = star;
                st.AddComponent<MeshRenderer>().sharedMaterial = red;
            }

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return prefab;
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default) =>
            Prim(PrimitiveType.Cube, parent, name, pos, size, mat, euler);

        static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>White texture whose alpha is fine random grain: raising the material's cutoff dissolves it.</summary>
        static Texture2D MakeNoise()
        {
            if (!File.Exists(NoisePath))
            {
                const int N = 128;
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                var rng = new System.Random(1944);
                var px = new Color32[N * N];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)rng.Next(4, 250));
                tex.SetPixels32(px);
                File.WriteAllBytes(NoisePath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(NoisePath);
            }
            var imp = (TextureImporter)AssetImporter.GetAtPath(NoisePath);
            if (imp.mipmapEnabled || imp.filterMode != FilterMode.Point || imp.sRGBTexture ||
                imp.textureCompression != TextureImporterCompression.Uncompressed)
            {
                imp.mipmapEnabled = false; // mips would average the grain into a flat grey and the dissolve would pop
                imp.filterMode = FilterMode.Point;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.sRGBTexture = false;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath);
        }

        static Material MakeMaterial(string name, Color color, float metallic, float smoothness, Texture2D noise)
        {
            string path = $"{Dir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", noise);
            mat.SetTextureScale("_BaseMap", new Vector2(4f, 4f));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            // Alpha-clipped, cutoff driven per part at runtime: 0 = solid, 1 = gone.
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Flat five-pointed star, 1 m across, facing +Z (both sides drawn).</summary>
        static Mesh MakeStarMesh()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(StarMeshPath);
            bool create = !mesh;
            if (create) mesh = new Mesh { name = "TankStar" };
            mesh.Clear();

            var v = new Vector3[11];
            var uv = new Vector2[11];
            v[0] = Vector3.zero;
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float r = (i % 2 == 0 ? 0.5f : 0.2f);
                v[i + 1] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
            }
            for (int i = 0; i < 11; i++) uv[i] = new Vector2(v[i].x + 0.5f, v[i].y + 0.5f);

            var tris = new int[10 * 3 * 2];
            for (int i = 0; i < 10; i++)
            {
                int a = i + 1, b = (i + 1) % 10 + 1;
                // front (+Z facing: clockwise seen from +Z) and back
                tris[i * 6 + 0] = 0; tris[i * 6 + 1] = a; tris[i * 6 + 2] = b;
                tris[i * 6 + 3] = 0; tris[i * 6 + 4] = b; tris[i * 6 + 5] = a;
            }
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            var n = new Vector3[11];
            for (int i = 0; i < 11; i++) n[i] = Vector3.forward;
            mesh.normals = n;
            mesh.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(mesh, StarMeshPath);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
