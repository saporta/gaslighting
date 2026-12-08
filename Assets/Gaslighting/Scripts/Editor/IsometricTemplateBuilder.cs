using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Build Isometric Template Scene
    /// Creates materials, prefabs (Player, DoorPair, StreetLamp) and a dark, foggy demo scene.
    /// </summary>
    public static partial class IsometricTemplateBuilder
    {
        const string Root = "Assets/Gaslighting";
        const string MatDir = Root + "/Materials";
        const string PrefabDir = Root + "/Prefabs";
        const string SceneDir = Root + "/Scenes";
        const string ScenePath = SceneDir + "/IsometricTemplate.unity";

        internal class Mats
        {
            public Material ground, road, wall, prop, player, lantern, metal, bulb, doorFrame, portal, doorLeaf, brass, fog, sprite;
        }

        [MenuItem("Tools/Gaslighting/Rebuild Prefabs Only")]
        public static void RebuildPrefabsOnly()
        {
            if (!EditorUtility.DisplayDialog("Rebuild prefabs?",
                    "Player, DoorPair, Key and StreetLamp prefabs (and template materials) will be regenerated. " +
                    "Instances in your scenes update; scene overrides are kept.", "Rebuild", "Cancel"))
                return;
            EnsureFolder(MatDir);
            EnsureFolder(PrefabDir);
            var mats = CreateMaterials();
            SavePrefab(BuildPlayer(mats), "Player");
            SavePrefab(BuildDoorPair(mats), "DoorPair");
            SavePrefab(BuildKey(mats), "Key");
            SavePrefab(BuildStreetLamp(mats), "StreetLamp");
            AssetDatabase.SaveAssets();
            Debug.Log("Gaslighting: prefabs rebuilt.");
        }

        [MenuItem("Tools/Gaslighting/Build Isometric Template Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) &&
                !EditorUtility.DisplayDialog("Rebuild template?",
                    $"{ScenePath} and the template prefabs will be overwritten.", "Rebuild", "Cancel"))
                return;

            EnsureFolder(MatDir);
            EnsureFolder(PrefabDir);
            EnsureFolder(SceneDir);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var mats = CreateMaterials();
            var playerPrefab = SavePrefab(BuildPlayer(mats), "Player");
            SavePrefab(BuildDoorPair(mats), "DoorPair");
            SavePrefab(BuildKey(mats), "Key");
            var lampPrefab = SavePrefab(BuildStreetLamp(mats), "StreetLamp");

            SetupLighting();
            BuildEnvironment(mats, lampPrefab, out var spawn);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = spawn;

            var rig = BuildCameraRig(player.transform);
            player.GetComponent<IsometricPlayerController>().cameraTransform = rig.GetComponentInChildren<Camera>().transform;

            BuildFog(mats);
            BuildPostProcessing();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player;
            Debug.Log("Gaslighting: isometric template built at " + ScenePath);
        }

        // ------------------------------------------------------------------ Materials

        internal static Mats CreateMaterials()
        {
            return new Mats
            {
                ground = Lit("Ground", new Color(0.22f, 0.22f, 0.24f), smoothness: 0.15f),
                road = Lit("Road", new Color(0.13f, 0.13f, 0.15f), smoothness: 0.35f),
                wall = Lit("Wall", new Color(0.35f, 0.31f, 0.29f), smoothness: 0.1f),
                prop = Lit("Crate", new Color(0.36f, 0.25f, 0.16f), smoothness: 0.1f),
                player = Lit("Player", new Color(0.55f, 0.5f, 0.45f), smoothness: 0.3f),
                lantern = Lit("Lantern", new Color(1f, 0.85f, 0.6f), emission: new Color(1f, 0.75f, 0.45f) * 3f),
                metal = Lit("LampMetal", new Color(0.08f, 0.09f, 0.1f), smoothness: 0.6f, metallic: 0.8f),
                bulb = Lit("LampBulb", new Color(0.9f, 0.85f, 0.75f), smoothness: 0.8f, emission: Color.white),
                doorFrame = Lit("DoorFrame", new Color(0.25f, 0.18f, 0.12f), smoothness: 0.2f),
                portal = Lit("DoorPortal", new Color(0.02f, 0.02f, 0.03f), emission: new Color(0.12f, 0.18f, 0.45f) * 1.5f),
                doorLeaf = Lit("DoorLeaf", new Color(0.18f, 0.12f, 0.08f), smoothness: 0.25f),
                brass = Lit("Brass", new Color(0.8f, 0.6f, 0.25f), smoothness: 0.75f, metallic: 0.9f, emission: new Color(0.35f, 0.25f, 0.08f)),
                fog = FogMaterial(),
                sprite = SpriteMaterial()
            };
        }

        static Material Lit(string name, Color color, float smoothness = 0.2f, float metallic = 0f, Color? emission = null)
        {
            var path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material FogMaterial()
        {
            var path = $"{MatDir}/Fog.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Gaslighting/FogLayer"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_ClearEdgeNoise", 0.15f); // keep light circles crisp
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Unlit sprite material: the character is always fully visible (it carries its own light).</summary>
        internal static Material SpriteMaterial()
        {
            var path = $"{MatDir}/PlayerSprite.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat) return mat;
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ------------------------------------------------------------------ Placeholder sprite

        const string SpritePath = Root + "/Sprites/PlayerPlaceholder.png";

        /// <summary>Generates a small pixel-art "hooded wanderer with a lantern" (facing right). Replace with your own art.</summary>
        internal static Sprite GetOrCreatePlayerSprite()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
            if (existing) return existing;

            EnsureFolder(Root + "/Sprites");
            const int w = 32, h = 64;
            var px = new Color32[w * h];
            Color32 cloak = new(38, 42, 56, 255), cloakLight = new(58, 63, 82, 255), hood = new(28, 30, 40, 255);
            Color32 face = new(214, 182, 150, 255), lantern = new(255, 214, 120, 255), metal = new(20, 20, 24, 255);

            void Set(int x, int y, Color32 c) { if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = c; }

            // Cloak: trapezoid, wider at the bottom.
            for (int y = 2; y < 44; y++)
            {
                float t = y / 44f;
                int half = Mathf.RoundToInt(Mathf.Lerp(9f, 5f, t));
                for (int x = 16 - half; x <= 16 + half; x++) Set(x, y, x > 16 + half - 3 ? cloakLight : cloak);
            }
            // Feet.
            for (int x = 11; x <= 14; x++) { Set(x, 0, metal); Set(x, 1, metal); }
            for (int x = 18; x <= 21; x++) { Set(x, 0, metal); Set(x, 1, metal); }
            // Hood + face.
            for (int y = 40; y < 58; y++)
            for (int x = 6; x < 26; x++)
            {
                float dx = x - 16f, dy = y - 49f;
                if (dx * dx + dy * dy <= 64f) Set(x, y, hood);
            }
            for (int y = 45; y < 52; y++)
            for (int x = 17; x < 23; x++)
            {
                float dx = x - 19.5f, dy = y - 48.5f;
                if (dx * dx / 9f + dy * dy / 12f <= 1f) Set(x, y, face);
            }
            // Arm + lantern held out in front (right).
            for (int x = 20; x < 26; x++) Set(x, 30, cloakLight);
            for (int y = 26; y < 30; y++) Set(26, y, metal);
            for (int y = 18; y < 26; y++)
            for (int x = 24; x < 30; x++) Set(x, y, (x == 24 || x == 29 || y == 18 || y == 25) ? metal : lantern);

            // 1px dark outline.
            var outlined = (Color32[])px.Clone();
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (px[y * w + x].a > 0) continue;
                bool edge = false;
                for (int oy = -1; oy <= 1 && !edge; oy++)
                for (int ox = -1; ox <= 1 && !edge; ox++)
                {
                    int nx = x + ox, ny = y + oy;
                    if (nx >= 0 && nx < w && ny >= 0 && ny < h && px[ny * w + nx].a > 0) edge = true;
                }
                if (edge) outlined[y * w + x] = new Color32(5, 5, 8, 255);
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(outlined);
            tex.Apply();
            System.IO.File.WriteAllBytes(SpritePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(SpritePath);

            var importer = (TextureImporter)AssetImporter.GetAtPath(SpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f; // 32x64 px -> 1 x 2 world units
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
        }

        // ------------------------------------------------------------------ Prefabs

        /// <summary>Adds the camera-facing 2D sprite under the player's Visual object.</summary>
        internal static GameObject AddPlayerSprite(Transform visual)
        {
            var spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(visual, false);
            var sr = spriteGo.AddComponent<SpriteRenderer>();
            sr.sprite = GetOrCreatePlayerSprite();
            sr.sharedMaterial = SpriteMaterial();
            spriteGo.AddComponent<BillboardSprite>();
            return spriteGo;
        }

        static GameObject BuildPlayer(Mats m)
        {
            var root = new GameObject("Player") { tag = "Player" };

            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.skinWidth = 0.05f;

            root.AddComponent<IsometricPlayerController>();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            AddPlayerSprite(visual);

            var lightGo = new GameObject("CharacterLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Spot;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.8f;

            var revealer = lightGo.AddComponent<FogRevealer>();

            var cl = root.AddComponent<CharacterLight>();
            cl.lightSource = light;
            cl.fogRevealer = revealer;
            return root;
        }

        /// <summary>
        /// One door: frame, a dark doorway behind, a wooden leaf on a hinge (with handle and a padlock that shows only
        /// while locked), trigger, arrival point and a <see cref="Door"/> component.
        /// </summary>
        static GameObject BuildDoor(Mats m, string name)
        {
            var root = new GameObject(name);
            var box = root.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1.2f, 0.5f);
            box.size = new Vector3(1.5f, 2.4f, 1.0f);

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            Prim(PrimitiveType.Cube, "PostLeft", visual, new Vector3(-0.9f, 1.3f, 0f), new Vector3(0.25f, 2.6f, 0.35f), m.doorFrame, keepCollider: true);
            Prim(PrimitiveType.Cube, "PostRight", visual, new Vector3(0.9f, 1.3f, 0f), new Vector3(0.25f, 2.6f, 0.35f), m.doorFrame, keepCollider: true);
            Prim(PrimitiveType.Cube, "Lintel", visual, new Vector3(0f, 2.7f, 0f), new Vector3(2.05f, 0.25f, 0.35f), m.doorFrame, keepCollider: true);

            var arrival = new GameObject("ArrivalPoint").transform;
            arrival.SetParent(root.transform, false);
            arrival.localPosition = new Vector3(0f, 0.05f, 1.6f);

            var door = root.AddComponent<Door>();
            door.arrivalPoint = arrival;
            AddDoorLeaf(visual, door, m);
            return root;
        }

        /// <summary>Adds the dark doorway, the hinged leaf (handle, hinges) and the padlock under a door's Visual.</summary>
        internal static void AddDoorLeaf(Transform visual, DoorBase door, Mats m)
        {
            // What you see through the open door.
            Prim(PrimitiveType.Cube, "Doorway", visual, new Vector3(0f, 1.2f, -0.13f), new Vector3(1.55f, 2.4f, 0.04f), m.portal);

            // Leaf on a hinge at the left post; swings outward (towards the arrival side).
            var hinge = new GameObject("Hinge").transform;
            hinge.SetParent(visual, false);
            hinge.localPosition = new Vector3(-0.775f, 0f, -0.03f);
            Prim(PrimitiveType.Cube, "Leaf", hinge, new Vector3(0.775f, 1.2f, 0f), new Vector3(1.53f, 2.38f, 0.08f), m.doorLeaf);
            Prim(PrimitiveType.Cube, "Handle", hinge, new Vector3(1.35f, 1.1f, 0.07f), new Vector3(0.08f, 0.08f, 0.08f), m.brass);
            Prim(PrimitiveType.Cube, "HingeTop", hinge, new Vector3(0.05f, 2.0f, 0.05f), new Vector3(0.14f, 0.1f, 0.04f), m.metal);
            Prim(PrimitiveType.Cube, "HingeBottom", hinge, new Vector3(0.05f, 0.4f, 0.05f), new Vector3(0.14f, 0.1f, 0.04f), m.metal);

            var padlock = new GameObject("Padlock").transform;
            padlock.SetParent(hinge, false);
            padlock.localPosition = new Vector3(1.35f, 0.88f, 0.09f);
            Prim(PrimitiveType.Cube, "Body", padlock, Vector3.zero, new Vector3(0.17f, 0.15f, 0.07f), m.brass);
            Prim(PrimitiveType.Cube, "ShackleL", padlock, new Vector3(-0.055f, 0.11f, 0f), new Vector3(0.03f, 0.08f, 0.03f), m.metal);
            Prim(PrimitiveType.Cube, "ShackleR", padlock, new Vector3(0.055f, 0.11f, 0f), new Vector3(0.03f, 0.08f, 0.03f), m.metal);
            Prim(PrimitiveType.Cube, "ShackleTop", padlock, new Vector3(0f, 0.15f, 0f), new Vector3(0.14f, 0.03f, 0.03f), m.metal);
            padlock.gameObject.SetActive(false);

            door.hinge = hinge;
            door.lockVisual = padlock.gameObject;
        }

        /// <summary>
        /// Upgrades DoorPair.prefab in place (keeps object ids, so door positions/names set in scenes survive):
        /// replaces the old flat panel with the hinged leaf + padlock.
        /// </summary>
        internal static bool UpgradeDoorPairPrefab()
        {
            var path = $"{PrefabDir}/DoorPair.prefab";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!asset) return false;
            bool needed = false;
            foreach (var d in asset.GetComponentsInChildren<DoorBase>(true)) needed |= !d.hinge;
            if (!needed) return false;

            var m = CreateMaterials();
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (var d in root.GetComponentsInChildren<DoorBase>(true))
                {
                    if (d.hinge) continue;
                    var visual = d.transform.Find("Visual");
                    if (!visual)
                    {
                        visual = new GameObject("Visual").transform;
                        visual.SetParent(d.transform, false);
                    }
                    var panel = visual.Find("Panel");
                    if (panel) Object.DestroyImmediate(panel.gameObject);
                    AddDoorLeaf(visual, d, m);
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("Gaslighting: DoorPair prefab upgraded with a hinged door leaf and padlock.");
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Creates Assets/Gaslighting/Prefabs/Key.prefab if it doesn't exist yet.</summary>
        internal static GameObject EnsureKeyPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Key.prefab");
            return existing ? existing : SavePrefab(BuildKey(CreateMaterials()), "Key");
        }

        /// <summary>A small brass key (pickup). keyId "rusty_key" by default.</summary>
        static GameObject BuildKey(Mats m)
        {
            var root = new GameObject("Key");
            var col = root.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.9f;
            col.center = Vector3.up * 0.4f;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            visual.localPosition = new Vector3(0f, 0.35f, 0f);
            visual.localScale = Vector3.one * 1.3f;
            var bow = Prim(PrimitiveType.Cylinder, "Bow", visual, new Vector3(-0.12f, 0f, 0f), new Vector3(0.2f, 0.02f, 0.2f), m.brass);
            bow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Prim(PrimitiveType.Cube, "Shaft", visual, new Vector3(0.12f, 0f, 0f), new Vector3(0.3f, 0.045f, 0.035f), m.brass);
            Prim(PrimitiveType.Cube, "ToothA", visual, new Vector3(0.24f, -0.045f, 0f), new Vector3(0.04f, 0.07f, 0.035f), m.brass);
            Prim(PrimitiveType.Cube, "ToothB", visual, new Vector3(0.17f, -0.035f, 0f), new Vector3(0.035f, 0.05f, 0.035f), m.brass);
            foreach (var r in visual.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var pickup = root.AddComponent<KeyPickup>();
            pickup.visual = visual;
            return root;
        }

        /// <summary>Parent "DoorPair" with two linked doors (Door A / Door B) that you move independently.</summary>
        static GameObject BuildDoorPair(Mats m)
        {
            var root = new GameObject("DoorPair");
            var a = BuildDoor(m, "Door A");
            var b = BuildDoor(m, "Door B");
            a.transform.SetParent(root.transform, false);
            b.transform.SetParent(root.transform, false);
            a.transform.localPosition = new Vector3(-2f, 0f, 0f);
            b.transform.localPosition = new Vector3(2f, 0f, 0f);
            var pair = root.AddComponent<DoorPair>();
            pair.doorA = a.GetComponent<DoorBase>();
            pair.doorB = b.GetComponent<DoorBase>();
            DoorBase.Link(pair.doorA, pair.doorB);
            return root;
        }

        /// <summary>Creates Assets/Gaslighting/Prefabs/DoorPair.prefab if it doesn't exist yet.</summary>
        internal static GameObject EnsureDoorPairPrefab()
        {
            var path = $"{PrefabDir}/DoorPair.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing) return existing;
            EnsureFolder(MatDir);
            EnsureFolder(PrefabDir);
            return SavePrefab(BuildDoorPair(CreateMaterials()), "DoorPair");
        }

        [MenuItem("GameObject/Gaslighting/Door Pair", false, 10)]
        static void CreateDoorPairInScene(MenuCommand cmd)
        {
            var prefab = EnsureDoorPairPrefab();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            GameObjectUtility.SetParentAndAlign(go, cmd.context as GameObject);
            PlaceInFrontOfSceneView(go.transform, cmd.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go, "Create Door Pair");
            Selection.activeGameObject = go;
        }

        [MenuItem("GameObject/Gaslighting/Walkable Surface", false, 11)]
        static void CreateWalkableSurfaceInScene(MenuCommand cmd)
        {
            var go = new GameObject("WalkableSurface");
            go.AddComponent<WalkableSurface>();
            GameObjectUtility.SetParentAndAlign(go, cmd.context as GameObject);
            PlaceInFrontOfSceneView(go.transform, cmd.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go, "Create Walkable Surface");
            Selection.activeGameObject = go;
        }

        static void PlaceInFrontOfSceneView(Transform t, GameObject parent)
        {
            if (parent) return; // SetParentAndAlign already placed it
            var view = SceneView.lastActiveSceneView;
            if (!view) return;
            Vector3 p = view.pivot;
            t.position = new Vector3(p.x, 0f, p.z);
        }

        static GameObject BuildStreetLamp(Mats m)
        {
            var root = new GameObject("StreetLamp");

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            Prim(PrimitiveType.Cylinder, "Base", visual, new Vector3(0, 0.15f, 0), new Vector3(0.5f, 0.15f, 0.5f), m.metal, keepCollider: true);
            Prim(PrimitiveType.Cylinder, "Post", visual, new Vector3(0, 2f, 0), new Vector3(0.15f, 2f, 0.15f), m.metal, keepCollider: true);
            Prim(PrimitiveType.Cube, "Arm", visual, new Vector3(0.5f, 3.95f, 0), new Vector3(1.05f, 0.08f, 0.08f), m.metal);
            Prim(PrimitiveType.Cube, "Housing", visual, new Vector3(1.0f, 3.85f, 0), new Vector3(0.5f, 0.18f, 0.5f), m.metal);
            var bulb = Prim(PrimitiveType.Sphere, "Bulb", visual, new Vector3(1.0f, 3.68f, 0), Vector3.one * 0.28f, m.bulb);

            var lightGo = new GameObject("LampLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(1.0f, 3.45f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Spot;
            light.shadows = LightShadows.Soft;
            var revealer = lightGo.AddComponent<FogRevealer>();

            var lamp = root.AddComponent<StreetLamp>();
            lamp.lampLight = light;
            lamp.fogRevealer = revealer;
            lamp.bulbRenderer = bulb.GetComponent<Renderer>();

            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            lamp.audioSource = audio;
            return root;
        }

        static GameObject SavePrefab(GameObject go, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ------------------------------------------------------------------ Scene

        static void SetupLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.012f, 0.014f, 0.022f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fog = false; // we use our own fog layers

            // Very faint moonlight so silhouettes are barely readable.
            var moon = new GameObject("Moonlight");
            moon.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            var l = moon.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(0.45f, 0.55f, 0.8f);
            l.intensity = 0.04f;
            l.shadows = LightShadows.None;
        }

        static void BuildEnvironment(Mats m, GameObject lampPrefab, out Vector3 spawn)
        {
            var env = new GameObject("Environment").transform;

            var ground = Prim(PrimitiveType.Plane, "Ground", env, Vector3.zero, new Vector3(8f, 1f, 6f), m.ground, keepCollider: true);
            ground.isStatic = true;
            // Flat planes, not thin boxes: paper-thin scaled cubes ended up unlit by realtime lights.
            Prim(PrimitiveType.Plane, "Road", env, new Vector3(0f, 0.01f, 0f), new Vector3(8f, 1f, 0.6f), m.road).isStatic = true;

            // North row of buildings along the street.
            var buildings = new GameObject("Buildings").transform;
            buildings.SetParent(env);
            Box("Building_A", buildings, new Vector3(-24f, 3f, 9f), new Vector3(10f, 6f, 6f), m.wall);
            Box("Building_B", buildings, new Vector3(-10f, 4f, 9.5f), new Vector3(12f, 8f, 7f), m.wall);
            Box("Building_C", buildings, new Vector3(5f, 2.5f, 9f), new Vector3(10f, 5f, 6f), m.wall);
            Box("Building_D", buildings, new Vector3(20f, 3.5f, 10f), new Vector3(14f, 7f, 8f), m.wall);

            // A closed house interior south-east (only reachable through a doorway).
            var house = new GameObject("HouseInterior").transform;
            house.SetParent(env);
            Vector3 hc = new(26f, 0f, -20f);
            float hw = 12f, hd = 10f;
            Box("Wall_N", house, hc + new Vector3(0, 1.5f, hd / 2), new Vector3(hw, 3f, 0.4f), m.wall);
            Box("Wall_E", house, hc + new Vector3(hw / 2, 1.5f, 0), new Vector3(0.4f, 3f, hd), m.wall);
            // South & west walls kept low so the isometric camera can see inside.
            Box("Wall_S_Low", house, hc + new Vector3(0, 0.4f, -hd / 2), new Vector3(hw, 0.8f, 0.4f), m.wall);
            Box("Wall_W_Low", house, hc + new Vector3(-hw / 2, 0.4f, 0), new Vector3(0.4f, 0.8f, hd), m.wall);
            Prim(PrimitiveType.Plane, "Floor", house, hc + new Vector3(0, 0.02f, 0), new Vector3(hw / 10f, 1f, hd / 10f), m.doorFrame).isStatic = true;
            Box("Table", house, hc + new Vector3(1.5f, 0.4f, -1f), new Vector3(2f, 0.8f, 1.2f), m.prop);

            // Crates / clutter.
            var props = new GameObject("Props").transform;
            props.SetParent(env);
            Vector3[] crates =
            {
                new(-15f, 0.5f, -5f), new(-14f, 0.5f, -6.2f), new(-6f, 0.5f, 5f),
                new(9f, 0.5f, -6f), new(13f, 0.5f, 5.2f), new(-28f, 0.5f, -10f), new(2f, 0.5f, -14f)
            };
            for (int i = 0; i < crates.Length; i++)
            {
                var c = Box($"Crate_{i}", props, crates[i], Vector3.one, m.prop);
                c.transform.rotation = Quaternion.Euler(0f, i * 23f, 0f);
            }

            // Street lamps (one starts off to demo toggling).
            var lamps = new GameObject("StreetLamps").transform;
            lamps.SetParent(env);
            Lamp(lampPrefab, lamps, new Vector3(-20f, 0f, -3.6f), 0f, true);
            Lamp(lampPrefab, lamps, new Vector3(-6f, 0f, 3.6f), 180f, false);
            Lamp(lampPrefab, lamps, new Vector3(8f, 0f, -3.6f), 0f, true);
            Lamp(lampPrefab, lamps, new Vector3(22f, 0f, -22f), 0f, false); // inside the house

            // Walkable areas (invisible): the street, and the house interior (reach it by adding a DoorPair).
            var walk = new GameObject("WalkableSurfaces").transform;
            walk.SetParent(env);
            Walkable(walk, "Walk_Street", new Vector3(0f, 0f, 0f), new Vector2(78f, 11.4f));
            Walkable(walk, "Walk_HouseInterior", hc, new Vector2(hw - 0.8f, hd - 0.8f));

            spawn = new Vector3(-2f, 0.05f, -1f);
        }

        static void Lamp(GameObject prefab, Transform parent, Vector3 pos, float yaw, bool on)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var lamp = go.GetComponent<StreetLamp>();
            lamp.startOn = on;
            EditorUtility.SetDirty(lamp);
        }

        static void Walkable(Transform parent, string name, Vector3 center, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.AddComponent<WalkableSurface>().size = size;
        }

        static GameObject BuildCameraRig(Transform target)
        {
            var rig = new GameObject("IsometricCameraRig");
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(rig.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 120f;
            camGo.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;

            var follow = rig.AddComponent<IsometricCameraFollow>();
            follow.cam = cam;
            follow.target = target;
            follow.SnapToTarget();
            return rig;
        }

        static void BuildFog(Mats m)
        {
            var go = new GameObject("FogOfDarkness");
            var fog = go.AddComponent<FogOfDarkness>();
            fog.fogMaterial = m.fog;
            fog.maskUpdateShader = Shader.Find("Hidden/Gaslighting/FogMaskUpdate");
            fog.areaSize = new Vector2(84f, 64f);
        }

        static void BuildPostProcessing()
        {
            var path = $"{Root}/Settings/GaslightingVolumeProfile.asset";
            EnsureFolder($"{Root}/Settings");
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path)) AssetDatabase.DeleteAsset(path);

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(1.4f);
            bloom.scatter.Override(0.75f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.4f);
            vignette.smoothness.Override(0.5f);
            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.Neutral);

            foreach (var c in profile.components)
            {
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);

            var go = new GameObject("PostProcessVolume");
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        // ------------------------------------------------------------------ Helpers

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale,
            Material mat, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider = true)
        {
            var go = Prim(PrimitiveType.Cube, name, parent, Vector3.zero, size, mat, collider);
            go.transform.position = pos;
            go.isStatic = true;
            return go;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }

        static void AddSceneToBuild(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
