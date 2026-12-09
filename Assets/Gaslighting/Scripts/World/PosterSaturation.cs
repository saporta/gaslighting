using UnityEngine;

namespace Gaslighting
{
    /// <summary>Turns "the player is near a poster" into screen colour, smoothly. Created automatically.</summary>
    public class PosterSaturation : MonoBehaviour
    {
        [Tooltip("Seconds for the colour to come in / drain away.")]
        public float fadeIn = 0.7f;
        public float fadeOut = 1.3f;

        static PosterSaturation s_Instance;
        float _value, _velocity;

        public static void Ensure()
        {
            if (s_Instance) return;
            var go = new GameObject("PosterSaturation (runtime)");
            s_Instance = go.AddComponent<PosterSaturation>();
        }

        void Update()
        {
            var player = IsometricPlayerController.Instance;
            float target = 0f;
            if (player && !LampCutscene.Playing)
            {
                Vector3 pos = player.transform.position;
                foreach (var p in Poster.All)
                    if (p && p.saturatesScreen)
                        target = Mathf.Max(target, p.saturation * p.Influence(pos));
            }
            float time = target > _value ? fadeIn : fadeOut;
            _value = Mathf.SmoothDamp(_value, target, ref _velocity, time * 0.35f, Mathf.Infinity, Time.deltaTime);
            if (_value < 0.001f && target <= 0f) _value = 0f;
            ScreenSaturation.Set(ScreenSaturation.Source.Posters, _value);
        }

        void OnDestroy()
        {
            if (s_Instance == this) s_Instance = null;
            ScreenSaturation.Set(ScreenSaturation.Source.Posters, 0f);
        }
    }
}
