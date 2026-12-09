using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Add Kid Animation To garden_light (open scene)
    /// Puts the hand-drawn kid-chasing-a-butterfly animation into the garden_light cutscene. It stands in the
    /// garden just behind the lamppost (as seen from the camera), placed so the line where the kid disappears
    /// in the drawing falls exactly on the post: he runs behind it and doesn't come out.
    /// Move the "KidAnimation" child to adjust (keep it straight behind the post for the effect). Save the scene.
    /// </summary>
    class GardenKidSetup : AssetPostprocessor
    {
        const string Dir = "Assets/Gaslighting/Sprites/GardenKid";
        const string AtlasPath = Dir + "/GardenKid_Atlas.png";
        const string MatPath = "Assets/Gaslighting/Materials/GardenKid.mat";

        void OnPreprocessTexture()
        {
            if (!assetPath.Replace(System.IO.Path.DirectorySeparatorChar, '/').StartsWith(Dir + "/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = true;
            t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency = true;
            t.npotScale = TextureImporterNPOTScale.None;
            t.mipmapEnabled = true;
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.maxTextureSize = 4096;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        [MenuItem("Tools/Gaslighting/Add Kid Animation To garden_light (open scene)")]
        static void Run()
        {
            LampCutscene cutscene = null;
            foreach (var c in Object.FindObjectsByType<LampCutscene>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.name == "garden_light") { cutscene = c; break; }
            if (!cutscene)
            {
                Debug.LogWarning("Gaslighting: no 'garden_light' with a LampCutscene in the open scene.");
                return;
            }
            // Re-import so the settings above apply even if the image came in before this script existed.
            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceUpdate);
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
            if (!atlas)
            {
                Debug.LogWarning($"Gaslighting: {AtlasPath} is missing.");
                return;
            }

            // Unlit, see-through material for the drawing.
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            mat.SetTexture("_BaseMap", atlas);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();

            // Straight behind the lamppost as the camera sees it: moving along the camera's flat forward
            // direction keeps the same left/right position on screen.
            var rig = Object.FindFirstObjectByType<IsometricCameraFollow>();
            Quaternion camRot = rig ? Quaternion.Euler(rig.pitch, rig.yaw, 0f) : (Camera.main ? Camera.main.transform.rotation : Quaternion.identity);
            Vector3 fwd = Vector3.ProjectOnPlane(camRot * Vector3.forward, Vector3.up).normalized;
            var lamp = cutscene.lamp ? cutscene.lamp.transform : cutscene.transform;
            const float behind = 1.6f;
            Vector3 anchor = lamp.position + fwd * behind;

            var root = cutscene.transform;
            var old = root.Find("KidAnimation");
            if (old) Undo.DestroyObjectImmediate(old.gameObject);
            var go = new GameObject("KidAnimation");
            Undo.RegisterCreatedObjectUndo(go, "Kid animation");
            go.transform.SetParent(root, true);
            go.transform.position = anchor;

            var fb = go.AddComponent<CutsceneFlipbook>();
            fb.cutscene = cutscene;
            fb.atlas = atlas;
            fb.material = mat;
            fb.columns = 8;
            fb.rows = 5;
            fb.frameCount = 37;
            fb.framesPerSecond = 12.5f;

            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Selection.activeGameObject = go;
            Debug.Log($"Gaslighting: kid animation added to garden_light, {behind} m behind the lamppost. It plays once, " +
                      $"{fb.startDelay} s into the cutscene (~{fb.frameCount / fb.framesPerSecond:0.0} s long). Save the scene.", go);
        }
    }
}
