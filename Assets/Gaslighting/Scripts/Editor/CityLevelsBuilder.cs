using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Build City Levels Scene
    /// A small city block on two height levels:
    ///  - the street (ground level) runs left-right in front of a raised terrace (4 m up);
    ///  - Door 1 is on a building at the right end of the street. It is locked: pick up the key on the street first;
    ///  - Door 2 is on the terrace, top-left, and is visible on screen from the start.
    /// Invisible WalkableSurfaces mark the only paths the character can walk on, on each level.
    /// </summary>
    public static partial class IsometricTemplateBuilder
    {
        const string CityScenePath = SceneDir + "/CityLevels.unity";
        const float TerraceHeight = 4f;

        [MenuItem("Tools/Gaslighting/Build City Levels Scene")]
        public static void BuildCityLevels()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CityScenePath) &&
                !EditorUtility.DisplayDialog("Rebuild city scene?", $"{CityScenePath} will be overwritten.", "Rebuild", "Cancel"))
                return;

            EnsureFolder(MatDir);
            EnsureFolder(PrefabDir);
            EnsureFolder(SceneDir);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var m = CreateMaterials();

            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Player.prefab") ??
                               SavePrefab(BuildPlayer(m), "Player");
            var lampPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/StreetLamp.prefab") ??
                             SavePrefab(BuildStreetLamp(m), "StreetLamp");
            UpgradeDoorPairPrefab();                 // in place, so DoorPairs in other scenes keep their overrides
            var doorPairPrefab = EnsureDoorPairPrefab();

            SetupLighting();
            // Very dark, but not pitch black: shapes stay faintly readable in the fog.
            RenderSettings.ambientLight = new Color(0.08f, 0.085f, 0.1f);
            var moon = GameObject.Find("Moonlight");
            if (moon) moon.GetComponent<Light>().intensity = 0.7f;

            var city = new GameObject("City").transform;

            // ---------------------------------------------------------- Ground level
            var ground = Prim(PrimitiveType.Plane, "Ground", city, new Vector3(-6f, 0f, 4f), new Vector3(8f, 1f, 6f), m.ground, keepCollider: true);
            ground.isStatic = true;
            Prim(PrimitiveType.Plane, "Street", city, new Vector3(-6f, 0.01f, 0.5f), new Vector3(4.2f, 1f, 0.6f), m.road).isStatic = true;

            var low = new GameObject("GroundLevel").transform;
            low.SetParent(city);
            // Low wall along the near side of the street (kept low so it never hides the player).
            Box("NearWall", low, new Vector3(-6f, 0.4f, -3.4f), new Vector3(42f, 0.8f, 0.4f), m.wall);
            // Building at the right end of the street (Door 1 is on its front).
            Box("Building_Door1", low, new Vector3(11f, 3f, 9f), new Vector3(10f, 6f, 10f), m.wall);
            Box("Building_East", low, new Vector3(21f, 4f, 6f), new Vector3(8f, 8f, 14f), m.wall);
            Box("Building_West", low, new Vector3(-31f, 3.5f, 4f), new Vector3(8f, 7f, 16f), m.wall);
            Box("Crate_A", low, new Vector3(-12f, 0.5f, 2.6f), Vector3.one, m.prop);
            Box("Crate_B", low, new Vector3(3f, 0.4f, -2.6f), Vector3.one * 0.8f, m.prop);

            // ---------------------------------------------------------- Upper level (terrace)
            var up = new GameObject("UpperLevel").transform;
            up.SetParent(city);
            Box("Terrace", up, new Vector3(-13f, TerraceHeight * 0.5f, 9f), new Vector3(26f, TerraceHeight, 10f), m.wall);
            Box("Terrace_BackWall", up, new Vector3(-13f, TerraceHeight + 1.5f, 14.3f), new Vector3(26f, 3f, 0.6f), m.wall);
            Box("Building_TerraceA", up, new Vector3(-20f, 4.5f, 17.7f), new Vector3(10f, 9f, 6f), m.wall);
            Box("Building_TerraceB", up, new Vector3(-6f, 4.5f, 17.7f), new Vector3(10f, 9f, 6f), m.wall);
            Box("Shed", up, new Vector3(-24.5f, TerraceHeight + 1.5f, 7f), new Vector3(3f, 3f, 5f), m.wall);
            Box("Crate_C", up, new Vector3(-9f, TerraceHeight + 0.5f, 10.8f), Vector3.one, m.prop);

            // ---------------------------------------------------------- Lamps
            var lamps = new GameObject("StreetLamps").transform;
            lamps.SetParent(city);
            Lamp(lampPrefab, lamps, new Vector3(-20f, 0f, -2.4f), 0f, true);
            Lamp(lampPrefab, lamps, new Vector3(-6f, 0f, -2.4f), 0f, false);
            Lamp(lampPrefab, lamps, new Vector3(6f, 0f, -2.4f), 0f, true);
            Lamp(lampPrefab, lamps, new Vector3(-15f, TerraceHeight, 11f), 0f, true);
            Lamp(lampPrefab, lamps, new Vector3(-5f, TerraceHeight, 5.4f), 0f, false);

            // ---------------------------------------------------------- Door pair (street <-> terrace)
            var pairGo = (GameObject)PrefabUtility.InstantiatePrefab(doorPairPrefab, city);
            pairGo.name = "DoorPair_StreetToTerrace";
            var door1 = pairGo.transform.Find("Door A");
            var door2 = pairGo.transform.Find("Door B");
            door1.name = "Door 1 (street)";
            door2.name = "Door 2 (terrace)";
            door1.SetPositionAndRotation(new Vector3(10f, 0f, 3.9f), Quaternion.Euler(0f, 180f, 0f));
            door2.SetPositionAndRotation(new Vector3(-20f, TerraceHeight, 13.6f), Quaternion.Euler(0f, 180f, 0f));
            pairGo.GetComponent<DoorPair>().AutoLink();

            // Door 1 is locked; the key lies on the street next to a crate, found with the character's light.
            LockDoorWithKey(door1.GetComponent<DoorBase>(), city, new Vector3(-10.5f, 0f, 2.3f));

            // ---------------------------------------------------------- Walkable paths (invisible)
            var walk = new GameObject("WalkableSurfaces").transform;
            walk.SetParent(city);
            Walkable(walk, "Walk_Street", new Vector3(-6f, 0f, 0.5f), new Vector2(40f, 5f));
            Walkable(walk, "Walk_ToDoor1", new Vector3(10f, 0f, 3.1f), new Vector2(3.6f, 1.8f));
            Walkable(walk, "Walk_Terrace", new Vector3(-12f, TerraceHeight, 8f), new Vector2(22f, 3.2f));
            Walkable(walk, "Walk_ToDoor2", new Vector3(-20f, TerraceHeight, 11.8f), new Vector2(2.6f, 3.6f));

            // ---------------------------------------------------------- Player, camera, fog, post
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = new Vector3(-18f, 0.05f, 0.5f);
            var rig = BuildCameraRig(player.transform);
            player.GetComponent<IsometricPlayerController>().cameraTransform = rig.GetComponentInChildren<Camera>().transform;

            BuildFog(m);
            var fog = Object.FindFirstObjectByType<FogOfDarkness>();
            fog.transform.position = new Vector3(-6f, 0f, 4f);
            fog.areaSize = new Vector2(84f, 64f);
            fog.fogThickness = 3.2f;
            fog.topHeight = 9.5f;          // terrace (4 m) + fog band, and up to the rooftops
            fog.layerCount = 20;
            fog.density = 0.45f;           // dark, but you can make out shapes
            fog.clearSpeed = 8f;

            BuildPostProcessing();

            EditorSceneManager.SaveScene(scene, CityScenePath);
            AddSceneToBuild(CityScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player;
            Debug.Log("Gaslighting: city levels scene built at " + CityScenePath);
        }

        const string CityKeyId = "rusty_key";

        /// <summary>Locks the door with the rusty key and places that key in the world.</summary>
        static GameObject LockDoorWithKey(DoorBase door, Transform parent, Vector3 keyPosition)
        {
            Undo.RecordObject(door, "Lock door");
            door.locked = true;
            door.requiredKeyId = CityKeyId;
            door.lockedText = "Locked. There must be a key somewhere...";
            if (door.lockVisual)
            {
                Undo.RecordObject(door.lockVisual, "Lock door");
                door.lockVisual.SetActive(true);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(door);

            var key = (GameObject)PrefabUtility.InstantiatePrefab(EnsureKeyPrefab(), parent);
            Undo.RegisterCreatedObjectUndo(key, "Place key");
            key.name = "Key (rusty_key)";
            key.transform.position = keyPosition;
            var pickup = key.GetComponent<KeyPickup>();
            pickup.keyId = CityKeyId;
            pickup.displayName = "Rusty Key";
            PrefabUtility.RecordPrefabInstancePropertyModifications(pickup);
            return key;
        }

        /// <summary>
        /// Adds the lock + key to an already-built (and possibly hand-edited) city scene without rebuilding it:
        /// locks "Door 1 (street)" and drops the key next to Crate_A (or near the player start).
        /// </summary>
        [MenuItem("Tools/Gaslighting/Lock Door 1 And Place Key (open scene)")]
        static void LockDoorInOpenScene()
        {
            UpgradeDoorPairPrefab();

            DoorBase door = null;
            foreach (var d in Object.FindObjectsByType<DoorBase>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (d.name.StartsWith("Door 1")) door = d;
            if (!door)
            {
                EditorUtility.DisplayDialog("Lock door", "No door named \"Door 1 ...\" in the open scene.", "OK");
                return;
            }
            foreach (var k in Object.FindObjectsByType<KeyPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (k.keyId == CityKeyId) Undo.DestroyObjectImmediate(k.gameObject);

            var crate = GameObject.Find("Crate_A");
            var player = Object.FindFirstObjectByType<IsometricPlayerController>();
            Vector3 pos = crate ? new Vector3(crate.transform.position.x + 1.5f, 0f, crate.transform.position.z - 0.3f)
                : player ? player.transform.position + new Vector3(4f, 0f, 0f) : Vector3.zero;
            var parent = GameObject.Find("City");
            var key = LockDoorWithKey(door, parent ? parent.transform : null, pos);

            EditorSceneManager.MarkSceneDirty(door.gameObject.scene);
            EditorSceneManager.SaveScene(door.gameObject.scene);
            Selection.activeGameObject = key;
            Debug.Log($"Gaslighting: '{door.name}' locked (key id '{CityKeyId}'), key placed at {pos}. Scene saved.");
        }
    }
}
