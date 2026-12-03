#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChasingLight.EditorTools
{
    /// <summary>
    /// Dựng Assets/Scenes/Boot.unity (loading screen) và đặt làm scene index 0.
    /// Menu: Chasing Light/Create Boot Scene. Tự chạy một lần nếu chưa có Boot.unity.
    /// Có thể thay Background / thiết kế thanh loading ngay trong Inspector sau khi dựng.
    /// </summary>
    public static class BootSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Boot.unity";

        [InitializeOnLoadMethod]
        private static void AutoCreateOnce()
        {
            if (File.Exists(ScenePath)) return;
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(ScenePath) && !EditorApplication.isPlayingOrWillChangePlaymode)
                    Build(false);
            };
        }

        [MenuItem("Chasing Light/Create Boot Scene")]
        private static void Menu()
        {
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Boot Scene", "Boot.unity đã tồn tại. Dựng lại sẽ ghi đè mọi chỉnh sửa. Tiếp tục?", "Ghi đè", "Huỷ"))
                return;
            Build(true);
        }

        private static void Build(bool interactive)
        {
            if (interactive && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera (Canvas overlay không bắt buộc, nhưng tránh cảnh báo "No cameras rendering")
            var camGo = new GameObject("Main Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.08f, 0.06f);
            cam.orthographic = true;
            camGo.tag = "MainCamera";

            // Canvas
            var canvasGo = new GameObject("BootCanvas", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Background (thay sprite tại đây)
            var bg = CreateImage("Background", canvasGo.transform, null, new Color(0.10f, 0.16f, 0.12f));
            Stretch(bg.rectTransform);
            bg.raycastTarget = false;
            var bgFitter = bg.gameObject.AddComponent<AspectRatioFitter>();
            bgFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            bgFitter.aspectRatio = 16f / 9f;
            // Anchor giữa để EnvelopeParent hoạt động
            bg.rectTransform.anchorMin = bg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            bg.rectTransform.sizeDelta = new Vector2(1920, 1080);

            // Overlay tối nhẹ phía dưới để chữ dễ đọc
            var shade = CreateImage("BottomShade", canvasGo.transform, null, new Color(0, 0, 0, 0.35f));
            shade.rectTransform.anchorMin = new Vector2(0, 0);
            shade.rectTransform.anchorMax = new Vector2(1, 0.25f);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            shade.raycastTarget = false;

            // Logo / tiêu đề (thay bằng sprite logo nếu có)
            var logo = CreateImage("Logo", canvasGo.transform, null, new Color(1, 1, 1, 0));
            SetRect(logo.rectTransform, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(900, 420), Vector2.zero);
            logo.preserveAspect = true;
            logo.raycastTarget = false;

            var title = CreateText("TitleText", logo.transform, "CHASING LIGHT", 120, FontStyles.Bold, new Color(1f, 0.85f, 0.3f));
            Stretch(title.rectTransform);
            title.alignment = TextAlignmentOptions.Center;

            // Thanh loading
            var barSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            var frame = CreateImage("LoadingBar", canvasGo.transform, barSprite, new Color(0.96f, 0.96f, 0.98f));
            frame.type = Image.Type.Sliced;
            SetRect(frame.rectTransform, new Vector2(0.5f, 0.12f), new Vector2(0.5f, 0.12f), new Vector2(1000, 64), Vector2.zero);
            frame.raycastTarget = false;

            var track = CreateImage("Track", frame.transform, barSprite, new Color(0.12f, 0.14f, 0.22f));
            track.type = Image.Type.Sliced;
            track.rectTransform.anchorMin = Vector2.zero;
            track.rectTransform.anchorMax = Vector2.one;
            track.rectTransform.offsetMin = new Vector2(8, 8);
            track.rectTransform.offsetMax = new Vector2(-8, -8);
            track.raycastTarget = false;

            var fillImg = CreateImage("Fill", track.transform, barSprite, new Color(0.25f, 0.55f, 1f));
            fillImg.type = Image.Type.Sliced;
            fillImg.rectTransform.anchorMin = new Vector2(0, 0);
            fillImg.rectTransform.anchorMax = new Vector2(0, 1); // x được BootController điều khiển
            fillImg.rectTransform.offsetMin = fillImg.rectTransform.offsetMax = Vector2.zero;
            fillImg.raycastTarget = false;

            // CatHead: vị trí gắn đầu mèo, chạy theo đầu thanh. Thay sprite "Source Image" bằng đầu mèo,
            // chỉnh Width/Height và Pos Y để nhô lên khỏi thanh như mẫu.
            var knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var knob = CreateImage("CatHead", frame.transform, knobSprite, new Color(0.1f, 0.1f, 0.12f));
            var knobRt = knob.rectTransform;
            knobRt.SetParent(track.transform, false);
            knobRt.anchorMin = new Vector2(0, 0.5f);
            knobRt.anchorMax = new Vector2(0, 0.5f);
            knobRt.pivot = new Vector2(0.5f, 0.5f);
            knobRt.sizeDelta = new Vector2(110, 110);
            knobRt.anchoredPosition = Vector2.zero;
            knob.preserveAspect = true;
            knob.raycastTarget = false;

            // Text
            var percent = CreateText("PercentText", canvasGo.transform, "0%", 36, FontStyles.Bold, Color.white);
            SetRect(percent.rectTransform, new Vector2(0.5f, 0.12f), new Vector2(0.5f, 0.12f), new Vector2(300, 50), new Vector2(0, 70));
            percent.alignment = TextAlignmentOptions.Center;

            var tip = CreateText("TipText", canvasGo.transform, "", 24, FontStyles.Normal, new Color(1, 1, 1, 0.75f));
            SetRect(tip.rectTransform, new Vector2(0.5f, 0.04f), new Vector2(0.5f, 0.04f), new Vector2(1400, 40), Vector2.zero);
            tip.alignment = TextAlignmentOptions.Center;

            // Services + Controller
            var root = new GameObject("BootController");
            var auth = root.AddComponent<AuthService>();
            var authSo = new SerializedObject(auth);
            authSo.FindProperty("_config").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AuthConfig>("Assets/Resources/AuthConfig.asset");
            authSo.ApplyModifiedPropertiesWithoutUndo();

            var boot = root.AddComponent<BootController>();
            var so = new SerializedObject(boot);
            so.FindProperty("_authService").objectReferenceValue = auth;
            so.FindProperty("_fill").objectReferenceValue = fillImg.rectTransform;
            so.FindProperty("_knob").objectReferenceValue = knobRt;
            so.FindProperty("_percentText").objectReferenceValue = percent;
            so.FindProperty("_tipText").objectReferenceValue = tip;
            so.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterAsFirstScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[BootSceneBuilder] Đã tạo " + ScenePath + " và đặt làm scene index 0.");
        }

        private static void RegisterAsFirstScene()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == ScenePath);
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ── Helpers ──────────────────────────────────────────────────────────

        private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            return img;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, FontStyles style, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.raycastTarget = false;
            return t;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static void SetRect(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 size, Vector2 pos)
        {
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }
    }
}
#endif

