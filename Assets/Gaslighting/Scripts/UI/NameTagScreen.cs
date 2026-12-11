using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
#endif

namespace Gaslighting
{
    /// <summary>
    /// The employee name-tag card from the Figma "Name tag" frame. Shown once when the game starts (after the main
    /// menu): the game freezes, the card drops in on its lanyard and swings from the neck until it settles in the
    /// Figma pose, the text types itself in, and {X} / CLOSE CARD (or the X key) closes it and starts the game.
    /// Content and swing settings: Resources/NameTagSettings.
    /// </summary>
    public class NameTagScreen : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        static bool s_Shown;

        // Figma layout (1920 x 1080 frame, y down).
        const float NeckX = 960f, NeckY = -450f;        // pivot of the lanyard, above the screen
        const float ClipX = 960f, ClipY = 269.19f;      // card hangs from the clip
        const int BodySize = 20;                        // Proto Mono 19.675
        const int NumberSize = 66;                      // Kyrilla Sans Serif Black 65.826
        float Line;

        NameTagSettings _s;
        float _prevTimeScale = 1f;

        RectTransform _neck, _card;
        Image _background;
        CanvasGroup _closeGroup;
        float _t, _closeT = -1f;

        // Swing state: neck angle (deg) + the card's own lagging angle around the clip.
        float _theta, _thetaVel, _phi, _phiVel;

        Text _role, _company, _idLabel, _idNumber, _xKey;
        Image[] _photoBox, _closeSquare, _closeRect;
        Image _photo;
        Image _closeSquareFill, _closeRectFill;
        Text _closeText;
        RectMask2D _closeMask;
        bool _hover;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Shown = false;
            IsOpen = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryShowOnStart();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryShowOnStart();

        static void TryShowOnStart()
        {
            if (!IsometricPlayerController.Instance)
            {
                // Not a level (e.g. the main menu): the next time a level starts is a new run, so show the card again.
                s_Shown = false;
                return;
            }
            if (s_Shown || IsOpen) return;
            var settings = Resources.Load<NameTagSettings>("NameTagSettings");
            if (settings && !settings.showOnGameStart) return;
            Show();
        }

        /// <summary>Open the card now (also usable from anywhere, e.g. a "show my ID" key later).</summary>
        public static void Show()
        {
            if (IsOpen) return;
            s_Shown = true;
            var go = new GameObject("NameTagScreen", typeof(RectTransform));
            go.transform.SetParent(HudUi.Canvas.transform, false);
            go.AddComponent<NameTagScreen>();
        }

        void Awake()
        {
            IsOpen = true;
            _s = Resources.Load<NameTagSettings>("NameTagSettings");
            if (!_s) _s = ScriptableObject.CreateInstance<NameTagSettings>();

            _prevTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            GameInput.Blocked = true;

            Line = HudUi.LineWidth();
            EnsureClickable();
            Build();

            _theta = _s.startAngle;
            _thetaVel = 0f;
            Animate(0f);
        }

        void OnDestroy()
        {
            if (!IsOpen) return;
            IsOpen = false;
            GameInput.Blocked = false;
            Time.timeScale = _prevTimeScale;
        }

        // ---------- Build ----------

