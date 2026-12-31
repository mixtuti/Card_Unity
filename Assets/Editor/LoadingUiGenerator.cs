#if UNITY_EDITOR
using System;
using System.Linq;
using Framework.Loading;
using Framework.SceneManagement;
using Framework.UI;
using Framework.UI.Animation;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>常駐ローディング画面とタイトル遷移を設定する。</summary>
    public static class LoadingUiGenerator
    {
        /// <summary>Bootstrapのルートローダーにテーマ付き画面を生成する。</summary>
        [MenuItem("Tools/Card Games/Setup Loading UI")]
        public static void Generate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = EditorSceneManager.GetActiveScene();
            var title = FindScene("Title");
            if (title == null || FindScene("MatchSetup") == null || FindScene("Poker") == null) return;
            if (scene.name != "Bootstrap") { Debug.LogError("Bootstrapシーンを開いてください。"); return; }
            var loaders = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<SceneLoader>(true)).ToArray();
            if (loaders.Length > 1 || (loaders.Length == 1 && loaders[0].transform.parent != null)) { Debug.LogError("SceneLoaderはルートに1個だけ配置してください。"); return; }
            if (!EditorUtility.DisplayDialog("Loading UI", "既存ローディング画面を保持して新しい画面を設定します。", "生成", "キャンセル")) return;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            try
            {
                var theme = AssetDatabase.LoadAssetAtPath<UIThemeSettings>("Assets/Data/UIThemeSettings.asset");
                var loader = loaders.FirstOrDefault();
                if (loader == null)
                {
                    var go = new GameObject("SceneLoader");
                    Undo.RegisterCreatedObjectUndo(go, "Create loader");
                    loader = Undo.AddComponent<SceneLoader>(go);
                }
                var old = loader.transform.Find("GeneratedLoadingCanvas");
                if (old != null) { Debug.LogWarning("生成済みです。既存画面を編集してください。"); return; }
                var settings = new SerializedObject(loader);
                var previous = settings.FindProperty("loadingScreen").objectReferenceValue as LoadingScreen;
                if (previous != null && previous.transform.IsChildOf(loader.transform) && previous.transform != loader.transform)
                {
                    Undo.RecordObject(previous.gameObject, "Hide old loading screen");
                    previous.gameObject.SetActive(false);
                }
                var root = Rect("GeneratedLoadingCanvas", loader.transform, 0, 0, 1, 1);
                var canvas = Undo.AddComponent<Canvas>(root.gameObject);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 32000;
                var scaler = Undo.AddComponent<CanvasScaler>(root.gameObject);
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = .5f;
                Undo.AddComponent<GraphicRaycaster>(root.gameObject);
                var panel = Rect("LoadingPanel", root, 0, 0, 1, 1);
                var bg = Undo.AddComponent<Image>(panel.gameObject);
                bg.color = theme != null ? theme.Background : new Color32(28,50,40,255);
                var cg = Undo.AddComponent<CanvasGroup>(panel.gameObject);
                var screen = Undo.AddComponent<LoadingScreen>(panel.gameObject);
                Color text = theme != null ? theme.Text : new Color32(243,221,176,255);
                Color gold = theme != null ? theme.Primary : new Color32(216,183,117,255);
                Color surface = theme != null ? theme.Panel : new Color32(48,75,60,255);
                var font = theme != null ? theme.DefaultFont : null;
                var logo = Rect("Logo",panel,.2f,.69f,.8f,.9f);
                if (theme != null && theme.Logo != null)
                {
                    var image = Undo.AddComponent<Image>(logo.gameObject);
                    image.sprite = theme.Logo;
                    image.preserveAspect = true;
                    image.raycastTarget = false;
                }
                else Label(logo,"鹿人店の遊び時間",70,theme != null ? theme.TitleFont ?? font : font,text);
                var waveLabel = Label(Rect("LoadingText",panel,.2f,.42f,.8f,.59f),"Now Loading...",60,font,text);
                var wave = Undo.AddComponent<TextWaveAnimator>(waveLabel.gameObject);
                Assign(wave,"targetText",waveLabel);
                Label(Rect("Tip",panel,.15f,.24f,.85f,.36f),"キャラクターの組み合わせで連携能力が発動することがあります。",32,font,text);
                var bar = Rect("Progress",panel,.15f,.12f,.85f,.15f);
                var track = Undo.AddComponent<Image>(bar.gameObject);
                track.color = surface;
                var fill = Rect("Fill",bar,0,0,1,1);
                var fillImage = Undo.AddComponent<Image>(fill.gameObject);
                fillImage.color = gold;
                var slider = Undo.AddComponent<Slider>(bar.gameObject);
                slider.fillRect = fill;
                slider.minValue = 0;
                slider.maxValue = 1;
                slider.interactable = false;
                slider.transition = Selectable.Transition.None;
                var percent = Label(Rect("Percentage",panel,.7f,.16f,.85f,.23f),"0%",40,theme != null ? theme.NumberFont ?? font : font,text);
                var progress = Undo.AddComponent<LoadingProgressBar>(bar.gameObject);
                Assign(progress,"progressSlider",slider);
                Assign(progress,"percentageText",percent);
                Assign(screen,"canvasGroup",cg);
                Assign(screen,"progressBar",progress);
                Assign(screen,"textWaveAnimator",wave);
                settings.Update();
                settings.FindProperty("loadingScreen").objectReferenceValue = screen;
                settings.FindProperty("initialScene").FindPropertyRelative("scenePath").stringValue = title;
                settings.FindProperty("useLoadingScreenOnStartup").boolValue = true;
                settings.ApplyModifiedProperties();
                panel.gameObject.SetActive(false);
                Undo.RecordObject(loader.gameObject,"Enable loader");
                loader.gameObject.SetActive(true);
                Undo.RecordObject(loader,"Enable loader");
                loader.enabled = true;
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(group);
                Selection.activeGameObject = loader.gameObject;
                Debug.Log("Loading UI設定完了。Bootstrapを保存してください。",loader);
            }
            catch (Exception e) { Undo.RevertAllDownToGroup(group); Debug.LogException(e); }
        }

        /// <summary>タイトルのSoloPlayボタンをMatchSetupへ接続する。</summary>
        [MenuItem("Tools/Card Games/Connect Solo Play")]
        public static void ConnectSoloPlay()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = EditorSceneManager.GetActiveScene();
            var target = FindScene("MatchSetup");
            if (target == null) return;
            if (scene.name != "Title") { Debug.LogError("Titleシーンを開いてください。"); return; }
            var selected = Selection.activeGameObject;
            var button = selected != null ? selected.GetComponent<Button>() : null;
            if (button == null)
            {
                var candidates = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Button>(true)).Where(x => x.name == "SoloPlay" && x.gameObject.activeInHierarchy).ToArray();
                if (candidates.Length != 1) { Debug.LogError("SoloPlayボタンを選択してください。"); return; }
                button = candidates[0];
            }
            if (!EditorUtility.DisplayDialog("Solo Play", button.name + " のOnClickをMatchSetupへの遷移に置き換えます。", "接続", "キャンセル")) return;
            var link = button.GetComponent<SceneLoadButton>();
            if (link == null) link = Undo.AddComponent<SceneLoadButton>(button.gameObject);
            var so = new SerializedObject(link);
            so.FindProperty("targetScene").FindPropertyRelative("scenePath").stringValue = target;
            so.FindProperty("useLoadingScreen").boolValue = true;
            so.ApplyModifiedProperties();
            Undo.RecordObject(button,"Connect Solo Play");
            for (int i = button.onClick.GetPersistentEventCount()-1; i >= 0; i--) UnityEventTools.RemovePersistentListener(button.onClick,i);
            UnityEventTools.AddPersistentListener(button.onClick,link.LoadScene);
            button.interactable = true;
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("SoloPlay → " + target,button);
        }

        /// <summary>有効なビルドシーンから一意のパスを取得する。</summary>
        private static string FindScene(string name)
        {
            var matches = EditorBuildSettings.scenes.Where(x => x.enabled && System.IO.Path.GetFileNameWithoutExtension(x.path) == name).ToArray();
            if (matches.Length == 1) return matches[0].path;
            Debug.LogError("Scene Listに有効な " + name + " シーンを1件登録してください。");
            return null;
        }

        /// <summary>参照フィールドをUndo対応で設定する。</summary>
        private static void Assign(UnityEngine.Object owner,string field,UnityEngine.Object value)
        {
            var so = new SerializedObject(owner);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedProperties();
        }

        /// <summary>親のアンカー範囲にUIを生成する。</summary>
        private static RectTransform Rect(string name,Transform parent,float x,float y,float right,float top)
        {
            var go = new GameObject(name,typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go,"Create loading UI");
            Undo.SetTransformParent(go.transform,parent,"Parent loading UI");
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            rect.anchorMin = new Vector2(x,y);
            rect.anchorMax = new Vector2(right,top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>指定フォントと色でラベルを生成する。</summary>
        private static TMP_Text Label(RectTransform rect,string value,float size,TMP_FontAsset font,Color color)
        {
            var label = Undo.AddComponent<TextMeshProUGUI>(rect.gameObject);
            if (font != null) label.font = font;
            label.text = value;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }
    }
}
#endif
