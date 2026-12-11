using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace Gaslighting
{
    /// <summary>
    /// Pause menu in the same drawn-line style as the name tag and prompts: Esc (or Start on a gamepad) opens it in a
    /// level; the game, its input and all sound freeze, PAUSED types in and three buttons draw themselves:
    /// {ESC} RESUME, {M} MAIN MENU (fades out and returns to the title screen) and {Q} EXIT (quits the game).
    /// Mouse, arrows / W S + Enter, or the shown keys work.
    /// Created automatically; nothing to set up in the scene.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        const int BodySize = 20;     // Proto Mono, as on the card
        const int TitleSize = 66;    // Kyrilla Sans Serif Black, as the card's number
        const float KeyW = 91f, LabelW = 220f, RowH = 61f;
        const string MainMenuScene = "MainMenu";
        const float MainMenuFade = 0.6f;
        const float RowX = 960f - (KeyW + LabelW) * 0.5f;
        const float RowY0 = 500f, RowGap = 84f;

        static PauseMenu s_Instance;

        class Row
        {
            public Image[] keyBox, labelBox;
            public Image keyFill, labelFill;
            public Text key, label;
            public RectMask2D mask;
            public System.Action action;
        }

        float _line, _t, _closeT = -1f;
        float _prevTimeScale = 1f;
        bool _prevBlocked, _quitting, _leaving;
        int _selected;
        int _hover = -1;
        Image _background;
        Text _title;
        CanvasGroup _group;
        Row[] _rows;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsOpen = false;
            s_Instance = null;
            s_Leaving = false;
        }

        static bool s_Leaving;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            var go = new GameObject("PauseMenu (input)");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideInHierarchy;
            go.AddComponent<Listener>();
        }

        static Listener s_Listener;

        /// <summary>Watches for Esc in levels and opens the menu; also outlives the level for the trip to the main menu.</summary>
        class Listener : MonoBehaviour
        {
            void Awake() => s_Listener = this;

            void Update()
            {
                if (IsOpen || NameTagScreen.IsOpen || s_Leaving) return;
                if (!IsometricPlayerController.Instance) return; // not a level (main menu)
                if (PausePressed()) Open();
            }
        }

        public static void Open()
        {
            if (IsOpen) return;
            var go = new GameObject("PauseMenu", typeof(RectTransform));
            go.transform.SetParent(HudUi.Canvas.transform, false);
            s_Instance = go.AddComponent<PauseMenu>();
        }

        static bool PausePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        void Awake()
        {
            IsOpen = true;
            _prevTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            _prevBlocked = GameInput.Blocked;
            GameInput.Blocked = true;
            AudioListener.pause = true;

            _line = HudUi.LineWidth();
            EnsureClickable();
            Build();
            Animate();
        }

        void OnDestroy()
        {
            if (s_Instance == this) s_Instance = null;
            if (!IsOpen) return;
            IsOpen = false;
            if (_quitting || _leaving) return;
            Time.timeScale = _prevTimeScale;
            GameInput.Blocked = _prevBlocked;
            AudioListener.pause = false;
        }

        // ---------- Build ----------

        static void EnsureClickable()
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
            _group = gameObject.AddComponent<CanvasGroup>();

            var bg = new GameObject("Background", typeof(RectTransform)).GetComponent<RectTransform>();
            bg.SetParent(root, false);
            bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one;
            bg.offsetMin = bg.offsetMax = Vector2.zero;
            _background = bg.gameObject.AddComponent<Image>();
            _background.color = new Color(0f, 0f, 0f, 0f);
            _background.raycastTarget = true; // swallow clicks to the game

            // Fixed 1920x1080 stage, centred, like the name tag.
            var stage = new GameObject("Stage", typeof(RectTransform)).GetComponent<RectTransform>();
            stage.SetParent(root, false);
            stage.anchorMin = stage.anchorMax = new Vector2(0.5f, 0.5f);
            stage.sizeDelta = new Vector2(1920f, 1080f);

            var titleFont = Resources.Load<Font>("Fonts/KyrillaSansSerif-Black");
            _title = HudUi.Rect("Title", stage, 560f, 360f, 800f, 100f).gameObject.AddComponent<Text>();
            _title.font = titleFont ? titleFont : HudUi.Font;
            _title.fontSize = TitleSize;
            _title.color = HudUi.TextColor;
            _title.alignment = TextAnchor.MiddleCenter;
            _title.horizontalOverflow = HorizontalWrapMode.Overflow;
            _title.verticalOverflow = VerticalWrapMode.Overflow;
            _title.raycastTarget = false;
            _title.text = "";

            _rows = new[]
            {
                MakeRow(stage, 0, "{ESC}", "RESUME", Resume),
                MakeRow(stage, 1, "{M}", "MAIN MENU", ToMainMenu),
                MakeRow(stage, 2, "{Q}", "EXIT", Exit),
            };
        }

        Row MakeRow(RectTransform stage, int index, string key, string label, System.Action action)
        {
            float y = RowY0 + index * RowGap;
            var rt = HudUi.Rect("Row_" + label, stage, RowX, y, KeyW + LabelW - _line, RowH);
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var button = rt.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => action());
            rt.gameObject.AddComponent<HoverFlag>().Changed = h =>
            {
                if (h) { _hover = index; _selected = index; }
                else if (_hover == index) _hover = -1;
            };

            var row = new Row { action = action };
            float lx = KeyW - _line; // boxes share their middle edge
            row.keyFill = HudUi.Fill("KeyFill", rt, 0f, 0f, KeyW, RowH);
            row.labelFill = HudUi.Fill("LabelFill", rt, lx, 0f, LabelW, RowH);
            row.keyBox = HudUi.Box("Key", rt, 0f, 0f, KeyW, RowH, _line, false);
            row.labelBox = HudUi.Box("Label", rt, lx, 0f, LabelW, RowH, _line, false);
            row.key = HudUi.Label("KeyText", rt, 0f, 0f, KeyW, RowH, BodySize, out _);
            row.key.text = key;
            row.label = HudUi.Label("LabelText", rt, lx, 0f, LabelW, RowH, BodySize, out row.mask);
            row.label.text = label;
            return row;
        }

        // ---------- Run ----------

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);
            _t += dt;

            if (_closeT < 0f && _t > 0.1f)
            {
                if (PausePressed()) Resume();
                else if (KeyDown(Key.Q)) Exit();
                else if (KeyDown(Key.M)) ToMainMenu();
                else if (KeyDown(Key.UpArrow) || KeyDown(Key.W)) _selected = (_selected + _rows.Length - 1) % _rows.Length;
                else if (KeyDown(Key.DownArrow) || KeyDown(Key.S)) _selected = (_selected + 1) % _rows.Length;
                else if (Confirm()) _rows[_selected].action();
            }

            if (_closeT >= 0f)
            {
                _closeT += dt;
                if (_closeT > 0.22f) { Destroy(gameObject); return; }
            }
            Animate();
        }

        void Animate()
        {
            float t = _t;
            float close = _closeT >= 0f ? HudUi.Step(_closeT, 0f, 0.2f) : 0f;
            _group.alpha = 1f - close;
            _group.blocksRaycasts = _closeT < 0f;
            _background.color = new Color(0f, 0f, 0f, 0.72f * HudUi.Step(t, 0f, 0.25f));

            const string title = "PAUSED";
            int n = Mathf.RoundToInt(title.Length * HudUi.Step(t, 0.05f, 0.35f));
            _title.text = title.Substring(0, Mathf.Clamp(n, 0, title.Length));

            for (int i = 0; i < _rows.Length; i++)
            {
                var r = _rows[i];
                float s = 0.15f + i * 0.12f;
                HudUi.DrawPath(r.keyBox, HudUi.Step(t, s, 0.3f));
                HudUi.DrawPath(r.labelBox, HudUi.Step(t, s + 0.15f, 0.35f));
                float keyA = HudUi.Flicker(t, s + 0.1f, 0.3f, 2);
                HudUi.Reveal(r.mask, HudUi.Step(t, s + 0.25f, 0.35f));

                // Selected / hovered: fills in light with dark text (same as the card's close button).
                bool on = i == _selected;
                float fillA = HudUi.Step(t, s, 0.3f);
                var fill = on ? HudUi.LineColor : HudUi.FillColor;
                float k = 1f - Mathf.Exp(-25f * Mathf.Min(Time.unscaledDeltaTime, 0.05f));
                r.keyFill.color = Color.Lerp(r.keyFill.color, new Color(fill.r, fill.g, fill.b, fill.a * fillA), k);
                r.labelFill.color = Color.Lerp(r.labelFill.color, new Color(fill.r, fill.g, fill.b, fill.a * fillA), k);
                var ink = on ? Color.black : Color.white;
                r.key.color = new Color(ink.r, ink.g, ink.b, keyA);
                r.label.color = new Color(ink.r, ink.g, ink.b, 1f);
            }
        }

        public void Resume()
        {
            if (_closeT >= 0f) return;
            _closeT = 0f;
        }

        /// <summary>Close the menu, fade to black and load the title screen; the next run starts fresh.</summary>
        public void ToMainMenu()
        {
            if (_closeT >= 0f || !s_Listener) return;
            _leaving = true;
            s_Leaving = true;
            _closeT = 0f;
            s_Listener.StartCoroutine(LeaveToMainMenu(_prevTimeScale));
        }

        static System.Collections.IEnumerator LeaveToMainMenu(float timeScale)
        {
            // Everything stays frozen and silent while the screen goes black.
            ScreenFade.FadeTo(1f, MainMenuFade);
            yield return new WaitForSecondsRealtime(MainMenuFade + 0.15f);

            LampCutscene.ResetState();
            ScreenSaturation.Set(ScreenSaturation.Source.Posters, 0f);
            KeyInventory.Clear();
            GameInput.Blocked = false;
            Time.timeScale = timeScale > 0f ? timeScale : 1f;
            AudioListener.pause = false;
            s_Leaving = false;
            UnityEngine.SceneManagement.SceneManager.LoadScene(MainMenuScene);
        }

        public void Exit()
        {
            if (_closeT >= 0f) return;
            _quitting = true;
            _closeT = 0f;
            Time.timeScale = 1f;
            AudioListener.pause = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------- Input ----------

#if ENABLE_INPUT_SYSTEM
        static bool KeyDown(Key k) => Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame;

        static bool Confirm() =>
            (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame
                                         || Keyboard.current.numpadEnterKey.wasPressedThisFrame
                                         || Keyboard.current.spaceKey.wasPressedThisFrame))
            || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
#else
        enum Key { Q, M, UpArrow, W, DownArrow, S }

        static bool KeyDown(Key k) => Input.GetKeyDown(k switch
        {
            Key.Q => KeyCode.Q, Key.M => KeyCode.M, Key.UpArrow => KeyCode.UpArrow, Key.W => KeyCode.W,
            Key.DownArrow => KeyCode.DownArrow, _ => KeyCode.S,
        });

        static bool Confirm() => Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space);
#endif

        class HoverFlag : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public System.Action<bool> Changed;
            public void OnPointerEnter(PointerEventData e) => Changed?.Invoke(true);
            public void OnPointerExit(PointerEventData e) => Changed?.Invoke(false);
        }
    }
}
