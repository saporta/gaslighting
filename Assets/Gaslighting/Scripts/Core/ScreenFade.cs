using System.Collections;
using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Full-screen black fade. Fades in from black automatically when a scene starts;
    /// call <see cref="FadeTo"/> from anywhere for other fades.
    /// </summary>
    public class ScreenFade : MonoBehaviour
    {
        public static float StartHold = 0.25f;     // seconds of black before the fade starts
        public static float StartFadeTime = 1.6f;  // seconds of the fade itself

        static ScreenFade s_Instance;
        static Texture2D s_Tex;

        float _alpha = 1f;
        Coroutine _routine;

        public static float Alpha => s_Instance ? s_Instance._alpha : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Create()
        {
            if (s_Instance) return;
            var go = new GameObject("ScreenFade (runtime)");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<ScreenFade>();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, _) => s_Instance.FadeInFromBlack();
        }

        void FadeInFromBlack()
        {
            _alpha = 1f;
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(Fade(0f, StartFadeTime, StartHold));
        }

        /// <summary>Fade to a black level (0 = clear, 1 = black) over <paramref name="seconds"/>.</summary>
        public static void FadeTo(float alpha, float seconds)
        {
            if (!s_Instance) Create();
            if (s_Instance._routine != null) s_Instance.StopCoroutine(s_Instance._routine);
            s_Instance._routine = s_Instance.StartCoroutine(s_Instance.Fade(alpha, seconds, 0f));
        }

        IEnumerator Fade(float to, float seconds, float delay)
        {
            // Let the first frames (often long loading hitches) pass, and cap the step per frame so a hitch
            // can't swallow the fade.
            yield return null;
            yield return null;
            for (float d = 0f; d < delay; d += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f)) yield return null;
            float from = _alpha;
            for (float t = 0f; t < seconds; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
            {
                _alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            _alpha = to;
            _routine = null;
        }

        void OnGUI()
        {
            if (_alpha <= 0.001f) return;
            if (!s_Tex)
            {
                s_Tex = new Texture2D(1, 1);
                s_Tex.SetPixel(0, 0, Color.black);
                s_Tex.Apply();
            }
            GUI.depth = -1000; // on top of the HUD and prompts
            GUI.color = new Color(1f, 1f, 1f, _alpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), s_Tex);
            GUI.color = Color.white;
        }
    }
}
