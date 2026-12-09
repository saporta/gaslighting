using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Crowd of people fleeing down the street during a <see cref="LampCutscene"/> (the final_light scene).
    /// Runners appear (fade in) at <see cref="startPoint"/>, run along the street and fade out at
    /// <see cref="endPoint"/>, spawned over the first part of the cutscene. Billboard sprites with the
    /// Runner_Run_DownRight flipbook; they're brighter inside the searchlight beam.
    /// Set up with Tools > Gaslighting > Add Fleeing Runners To final_light (open scene).
    /// </summary>
    public class CutsceneRunners : MonoBehaviour
    {
        public LampCutscene cutscene;

        [Header("Path (runners go from start to end)")]
        public Transform startPoint;
        public Transform endPoint;
        [Tooltip("Runners spread across the street this far either side of the path (m).")]
        public float streetHalfWidth = 2.5f;
        [Tooltip("Only show runners inside the searchlight's spot: they fade in as they enter the light and fade " +
                 "out as they leave it. Off = fade in/out at the ends of the path.")]
        public bool onlyInLight = true;
        [Tooltip("Where the fade happens, as a multiple of the light spot's radius: fully visible inside x, gone beyond y.")]
        public Vector2 lightFade = new(0.45f, 1.05f);
        [Tooltip("Fraction of the path used to fade in at the start and out at the end (when Only In Light is off).")]
        [Range(0f, 0.45f)] public float fadeFraction = 0.2f;

        [Header("Crowd")]
        [Min(1)] public int count = 12;
        [Tooltip("Runners keep coming for this fraction of the cutscene (the tank comes after).")]
        [Range(0.05f, 1f)] public float spawnFraction = 0.5f;
        [Tooltip("Delay after the cutscene starts before the first runner (s).")]
        public float firstDelay = 0.6f;
        public Vector2 speedRange = new(4.2f, 6.2f);
        [Tooltip("Size variation (1 = sprite's own size, about 1.75 m).")]
        public Vector2 scaleRange = new(0.88f, 1.08f);
        [Tooltip("Some runners come in small groups.")]
        [Range(0f, 1f)] public float groupChance = 0.35f;

        [Header("Look")]
        public Sprite[] runFrames;
        [Tooltip("The sheet is timed at 12 fps at about 5 m/s; the rate follows each runner's speed.")]
        public float framesPerSecond = 12f;
        public float referenceSpeed = 5f;
        public Material material;
        [Tooltip("Brightness outside the light / inside the searchlight spot.")]
        public float darkBrightness = 0.35f;
        public float litBrightness = 1f;
        [Tooltip("Searchlight that lights them (defaults to the cutscene's lamp).")]
        public StreetLamp litBy;

        [Header("Tank (rolls in after the crowd)")]
        [Tooltip("Built by Tools > Gaslighting > Add Tank To final_light (open scene). Empty = no tank.")]
        public GameObject tankPrefab;
        [Tooltip("Seconds after the first runners appear before the tank rolls in.")]
        public float tankDelay = 3.5f;
        public float tankSpeed = 2.4f;
        [Tooltip("Tank length (m); used to keep it fully in the dark at the ends of its run.")]
        public float tankLength = 7.6f;
        [Tooltip("No more runners once the tank is coming, so nobody runs through it.")]
        public bool runnersStopForTank = true;

        readonly List<Runner> _runners = new();

        GameObject _tank;
        Renderer[] _tankParts;
        Transform _turret;
        readonly List<Transform> _wheels = new();
        Vector3 _tankFrom, _tankTo;
        float _tankTravel, _tankLen;
        MaterialPropertyBlock _mpb;
        static readonly int ID_Cutoff = Shader.PropertyToID("_Cutoff");

        class Runner
        {
            public Transform t;
            public SpriteRenderer sr;
            public Vector3 from, to;
            public float speed, travelled, length, phase, scale;
        }

        void Reset()
        {
            cutscene = GetComponent<LampCutscene>();
            litBy = GetComponent<StreetLamp>();
        }

        void OnEnable()
        {
            if (!cutscene) cutscene = GetComponent<LampCutscene>();
            if (cutscene) cutscene.Started += OnStarted;
        }

        void OnDisable()
        {
            if (cutscene) cutscene.Started -= OnStarted;
            Clear();
        }

        void OnStarted(LampCutscene cs)
        {
            float window = cs.duration * spawnFraction;
            if (tankPrefab)
            {
                if (runnersStopForTank) window = Mathf.Min(window, firstDelay + tankDelay - 0.3f);
                StartCoroutine(TankRoutine());
            }
            StartCoroutine(Spawn(window));
        }

        IEnumerator TankRoutine()
        {
            yield return new WaitForSeconds(firstDelay + tankDelay);
            if (!startPoint || !endPoint) yield break;
            Vector3 from = startPoint.position, to = endPoint.position;
            if (TryGetSpot(out Vector3 spot, out float spotR))
            {
                // Only the stretch around the light, with room for the whole hull to start and end in the dark.
                Vector3 dir = Flat(to - from).normalized;
                float len = Vector3.Distance(from, to);
                float s0 = Mathf.Clamp(Vector3.Dot(spot - from, dir), 0f, len);
                float reach = spotR * lightFade.y + tankLength * 0.5f + 0.5f;
                Vector3 f0 = from;
                from = f0 + dir * Mathf.Max(0f, s0 - reach);
                to = f0 + dir * Mathf.Min(len, s0 + reach);
                from.y = to.y = spot.y;
            }
            _tankFrom = from;
            _tankTo = to;
            _tankLen = Vector3.Distance(from, to);
            _tankTravel = 0f;

            _tank = Instantiate(tankPrefab, from, Quaternion.LookRotation(Flat(to - from).normalized, Vector3.up), transform);
            _tank.name = "Tank (cutscene)";
            _tankParts = _tank.GetComponentsInChildren<Renderer>();
            _turret = FindDeep(_tank.transform, "Turret");
            _wheels.Clear();
            foreach (var t in _tank.GetComponentsInChildren<Transform>())
                if (t.name.StartsWith("Wheel")) _wheels.Add(t);
            UpdateTank(0f);
        }

        void UpdateTank(float dt)
        {
            if (!_tank) return;
            _tankTravel += tankSpeed * dt;
            float k = _tankLen > 0.01f ? _tankTravel / _tankLen : 1f;
            if (k >= 1f)
            {
                Destroy(_tank);
                _tank = null;
                return;
            }

            // Heavy and slow: a little pitch and sway as it grinds along.
            float time = Time.time;
            Vector3 pos = Vector3.Lerp(_tankFrom, _tankTo, k) + Vector3.up * (Mathf.Sin(time * 9f) * 0.012f);
            Quaternion rot = Quaternion.LookRotation(Flat(_tankTo - _tankFrom).normalized, Vector3.up)
                             * Quaternion.Euler(Mathf.Sin(time * 2.3f) * 0.6f, 0f, Mathf.Sin(time * 3.1f) * 0.4f);
            _tank.transform.SetPositionAndRotation(pos, rot);
            if (_turret) _turret.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 0.45f) * 9f, 0f);
            foreach (var w in _wheels) w.Rotate(tankSpeed * dt / 0.42f * Mathf.Rad2Deg, 0f, 0f, Space.Self);

            // Each part dissolves in/out on its own as it enters/leaves the beam (the front shows first).
            bool hasSpot = TryGetSpot(out Vector3 spot, out float spotR);
            var lamp = Lamp;
            float lampOn = lamp ? Mathf.Clamp01(lamp.Brightness) : 0f;
            _mpb ??= new MaterialPropertyBlock();
            foreach (var r in _tankParts)
            {
                if (!r) continue;
                float lit = hasSpot ? LightAt(r.bounds.center, spot, spotR) * lampOn : 1f;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(ID_Cutoff, 1f - lit);
                r.SetPropertyBlock(_mpb);
                r.enabled = lit > 0.001f;
            }
        }

        float LightAt(Vector3 p, Vector3 spot, float spotR)
        {
            Vector3 d = p - spot; d.y = 0f;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lightFade.x, lightFade.y, d.magnitude / spotR));
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var f = FindDeep(c, name);
                if (f) return f;
            }
            return null;
        }

        IEnumerator Spawn(float window)
        {
            if (!startPoint || !endPoint || runFrames == null || runFrames.Length == 0) yield break;
            yield return new WaitForSeconds(firstDelay);
            window = Mathf.Max(0.1f, window - firstDelay);

            // Spread the spawns over the window, a bit irregular, sometimes in little groups.
            int left = count;
            float gap = window / Mathf.Max(1, count);
            while (left > 0)
            {
                int group = Random.value < groupChance ? Mathf.Min(left, Random.Range(2, 4)) : 1;
                for (int i = 0; i < group; i++) SpawnOne(i * Random.Range(0.4f, 0.9f));
                left -= group;
                yield return new WaitForSeconds(gap * group * Random.Range(0.6f, 1.4f));
            }
        }

        void SpawnOne(float headStartBack)
        {
            Vector3 a = startPoint.position, b = endPoint.position;
            Vector3 along = b - a; along.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, along.normalized);
            float lateral = Random.Range(-streetHalfWidth, streetHalfWidth);

            Vector3 from = a + side * lateral, to = b + side * lateral;
            // Only run the stretch around the light (they're invisible elsewhere), so no long waits in the dark.
            if (onlyInLight && TryGetSpot(out Vector3 spot, out float spotR))
            {
                Vector3 dir = (to - from).normalized;
                float len = Vector3.Distance(from, to);
                float s0 = Mathf.Clamp(Vector3.Dot(spot - from, dir), 0f, len);
                float reach = spotR * lightFade.y + 0.5f;
                float s1 = Mathf.Max(0f, s0 - reach), s2 = Mathf.Min(len, s0 + reach);
                Vector3 f0 = from;
                from = f0 + dir * s1;
                to = f0 + dir * s2;
                from.y = to.y = spot.y; // run on the lit ground
            }

            var go = new GameObject("Runner (cutscene)");
            go.transform.SetParent(transform, true);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = runFrames[0];
            if (material) sr.sharedMaterial = material;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            var bb = go.AddComponent<BillboardSprite>();
            bb.flipWithMovement = false; // facing is set from the run direction below

            var r = new Runner
            {
                t = go.transform,
                sr = sr,
                from = from,
                to = to,
                speed = Random.Range(speedRange.x, speedRange.y),
                phase = Random.Range(0f, runFrames.Length),
                scale = Random.Range(scaleRange.x, scaleRange.y),
            };
            r.length = Vector3.Distance(r.from, r.to);
            r.travelled = -headStartBack; // a few steps behind the leader of its group
            r.t.position = r.from;
            r.t.localScale = Vector3.one * r.scale;
            // The art faces screen-right; flip it for runners heading screen-left.
            var cam = Camera.main;
            Vector3 screenRight = cam ? cam.transform.right : Vector3.right;
            sr.flipX = Vector3.Dot(r.to - r.from, screenRight) < 0f;
            sr.color = new Color(1f, 1f, 1f, 0f);
            _runners.Add(r);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            UpdateTank(dt);
            if (_runners.Count == 0) return;
            bool hasSpot = TryGetSpot(out Vector3 spot, out float spotR);
            StreetLamp lamp = Lamp;
            float lampOn = lamp ? Mathf.Clamp01(lamp.Brightness) : 0f;

            for (int i = _runners.Count - 1; i >= 0; i--)
            {
                var r = _runners[i];
                r.travelled += r.speed * dt;
                float k = r.length > 0.01f ? r.travelled / r.length : 1f;
                if (k >= 1f)
                {
                    Destroy(r.t.gameObject);
                    _runners.RemoveAt(i);
                    continue;
                }
                r.t.position = Vector3.Lerp(r.from, r.to, Mathf.Max(0f, k));

                // Flipbook, timed to the runner's speed.
                r.phase = Mathf.Repeat(r.phase + framesPerSecond * (r.speed / Mathf.Max(0.1f, referenceSpeed)) * dt, runFrames.Length);
                var f = runFrames[Mathf.Min((int)r.phase, runFrames.Length - 1)];
                if (f) r.sr.sprite = f;

                // How much of the searchlight falls on them (smooth, no hard edge).
                float lit = 0f;
                if (hasSpot)
                {
                    Vector3 d = r.t.position - spot; d.y = 0f;
                    float x = d.magnitude / spotR;
                    lit = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lightFade.x, lightFade.y, x));
                    lit *= lampOn;
                }

                float a;
                if (onlyInLight && hasSpot)
                    a = k < 0f ? 0f : lit;           // fade in entering the light, out leaving it
                else
                {
                    float e = k < 0f ? 0f : Mathf.Min(Mathf.Clamp01(k / Mathf.Max(0.01f, fadeFraction)),
                                                      Mathf.Clamp01((1f - k) / Mathf.Max(0.01f, fadeFraction)));
                    a = e * e * (3f - 2f * e);       // smoothstep: no abrupt pop at the ends
                }
                float b = Mathf.Lerp(darkBrightness, litBrightness, lit);
                r.sr.color = new Color(b, b, b, a);
            }
        }

        StreetLamp Lamp => litBy ? litBy : (cutscene ? cutscene.lamp : null);

        bool TryGetSpot(out Vector3 spot, out float radius)
        {
            var lamp = Lamp;
            spot = lamp ? lamp.LitAreaCenter : Vector3.zero;
            radius = lamp ? (lamp.aimTarget ? lamp.beamRadius : lamp.lightRadius) : 0f;
            return lamp && radius > 0.01f;
        }

        void Clear()
        {
            if (_tank) Destroy(_tank);
            _tank = null;
            foreach (var r in _runners) if (r.t) Destroy(r.t.gameObject);
            _runners.Clear();
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            if (!startPoint || !endPoint) return;
            Vector3 a = startPoint.position, b = endPoint.position;
            Vector3 along = b - a; along.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, along.normalized) * streetHalfWidth;
            Gizmos.color = new Color(1f, 0.4f, 0.3f, 0.9f);
            Gizmos.DrawLine(a + side, b + side);
            Gizmos.DrawLine(a - side, b - side);
            Gizmos.DrawLine(a - side, a + side);
            Gizmos.DrawLine(b - side, b + side);
            UnityEditor.Handles.color = Gizmos.color;
            UnityEditor.Handles.ArrowHandleCap(0, Vector3.Lerp(a, b, 0.5f), Quaternion.LookRotation(along.sqrMagnitude > 0 ? along : Vector3.forward), 2f, EventType.Repaint);
        }
#endif
    }
}
