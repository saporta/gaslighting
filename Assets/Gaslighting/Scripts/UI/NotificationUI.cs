using UnityEngine;
using UnityEngine.UI;

namespace Gaslighting
{
    /// <summary>
    /// The "~ BUT WHAT DO YOU MEAN IT'S NOT WORKING ~" notification from Figma: centred Proto Mono text between two
    /// tildes, low on the screen. It appears like the main-menu sign (the tildes flicker in, the text is revealed
    /// from the left with ease-in-out), holds, then fades out. Use <see cref="Show"/> (or GameHud.Toast).
    /// </summary>
    public class NotificationUI : MonoBehaviour
    {
        /// <summary>Size multiplier over the Figma design (1 = Figma pixels on a 1920x1080 screen).</summary>
        public static float Scale = 1.3f;
        /// <summary>Height of the text's centre above the bottom of the screen (1080-high reference).</summary>
        public static float BottomOffset = 220f;

        static NotificationUI s_Instance;

        RectTransform _root;
        CanvasGroup _group;
        Text _left, _right;
        RectMask2D _mask;
        float _t, _hold;
        bool _active;

        const float IntroTime = 1.3f;
        const float FadeOutTime = 0.5f;

        public static void Show(string text, float seconds = 3f)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (!s_Instance)
            {
                var go = new GameObject("NotificationUI", typeof(RectTransform), typeof(CanvasGroup));
                go.transform.SetParent(HudUi.Canvas.transform, false);
                s_Instance = go.AddComponent<NotificationUI>();
            }
            s_Instance.Build(text, seconds);
        }

        void Awake()
        {
            _root = (RectTransform)transform;
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0f);
            _root.pivot = new Vector2(0.5f, 0.5f);
            _group = GetComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _group.alpha = 0f;
        }

        void Build(string text, float seconds)
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);

            float s = Scale;
            int font = Mathf.RoundToInt(HudUi.FigmaFontSize * s);
            string body = text.Trim().ToUpperInvariant();
            float textW = HudUi.Measure(body, font, out float textH) + 4f * s;
            float tildeW = 13f * s, gap = 16f * s;
            float h = Mathf.Max(textH, 25f * s);
            float w = tildeW + gap + textW + gap + tildeW;

            _root.sizeDelta = new Vector2(w, h);
            _root.anchoredPosition = new Vector2(0f, BottomOffset);

            _left = HudUi.Label("TildeLeft", transform, 0, 0, tildeW, h, font, out _);
            _left.text = "~";
            var body0 = HudUi.Label("Text", transform, tildeW + gap, 0, textW, h, font, out _mask);
            body0.text = body;
            _right = HudUi.Label("TildeRight", transform, w - tildeW, 0, tildeW, h, font, out _);
            _right.text = "~";

            _t = 0f;
            _hold = Mathf.Max(seconds, IntroTime);
            _active = true;
            _group.alpha = 1f;
            Animate(0f);
        }

        void Update()
        {
            if (!_active) return;
            _t += Time.unscaledDeltaTime;
            Animate(_t);
            if (_t > _hold + FadeOutTime) { _active = false; _group.alpha = 0f; }
        }

        void Animate(float t)
        {
            _left.color = new Color(1f, 1f, 1f, HudUi.Flicker(t, 0f, 0.5f, 2));
            _right.color = new Color(1f, 1f, 1f, HudUi.Flicker(t, 0.1f, 0.5f, 2));
            HudUi.Reveal(_mask, HudUi.Step(t, 0.25f, 1.05f));
            _group.alpha = 1f - HudUi.Step(t, _hold, FadeOutTime);
        }
    }
}
