using UnityEngine;
using UnityEngine.UI;

namespace Gaslighting
{
    /// <summary>
    /// The "{E} ACTIVATE LAMP" interaction prompt from Figma: a small key box, a diagonal line and a label box.
    /// Shown above the player's head while something requests it each frame (<see cref="InteractionPrompt.Draw"/>).
    /// It draws itself in like the main-menu sign: lines trim in with ease-in-out, the key flickers twice and the
    /// label is revealed from the left.
    /// </summary>
    public class PromptUI : MonoBehaviour
    {
        /// <summary>Size multiplier over the Figma design (1 = Figma pixels on a 1920x1080 screen).</summary>
        public static float Scale = 1.3f;
        /// <summary>Gap between the top of the player and the bottom of the prompt, in Figma pixels.</summary>
        public static float HeadGap = 18f;

        static PromptUI s_Instance;

        string _requested, _shown;
        Vector3 _requestedPos;
        int _requestFrame = -1;

        RectTransform _root;
        CanvasGroup _group;
        float _t, _width, _height;
        float _fade;

        Image[] _keyBox, _labelBox;
        Image _diagonal;
        Image[] _fills;
        Text _keyText;
        RectMask2D _labelMask;

        public static void Request(Vector3 worldPos, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (!s_Instance)
            {
                var go = new GameObject("PromptUI", typeof(RectTransform), typeof(CanvasGroup));
                go.transform.SetParent(HudUi.Canvas.transform, false);
                s_Instance = go.AddComponent<PromptUI>();
            }
            s_Instance._requested = text;
            s_Instance._requestedPos = worldPos;
            s_Instance._requestFrame = Time.frameCount;
        }

        void Awake()
        {
            _root = (RectTransform)transform;
            _root.anchorMin = _root.anchorMax = Vector2.zero;
            _root.pivot = new Vector2(0f, 0f);
            _group = GetComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _group.alpha = 0f;
        }

        void LateUpdate()
        {
            // OnGUI runs after LateUpdate, so a request from the previous frame still counts.
            bool wanted = _requestFrame >= Time.frameCount - 1;
            float dt = Time.unscaledDeltaTime;

            if (wanted && (_shown != _requested || _fade <= 0f))
            {
                Build(_requested);
                _t = 0f;
            }

            _fade = Mathf.MoveTowards(_fade, wanted ? 1f : 0f, dt / (wanted ? 0.05f : 0.18f));
            _group.alpha = _fade;
            if (_shown == null) return;

            _t += dt;
            Animate(_t);
            Place();
        }

        void Place()
        {
            var cam = Camera.main;
            if (!cam) return;

            Vector3 world = _requestedPos;
            var player = IsometricPlayerController.Instance;
            if (player) world = HeadTop(player.gameObject);

            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0f) { _group.alpha = 0f; return; }

            var canvasRt = (RectTransform)HudUi.Canvas.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, null, out var local);
            Vector2 bottomLeft = local + canvasRt.rect.size * 0.5f; // canvas local (centre) -> bottom-left origin
            float s = Scale;
            _root.anchoredPosition = new Vector2(bottomLeft.x - _width * 0.5f, bottomLeft.y + HeadGap * s);
        }

        static Vector3 HeadTop(GameObject player)
        {
            // The visible sprite is taller than the collider, so use whichever reaches higher.
            Vector3 top = player.transform.position + Vector3.up * 2f;
            bool found = false;
            foreach (var r in player.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!r.enabled) continue;
                var b = r.bounds;
                if (!found || b.max.y > top.y) top = new Vector3(b.center.x, b.max.y, b.center.z);
                found = true;
            }
            var col = player.GetComponentInChildren<Collider>();
            if (col && (!found || col.bounds.max.y > top.y))
                top = new Vector3(col.bounds.center.x, col.bounds.max.y, col.bounds.center.z);
            return top;
        }

        // "[E] Activate lamp" -> key "{E}", label "ACTIVATE LAMP". Without a [key] only the label box is shown.
        static void Parse(string text, out string key, out string label)
        {
            key = null;
            label = text.Trim();
            if (label.StartsWith("[") || label.StartsWith("{"))
            {
                int close = label.IndexOfAny(new[] { ']', '}' });
                if (close > 0)
                {
                    key = "{" + label.Substring(1, close - 1).Trim() + "}";
                    label = label.Substring(close + 1).Trim();
                }
            }
            label = label.ToUpperInvariant();
            key = key?.ToUpperInvariant();
        }

        void Build(string text)
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            _shown = text;
            Parse(text, out var key, out var label);

            float s = Scale;
            float line = HudUi.LineWidth(Mathf.Max(1.5f, 1f * s));
            int font = Mathf.RoundToInt(HudUi.FigmaFontSize * s);
            float box = 45f * s;
            float labelW = Mathf.Max(200f * s, HudUi.Measure(label, font, out _) + 36f * s);
            float labelX = key != null ? box : 0f;
            float labelY = key != null ? box : 0f;

            _width = labelX + labelW;
            _height = labelY + box;
            _root.sizeDelta = new Vector2(_width, _height);

            var fills = new System.Collections.Generic.List<Image>();
            fills.Add(HudUi.Fill("LabelFill", transform, labelX, labelY, labelW, box));
            _labelBox = HudUi.Box("LabelBox", transform, labelX, labelY, labelW, box, line, key != null);
            var text0 = HudUi.Label("Label", transform, labelX, labelY, labelW, box, font, out _labelMask);
            text0.text = label;

            _keyBox = null; _diagonal = null; _keyText = null;
            if (key != null)
            {
                fills.Add(HudUi.Fill("KeyFill", transform, 0, 0, box, box));
                _keyBox = HudUi.Box("KeyBox", transform, 0, 0, box, box, line, false);
                _keyText = HudUi.Label("Key", transform, 0, 0, box, box, font, out _);
                _keyText.text = key;

                // From the key box's bottom-left corner down to the label box's bottom-left corner.
                float len = Mathf.Sqrt(2f) * box;
                _diagonal = HudUi.Line("Diagonal", transform, 0, box, len, line, true, 0);
                var rt = _diagonal.rectTransform;
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(line * 0.5f, -box);
                rt.localRotation = Quaternion.Euler(0f, 0f, -45f);
            }
            _fills = fills.ToArray();
            Animate(0f);
        }

        // Same language as the main menu sign: trim-path lines, flicker, reveal; total ~1 s.
        void Animate(float t)
        {
            float fillA = HudUi.Step(t, 0f, 0.35f);
            foreach (var f in _fills) f.color = new Color(HudUi.FillColor.r, HudUi.FillColor.g, HudUi.FillColor.b, HudUi.FillColor.a * fillA);

            if (_keyBox != null)
            {
                HudUi.DrawPath(_keyBox, HudUi.Step(t, 0f, 0.35f));
                _keyText.color = new Color(1f, 1f, 1f, HudUi.Flicker(t, 0.15f, 0.45f, 2));
                _diagonal.fillAmount = HudUi.Step(t, 0.3f, 0.15f);
                HudUi.DrawPath(_labelBox, HudUi.Step(t, 0.42f, 0.45f));
                HudUi.Reveal(_labelMask, HudUi.Step(t, 0.55f, 0.45f));
            }
            else
            {
                HudUi.DrawPath(_labelBox, HudUi.Step(t, 0f, 0.45f));
                HudUi.Reveal(_labelMask, HudUi.Step(t, 0.15f, 0.45f));
            }
        }
    }
}