        void EnsureClickable()
        {
            var canvas = HudUi.Canvas;
            if (!canvas.GetComponent<GraphicRaycaster>()) canvas.gameObject.AddComponent<GraphicRaycaster>();
            if (EventSystem.current) return;
            var es = new GameObject("EventSystem (runtime)", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
            DontDestroyOnLoad(es);
        }

        void Build()
        {
            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            root.SetAsLastSibling();

            // Frozen game behind, darkened (full black in the Figma frame).
            var bg = new GameObject("Background", typeof(RectTransform)).GetComponent<RectTransform>();
            bg.SetParent(root, false);
            bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one;
            bg.offsetMin = bg.offsetMax = Vector2.zero;
            _background = bg.gameObject.AddComponent<Image>();
            _background.color = new Color(0f, 0f, 0f, 0f);
            _background.raycastTarget = true; // swallow clicks to the game

            // Fixed 1920x1080 stage, centred, so Figma coordinates can be used directly.
            var stage = new GameObject("Stage", typeof(RectTransform)).GetComponent<RectTransform>();
            stage.SetParent(root, false);
            stage.anchorMin = stage.anchorMax = new Vector2(0.5f, 0.5f);
            stage.sizeDelta = new Vector2(1920f, 1080f);

            // Neck: the pivot the whole lanyard + card swings around.
            _neck = HudUi.Rect("Neck", stage, NeckX, NeckY, 0f, 0f);

            // Lanyard straps (rotated 60° / 120° in Figma); the right one is filled so it overlaps the left.
            Strap("StrapLeft", 864.19f, 84.17f, -60f, false);
            Strap("StrapRight", 1056.19f, 84.17f, -120f, true);

            // Card group hangs from the clip and gets its own small lagging swing.
            _card = HudUi.Rect("Card", _neck, ClipX - NeckX, ClipY - NeckY, 0f, 0f);
            BoxAt(_card, "Body", 756f, 277.19f, 408f, 576f, true);
            BoxAt(_card, "Clip", 902f, 251.19f, 116f, 36f, true);

            _photoBox = BoxAt(_card, "PhotoFrame", 785f, 314.19f, 181f, 206f, false, drawn: false);
            if (_s.photo)
            {
                var photo = _photo = HudUi.Rect("Photo", _card, 785f + Line - ClipX, 314.19f + Line - ClipY, 181f - 2 * Line, 206f - 2 * Line)
                    .gameObject.AddComponent<Image>();
                photo.sprite = _s.photo;
                photo.preserveAspect = true;
                photo.raycastTarget = false;
            }

            var body = HudUi.Font;
            var number = Resources.Load<Font>("Fonts/KyrillaSansSerif-Black");
            if (!number) number = body;
            _role = TextAt(_card, "Role", 996f, 314.19f, body, BodySize);
            _company = TextAt(_card, "Company", 785f, 539.19f, body, BodySize);
            _idLabel = TextAt(_card, "IdLabel", 785f, 736.19f, body, BodySize);
            _idNumber = TextAt(_card, "IdNumber", 785f, 752.19f, number, NumberSize);

            // Close button (doesn't swing): {X} square on top of a CLOSE CARD box.
            var close = HudUi.Rect("Close", stage, 1228f, 216.19f, 159f, 121f);
            _closeGroup = close.gameObject.AddComponent<CanvasGroup>();
            var hit = close.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var button = close.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(Close);
            close.gameObject.AddComponent<HoverFlag>().Changed = h => _hover = h;

            _closeSquareFill = HudUi.Fill("SquareFill", close, 98f, 0f, 61f, 61f);
            _closeRectFill = HudUi.Fill("RectFill", close, 0f, 60f, 159f, 61f);
            _closeSquare = HudUi.Box("Square", close, 98f, 0f, 61f, 61f, Line, false);
            _closeRect = HudUi.Box("Rect", close, 0f, 60f, 159f, 61f, Line, false);
            _xKey = HudUi.Label("X", close, 98f, 0f, 61f, 61f, BodySize, out _);
            _xKey.text = "{X}";
            _closeText = HudUi.Label("CloseText", close, 0f, 60f, 159f, 61f, BodySize, out _closeMask);
            _closeText.text = "CLOSE CARD";
        }

        void Strap(string name, float cx, float cy, float angle, bool filled)
        {
            const float w = 406.407f, h = 36f;
            var rt = HudUi.Rect(name, _neck, 0f, 0f, w, h);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(cx - NeckX, -(cy - NeckY));
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (filled) Solid(rt, 0f, 0f, w, h);
            Full(HudUi.Box(name + "Line", rt, 0f, 0f, w, h, Line, false));
        }

        // A box placed by Figma coordinates inside the card group (origin = the clip).
        Image[] BoxAt(RectTransform parent, string name, float x, float y, float w, float h, bool filled, bool drawn = true)
        {
            if (filled) Solid(parent, x - ClipX, y - ClipY, w, h);
            var lines = HudUi.Box(name, parent, x - ClipX, y - ClipY, w, h, Line, false);
            if (drawn) Full(lines);
            return lines;
        }

        static void Solid(Transform parent, float x, float y, float w, float h)
        {
            var img = HudUi.Rect("Fill", parent, x, y, w, h).gameObject.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
        }

        static void Full(Image[] lines)
        {
            foreach (var l in lines) l.fillAmount = 1f;
        }

        static Text TextAt(RectTransform parent, string name, float x, float y, Font font, int size)
        {
            var t = HudUi.Rect(name, parent, x - ClipX, y - ClipY, 360f, 120f).gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = HudUi.TextColor;
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = "";
            return t;
        }

        // ---------- Run ----------

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);
            _t += dt;

            // Damped pendulum from the neck; the card lags behind it around the clip.
            float w = 2f * Mathf.PI * Mathf.Max(0.05f, _s.swingFrequency);
            float z = _s.swingDamping;
            float w2 = w * 1.9f, z2 = 0.22f;
            const int steps = 4;
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                float acc = -w * w * _theta - 2f * z * w * _thetaVel;
                _thetaVel += acc * h;
                _theta += _thetaVel * h;
                float accPhi = -w2 * w2 * _phi - 2f * z2 * w2 * _phiVel - 0.35f * acc;
                _phiVel += accPhi * h;
                _phi += _phiVel * h;
            }

            if (_closeT < 0f && _t > 0.4f && ClosePressed()) Close();
            _xQueued = false;
            if (_closeT >= 0f) _closeT += dt;

            Animate(_t);

            if (_closeT > 0.75f) Destroy(gameObject);
        }

        bool _xQueued;

