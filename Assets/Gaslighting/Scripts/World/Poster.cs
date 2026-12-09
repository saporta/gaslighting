using System.Collections.Generic;
using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// A propaganda poster pasted on a wall. The prefab's pivot is the centre of the poster on the wall surface,
    /// with +Z pointing out of the wall. The "Paper" child is the printed quad.
    ///
    /// When the player comes close to a poster with <see cref="saturatesScreen"/> on, colour seeps back into the
    /// black and white picture (like in the cutscenes) and drains out again as they walk away.
    /// Place them by hand, or with Tools > Gaslighting > Scatter Posters In City (open scene).
    /// </summary>
    [ExecuteAlways]
    public class Poster : MonoBehaviour
    {
        [Tooltip("Poster width in metres (height follows the artwork's proportions).")]
        public float width = 0.95f;
        [Tooltip("Height / width of the artwork.")]
        public float aspect = 3120f / 2160f;
        public Transform paper;

        [Header("Colour when the player is near")]
        public bool saturatesScreen = true;
        [Tooltip("Colour added at full strength (0 = none, 1 = full colour). Cutscenes use 0.35.")]
        [Range(0f, 1f)] public float saturation = 0.3f;
        [Tooltip("Full colour within this distance (m)...")]
        public float innerRadius = 1.8f;
        [Tooltip("...fading to none at this distance (m).")]
        public float outerRadius = 4.5f;
        [Tooltip("Only counts while the player is within this height of the poster's floor (m). Huge posters: set it high.")]
        public float verticalRange = 2.5f;
        [Tooltip("Optional: only brings colour while this floodlight is on (scaled by how bright it is).")]
        public PosterFloodlight litBy;

        static readonly List<Poster> s_All = new();

        public float Height => width * aspect;

        void OnEnable()
        {
            ApplySize();
            if (!Application.isPlaying) return;
            s_All.Add(this);
            PosterSaturation.Ensure();
        }

        void OnDisable() => s_All.Remove(this);

        void OnValidate() => ApplySize();

        public void ApplySize()
        {
            if (!paper) paper = transform.Find("Paper");
            if (paper) paper.localScale = new Vector3(width, Height, 1f);
        }

        /// <summary>0..1: how close the player is (1 = within the inner radius).</summary>
        public float Influence(Vector3 player)
        {
            if (litBy && litBy.Level <= 0f) return 0f;
            Vector3 p = transform.position;
            // Street posters hang ~1.6 m up the wall; compare against the player's floor height.
            float dy = Mathf.Abs(player.y - (p.y - 1.6f));
            if (dy > verticalRange) return 0f;
            Vector3 d = player - p; d.y = 0f;
            float k = Mathf.InverseLerp(outerRadius, innerRadius, d.magnitude);
            k = k * k * (3f - 2f * k);
            return litBy ? k * litBy.Level : k;
        }

        internal static IReadOnlyList<Poster> All => s_All;

        void OnDrawGizmosSelected()
        {
            if (!saturatesScreen) return;
            Gizmos.color = new Color(1f, 0.25f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, innerRadius);
            Gizmos.color = new Color(1f, 0.25f, 0.2f, 0.25f);
            Gizmos.DrawWireSphere(transform.position, outerRadius);
        }
    }
}
