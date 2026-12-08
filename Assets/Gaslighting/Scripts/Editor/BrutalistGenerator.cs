using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    [CustomEditor(typeof(BrutalistArchitecture))]
    class BrutalistArchitectureEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            var b = (BrutalistArchitecture)target;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Generate", GUILayout.Height(28))) BrutalistGenerator.Generate(b);
                if (GUILayout.Button("New Seed + Generate", GUILayout.Height(28)))
                {
                    Undo.RecordObject(b, "New seed");
                    b.seed = Random.Range(1, 99999);
                    BrutalistGenerator.Generate(b);
                }
                if (GUILayout.Button("Clear", GUILayout.Height(28))) BrutalistGenerator.Clear(b);
            }
        }
    }

    /// <summary>Builds the brutalist background and decoration for a <see cref="BrutalistArchitecture"/>.</summary>
    static class BrutalistGenerator
    {
        const string MatDir = "Assets/Gaslighting/Materials";

        [MenuItem("Tools/Gaslighting/Generate Brutalist Architecture")]
        static void GenerateMenu()
        {
            var b = Object.FindFirstObjectByType<BrutalistArchitecture>();
            if (!b)
            {
                var go = new GameObject("BrutalistArchitecture");
                Undo.RegisterCreatedObjectUndo(go, "Create Brutalist Architecture");
                b = go.AddComponent<BrutalistArchitecture>();
            }
            Generate(b);
            Selection.activeGameObject = b.gameObject;
        }

        // ------------------------------------------------------------------ data

        struct Walk
        {
            public Rect rect;      // world XZ
            public float y;        // floor height
            public float bandTop;  // highest point the character can reach above this area (lifts go further)
        }

        class Ctx
        {
            public BrutalistArchitecture b;
            public System.Random rng;
            public List<Walk> walks = new();
            public List<Vector3> samples = new();   // points on the walkways that must stay visible
            public List<Bounds> obstacles = new();  // existing scene geometry + what we already placed
            public Rect area;                       // union of walkable rects
            public float minY, maxY;
            public Vector2 camFwd;                  // horizontal camera forward (from camera towards the scene)
            public float tanPitch;
            public Transform root;
            public int placed;

            public float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            public float Range(Vector2 r) => Range(r.x, r.y);
            public int Int(int a, int bExclusive) => rng.Next(a, bExclusive);
            public bool Chance(float p) => rng.NextDouble() < p;
        }

        // ------------------------------------------------------------------ entry points

        public static void Clear(BrutalistArchitecture b)
        {
            var old = b.Generated;
            if (old) Undo.DestroyObjectImmediate(old.gameObject);
            EditorSceneManager.MarkSceneDirty(b.gameObject.scene);
        }

        public static void Generate(BrutalistArchitecture b)
        {
            EnsureMaterials(b);
            Clear(b);

            var ctx = new Ctx { b = b, rng = new System.Random(b.seed) };
            var rootGo = new GameObject("Generated");
            Undo.RegisterCreatedObjectUndo(rootGo, "Generate Brutalist Architecture");
            rootGo.transform.SetParent(b.transform, false);
            rootGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            ctx.root = rootGo.transform;

            CollectWalkables(ctx);
            CollectCamera(ctx);
            CollectObstacles(ctx, b);

            var bg = new GameObject("Background").transform;
            bg.SetParent(ctx.root, false);
            var deco = new GameObject("Decoration").transform;
            deco.SetParent(ctx.root, false);

            int bgCount = BuildBackground(ctx, bg);
            int decoCount = BuildDecoration(ctx, deco);

            foreach (var r in ctx.root.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(r.gameObject,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

            EditorSceneManager.MarkSceneDirty(b.gameObject.scene);
            Debug.Log($"Gaslighting: brutalist architecture generated (seed {b.seed}): {bgCount} megastructures, " +
                      $"{decoCount} decoration pieces, {ctx.placed} blocks. Save the scene to keep it.", b);
        }

        // ------------------------------------------------------------------ scene analysis

        static void CollectWalkables(Ctx c)
        {
            var liftExtra = new Dictionary<WalkableSurface, float>();
            foreach (var lift in Object.FindObjectsByType<Lift>(FindObjectsSortMode.None))
                if (lift.walkSurface)
                    liftExtra[lift.walkSurface] = lift.TryFindFloorAbove(out float h) && lift.autoDetectHeight ? h : lift.travelHeight;

            foreach (var s in Object.FindObjectsByType<WalkableSurface>(FindObjectsSortMode.None))
            {
                float y = s.transform.position.y;
                liftExtra.TryGetValue(s, out float extra);
                c.walks.Add(new Walk { rect = s.WorldRectXZ(), y = y, bandTop = y + 2.8f + extra });
            }

            if (c.walks.Count == 0)
            {
                Vector3 p = c.b.transform.position;
                c.walks.Add(new Walk { rect = new Rect(p.x - 10f, p.z - 10f, 20f, 20f), y = p.y, bandTop = p.y + 2.8f });
            }

            c.area = c.walks[0].rect;
            c.minY = float.MaxValue;
            c.maxY = float.MinValue;
            foreach (var w in c.walks)
            {
                c.area = Rect.MinMaxRect(Mathf.Min(c.area.xMin, w.rect.xMin), Mathf.Min(c.area.yMin, w.rect.yMin),
                                         Mathf.Max(c.area.xMax, w.rect.xMax), Mathf.Max(c.area.yMax, w.rect.yMax));
                c.minY = Mathf.Min(c.minY, w.y);
                c.maxY = Mathf.Max(c.maxY, w.bandTop);

                // Sample points on the walkway that must stay visible from the camera.
                const float step = 1.25f;
                for (float x = w.rect.xMin; x <= w.rect.xMax + 0.01f; x += step)
                for (float z = w.rect.yMin; z <= w.rect.yMax + 0.01f; z += step)
                    c.samples.Add(new Vector3(x, w.y, z));
                // ...and along the lift shaft.
                if (w.bandTop - w.y > 3f)
                    for (float yy = w.y; yy <= w.bandTop - 2.8f; yy += 1f)
                        c.samples.Add(new Vector3(w.rect.center.x, yy, w.rect.center.y));
            }
        }

        static void CollectCamera(Ctx c)
        {
            float yaw = 45f, pitch = 35f;
            var follow = Object.FindFirstObjectByType<IsometricCameraFollow>();
            if (follow) { yaw = follow.yaw; pitch = follow.pitch; }
            else if (Camera.main)
            {
                var e = Camera.main.transform.eulerAngles;
                yaw = e.y;
                pitch = e.x;
            }
            Vector3 f = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            c.camFwd = new Vector2(f.x, f.z).normalized;
            c.tanPitch = Mathf.Tan(Mathf.Clamp(pitch, 5f, 85f) * Mathf.Deg2Rad);
        }

        static void CollectObstacles(Ctx c, BrutalistArchitecture b)
        {
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.transform.IsChildOf(b.transform)) continue;
                if (r is SpriteRenderer || r is ParticleSystemRenderer) continue;
                if (r.GetComponentInParent<FogOfDarkness>() || r.GetComponentInParent<IsometricPlayerController>()) continue;
                Bounds bd = r.bounds;
                if (bd.size.y < 0.3f) continue; // ground planes
                if (bd.size.x > 400f || bd.size.z > 400f) continue;
                c.obstacles.Add(bd);
            }
        }

        // ------------------------------------------------------------------ rules

        /// <summary>
        /// Highest top (world Y) a mass of horizontal radius <paramref name="radius"/> at <paramref name="p"/> may have
        /// without hiding a walkway from the (orthographic, isometric) camera.
        /// </summary>
        static float AllowedTop(Ctx c, Vector2 p, float radius)
        {
            if (!c.b.keepPathsVisible) return float.MaxValue;
            float top = float.MaxValue;
            Vector2 side = new(-c.camFwd.y, c.camFwd.x);
            foreach (var s in c.samples)
            {
                Vector2 d = p - new Vector2(s.x, s.z);
                float along = Vector2.Dot(d, c.camFwd);         // < 0: towards the camera from the sample
                if (along > radius) continue;                    // fully behind the walkway: can't hide it
                float lateral = Mathf.Abs(Vector2.Dot(d, side));
                if (lateral > radius + 0.6f) continue;
                float dist = Mathf.Max(0f, -along - radius);
                top = Mathf.Min(top, s.y + c.b.visibleHeight + dist * c.tanPitch);
            }
            return top;
        }

        /// <summary>Does a mass (circle footprint, vertical span) cut into a walkable area or its headroom?</summary>
        static bool HitsWalkable(Ctx c, Vector2 p, float radius, float bottom, float top)
        {
            float pad = radius + c.b.clearance;
            foreach (var w in c.walks)
            {
                if (top < w.y - 0.3f || bottom > w.bandTop) continue;
                float dx = Mathf.Max(w.rect.xMin - p.x, 0f, p.x - w.rect.xMax);
                float dz = Mathf.Max(w.rect.yMin - p.y, 0f, p.y - w.rect.yMax);
                if (dx * dx + dz * dz < pad * pad) return true;
            }
            return false;
        }

        static bool HitsObstacle(Ctx c, Bounds bd)
        {
            bd.Expand(new Vector3(0.2f, -0.1f, 0.2f));
            foreach (var o in c.obstacles)
                if (o.Intersects(bd)) return true;
            return false;
        }

        /// <summary>Top of whatever solid surface is under p, or null over the void.</summary>
        static float? GroundAt(Ctx c, Vector2 p)
        {
            var origin = new Vector3(p.x, c.maxY + 60f, p.y);
            var hits = Physics.RaycastAll(origin, Vector3.down, 400f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(c.b.transform)) continue;
                if (h.collider.GetComponentInParent<IsometricPlayerController>()) continue;
                if (h.point.y > best) best = h.point.y;
            }
            return best > float.MinValue ? best : null;
        }

        // ------------------------------------------------------------------ background

        static int BuildBackground(Ctx c, Transform parent)
        {
            var b = c.b;
            var towers = new List<(Vector3 pos, float w, float d, float top)>();
            int built = 0;
            Vector2 center = c.area.center;
            Vector2 half = c.area.size * 0.5f;

            for (int attempt = 0; attempt < b.backgroundCount * 6 && built < b.backgroundCount; attempt++)
            {
                // Mostly behind the play area, some to the sides; never between the camera and it.
                float ang = c.Range(-110f, 110f) * Mathf.Deg2Rad;
                Vector2 dir = Rotate(c.camFwd, ang);
                float edge = Mathf.Abs(dir.x) * half.x + Mathf.Abs(dir.y) * half.y;
                Vector2 p = center + dir * (edge + c.Range(b.backgroundDistance));

                float w = c.Range(b.backgroundWidth), d = c.Range(b.backgroundWidth);
                float radius = Mathf.Sqrt(w * w + d * d) * 0.5f;
                float baseY = c.minY - b.backgroundBaseDepth;
                float top = c.minY + c.Range(b.backgroundHeight);
                top = Mathf.Min(top, AllowedTop(c, p, radius) - 0.5f);
                if (top - c.minY < 6f) continue;
                if (HitsWalkable(c, p, radius, baseY, top)) continue;

                var bd = new Bounds(new Vector3(p.x, (baseY + top) * 0.5f, p.y), new Vector3(w, top - baseY, d));
                if (HitsObstacle(c, bd)) continue;
                float yaw = Mathf.Round(c.Range(0f, 4f)) * 90f + (c.Chance(0.25f) ? 45f : 0f);

                var t = Group(parent, $"Megastructure_{built:00}", new Vector3(p.x, baseY, p.y), yaw);
                BuildMegastructure(c, t, w, d, top - baseY, radius);
                c.obstacles.Add(bd);
                towers.Add((new Vector3(p.x, baseY, p.y), w, d, top));
                built++;
            }

            // Sky bridges between neighbouring towers, high above everything.
            for (int i = 0; i < towers.Count; i++)
            {
                if (!c.Chance(b.skyBridgeChance)) continue;
                int j = Nearest(towers, i);
                if (j < 0 || j < i) continue;
                var a = towers[i];
                var o = towers[j];
                float y = Mathf.Min(a.top, o.top) - c.Range(4f, 18f);
                if (y < c.maxY + 6f) continue;
                Vector3 pa = new(a.pos.x, y, a.pos.z), pb = new(o.pos.x, y, o.pos.z);
                Vector3 mid = (pa + pb) * 0.5f;
                float len = Vector3.Distance(pa, pb);
                float bw = c.Range(3f, 6f), bh = c.Range(1.5f, 3.5f);
                if (y + bh > AllowedTop(c, new Vector2(mid.x, mid.z), bw)) continue;
                var t = Group(parent, $"SkyBridge_{i:00}_{j:00}", mid, Mathf.Atan2(pb.x - pa.x, pb.z - pa.z) * Mathf.Rad2Deg);
                Block(c, t, new Vector3(0f, bh * 0.5f, 0f), new Vector3(bw, bh, len), c.b.concrete);
                // Dark slit window band along the bridge.
                Block(c, t, new Vector3(0f, bh * 0.55f, 0f), new Vector3(bw + 0.06f, bh * 0.18f, len * 0.92f), c.b.concreteDark);
            }
            return built;
        }

        static void BuildMegastructure(Ctx c, Transform t, float w, float d, float h, float radius)
        {
            var m = c.b;
            // Main shaft.
            Block(c, t, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), Pick(c, m.concrete, m.concreteDark, m.concrete));

            // Horizontal slit bands (deep-set window strips) on the upper part.
            int bands = c.Int(3, 12);
            float bandStart = h * c.Range(0.45f, 0.7f);
            for (int i = 0; i < bands; i++)
            {
                float y = bandStart + (h - bandStart) * (i + 0.5f) / bands;
                if (c.Chance(0.3f)) continue;
                Block(c, t, new Vector3(0f, y, 0f), new Vector3(w + 0.3f, c.Range(0.4f, 1.2f), d + 0.3f), m.concreteDark);
            }

            // Cantilevered crown: a wider block hanging over the shaft.
            if (c.Chance(0.6f))
            {
                float cw = w * c.Range(1.2f, 1.8f), cd = d * c.Range(1.0f, 1.6f), ch = Mathf.Min(h * 0.2f, c.Range(6f, 18f));
                Vector3 off = new(c.Range(-w, w) * 0.25f, h - ch * 0.5f + c.Range(0f, 4f), c.Range(-d, d) * 0.25f);
                Block(c, t, off, new Vector3(cw, ch, cd), m.concrete);
                Block(c, t, off + Vector3.down * (ch * 0.5f + 0.4f), new Vector3(cw * 0.96f, 0.8f, cd * 0.96f), m.concreteDark);
            }
            else
            {
                // Stepped top.
                float sw = w, sd = d, y = h;
                int steps = c.Int(1, 4);
                for (int i = 0; i < steps; i++)
                {
                    sw *= c.Range(0.55f, 0.8f);
                    sd *= c.Range(0.55f, 0.8f);
                    float sh = c.Range(3f, 9f);
                    Block(c, t, new Vector3(0f, y + sh * 0.5f, 0f), new Vector3(sw, sh, sd), m.concreteLight);
                    y += sh;
                }
            }

            // Vertical fins on one or two faces.
            if (c.Chance(0.55f))
            {
                int fins = c.Int(4, 11);
                float finH = h * c.Range(0.3f, 0.7f), finD = c.Range(1f, 2.5f);
                bool alongX = c.Chance(0.5f);
                float face = (alongX ? d : w) * 0.5f + finD * 0.5f;
                float span = alongX ? w : d;
                for (int i = 0; i < fins; i++)
                {
                    float s = -span * 0.5f + span * (i + 0.5f) / fins;
                    Vector3 pos = alongX ? new Vector3(s, h - finH * 0.5f - c.Range(0f, 6f), -face)
                                         : new Vector3(-face, h - finH * 0.5f - c.Range(0f, 6f), s);
                    Vector3 size = alongX ? new Vector3(0.5f, finH, finD) : new Vector3(finD, finH, 0.5f);
                    Block(c, t, pos, size, m.concrete);
                }
            }

            // Side annex towers.
            int annexes = c.Int(0, 3);
            for (int i = 0; i < annexes; i++)
            {
                float aw = w * c.Range(0.3f, 0.55f), ad = d * c.Range(0.3f, 0.55f), ah = h * c.Range(0.4f, 0.85f);
                Vector3 pos = new((c.Chance(0.5f) ? 1 : -1) * (w * 0.5f + aw * 0.5f - 0.3f), ah * 0.5f,
                                  c.Range(-d, d) * 0.3f);
                Block(c, t, pos, new Vector3(aw, ah, ad), m.concreteLight);
            }
        }

        // ------------------------------------------------------------------ decoration

        static int BuildDecoration(Ctx c, Transform parent)
        {
            var b = c.b;
            int built = 0;
            Rect zone = Rect.MinMaxRect(c.area.xMin - b.decorationRange, c.area.yMin - b.decorationRange,
                                        c.area.xMax + b.decorationRange, c.area.yMax + b.decorationRange);

            for (int attempt = 0; attempt < b.decorationAttempts; attempt++)
            {
                Vector2 p = new(c.Range(zone.xMin, zone.xMax), c.Range(zone.yMin, zone.yMax));
                float? ground = GroundAt(c, p);
                float baseY = ground ?? c.minY - c.Range(10f, 30f);   // over the void: rise from the dark below

                int kind = c.Int(0, 7);
                float w = c.Range(1.2f, kind == 0 ? 7f : 4.5f), d = c.Range(1.2f, kind == 0 ? 7f : 4.5f);
                if (kind == 5) { w = c.Range(4f, 9f); d = c.Range(0.8f, 1.6f); }          // fin row footprint
                float radius = Mathf.Sqrt(w * w + d * d) * 0.5f;

                float cap = AllowedTop(c, p, radius) - 0.15f;
                float maxH = Mathf.Min(b.maxDecorationHeight + (ground.HasValue ? 0f : c.minY - baseY), cap - baseY);
                if (maxH < 0.5f) continue;
                float h = Mathf.Lerp(0.5f, maxH, Mathf.Pow((float)c.rng.NextDouble(), 1.6f));
                if (!ground.HasValue) h = Mathf.Max(h, Mathf.Min(maxH, c.minY - baseY + 0.5f)); // must at least reach up out of the void

                if (HitsWalkable(c, p, radius, baseY, baseY + h)) continue;
                var bd = new Bounds(new Vector3(p.x, baseY + h * 0.5f, p.y), new Vector3(radius * 2f, h, radius * 2f));
                if (HitsObstacle(c, bd)) continue;

                float yaw = Mathf.Round(c.Range(0f, 4f)) * 90f;
                var t = Group(parent, $"Deco_{built:000}", new Vector3(p.x, baseY, p.y), yaw);
                switch (kind)
                {
                    case 0: DecoBlock(c, t, w, d, h); break;
                    case 1: DecoSteps(c, t, w, d, h); break;
                    case 2: DecoColumns(c, t, w, d, h); break;
                    case 3: if (h >= 2.5f) DecoSlabOnPillars(c, t, w, d, h); else DecoBlock(c, t, w, d, h); break;
                    case 4: DecoCylinder(c, t, Mathf.Min(w, d), h); break;
                    case 5: DecoFins(c, t, w, d, h); break;
                    default: DecoCoffered(c, t, w, d, h); break;
                }
                c.obstacles.Add(bd);
                built++;
            }
            return built;
        }

        static void DecoBlock(Ctx c, Transform t, float w, float d, float h)
        {
            Block(c, t, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), Pick(c, c.b.concrete, c.b.concreteDark, c.b.concreteLight));
            if (h > 2f && c.Chance(0.5f)) // chamfer-like cap
                Block(c, t, new Vector3(0f, h - 0.15f, 0f), new Vector3(w + 0.25f, 0.3f, d + 0.25f), c.b.concreteLight);
        }

        static void DecoSteps(Ctx c, Transform t, float w, float d, float h)
        {
            int tiers = c.Int(2, 5);
            float y = 0f, tw = w, td = d;
            for (int i = 0; i < tiers; i++)
            {
                float th = h / tiers;
                Block(c, t, new Vector3(0f, y + th * 0.5f, 0f), new Vector3(tw, th, td), i % 2 == 0 ? c.b.concrete : c.b.concreteLight);
                y += th;
                tw *= c.Range(0.6f, 0.85f);
                td *= c.Range(0.6f, 0.85f);
            }
        }

        static void DecoColumns(Ctx c, Transform t, float w, float d, float h)
        {
            float plinth = Mathf.Min(0.5f, h * 0.2f);
            Block(c, t, new Vector3(0f, plinth * 0.5f, 0f), new Vector3(w, plinth, d), c.b.concreteDark);
            int nx = Mathf.Max(1, Mathf.RoundToInt(w / 1.4f)), nz = Mathf.Max(1, Mathf.RoundToInt(d / 1.4f));
            float s = c.Range(0.35f, 0.6f);
            for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                if (nx * nz > 2 && c.Chance(0.25f)) continue;
                float ch = h * c.Range(0.55f, 1f);
                float x = -w * 0.5f + w * (i + 0.5f) / nx, z = -d * 0.5f + d * (j + 0.5f) / nz;
                Block(c, t, new Vector3(x, plinth + (ch - plinth) * 0.5f, z), new Vector3(s, ch - plinth, s), c.b.concrete);
            }
        }

        static void DecoSlabOnPillars(Ctx c, Transform t, float w, float d, float h)
        {
            float slab = Mathf.Clamp(h * 0.15f, 0.35f, 1.2f);
            float sw = w * c.Range(1.1f, 1.5f), sd = d * c.Range(1.0f, 1.3f);
            Block(c, t, new Vector3(0f, h - slab * 0.5f, 0f), new Vector3(sw, slab, sd), c.b.concreteLight);
            float p = c.Range(0.4f, 0.7f);
            int pillars = c.Chance(0.5f) ? 2 : 4;
            for (int i = 0; i < pillars; i++)
            {
                float x = (i % 2 == 0 ? -1 : 1) * (w * 0.5f - p * 0.5f);
                float z = pillars == 2 ? 0f : (i < 2 ? -1 : 1) * (d * 0.5f - p * 0.5f);
                Block(c, t, new Vector3(x, (h - slab) * 0.5f, z), new Vector3(p, h - slab, pillars == 2 ? d * 0.6f : p), c.b.concrete);
            }
        }

        static void DecoCylinder(Ctx c, Transform t, float diameter, float h)
        {
            var go = Prim(c, PrimitiveType.Cylinder, t, new Vector3(0f, h * 0.5f, 0f), new Vector3(diameter, h * 0.5f, diameter), c.b.concrete);
            go.name = "Silo";
            if (h > 2f)
            {
                var ring = Prim(c, PrimitiveType.Cylinder, t, new Vector3(0f, h * c.Range(0.6f, 0.9f), 0f),
                    new Vector3(diameter * 1.08f, 0.15f, diameter * 1.08f), c.b.concreteDark);
                ring.name = "Band";
            }
        }

        static void DecoFins(Ctx c, Transform t, float w, float d, float h)
        {
            int fins = Mathf.Max(3, Mathf.RoundToInt(w / 0.9f));
            for (int i = 0; i < fins; i++)
            {
                float x = -w * 0.5f + w * (i + 0.5f) / fins;
                float fh = h * (c.Chance(0.3f) ? c.Range(0.6f, 1f) : 1f);
                Block(c, t, new Vector3(x, fh * 0.5f, 0f), new Vector3(0.22f, fh, d), c.b.concrete);
            }
            Block(c, t, new Vector3(0f, 0.15f, 0f), new Vector3(w, 0.3f, d * 1.1f), c.b.concreteDark);
        }

        static void DecoCoffered(Ctx c, Transform t, float w, float d, float h)
        {
            // Solid mass with a grid of recessed dark "windows" on its faces.
            Block(c, t, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), c.b.concrete);
            if (h < 1.5f) return;
            int rows = Mathf.Max(1, Mathf.FloorToInt(h / 1.4f)), cols = Mathf.Max(1, Mathf.FloorToInt(w / 1.3f));
            for (int r = 0; r < rows; r++)
            for (int k = 0; k < cols; k++)
            {
                float x = -w * 0.5f + w * (k + 0.5f) / cols, y = h * (r + 0.5f) / rows;
                Block(c, t, new Vector3(x, y, 0f), new Vector3(w / cols * 0.45f, h / rows * 0.4f, d + 0.06f), c.b.concreteDark);
            }
        }

        // ------------------------------------------------------------------ helpers

        static Transform Group(Transform parent, string name, Vector3 pos, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            return t;
        }

        static GameObject Block(Ctx c, Transform parent, Vector3 localCenter, Vector3 size, Material mat) =>
            Prim(c, PrimitiveType.Cube, parent, localCenter, size, mat);

        static GameObject Prim(Ctx c, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>()); // decoration only; never walkable
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            if (c.b.concreteCracked && mat != c.b.concreteDark && c.Chance(c.b.crackedChance)) mat = c.b.concreteCracked;
            r.sharedMaterial = mat;
            c.placed++;
            return go;
        }

        static Material Pick(Ctx c, Material a, Material b, Material d)
        {
            double v = c.rng.NextDouble();
            return v < 0.55 ? a : v < 0.8 ? b : d;
        }

        static Vector2 Rotate(Vector2 v, float radians)
        {
            float cs = Mathf.Cos(radians), sn = Mathf.Sin(radians);
            return new Vector2(v.x * cs - v.y * sn, v.x * sn + v.y * cs);
        }

        static int Nearest(List<(Vector3 pos, float w, float d, float top)> towers, int i)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int j = 0; j < towers.Count; j++)
            {
                if (j == i) continue;
                float dd = (towers[j].pos - towers[i].pos).sqrMagnitude;
                if (dd < bestD) { bestD = dd; best = j; }
            }
            return bestD < 80f * 80f ? best : -1;
        }

        static void EnsureMaterials(BrutalistArchitecture b)
        {
            Undo.RecordObject(b, "Brutalist materials");
            // Prefer the textured (triplanar PBR) concretes when they exist.
            static bool Plain(Material m) => !m || m.shader == null || m.shader.name != "Gaslighting/TriplanarPBR";
            if (AssetDatabase.IsValidFolder("Assets/Gaslighting/Textures"))
            {
                var pbr = PbrTextureSetup.EnsureMaterials();
                if (pbr != null)
                {
                    if (Plain(b.concrete)) b.concrete = pbr.wallA;
                    if (Plain(b.concreteLight)) b.concreteLight = pbr.wallB;
                    if (Plain(b.concreteDark)) b.concreteDark = pbr.wallDark;
                    if (!b.concreteCracked) b.concreteCracked = pbr.cracked;
                }
            }
            if (!b.concrete) b.concrete = Concrete("Concrete", 0.34f);
            if (!b.concreteDark) b.concreteDark = Concrete("ConcreteDark", 0.12f);
            if (!b.concreteLight) b.concreteLight = Concrete("ConcreteLight", 0.48f);
        }

        static Material Concrete(string name, float grey)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color(grey, grey * 0.98f, grey * 0.95f));
            mat.SetFloat("_Smoothness", 0.06f);
            mat.SetFloat("_Metallic", 0f);
            mat.enableInstancing = true;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }
}