#if ENABLE_INPUT_SYSTEM
        // Read X straight from the input events so even a very short tap (down + up in one frame) counts.
        void OnEnable() => InputSystem.onEvent += OnInputEvent;
        void OnDisable() => InputSystem.onEvent -= OnInputEvent;

        void OnInputEvent(InputEventPtr e, InputDevice device)
        {
            if (device is not Keyboard kb || !(e.IsA<StateEvent>() || e.IsA<DeltaStateEvent>())) return;
            if (kb.xKey.ReadValueFromEvent(e, out float v) && v > 0.5f) _xQueued = true;
        }
#endif

        bool ClosePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return _xQueued
                || (Keyboard.current != null && Keyboard.current.xKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.X);
#endif
        }

        public void Close()
        {
            if (_closeT >= 0f) return;
            _closeT = 0f;
            _thetaVel += 30f; // a little kick as it's pulled away
        }

        void Animate(float t)
        {
            // Drop in from above, ease-out; on close, lift out, ease-in.
            float d = Mathf.Clamp01(t / Mathf.Max(0.01f, _s.dropTime));
            float drop = Mathf.Pow(1f - d, 3f); // ease-out: fast in, soft landing
            float lift = _closeT >= 0f ? Mathf.Pow(Mathf.Clamp01(_closeT / 0.55f), 3f) : 0f; // ease-in
            float offset = drop * 1300f + lift * 1400f;
            _neck.anchoredPosition = new Vector2(NeckX, -NeckY + offset);
            _neck.localRotation = Quaternion.Euler(0f, 0f, _theta);
            _card.localRotation = Quaternion.Euler(0f, 0f, _phi);

            float bgIn = HudUi.Step(t, 0f, 0.4f) * (1f - (_closeT >= 0f ? HudUi.Step(_closeT, 0.15f, 0.6f) : 0f));
            _background.color = new Color(0f, 0f, 0f, _s.backgroundOpacity * bgIn);

            // Card content types itself in while it swings.
            HudUi.DrawPath(_photoBox, HudUi.Step(t, 0.7f, 0.6f));
            if (_photo) _photo.color = new Color(1f, 1f, 1f, HudUi.Step(t, 1.1f, 0.5f));
            Type(_role, _s.role, t, 0.9f, 0.45f);
            Type(_company, _s.company, t, 1.2f, 0.8f);
            Type(_idLabel, _s.idLabel, t, 1.7f, 0.5f);
            Type(_idNumber, _s.idNumber, t, 2.0f, 0.6f);

            // Close button: same language as the prompt (trim path, {X} flickers twice, label reveal).
            HudUi.DrawPath(_closeSquare, HudUi.Step(t, 1.3f, 0.35f));
            _xKey.color = WithAlpha(_xKey.color, HudUi.Flicker(t, 1.45f, 0.45f, 2));
            HudUi.DrawPath(_closeRect, HudUi.Step(t, 1.6f, 0.45f));
            HudUi.Reveal(_closeMask, HudUi.Step(t, 1.75f, 0.45f));

            // Hover: the button fills in light and its text goes dark.
            float fillA = HudUi.Step(t, 1.3f, 0.4f);
            var on = _hover ? HudUi.LineColor : HudUi.FillColor;
            _closeSquareFill.color = Color.Lerp(_closeSquareFill.color, WithAlpha(on, on.a * fillA), 0.35f);
            _closeRectFill.color = Color.Lerp(_closeRectFill.color, WithAlpha(on, on.a * fillA), 0.35f);
            var ink = _hover ? Color.black : Color.white;
            _xKey.color = new Color(ink.r, ink.g, ink.b, _xKey.color.a);
            _closeText.color = new Color(ink.r, ink.g, ink.b, 1f);

            _closeGroup.alpha = _closeT >= 0f ? 1f - HudUi.Step(_closeT, 0f, 0.3f) : 1f;
            _closeGroup.blocksRaycasts = _closeT < 0f;
        }

        static void Type(Text text, string full, float t, float start, float dur)
        {
            full = (full ?? "").ToUpperInvariant();
            int n = Mathf.RoundToInt(full.Length * HudUi.Step(t, start, dur));
            text.text = full.Substring(0, Mathf.Clamp(n, 0, full.Length));
        }

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        class HoverFlag : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public System.Action<bool> Changed;
            public void OnPointerEnter(PointerEventData e) => Changed?.Invoke(true);
            public void OnPointerExit(PointerEventData e) => Changed?.Invoke(false);
        }
    }
}
