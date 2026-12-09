using UnityEngine;

namespace Gaslighting
{
    /// <summary>
    /// Minimal on-screen HUD: messages use the Figma-style <see cref="NotificationUI"/>; the keys you carry are listed
    /// in the top-left corner (IMGUI placeholder). Created automatically when Play mode starts; call <see cref="Toast"/> from anywhere.
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        static GameHud s_Instance;

        GUIStyle _small;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (s_Instance) return;
            var go = new GameObject("GameHud (runtime)");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<GameHud>();
        }

        public static void Toast(string text, float seconds = 2.2f) => NotificationUI.Show(text, seconds);

        void OnGUI()
        {
            _small ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 14, normal = { textColor = new Color(0.9f, 0.85f, 0.7f) }
            };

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
