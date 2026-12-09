using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Tools > Gaslighting > Build Main Menu Scene
    /// Builds MainMenu.unity from the Figma design ("Slide 16:9 - 2", 1920x1080).
    /// All positions below are Figma frame coordinates (top-left origin, pixels): the CENTER of each layer.
    /// </summary>
    public static class MainMenuBuilder
    {
        const string Root = "Assets/Gaslighting";
        const string SpriteDir = Root + "/Sprites/MainMenu";
        const string ScenePath = Root + "/Scenes/MainMenu.unity";
        const string TitleVideoPath = Root + "/Video/TitleIntro.mp4";
        static readonly Vector2 Reference = new(1920, 1080);

        [MenuItem("Tools/Gaslighting/Build Main Menu Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) &&
                !EditorUtility.DisplayDialog("Rebuild main menu?", $"{ScenePath} will be overwritten.", "Rebuild", "Cancel"))
                return;

            ConfigureSprites();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera (only clears to black; everything is drawn by the overlay canvas)
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;

            // Event system (project uses the new Input System only)
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            // Canvas
            var canvasGo = new GameObject("MainMenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var canvasRt = (RectTransform)canvasGo.transform;

            // Black backdrop that fills any aspect ratio
            Stretch(NewImage("Background", canvasRt, null, Color.black, false));

            // Fixed 1920x1080 stage: children use Figma coordinates
            var stage = new GameObject("Stage", typeof(RectTransform)).GetComponent<RectTransform>();
            stage.SetParent(canvasRt, false);
            stage.sizeDelta = Reference;

            // Layer order follows Figma (bottom -> top)
            // Title: recorded Figma shader animation (includes the background glow), plays once then freezes.
            var titleGo = new GameObject("Title_GASLIGHT_Video", typeof(RectTransform), typeof(RawImage), typeof(VideoPlayer));
            titleGo.transform.SetParent(stage, false);
            Stretch((RectTransform)titleGo.transform);
            titleGo.GetComponent<RawImage>().raycastTarget = false;
            var vp = titleGo.GetComponent<VideoPlayer>();
            vp.source = VideoSource.VideoClip;
            vp.clip = AssetDatabase.LoadAssetAtPath<VideoClip>(TitleVideoPath);
            if (!vp.clip) Debug.LogError($"Gaslighting: missing video {TitleVideoPath}");
            vp.playOnAwake = false;
            vp.isLooping = false;
            vp.skipOnDrop = true;
            vp.audioOutputMode = VideoAudioOutputMode.None;
            titleGo.AddComponent<MainMenuTitleVideo>();

            var sign = new GameObject("Sign", typeof(RectTransform)).GetComponent<RectTransform>();
            sign.SetParent(stage, false);
            Stretch(sign);
            var txtEvacuate = Place("Text_Evacuate", sign, "TextEvacuate", 491.44f, 453.19f);
            var txtDragKey = Place("Text_DragKey", sign, "TextDragKey", 491.44f, 549.39f);
            var txtCaution = Place("Text_Caution", sign, "TextCaution", 244.2f, 383.73f);
            var frameMain = Place("Frame_Main", sign, "SignMain", 491.44f, 453.53f);
            var frameBottom = Place("Frame_Bottom", sign, "SignBottom", 491.44f, 549.39f);
            var frameTop = Place("Frame_Top", sign, "SignTop", 254.71f, 383.73f);
            var lineLower = Place("Line_Lower", sign, "SignLineLower", 370.78f, 498.87f);
            var corner = Place("Corner", sign, "SignCorner", 629.64f, 510.61f);
            var lineUpper = Place("Line_Upper", sign, "SignLineUpper", 370.78f, 383.79f);

            var keyBox = Place("KeyBox", stage, "KeyBox", 601.62f, 649.42f);
            var door = Place("Door", stage, "Door", 1492.97f, 170.05f);
            var keyImg = Place("Key", stage, "Key", 601.62f, 649.42f, raycast: true);

            var key = keyImg.gameObject.AddComponent<MainMenuKey>();
            key.target = door;

            // Intro: lines trace themselves in, text reveals (ease in-out), CAUTION flickers twice.
            var intro = canvasGo.AddComponent<MainMenuIntro>();
            intro.key = key;
            intro.steps.Add(Draw(frameTop, Image.FillMethod.Horizontal, (int)Image.OriginHorizontal.Right, 1.2f, 0.55f));
            intro.steps.Add(Flicker(txtCaution, 1.6f, 0.7f));
            intro.steps.Add(Draw(lineUpper, Image.FillMethod.Horizontal, (int)Image.OriginHorizontal.Left, 1.6f, 0.35f));
            intro.steps.Add(Draw(frameMain, Image.FillMethod.Horizontal, (int)Image.OriginHorizontal.Left, 1.85f, 0.7f));
            intro.steps.Add(Reveal(txtEvacuate, 2.3f, 0.9f));
            intro.steps.Add(Draw(lineLower, Image.FillMethod.Horizontal, (int)Image.OriginHorizontal.Left, 2.4f, 0.35f));
            intro.steps.Add(Draw(corner, Image.FillMethod.Vertical, (int)Image.OriginVertical.Top, 2.45f, 0.3f));
            intro.steps.Add(Draw(frameBottom, Image.FillMethod.Horizontal, (int)Image.OriginHorizontal.Left, 2.65f, 0.7f));
            intro.steps.Add(Reveal(txtDragKey, 3.1f, 0.8f));
            intro.steps.Add(Draw(keyBox, Image.FillMethod.Vertical, (int)Image.OriginVertical.Top, 3.2f, 0.6f));
            intro.steps.Add(Draw(door, Image.FillMethod.Vertical, (int)Image.OriginVertical.Bottom, 3.3f, 0.8f));
            intro.steps.Add(Fade(keyImg, 3.7f, 0.5f));

            // Fader (black overlay for fade in/out) — on top of everything
            var faderImg = NewImage("Fader", canvasRt, null, Color.black, true);
            Stretch(faderImg.rectTransform);
            var fader = faderImg.gameObject.AddComponent<CanvasGroup>();

            var controller = canvasGo.AddComponent<MainMenuController>();
            controller.key = key;
            controller.fader = fader;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildFirst(ScenePath);
            Selection.activeGameObject = canvasGo;
            Debug.Log($"Gaslighting: main menu built at {ScenePath} (first scene in Build Settings).");
        }

        static MainMenuIntro.Step Draw(RectTransform rt, Image.FillMethod method, int origin, float start, float duration)
        {
            var img = rt.GetComponent<Image>();
            img.type = Image.Type.Filled;
            img.fillMethod = method;
            img.fillOrigin = origin;
            return new MainMenuIntro.Step { target = img, kind = MainMenuIntro.Kind.Draw, start = start, duration = duration };
        }

        static MainMenuIntro.Step Reveal(RectTransform rt, float start, float duration)
        {
            var step = Draw(rt, Image.FillMethod.Horizontal, (int)Image.OriginHorizontal.Left, start, duration);
            step.kind = MainMenuIntro.Kind.Reveal;
            return step;
        }

        static MainMenuIntro.Step Flicker(RectTransform rt, float start, float duration) =>
            new() { target = rt.GetComponent<Image>(), kind = MainMenuIntro.Kind.Flicker, start = start, duration = duration, flickers = 2 };

        static MainMenuIntro.Step Fade(RectTransform rt, float start, float duration) =>
            new() { target = rt.GetComponent<Image>(), kind = MainMenuIntro.Kind.Fade, start = start, duration = duration };

        static RectTransform Place(string name, RectTransform parent, string sprite, float cx, float cy, bool raycast = false)
        {
            var spr = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/{sprite}.png");
            if (!spr) Debug.LogError($"Gaslighting: missing sprite {SpriteDir}/{sprite}.png");
            var img = NewImage(name, parent, spr, Color.white, raycast);
            img.SetNativeSize();
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); // Figma origin = top-left of the stage
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(cx, -cy);
            return rt;
        }

        static Image NewImage(string name, RectTransform parent, Sprite sprite, Color color, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        static RectTransform Stretch(Graphic g) => Stretch(g.rectTransform);

        static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static void ConfigureSprites()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SpriteDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) continue;
                bool big = ti.assetPath.EndsWith("Title.png") || ti.assetPath.EndsWith("Glow.png");
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = 100;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = 2048;
                ti.textureCompression = big ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
        }

        static void AddSceneToBuildFirst(string path)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
