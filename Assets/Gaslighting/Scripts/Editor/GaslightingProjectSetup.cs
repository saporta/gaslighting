using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// One-time project setup that runs automatically when scripts load:
    ///  - upgrades the Player prefab from the old 3D capsule to the 2D billboard sprite;
    ///  - installs the black &amp; white film-grain compositor on the project's URP renderers.
    /// Both are also available from Tools > Gaslighting.
    /// </summary>
    [InitializeOnLoad]
    public static class GaslightingProjectSetup
    {
        const string PlayerPrefabPath = "Assets/Gaslighting/Prefabs/Player.prefab";
        const string NoirMaterialPath = "Assets/Gaslighting/Materials/NoirFilmCompositor.mat";
        const string NoirFeatureName = "Noir Film Compositor";

        static string NoirInstalledKey => "Gaslighting.NoirInstalled.v1." + Application.dataPath;

        static GaslightingProjectSetup()
        {
            EditorApplication.delayCall += AutoRun;
        }

        static void AutoRun()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;

            UpgradePlayerPrefab();
            FixFlatSurfacesInOpenScenes(silent: true);
            RemoveOldDoorwaysFromOpenScenes();
            IsometricTemplateBuilder.EnsureDoorPairPrefab();
            IsometricTemplateBuilder.UpgradeDoorPairPrefab(); // hinged leaf + padlock (in place)

            // Installed once automatically; if you remove the feature yourself it won't be re-added.
            if (!EditorPrefs.GetBool(NoirInstalledKey, false))
            {
                if (InstallNoirCompositor()) EditorPrefs.SetBool(NoirInstalledKey, true);
            }
        }

        // ------------------------------------------------------------------ Player prefab

        [MenuItem("Tools/Gaslighting/Upgrade Player Prefab To Sprite")]
        static void UpgradePlayerPrefabMenu()
        {
            if (!UpgradePlayerPrefab()) Debug.Log("Gaslighting: Player prefab already uses a sprite (or was not found).");
        }

        static bool UpgradePlayerPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (!prefab || prefab.GetComponentInChildren<BillboardSprite>(true)) return false;

            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var visual = root.transform.Find("Visual");
                if (!visual)
                {
                    visual = new GameObject("Visual").transform;
                    visual.SetParent(root.transform, false);
                }

                // Remove the old 3D capsule / marker / lantern meshes.
                for (int i = visual.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(visual.GetChild(i).gameObject);

                IsometricTemplateBuilder.AddPlayerSprite(visual);

                var light = root.GetComponentInChildren<Light>(true);
                if (light) light.type = LightType.Spot;

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                Debug.Log("Gaslighting: Player prefab upgraded to a camera-facing 2D sprite.");
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ------------------------------------------------------------------ Road / floor

        [MenuItem("Tools/Gaslighting/Fix Road And Floor Lighting")]
        static void FixFlatSurfacesMenu() => FixFlatSurfacesInOpenScenes(silent: false);

        /// <summary>
        /// The template used paper-thin scaled cubes for the road and house floor, and those ended up receiving no
        /// realtime light (so the character's light was invisible on the road). Swap them for flat planes.
        /// </summary>
        static void FixFlatSurfacesInOpenScenes(bool silent)
        {
            Mesh plane = null;
            int fixedCount = 0;
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                bool dirty = false;
                foreach (var root in scene.GetRootGameObjects())
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.name != "Road" && mf.name != "Floor") continue;
                    if (!mf.sharedMesh || mf.sharedMesh.name != "Cube") continue;
                    if (!plane)
                    {
                        var tmp = GameObject.CreatePrimitive(PrimitiveType.Plane);
                        plane = tmp.GetComponent<MeshFilter>().sharedMesh;
                        Object.DestroyImmediate(tmp);
                    }
                    var t = mf.transform;
                    Undo.RecordObject(mf, "Fix flat surface");
                    Undo.RecordObject(t, "Fix flat surface");
                    Vector3 s = t.localScale;
                    mf.sharedMesh = plane;
                    t.localScale = new Vector3(s.x / 10f, 1f, s.z / 10f);
                    var box = mf.GetComponent<BoxCollider>();
                    if (box) Undo.DestroyObjectImmediate(box);
                    dirty = true;
                    fixedCount++;
                }
                if (dirty) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            }
            if (fixedCount > 0)
                Debug.Log($"Gaslighting: replaced {fixedCount} thin road/floor box(es) with flat planes. Save the scene to keep it.");
            else if (!silent)
                Debug.Log("Gaslighting: no thin road/floor boxes found in the open scenes.");
        }

        // ------------------------------------------------------------------ Old doorways

        /// <summary>
        /// Deletes the old "Doorways" group (and any leftover Door_* objects whose prefab/script is gone) from the
        /// open scenes. The old Doorway script was replaced by DoorBase / Door / DoorPair.
        /// </summary>
        static void RemoveOldDoorwaysFromOpenScenes()
        {
            int removed = 0;
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                var doomed = new System.Collections.Generic.List<GameObject>();
                foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    var go = t.gameObject;
                    bool oldGroup = go.name == "Doorways";
                    bool oldDoor = go.name.StartsWith("Door_") &&
                                   (PrefabUtility.IsPrefabAssetMissing(go) ||
                                    GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) > 0);
                    if (oldGroup || oldDoor) doomed.Add(go);
                }
                foreach (var go in doomed)
                {
                    if (!go) continue; // already removed with its parent
                    Undo.DestroyObjectImmediate(go);
                    removed++;
                }
                if (doomed.Count > 0) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            }
            if (removed > 0) Debug.Log($"Gaslighting: removed {removed} old doorway object(s). Save the scene to keep it.");
        }

        // ------------------------------------------------------------------ Noir compositor

        [MenuItem("Tools/Gaslighting/Install Noir Film Compositor (B&W + Grain)")]
        static void InstallNoirCompositorMenu() => InstallNoirCompositor();

        public static bool InstallNoirCompositor()
        {
            var shader = Shader.Find("Gaslighting/NoirFilmCompositor");
            if (!shader)
            {
                Debug.LogWarning("Gaslighting: NoirFilmCompositor shader not found yet; try the menu again after import.");
                return false;
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(NoirMaterialPath);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, NoirMaterialPath);
            }

            int added = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                if (!data) continue;
                if (data.rendererFeatures.Any(f => f is FullScreenPassRendererFeature fs && fs.passMaterial == mat))
                    continue;

                var feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = NoirFeatureName;
                feature.passMaterial = mat;
                feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
                feature.fetchColorBuffer = true;

                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

                var so = new SerializedObject(data);
                var features = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedProperties();

                data.SetDirty();
                EditorUtility.SetDirty(data);
                added++;
                Debug.Log($"Gaslighting: added '{NoirFeatureName}' to {path}");
            }

            AssetDatabase.SaveAssets();
            if (added == 0) Debug.Log("Gaslighting: Noir Film Compositor already installed on all renderers.");
            return true;
        }
    }
}
