using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Poster import settings, prefabs and placement.
    ///
    /// Tools > Gaslighting > Build Poster Prefabs
    ///   One material and two prefabs per image in Textures/Posters:
    ///   Prefabs/Posters/Poster_X (street size, brings colour back when the player is near)
    ///   Prefabs/Posters/PosterHuge_X (billboard for the background towers, faintly floodlit, no colour effect).
    ///
    /// Tools > Gaslighting > Scatter Posters In City (open scene)
    ///   Replaces the scene's "Posters" object: street posters pasted slightly crooked on walls along the walkways
    ///   (only on wall faces the camera can see), plus a few huge, perfectly straight ones on the background
    ///   brutalist towers. Undoable; save the scene to keep it. Run it again for a new random layout.
    /// </summary>
    class PosterBuilder : AssetPostprocessor
    {
        const string TextureDir = "Assets/Gaslighting/Textures/Posters";
        const string MaterialDir = "Assets/Gaslighting/Materials/Posters";
        const string PrefabDir = "Assets/Gaslighting/Prefabs/Posters";
        const string DecalDir = "Assets/Gaslighting/Textures/Decals";

        // ------------------------------------------------------------------ import

        void OnPreprocessTexture()
        {
            if (assetPath.Replace(System.IO.Path.DirectorySeparatorChar, '/').StartsWith(DecalDir + "/"))
            {
                // Wall decals (bullet holes, blood): keep the transparency.
                var d = (TextureImporter)assetImporter;
                d.textureType = TextureImporterType.Default;
                d.sRGBTexture = true;
                d.alphaSource = TextureImporterAlphaSource.FromInput;
                d.alphaIsTransparency = true;
                d.mipmapEnabled = true;
                d.wrapMode = TextureWrapMode.Clamp;
                d.anisoLevel = 4;
                d.maxTextureSize = 2048;
                d.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }
            if (!assetPath.Replace('\\', '/').StartsWith(TextureDir + "/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = true;
            t.alphaSource = TextureImporterAlphaSource.None;
            t.mipmapEnabled = true;
            t.wrapMode = TextureWrapMode.Clamp;
            t.anisoLevel = 4;
            t.maxTextureSize = 2048;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        // ------------------------------------------------------------------ prefabs

        [MenuItem("Tools/Gaslighting/Build Poster Prefabs")]
        static void BuildPrefabsMenu()
        {
            var list = BuildPrefabs();
            Debug.Log($"Gaslighting: built {list.Count} poster designs in {PrefabDir}.");
        }

        class Design
        {
            public string name;
            public GameObject street, huge;
            public float aspect;
        }

        static List<Design> BuildPrefabs()
        {
            Directory.CreateDirectory(MaterialDir);
            Directory.CreateDirectory(PrefabDir);
            AssetDatabase.Refresh();

            var designs = new List<Design>();
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { TextureDir });
            System.Array.Sort(guids, System.StringComparer.Ordinal);
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (!tex) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                string shortName = name.StartsWith("Poster_") ? name.Substring(7) : name;

                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.GetSourceTextureWidthAndHeight(out int w, out int h);
                float aspect = w > 0 ? (float)h / w : 1.4f;

                var street = MakeMaterial($"Poster_{shortName}", tex, 0.06f);
                var huge = MakeMaterial($"PosterHuge_{shortName}", tex, 0.45f);
                designs.Add(new Design
                {
                    name = shortName,
                    aspect = aspect,
                    street = MakePrefab($"Poster_{shortName}", street, aspect, 0.95f, true),
                    huge = MakePrefab($"PosterHuge_{shortName}", huge, aspect, 10f, false),
                });
            }
            AssetDatabase.SaveAssets();
            return designs;
        }

        static Material MakeMaterial(string name, Texture2D tex, float glow)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.12f);
            mat.SetFloat("_Metallic", 0f);
            // A little light of their own so they read in the dark (the huge ones are floodlit).
            mat.SetTexture("_EmissionMap", tex);
            mat.SetColor("_EmissionColor", Color.white * glow);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static GameObject MakePrefab(string name, Material mat, float aspect, float width, bool saturates)
        {
            var root = new GameObject(name);
            var poster = root.AddComponent<Poster>();
            poster.width = width;
            poster.aspect = aspect;
            poster.saturatesScreen = saturates;

            var paper = GameObject.CreatePrimitive(PrimitiveType.Quad);
            paper.name = "Paper";
            Object.DestroyImmediate(paper.GetComponent<Collider>());
            paper.transform.SetParent(root.transform, false);
            // Quads face -Z; turn it to face out of the wall (+Z), a hair off the surface.
            paper.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            paper.transform.localPosition = new Vector3(0f, 0f, saturates ? 0.012f : 0.05f);
            var r = paper.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            poster.paper = paper.transform;
            poster.ApplySize();

            string path = $"{PrefabDir}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ wall splatter

        /// <summary>
        /// Prefabs/Posters/WallSplatter: the bullet holes and bloody handprints from Textures/Decals, as a see-through
        /// decal for a wall. Like a street poster, colour comes back when the player is near.
        /// </summary>
        [MenuItem("Tools/Gaslighting/Build Wall Splatter Prefab")]
        static void BuildSplatterMenu()
        {
            var prefab = BuildSplatter();
            if (prefab)
            {
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
                Debug.Log("Gaslighting: built Prefabs/Posters/WallSplatter. Drag it onto a wall (its blue Z arrow points out of the wall).", prefab);
            }
        }

        static GameObject BuildSplatter()
        {
            const string texPath = DecalDir + "/Splatter_BulletWall.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (!tex)
            {
                Debug.LogWarning($"Gaslighting: {texPath} is missing.");
                return null;
            }
            Directory.CreateDirectory(MaterialDir);
            Directory.CreateDirectory(PrefabDir);

            string matPath = $"{MaterialDir}/WallSplatter.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.2f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetTexture("_EmissionMap", tex);
            mat.SetColor("_EmissionColor", Color.white * 0.04f);
            mat.EnableKeyword("_EMISSION");
            // See-through: alpha blended over the wall.
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(mat);

            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.GetSourceTextureWidthAndHeight(out int w, out int h);
            var prefab = MakePrefab("WallSplatter", mat, w > 0 ? (float)h / w : 0.69f, 2.4f, true);
            var p = prefab.GetComponent<Poster>();
            p.saturation = 0.32f;
            p.innerRadius = 2.2f;
            p.outerRadius = 5f;
            PrefabUtility.SavePrefabAsset(prefab);
            AssetDatabase.SaveAssets();
            return prefab;
        }

        // ------------------------------------------------------------------ placement

        [MenuItem("Tools/Gaslighting/Scatter Posters In City (open scene)")]
        static void Scatter()
        {
            var designs = BuildPrefabs();
            if (designs.Count == 0)
            {
                Debug.LogWarning($"Gaslighting: no poster images in {TextureDir}.");
                return;
            }
            var cam = Camera.main ? Camera.main : Object.FindFirstObjectByType<Camera>();
            if (!cam)
            {
                Debug.LogWarning("Gaslighting: no camera in the scene to place posters for.");
                return;
            }

            var scene = EditorSceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "Posters") Undo.DestroyObjectImmediate(go);
            var root = new GameObject("Posters");
            Undo.RegisterCreatedObjectUndo(root, "Scatter posters");
            var streetRoot = new GameObject("Street").transform;
            streetRoot.SetParent(root.transform, false);
            var hugeRoot = new GameObject("Towers").transform;
            hugeRoot.SetParent(root.transform, false);

            var rng = new System.Random(System.Environment.TickCount);
            int street, huge;
            var temp = AddTemporaryColliders(scene);
            try
            {
                Physics.SyncTransforms();
                street = PlaceStreetPosters(designs, cam, streetRoot, rng);
                huge = PlaceTowerPosters(designs, cam, hugeRoot, rng);
            }
            finally
            {
                foreach (var c in temp) if (c) Object.DestroyImmediate(c);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            Debug.Log($"Gaslighting: placed {street} street posters and {huge} huge tower posters (under 'Posters'). " +
                      "Save the scene to keep them; run the menu again for a new layout.", root);
        }

        /// <summary>Most city geometry has no colliders; give every mesh one for the duration of the placement.</summary>
        static List<Collider> AddTemporaryColliders(UnityEngine.SceneManagement.Scene scene)
        {
            var list = new List<Collider>();
            foreach (var go in scene.GetRootGameObjects())
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(false))
            {
                if (!mf.sharedMesh || mf.GetComponent<Collider>()) continue;
                if (!mf.GetComponent<MeshRenderer>()) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.hideFlags = HideFlags.DontSave;
                list.Add(mc);
            }
            return list;
        }

        // Things posters must not cover or be pasted on.
        static bool IsExcluded(Collider c)
        {
            if (!c) return true;
            if (c.isTrigger) return true;
            return c.GetComponentInParent<DoorBase>() || c.GetComponentInParent<StreetLamp>() ||
                   c.GetComponentInParent<KeyPickup>() || c.GetComponentInParent<Poster>() ||
                   c.GetComponentInParent<Lift>() || c.GetComponentInParent<IsometricPlayerController>() ||
                   c.GetComponent<WalkableSurface>();
        }

        static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        static int PlaceStreetPosters(List<Design> designs, Camera cam, Transform parent, System.Random rng)
        {
            const int MaxPosters = 18;
            const float Spacing = 4.5f;
            const float StreetWidth = 0.95f;
            Vector3 toCam = Vector3.ProjectOnPlane(-cam.transform.forward, Vector3.up).normalized;

            // Things to keep posters clear of.
            var keepClear = new List<Bounds>();
            foreach (var d in Object.FindObjectsByType<DoorBase>(FindObjectsSortMode.None)) keepClear.Add(Expand(RendererBounds(d.gameObject), 0.4f));
            foreach (var l in Object.FindObjectsByType<StreetLamp>(FindObjectsSortMode.None)) keepClear.Add(Expand(RendererBounds(l.gameObject), 0.3f));

            // Candidate wall spots: from points on every walkway, look sideways for a wall that faces the camera.
            var candidates = new List<(Vector3 point, Vector3 normal, float floorY)>();
            Vector3[] dirs = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
            foreach (var s in Object.FindObjectsByType<WalkableSurface>(FindObjectsSortMode.None))
            {
                Rect rect = s.WorldRectXZ();
                float y = s.transform.position.y;
                for (float x = rect.xMin + 0.5f; x <= rect.xMax - 0.5f; x += 1.2f)
                for (float z = rect.yMin + 0.5f; z <= rect.yMax - 0.5f; z += 1.2f)
                {
                    foreach (var dir in dirs)
                    {
                        if (Vector3.Dot(-dir, toCam) < 0.25f) continue; // the wall's face would point away from the camera
                        Vector3 o = new(x, y + 1.6f, z);
                        if (!Physics.Raycast(o, dir, out var hit, 2.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        if (IsExcluded(hit.collider)) continue;
                        if (Mathf.Abs(hit.normal.y) > 0.15f || Vector3.Dot(hit.normal, toCam) < 0.25f) continue;
                        candidates.Add((hit.point, hit.normal, y));
                    }
                }
            }
            Shuffle(candidates, rng);

            var placed = new List<Vector3>();
            int count = 0, design = rng.Next(designs.Count);
            foreach (var c in candidates)
            {
                if (count >= MaxPosters) break;
                if (placed.Exists(p => (p - c.point).sqrMagnitude < Spacing * Spacing)) continue;

                // Sometimes a little group of two or three pasted side by side.
                int group = rng.NextDouble() < 0.3 ? (rng.NextDouble() < 0.4 ? 3 : 2) : 1;
                Vector3 n = c.normal;
                Vector3 right = Vector3.Cross(Vector3.up, n).normalized;
                float baseHeight = c.floorY + Range(rng, 1.45f, 1.75f);
                for (int i = 0; i < group && count < MaxPosters; i++)
                {
                    float w = StreetWidth * Range(rng, 0.85f, 1.1f);
                    Vector3 center = new Vector3(c.point.x, baseHeight + Range(rng, -0.08f, 0.08f), c.point.z)
                                     + right * (i * (StreetWidth + Range(rng, 0.05f, 0.25f)));
                    var d = designs[(design++) % designs.Count];
                    if (!FitsOnWall(center, n, w, w * d.aspect, keepClear)) continue;
                    if (!VisibleFromCamera(center + n * 0.03f, cam)) continue;

                    // Not hung straight: a few degrees off, now and then a lot.
                    float tilt = Range(rng, 1.5f, 6f) * (rng.NextDouble() < 0.5 ? -1f : 1f);
                    if (rng.NextDouble() < 0.12) tilt *= 2.2f;
                    var rot = Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(0f, 0f, tilt);

                    var go = (GameObject)PrefabUtility.InstantiatePrefab(d.street, parent);
                    go.transform.SetPositionAndRotation(center, rot);
                    var poster = go.GetComponent<Poster>();
                    poster.width = w;
                    poster.ApplySize();
                    Undo.RegisterCreatedObjectUndo(go, "Scatter posters");
                    placed.Add(center);
                    count++;
                }
            }
            return count;
        }

        /// <summary>Is the whole poster rectangle on one flat wall, clear of doors/lamps?</summary>
        static bool FitsOnWall(Vector3 center, Vector3 n, float w, float h, List<Bounds> keepClear)
        {
            Vector3 right = Vector3.Cross(Vector3.up, n).normalized;
            var box = new Bounds(center, Vector3.zero);
            Collider wall = null;
            float depth = 0f;
            for (int i = 0; i < 9; i++)
            {
                float fx = (i % 3 - 1) * 0.48f, fy = (i / 3 - 1) * 0.48f;
                Vector3 p = center + right * (fx * w) + Vector3.up * (fy * h);
                box.Encapsulate(p);
                if (!Physics.Raycast(p + n * 0.6f, -n, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore)) return false;
                if (IsExcluded(hit.collider)) return false;
                if (Vector3.Dot(hit.normal, n) < 0.97f) return false; // not the same flat face
                float dd = Vector3.Dot(hit.point - center, n);
                if (i == 0) { wall = hit.collider; depth = dd; }
                else if (Mathf.Abs(dd - depth) > 0.03f) return false;
            }
            box.Expand(new Vector3(0.1f, 0.1f, 0.1f));
            foreach (var b in keepClear) if (b.Intersects(box)) return false;
            return wall != null;
        }

        static bool VisibleFromCamera(Vector3 p, Camera cam)
        {
            Vector3 back = -cam.transform.forward;
            return !Physics.Raycast(p, back, 80f, ~0, QueryTriggerInteraction.Ignore);
        }

        static int PlaceTowerPosters(List<Design> designs, Camera cam, Transform parent, System.Random rng)
        {
            var arch = Object.FindFirstObjectByType<BrutalistArchitecture>();
            var bg = arch && arch.Generated ? arch.Generated.Find("Background") : null;
            if (!bg) return 0;

            float floorY = float.MaxValue;
            Vector3 playCenter = Vector3.zero;
            int nWalk = 0;
            foreach (var s in Object.FindObjectsByType<WalkableSurface>(FindObjectsSortMode.None))
            {
                floorY = Mathf.Min(floorY, s.transform.position.y);
                playCenter += s.transform.position;
                nWalk++;
            }
            if (nWalk == 0) return 0;
            playCenter /= nWalk;
            Vector3 toCam = Vector3.ProjectOnPlane(-cam.transform.forward, Vector3.up).normalized;

            // Nearest towers first: those are the ones you actually see behind the streets.
            var towers = new List<Transform>();
            foreach (Transform t in bg) if (t.name.StartsWith("Megastructure") && t.childCount > 0) towers.Add(t);
            towers.Sort((a, b) => Flat(a.position - playCenter).sqrMagnitude.CompareTo(Flat(b.position - playCenter).sqrMagnitude));

            const int MaxHuge = 5;
            int count = 0, design = rng.Next(designs.Count);
            foreach (var t in towers)
            {
                if (count >= MaxHuge) break;
                var shaft = t.GetChild(0);
                Vector3 c = shaft.localPosition, size = shaft.localScale;

                // The shaft face that looks most toward the camera.
                (Vector3 nLocal, float halfDepth, float faceWidth) best = default;
                float bestDot = 0.3f;
                foreach (var f in new[] { (Vector3.right, size.x * 0.5f, size.z), (Vector3.left, size.x * 0.5f, size.z),
                                          (Vector3.forward, size.z * 0.5f, size.x), (Vector3.back, size.z * 0.5f, size.x) })
                {
                    float dot = Vector3.Dot(t.TransformDirection(f.Item1), toCam);
                    if (dot > bestDot) { bestDot = dot; best = f; }
                }
                if (bestDot <= 0.3f) continue;

                var d = designs[(design++) % designs.Count];
                float w = Mathf.Min(best.faceWidth * Range(rng, 0.5f, 0.7f), 18f);
                float h = w * d.aspect;
                float top = t.TransformPoint(c + Vector3.up * size.y * 0.5f).y;
                float lowest = floorY + h * 0.5f + 4f;
                float highest = top - h * 0.5f - 3f;
                if (highest < lowest) continue;

                // Try a few heights; skip spots where something on the tower (fins, bands, blocks) sticks out over it.
                bool done = false;
                for (int attempt = 0; attempt < 6 && !done; attempt++)
                {
                    float y = Mathf.Lerp(lowest, Mathf.Min(highest, lowest + 22f), (float)rng.NextDouble());
                    Vector3 localCenter = new(c.x, t.InverseTransformPoint(new Vector3(0f, y, 0f)).y, c.z);
                    localCenter += best.nLocal * best.halfDepth;
                    if (Blocked(t, shaft, localCenter, best.nLocal, w, h)) continue;

                    Vector3 n = t.TransformDirection(best.nLocal);
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(d.huge, parent);
                    go.transform.SetPositionAndRotation(t.TransformPoint(localCenter) + n * 0.02f, Quaternion.LookRotation(n, Vector3.up));
                    var poster = go.GetComponent<Poster>();
                    poster.width = w;
                    poster.ApplySize();
                    Undo.RegisterCreatedObjectUndo(go, "Scatter posters");
                    count++;
                    done = true;
                }
            }
            return count;
        }

        /// <summary>Does any other block of the tower stick out in front of this poster rectangle?</summary>
        static bool Blocked(Transform tower, Transform shaft, Vector3 localCenter, Vector3 nLocal, float w, float h)
        {
            Vector3 along = Vector3.Cross(Vector3.up, nLocal);
            var poster = new Bounds(localCenter + nLocal * 0.6f, Vector3.zero);
            poster.Encapsulate(localCenter + along * (w * 0.5f + 0.5f) + Vector3.up * (h * 0.5f + 0.5f));
            poster.Encapsulate(localCenter - along * (w * 0.5f + 0.5f) - Vector3.up * (h * 0.5f + 0.5f) + nLocal * 1.2f);
            for (int i = 0; i < tower.childCount; i++)
            {
                var b = tower.GetChild(i);
                if (b == shaft) continue;
                var box = new Bounds(b.localPosition, b.localScale);
                if (box.Intersects(poster)) return true;
            }
            return false;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static Bounds Expand(Bounds b, float m) { b.Expand(m * 2f); return b; }

        static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
