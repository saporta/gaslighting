using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Settings for the procedural brutalist city around the playable area. Press "Generate" in the Inspector
    /// (or Tools > Gaslighting > Generate Brutalist Architecture). Everything it builds goes under the
    /// "Generated" child and is replaced on every generate; change the seed for a different layout.
    ///
    /// - Background: huge, unreachable megastructures (towers rising out of the void, cantilevered blocks, fins,
    ///   sky bridges) on the far side and the flanks of the play area.
    /// - Decoration: concrete masses, steps, columns, slabs on pillars and fins on everything that isn't walkable.
    ///
    /// Walkable surfaces are kept clear, and anything between the camera and a walkway is kept low enough that
    /// the play area stays visible.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class BrutalistArchitecture : MonoBehaviour
    {
        public int seed = 1977;

        [Header("Background megastructures")]
        [Min(0)] public int backgroundCount = 40;
        [Tooltip("Distance range (m) from the edge of the play area.")]
        public Vector2 backgroundDistance = new(22f, 150f);
        public Vector2 backgroundWidth = new(10f, 38f);
        [Tooltip("Height range (m) above the lowest floor.")]
        public Vector2 backgroundHeight = new(20f, 120f);
        [Tooltip("How deep below the lowest floor the towers start (they rise out of the dark).")]
        public float backgroundBaseDepth = 60f;
        [Range(0f, 1f)] public float skyBridgeChance = 0.35f;

        [Header("Decoration around the paths")]
        [Min(0)] public int decorationAttempts = 700;
        [Tooltip("How far beyond the walkable areas decoration is placed (m).")]
        public float decorationRange = 14f;
        [Tooltip("Gap kept between decoration and walkable areas (m).")]
        public float clearance = 0.9f;
        public float maxDecorationHeight = 16f;
        [Tooltip("Keep things between the camera and the walkways low so the play area stays visible.")]
        public bool keepPathsVisible = true;
        [Tooltip("How much of the character (m above the walkway) must stay visible.")]
        public float visibleHeight = 0.5f;

        [Header("Distance haze (makes the far architecture read as silhouettes)")]
        public bool distanceHaze = true;
        public Color hazeColor = new(0.11f, 0.115f, 0.13f);
        [Tooltip("Distance from the camera where the haze starts / is total (m). The isometric camera sits ~30 m away.")]
        public float hazeStart = 40f;
        public float hazeEnd = 260f;
        [Tooltip("Also paint the camera background with the haze colour so the skyline fades into it.")]
        public bool matchCameraBackground = true;

        [Header("Materials (created automatically if empty)")]
        public Material concrete;
        public Material concreteDark;
        public Material concreteLight;
        [Tooltip("Used on a few random pieces only.")]
        public Material concreteCracked;
        [Range(0f, 0.3f)] public float crackedChance = 0.05f;

        /// <summary>Root of everything generated. Rebuilt on every generate.</summary>
        public Transform Generated => transform.Find("Generated");

        void OnEnable() => ApplyHaze();
        void OnValidate() => ApplyHaze();

        void Start()
        {
            // Camera.main may not exist yet in OnEnable.
            ApplyHaze();
        }

        public void ApplyHaze()
        {
            if (!distanceHaze) return;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = hazeColor;
            RenderSettings.fogStartDistance = hazeStart;
            RenderSettings.fogEndDistance = Mathf.Max(hazeStart + 1f, hazeEnd);

            if (matchCameraBackground)
            {
                var cam = Camera.main;
                if (cam)
                {
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = hazeColor;
                }
            }
        }
    }
}
