using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gaslighting
{
    /// <summary>
    /// Ground fog that covers the play area. Builds a stack of horizontal fog layers at runtime and keeps a
    /// top-down "clear mask" render texture: every FogRevealer (character lantern, street lamps...) clears the fog
    /// around it, and when the light leaves (or turns off) the fog slowly rolls back in.
    /// </summary>
    [DisallowMultipleComponent]
    public class FogOfDarkness : MonoBehaviour
    {
        const int MaxRevealers = 32;
        static readonly List<FogRevealer> s_Revealers = new();

        public static void Register(FogRevealer r)
        {
            if (!s_Revealers.Contains(r)) s_Revealers.Add(r);
        }

        public static void Unregister(FogRevealer r) => s_Revealers.Remove(r);

        [Header("Area (XZ, centered on this transform)")]
        public Vector2 areaSize = new(80f, 60f);
        [Tooltip("Mask texels along the longest side of the area.")]
        [Range(64, 1024)] public int maskResolution = 256;

        [Header("Fog Look")]
        public Material fogMaterial;
        [Tooltip("Fog slices. Spread them from Bottom Height to above your highest walkable level.")]
        [Range(1, 32)] public int layerCount = 8;
        public float bottomHeight = 0.05f;
        [Tooltip("Highest fog slice. Set it to (highest level's height + Fog Thickness).")]
        public float topHeight = 3.2f;
        [Tooltip("Fog sits in a band this thick above whatever surface is behind it, on every height level.")]
        [Min(0.1f)] public float fogThickness = 3.2f;
        [Tooltip("How opaque the fog is where nothing lights it. 1 = black-out, lower = dark but you can make out shapes.")]
        [Range(0f, 1f)] public float density = 0.8f;
        [Tooltip("Lower layers are thicker than upper ones (ground hugging fog).")]
        [Range(0f, 1f)] public float groundBias = 0.4f;

        [Header("Clearing")]
        [Tooltip("How fast fog clears when a light arrives (mask units per second).")]
        public float clearSpeed = 8f;
        [Tooltip("How fast fog rolls back in once the light has gone (mask units per second).")]
        public float regrowSpeed = 0.35f;

        [Header("Internals")]
        public Shader maskUpdateShader;

        static readonly int ID_Mask = Shader.PropertyToID("_GaslightFogMask");
        static readonly int ID_Area = Shader.PropertyToID("_GaslightFogArea");
        static readonly int ID_GroundY = Shader.PropertyToID("_GaslightFogGroundY");
        static readonly int ID_Thickness = Shader.PropertyToID("_GaslightFogThickness");
        static readonly int ID_GroundBias = Shader.PropertyToID("_GaslightFogGroundBias");
        static readonly int ID_MaskArea = Shader.PropertyToID("_Area");
        static readonly int ID_Revealers = Shader.PropertyToID("_Revealers");
        static readonly int ID_RevealerCount = Shader.PropertyToID("_RevealerCount");
        static readonly int ID_ClearStep = Shader.PropertyToID("_ClearStep");
        static readonly int ID_RegrowStep = Shader.PropertyToID("_RegrowStep");
        static readonly int ID_RevealerEdge = Shader.PropertyToID("_RevealerEdge");
        static readonly int ID_LayerT = Shader.PropertyToID("_LayerT");
        static readonly int ID_LayerAlpha = Shader.PropertyToID("_LayerAlpha");

        RenderTexture _read, _write;
        Material _maskMat;
        Mesh _layerMesh;
        GameObject _layerRoot;
        MeshRenderer[] _layers;
        MaterialPropertyBlock _mpb;
        readonly Vector4[] _revealerData = new Vector4[MaxRevealers];
        readonly float[] _revealerEdge = new float[MaxRevealers];

        void OnEnable()
        {
            if (!maskUpdateShader) maskUpdateShader = Shader.Find("Hidden/Gaslighting/FogMaskUpdate");
            if (!maskUpdateShader || !fogMaterial)
            {
                Debug.LogWarning("FogOfDarkness: missing mask shader or fog material.", this);
                enabled = false;
                return;
            }

            _maskMat = new Material(maskUpdateShader) { hideFlags = HideFlags.HideAndDontSave };
            _mpb = new MaterialPropertyBlock();
            CreateMasks();
            BuildLayers();
            RequestDepthTexture();
        }

        /// <summary>The fog reads the depth buffer to find the surface behind it; make sure the camera provides it.</summary>
        static void RequestDepthTexture()
        {
            var cam = Camera.main;
            if (!cam) return;
            var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (data) data.requiresDepthOption = UnityEngine.Rendering.Universal.CameraOverrideOption.On;
        }

        void OnDisable()
        {
            ReleaseMask(ref _read);
            ReleaseMask(ref _write);
            if (_maskMat) Destroy(_maskMat);
            if (_layerMesh) Destroy(_layerMesh);
            if (_layerRoot) Destroy(_layerRoot);
            Shader.SetGlobalTexture(ID_Mask, Texture2D.whiteTexture);
        }

        void CreateMasks()
        {
            float longest = Mathf.Max(areaSize.x, areaSize.y);
            int w = Mathf.Max(8, Mathf.RoundToInt(maskResolution * areaSize.x / longest));
            int h = Mathf.Max(8, Mathf.RoundToInt(maskResolution * areaSize.y / longest));
            var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)
                ? RenderTextureFormat.R8
                : RenderTextureFormat.ARGB32;

            _read = NewMask(w, h, format);
            _write = NewMask(w, h, format);
        }

        static RenderTexture NewMask(int w, int h, RenderTextureFormat format)
        {
            var rt = new RenderTexture(w, h, 0, format, RenderTextureReadWrite.Linear)
            {
                name = "FogClearMask",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            rt.Create();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(false, true, Color.clear); // start fully fogged
            RenderTexture.active = prev;
            return rt;
        }

        static void ReleaseMask(ref RenderTexture rt)
        {
            if (!rt) return;
            rt.Release();
            Destroy(rt);
            rt = null;
        }

        void BuildLayers()
        {
            _layerMesh = CreatePlaneMesh(areaSize);
            _layerRoot = new GameObject("FogLayers (runtime)") { hideFlags = HideFlags.DontSave };
            _layerRoot.transform.SetParent(transform, false);

            _layers = new MeshRenderer[layerCount];
            for (int i = 0; i < layerCount; i++)
            {
                float t = layerCount == 1 ? 0f : i / (float)(layerCount - 1);
                var go = new GameObject($"FogLayer_{i}");
                go.transform.SetParent(_layerRoot.transform, false);
                go.transform.localPosition = new Vector3(0f, Mathf.Lerp(bottomHeight, topHeight, t), 0f);
                go.AddComponent<MeshFilter>().sharedMesh = _layerMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = fogMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _layers[i] = mr;
            }
        }

        static Mesh CreatePlaneMesh(Vector2 size)
        {
            float hx = size.x * 0.5f, hz = size.y * 0.5f;
            var mesh = new Mesh { name = "FogLayerPlane", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[]
            {
                new Vector3(-hx, 0, -hz), new Vector3(-hx, 0, hz),
                new Vector3(hx, 0, hz), new Vector3(hx, 0, -hz)
            };
            mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void Update()
        {
            Vector3 c = transform.position;
            var area = new Vector4(
                c.x - areaSize.x * 0.5f,
                c.z - areaSize.y * 0.5f,
                1f / Mathf.Max(0.01f, areaSize.x),
                1f / Mathf.Max(0.01f, areaSize.y));

            int count = 0;
            for (int i = 0; i < s_Revealers.Count && count < MaxRevealers; i++)
            {
                var r = s_Revealers[i];
                if (!r || !r.isActiveAndEnabled || r.radius <= 0f || r.strength <= 0.001f) continue;
                Vector3 p = r.transform.position;
                _revealerEdge[count] = r.edgeSoftness;
                _revealerData[count++] = new Vector4(p.x, p.z, r.radius, r.strength);
            }

            float dt = Time.deltaTime;
            _maskMat.SetVector(ID_MaskArea, area);
            _maskMat.SetVectorArray(ID_Revealers, _revealerData);
            _maskMat.SetFloat(ID_RevealerCount, count);
            _maskMat.SetFloat(ID_ClearStep, clearSpeed * dt);
            _maskMat.SetFloat(ID_RegrowStep, regrowSpeed * dt);
            _maskMat.SetFloatArray(ID_RevealerEdge, _revealerEdge);

            Graphics.Blit(_read, _write, _maskMat);
            (_read, _write) = (_write, _read);

            Shader.SetGlobalTexture(ID_Mask, _read);
            Shader.SetGlobalVector(ID_Area, area);
            Shader.SetGlobalFloat(ID_GroundY, c.y);
            Shader.SetGlobalFloat(ID_Thickness, fogThickness);
            Shader.SetGlobalFloat(ID_GroundBias, groundBias);

            UpdateLayerOpacity();
        }

        void UpdateLayerOpacity()
        {
            // The shader only draws the slices inside the fog band above each surface, so split the opacity
            // between the slices that fit in one band. (Height bias is applied in the shader.)
            int n = _layers.Length;
            float spacing = n > 1 ? Mathf.Max(0.01f, (topHeight - bottomHeight) / (n - 1)) : fogThickness;
            float slicesInBand = Mathf.Clamp(fogThickness / spacing, 1f, n);
            float perLayer = 1f - Mathf.Pow(1f - Mathf.Clamp(density, 0f, 0.999f), 1f / slicesInBand);
            for (int i = 0; i < n; i++)
            {
                float t = n == 1 ? 0f : i / (float)(n - 1);
                _mpb.SetFloat(ID_LayerT, t);
                _mpb.SetFloat(ID_LayerAlpha, perLayer);
                _layers[i].SetPropertyBlock(_mpb);
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.5f, 0.6f, 0.8f, 0.6f);
            Vector3 c = transform.position + Vector3.up * (bottomHeight + topHeight) * 0.5f;
            Gizmos.DrawWireCube(c, new Vector3(areaSize.x, topHeight - bottomHeight, areaSize.y));
        }
    }
}
