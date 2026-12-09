using System.Collections;
using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Plays a hand-drawn animation (frames packed in one texture, left to right, top to bottom) once, standing
    /// in the world facing the camera, when a <see cref="LampCutscene"/> starts. Used for the kid chasing a
    /// butterfly over the garden in the garden_light cutscene.
    ///
    /// This object sits on the ground. The <see cref="pivot"/> point of the frame (where the drawing's wipe
    /// line meets the ground) is placed on it, so a lamppost in front of it hides the edge where the kid
    /// disappears. Built by Tools > Gaslighting > Add Kid Animation To garden_light (open scene).
    /// </summary>
    public class CutsceneFlipbook : MonoBehaviour
    {
        public LampCutscene cutscene;

        [Header("Frames")]
        public Texture2D atlas;
        [Min(1)] public int columns = 8;
        [Min(1)] public int rows = 5;
        [Min(1)] public int frameCount = 37;
        public float framesPerSecond = 12.5f;

        [Header("Placement")]
        [Tooltip("Frame width / height in metres.")]
        public Vector2 frameSize = new(5.505f, 2.895f);
        [Tooltip("Point of the frame placed on this object (0..1 from the left, 0..1 from the bottom).")]
        public Vector2 pivot = new(0.157f, 0.032f);
        [Tooltip("Pushes the drawing slightly toward the camera so it isn't cut by the ground (m).")]
        public float liftTowardCamera = 0.05f;

        [Header("Timing")]
        [Tooltip("Seconds after the cutscene starts (lets the camera arrive first).")]
        public float startDelay = 1.0f;
        public float fadeIn = 0.3f;
        public float fadeOut = 0.3f;

        [Header("Look")]
        [Tooltip("Brightness of the drawing (it is not lit by the scene).")]
        public Color tint = new(0.92f, 0.92f, 0.92f, 1f);
        public Material material;

        Transform _quad;
        MeshRenderer _renderer;
        MaterialPropertyBlock _mpb;
        static readonly int ID_BaseMapST = Shader.PropertyToID("_BaseMap_ST");
        static readonly int ID_BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int ID_BaseMap = Shader.PropertyToID("_BaseMap");

        void OnEnable()
        {
            if (!cutscene) cutscene = GetComponentInParent<LampCutscene>();
            if (cutscene) cutscene.Started += OnStarted;
        }

        void OnDisable()
        {
            if (cutscene) cutscene.Started -= OnStarted;
            if (_quad) _quad.gameObject.SetActive(false);
        }

        void OnStarted(LampCutscene cs) => StartCoroutine(Play());

        IEnumerator Play()
        {
            if (!atlas) yield break;
            yield return new WaitForSeconds(startDelay);
            Build();
            _quad.gameObject.SetActive(true);

            float length = frameCount / Mathf.Max(0.1f, framesPerSecond);
            for (float t = 0f; t < length; t += Time.deltaTime)
            {
                int frame = Mathf.Min(frameCount - 1, (int)(t * framesPerSecond));
                float a = Mathf.Min(Mathf.Clamp01(t / Mathf.Max(0.01f, fadeIn)), Mathf.Clamp01((length - t) / Mathf.Max(0.01f, fadeOut)));
                Show(frame, a * a * (3f - 2f * a));
                yield return null;
            }
            _quad.gameObject.SetActive(false);
        }

        void Build()
        {
            if (_quad) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Flipbook (runtime)";
            Destroy(go.GetComponent<Collider>());
            _quad = go.transform;
            _quad.SetParent(transform, false);
            _renderer = go.GetComponent<MeshRenderer>();
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            if (material) _renderer.sharedMaterial = material;
            _mpb = new MaterialPropertyBlock();
            Place();
        }

        void Place()
        {
            if (!_quad) return;
            // Face the camera like the game's other sprites; the quad is offset so the pivot sits on this object.
            var cam = Camera.main;
            Quaternion rot = cam ? cam.transform.rotation : Quaternion.identity;
            Vector3 toCam = cam ? -cam.transform.forward : Vector3.back;
            _quad.SetPositionAndRotation(
                transform.position + rot * new Vector3((0.5f - pivot.x) * frameSize.x, (0.5f - pivot.y) * frameSize.y, 0f) + toCam * liftTowardCamera,
                rot);
            _quad.localScale = new Vector3(frameSize.x, frameSize.y, 1f);
        }

        void LateUpdate()
        {
            if (_quad && _quad.gameObject.activeSelf) Place();
        }

        void Show(int frame, float alpha)
        {
            int col = frame % columns, row = frame / columns;
            float sx = 1f / columns, sy = 1f / rows;
            _renderer.GetPropertyBlock(_mpb);
            _mpb.SetTexture(ID_BaseMap, atlas);
            _mpb.SetVector(ID_BaseMapST, new Vector4(sx, sy, col * sx, 1f - (row + 1) * sy));
            var c = tint; c.a *= alpha;
            _mpb.SetColor(ID_BaseColor, c);
            _renderer.SetPropertyBlock(_mpb);
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            var cam = Camera.main;
            Quaternion rot = cam ? cam.transform.rotation : Quaternion.identity;
            Vector3 c = transform.position + rot * new Vector3((0.5f - pivot.x) * frameSize.x, (0.5f - pivot.y) * frameSize.y, 0f);
            Gizmos.color = new Color(1f, 0.6f, 0.3f, 0.8f);
            Gizmos.matrix = Matrix4x4.TRS(c, rot, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(frameSize.x, frameSize.y, 0.01f));
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.DrawLine(transform.position, transform.position + rot * Vector3.up * frameSize.y);
        }
#endif
    }
}
