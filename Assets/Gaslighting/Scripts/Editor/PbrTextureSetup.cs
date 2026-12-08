using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Apply PBR Textures (open scene)
    ///  - sets up the imported texture sets in Assets/Gaslighting/Textures (normal maps, linear roughness);
    ///  - creates triplanar materials in Assets/Gaslighting/Materials/PBR;
    ///  - swaps materials on the open scene's renderers:
    ///      Road            -> asphalt
    ///      Ground          -> brushed concrete (street floor)
    ///      Wall / Concrete / imported model materials -> wall concretes (brushed concrete on top faces),
    ///                         with the cracked concrete on a few random pieces
    ///    Doors, lamps, crates, the player etc. keep their materials.
    /// Marks the scene dirty; save to keep it. Run it again any time (e.g. after regenerating architecture).
    /// </summary>
    static class PbrTextureSetup
    {
        const string TexDir = "Assets/Gaslighting/Textures";
        const string MatDir = "Assets/Gaslighting/Materials/PBR";
        const float CrackedChance = 0.05f;

        struct Set
        {
            public string folder, prefix;
            public Set(string folder, string prefix) { this.folder = folder; this.prefix = prefix; }
            public Texture2D Base => Load($"{prefix}_basecolor.jpg");
            public Texture2D Normal => Load($"{prefix}_normal.png");
            public Texture2D Rough => Load($"{prefix}_roughness.png");
            Texture2D Load(string file) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{folder}/{file}");
        }

        static readonly Set Asphalt = new("Asphalt", "asphalt_01");
        static readonly Set Brushed = new("BrushedConcrete", "brushed_concrete_04");
        static readonly Set Layers = new("ConcreteLayers", "concrete_layers");
        static readonly Set Wall = new("ConcreteWall", "concrete_wall_009");
        static readonly Set Cracked = new("CrackedConcrete", "cracked_concrete_wall");

        public class Mats
        {
            public Material asphalt, floor, wallA, wallB, wallDark, cracked;
        }

        [MenuItem("Tools/Gaslighting/Apply PBR Textures (open scene)")]
        static void ApplyMenu()
        {
            var m = EnsureMaterials();
            if (m == null) return;
            int swapped = ApplyToOpenScene(m);
            Debug.Log($"Gaslighting: PBR concrete/asphalt applied to {swapped} material slot(s). Save the scene to keep it.");
        }

        // ------------------------------------------------------------------ textures + materials

        static void ConfigureTextures()
        {
            foreach (var s in new[] { Asphalt, Brushed, Layers, Wall, Cracked })
            {
                Configure($"{TexDir}/{s.folder}/{s.prefix}_basecolor.jpg", TextureImporterType.Default, true);
                Configure($"{TexDir}/{s.folder}/{s.prefix}_normal.png", TextureImporterType.NormalMap, false);
                Configure($"{TexDir}/{s.folder}/{s.prefix}_roughness.png", TextureImporterType.Default, false);
            }
        }

        static void Configure(string path, TextureImporterType type, bool srgb)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!imp) return;
            bool dirty = imp.textureType != type || imp.sRGBTexture != srgb || imp.maxTextureSize != 2048 ||
                         imp.wrapMode != TextureWrapMode.Repeat || imp.anisoLevel != 4;
            if (!dirty) return;
            imp.textureType = type;
            imp.sRGBTexture = srgb;
            imp.maxTextureSize = 2048;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.anisoLevel = 4;
            imp.mipmapEnabled = true;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }

        public static Mats EnsureMaterials()
        {
            var shader = Shader.Find("Gaslighting/TriplanarPBR");
            if (!shader)
            {
                Debug.LogError("Gaslighting: TriplanarPBR shader not found (still importing?). Try again in a moment.");
                return null;
            }
            if (!Asphalt.Base)
            {
                Debug.LogError($"Gaslighting: textures not found in {TexDir}.");
                return null;
            }
            ConfigureTextures();
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Gaslighting/Materials", "PBR");

            var m = new Mats
            {
                asphalt = Mat(shader, "Asphalt", Asphalt, 4f, Color.white, null),
                floor = Mat(shader, "BrushedConcreteFloor", Brushed, 3f, Color.white, null),
                wallA = Mat(shader, "ConcreteWall", Wall, 4f, Color.white, Brushed),
                wallB = Mat(shader, "ConcreteLayers", Layers, 5f, Color.white, Brushed),
                wallDark = Mat(shader, "ConcreteWallDark", Wall, 4f, new Color(0.45f, 0.45f, 0.45f), Brushed),
                cracked = Mat(shader, "ConcreteCracked", Cracked, 4f, Color.white, Brushed),
            };
            AssetDatabase.SaveAssets();
            return m;
        }

        static Material Mat(Shader shader, string name, Set side, float tile, Color tint, Set? top)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", tint);
            mat.SetTexture("_BaseMap", side.Base);
            mat.SetTexture("_NormalMap", side.Normal);
            mat.SetTexture("_RoughnessMap", side.Rough);
            mat.SetFloat("_Tiling", tile);
            if (top.HasValue)
            {
                mat.EnableKeyword("_TOP_SET");
                mat.SetFloat("_UseTop", 1f);
                mat.SetColor("_TopColor", tint);
                mat.SetTexture("_TopBaseMap", top.Value.Base);
                mat.SetTexture("_TopNormalMap", top.Value.Normal);
                mat.SetTexture("_TopRoughnessMap", top.Value.Rough);
                mat.SetFloat("_TopTiling", 3f);
            }
            else
            {
                mat.DisableKeyword("_TOP_SET");
                mat.SetFloat("_UseTop", 0f);
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ assignment

        enum Kind { Keep, Road, Floor, Building, BuildingDark }

        static Kind Classify(Material mat)
        {
            if (!mat) return Kind.Keep;
            string n = mat.name;
            if (mat.shader && mat.shader.name == "Gaslighting/TriplanarPBR") return Kind.Keep; // already done
            switch (n)
            {
                case "Road": return Kind.Road;
                case "Ground": return Kind.Floor;
                case "Wall":
                case "Concrete":
                case "ConcreteLight": return Kind.Building;
                case "ConcreteDark": return Kind.BuildingDark;
            }
            // Materials that came from an imported model (e.g. the environment FBX) or Unity's default.
            string path = AssetDatabase.GetAssetPath(mat);
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".fbx" || ext == ".obj" || ext == ".blend") return Kind.Building;
            if (n.StartsWith("Default-Material") || n == "Lit" || n.StartsWith("Material")) return Kind.Building;
            return Kind.Keep;
        }

        public static int ApplyToOpenScene(Mats m)
        {
            int swapped = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r.GetComponentInParent<FogOfDarkness>() || r.GetComponentInParent<IsometricPlayerController>()) continue;
                if (r.GetComponentInParent<DoorBase>() || r.GetComponentInParent<StreetLamp>() || r.GetComponentInParent<KeyPickup>()) continue;

                var mats = r.sharedMaterials;
                bool changed = false;
                // Deterministic per object, so re-running gives the same layout.
                Vector3 p = r.transform.position;
                var rng = new System.Random(Mathf.RoundToInt(p.x * 73.1f) ^ (Mathf.RoundToInt(p.y * 19.7f) << 10) ^ (Mathf.RoundToInt(p.z * 51.3f) << 20) ^ r.name.GetHashCode());
                for (int i = 0; i < mats.Length; i++)
                {
                    Material pick = Classify(mats[i]) switch
                    {
                        Kind.Road => m.asphalt,
                        Kind.Floor => m.floor,
                        Kind.Building => rng.NextDouble() < CrackedChance ? m.cracked : (rng.NextDouble() < 0.5 ? m.wallA : m.wallB),
                        Kind.BuildingDark => m.wallDark,
                        _ => null
                    };
                    if (!pick || pick == mats[i]) continue;
                    mats[i] = pick;
                    changed = true;
                    swapped++;
                }
                if (!changed) continue;
                Undo.RecordObject(r, "Apply PBR textures");
                r.sharedMaterials = mats;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }

            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i));
            return swapped;
        }
    }
}
