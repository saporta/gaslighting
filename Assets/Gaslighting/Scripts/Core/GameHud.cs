using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Minimal on-screen HUD (IMGUI placeholder): a short message at the bottom of the screen and the keys you carry
    /// in the top-left corner. Created automatically when Play mode starts; call <see cref="Toast"/> from anywhere.
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        static GameHud s_Instance;

        string _toast;
        float _toastUntil;
        GUIStyle _style, _small;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (s_Instance) return;
            var go = new GameObject("GameHud (runtime)");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<GameHud>();
        }

        public static void Toast(string text, float seconds = 2.2f)
        {
            if (!s_Instance) Create();
            s_Instance._toast = text;
            s_Instance._toastUntil = Time.time + seconds;
        }

        void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, fontSize = 18, fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.92f, 0.75f) }
            };
            _small ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 14, normal = { textColor = new Color(0.9f, 0.85f, 0.7f) }
            };

            if (Time.time < _toastUntil)
            {
                float a = Mathf.Clamp01((_toastUntil - Time.time) / 0.4f);
                var rect = new Rect(0, Screen.height * 0.8f, Screen.width, 30f);
                Shadowed(rect, _toast, _style, a);
            }

            float y = 10f;
            foreach (var kv in KeyInventory.Keys)
            {
                Shadowed(new Rect(12f, y, 300f, 22f), "• " + kv.Value, _small, 1f);
                y += 20f;
            }
        }

        static void Shadowed(Rect r, string text, GUIStyle style, float alpha)
        {
            var c = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, alpha);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, style);
            style.normal.textColor = new Color(c.r, c.g, c.b, alpha);
            GUI.Label(r, text, style);
            style.normal.textColor = c;
        }
    }
}
