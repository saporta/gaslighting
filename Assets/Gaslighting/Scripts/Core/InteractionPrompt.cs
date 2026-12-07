using UnityEngine;

namespace Gaslighting
{
    /// <summary>Draws a small "[E] ..." label above a world position. Call from OnGUI.</summary>
    public static class InteractionPrompt
    {
        static GUIStyle s_Style;

        public static void Draw(Vector3 worldPos, string text)
        {
            var cam = Camera.main;
            if (!cam || string.IsNullOrEmpty(text)) return;
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z < 0f) return;

            s_Style ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.9f, 0.7f) }
            };

            var rect = new Rect(sp.x - 100f, Screen.height - sp.y - 15f, 200f, 30f);
            var shadow = new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height);
            var prev = s_Style.normal.textColor;
            s_Style.normal.textColor = Color.black;
            GUI.Label(shadow, text, s_Style);
            s_Style.normal.textColor = prev;
            GUI.Label(rect, text, s_Style);
        }
    }
}
