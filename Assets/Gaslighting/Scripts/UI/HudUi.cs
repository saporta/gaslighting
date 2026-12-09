using UnityEngine;
using UnityEngine.UI;

namespace Gaslighting
{
    /// <summary>
    /// Shared bits for the in-game UI (interaction prompt, notifications): one overlay canvas created on demand,
    /// the Proto Mono font, and the line / text / easing helpers used to draw the Figma-style boxes.
    /// </summary>
    public static class HudUi
    {
        public static readonly Color LineColor = new Color32(0xD9, 0xD9, 0xD9, 0xFF);
        public static readonly Color TextColor = Color.white;
        public static readonly Color FillColor = new Color32(0x1E, 0x1E, 0x1E, 0xC8);
        public const float FigmaFontSize = 19.675f;

        static Canvas s_Canvas;
        static Font s_Font;
        static Sprite s_White;

        public static Canvas Canvas
        {
            get
            {
                if (s_Canvas) return s_Canvas;
                var go = new GameObject("HudCanvas (runtime)", typeof(Canvas), typeof(CanvasScaler));
                Object.DontDestroyOnLoad(go);
                s_Canvas = go.GetComponent<Canvas>();
                s_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                s_Canvas.sortingOrder = 100;
                var scaler = go.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
                return s_Canvas;
            }
        }

        public static Font Font
        {
            get
            {
                if (!s_Font) s_Font = Resources.Load<Font>("Fonts/ProtoMono-Regular");
                if (!s_Font) s_Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return s_Font;
            }
        }

        static Sprite White
        {
            get
            {
                if (!s_White)
                    s_White = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
                return s_White;
            }
        }

        /// <summary>A RectTransform anchored to its parent's top-left, placed at (x, y) in "y down" units.</summary>
        public static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static Image Fill(string name, Transform parent, float x, float y, float w, float h)
        {
            var img = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
            img.color = FillColor;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>A straight line that can "draw itself in" through fillAmount (trim path).</summary>
        public static Image Line(string name, Transform parent, float x, float y, float w, float h, bool horizontal, int origin)
        {
            var img = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
            img.sprite = White;
            img.color = LineColor;
            img.raycastTarget = false;
            img.type = Image.Type.Filled;
            img.fillMethod = horizontal ? Image.FillMethod.Horizontal : Image.FillMethod.Vertical;
            img.fillOrigin = origin;
            img.fillAmount = 0f;
            return img;
        }

        /// <summary>Four lines around a box, ordered as one continuous path starting at a corner.</summary>
        public static Image[] Box(string name, Transform parent, float x, float y, float w, float h, float t, bool startBottomLeft)
        {
            var top = Line(name + "_Top", parent, x, y, w, t, true, startBottomLeft ? 1 : 0);
            var right = Line(name + "_Right", parent, x + w - t, y, t, h, false, startBottomLeft ? 0 : 1);
            var bottom = Line(name + "_Bottom", parent, x, y + h - t, w, t, true, startBottomLeft ? 0 : 1);
            var left = Line(name + "_Left", parent, x, y, t, h, false, startBottomLeft ? 1 : 0);
            // Clockwise from top-left, or counter-clockwise from bottom-left (so it continues the diagonal).
            return startBottomLeft ? new[] { bottom, right, top, left } : new[] { top, right, bottom, left };
        }

        /// <summary>Text inside a RectMask2D so it can be revealed from the left.</summary>
        public static Text Label(string name, Transform parent, float x, float y, float w, float h, int size, out RectMask2D mask)
        {
            var holder = Rect(name, parent, x, y, w, h);
            mask = holder.gameObject.AddComponent<RectMask2D>();
            var txt = Rect("Text", holder, 0, 0, w, h).gameObject.AddComponent<Text>();
            txt.font = Font;
            txt.fontSize = size;
            txt.color = TextColor;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        /// <summary>Width the text needs at this size (before it's laid out).</summary>
        public static float Measure(string text, int size, out float height)
        {
            var settings = new TextGenerationSettings
            {
                font = Font, fontSize = size, scaleFactor = 1f, lineSpacing = 1f, richText = false,
                horizontalOverflow = HorizontalWrapMode.Overflow, verticalOverflow = VerticalWrapMode.Overflow,
                textAnchor = TextAnchor.MiddleCenter, generateOutOfBounds = true, color = Color.white,
                pivot = new Vector2(0.5f, 0.5f),
            };
            var gen = new TextGenerator();
            float w = gen.GetPreferredWidth(text, settings);
            height = gen.GetPreferredHeight(text, settings);
            return w;
        }

        /// <summary>
        /// Line thickness in canvas units: the Figma width, but never thinner than ~1.2 real screen pixels so 1px
        /// strokes don't break up into dashes when the game window is small.
        /// </summary>
        public static float LineWidth(float figma = 1.5f)
        {
            float scale = Mathf.Sqrt((Screen.width / 1920f) * (Screen.height / 1080f)); // CanvasScaler, match 0.5
            return Mathf.Max(figma, 1.2f / Mathf.Max(0.05f, scale));
        }

        public static float EaseInOut(float x)
        {
            x = Mathf.Clamp01(x);
            return x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) / 2f;
        }

        /// <summary>Eased 0..1 progress of a step that starts at <paramref name="start"/> and lasts <paramref name="dur"/>.</summary>
        public static float Step(float t, float start, float dur) => EaseInOut(dur <= 0f ? (t >= start ? 1f : 0f) : (t - start) / dur);

        /// <summary>Draws a path of lines one after another (trim path), split by their lengths.</summary>
        public static void DrawPath(Image[] lines, float p)
        {
            float total = 0f;
            foreach (var l in lines) total += Length(l);
            float done = p * total;
            foreach (var l in lines)
            {
                float len = Length(l);
                l.fillAmount = len <= 0f ? 1f : Mathf.Clamp01(done / len);
                done -= len;
            }
        }

        static float Length(Image l)
        {
            var s = l.rectTransform.sizeDelta;
            return l.fillMethod == Image.FillMethod.Horizontal ? s.x : s.y;
        }

        /// <summary>Alpha of a "flickers N times then stays on" blink, like CAUTION in the main menu.</summary>
        public static float Flicker(float t, float start, float dur, int blinks)
        {
            if (t < start) return 0f;
            if (t >= start + dur) return 1f;
            int slots = blinks * 2 + 1;
            int i = Mathf.FloorToInt((t - start) / dur * slots);
            return i % 2 == 0 ? 1f : 0.08f;
        }

        public static void Reveal(RectMask2D mask, float p)
        {
            float w = ((RectTransform)mask.transform).sizeDelta.x;
            mask.padding = new Vector4(0f, 0f, w * (1f - Mathf.Clamp01(p)), 0f);
        }
    }
}
