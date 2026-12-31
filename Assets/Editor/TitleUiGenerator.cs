#if UNITY_EDITOR
using System.Linq;
using Framework.UI;
using Framework.SceneManagement;
using Game.Title;
using Game.Progression;
using Game.Characters;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>既存タイトルを保持したまま統合メニューを生成する。</summary>
    public static class TitleUiGenerator
    {
        private const string ThemePath = "Assets/Data/UIThemeSettings.asset";
        private const string RootName = "GeneratedTitleUI";
        private const string CatalogPath = "Assets/Data/Characters/Profiles/CharacterCatalog.asset";

        /// <summary>選択中のCanvasにタイトルUIを生成する。</summary>
        [MenuItem("Tools/Card Games/Setup Title UI")]
        public static void Generate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var canvas = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<Canvas>() : null;
            if (canvas == null) { Debug.LogWarning("タイトルCanvasを選択してください。"); return; }
            if (canvas.transform.Find(RootName) != null) { Debug.Log("生成済みです。既存UIを編集してください。"); return; }
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CatalogPath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && System.IO.Path.GetFileNameWithoutExtension(s.path) == "MatchSetup").ToArray();
            if (catalog == null || scenes.Length != 1) { Debug.LogError("CharacterCatalogと有効なMatchSetupシーン（1件）が必要です。"); return; }
            if (!EditorUtility.DisplayDialog("Title UI", "既存Canvasの直下UIを非表示にして統合タイトルを生成します。", "生成", "キャンセル")) return;
            var theme = GetTheme();
            var oldFont = canvas.GetComponentInChildren<TMP_Text>(true)?.font;
            var oldMenu = canvas.GetComponentInChildren<ProgressionMenu>(true);
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Title UI");
            try
            {
                foreach (Transform child in canvas.transform)
                {
                    if (!(child is RectTransform) || child.GetComponentInChildren<EventSystem>(true) != null) continue;
                    Undo.RecordObject(child.gameObject, "Hide old title");
                    child.gameObject.SetActive(false);
                }
                var root = Rect(RootName, canvas.transform, 0, 0, 1, 1);
                var bg = Undo.AddComponent<Image>(root.gameObject);
                bg.color = theme.Background;
                bg.sprite = theme.BackgroundSprite;
                bg.raycastTarget = false;
                var menu = Undo.AddComponent<ProgressionMenu>(root.gameObject);
                var title = Undo.AddComponent<TitleMenuController>(root.gameObject);
                var coin = Label(Rect("Coin",root,.76f,.90f,.97f,.98f),"COIN  0",34,theme.NumberFont ?? theme.DefaultFont ?? oldFont,theme.Text);
                var logo = Rect("Logo",root,.15f,.72f,.85f,.91f);
                if (theme.Logo != null) { var image = Undo.AddComponent<Image>(logo.gameObject); image.sprite = theme.Logo; image.preserveAspect = true; image.raycastTarget = false; }
                else Label(logo,"鹿人店の遊び時間",76,theme.TitleFont ?? theme.DefaultFont ?? oldFont,theme.Text);
                Label(Rect("Subtitle",root,.15f,.66f,.85f,.72f),"神獣たちと、楽しいひとときを。",30,theme.DefaultFont ?? oldFont,theme.Text);
                var solo = Make(root,"SoloPlay","ひとりで遊ぶ",.12f,.49f,.48f,.64f,theme,oldFont,true,null);
                var loader = Undo.AddComponent<SceneLoadButton>(solo.gameObject);
                var ls = new SerializedObject(loader);
                ls.FindProperty("targetScene").FindPropertyRelative("scenePath").stringValue = scenes[0].path;
                ls.ApplyModifiedProperties();
                UnityEventTools.AddPersistentListener(solo.onClick,loader.LoadScene);
                Make(root,"Online","オンライン / COMING SOON",.52f,.49f,.88f,.64f,theme,oldFont,false,null).interactable=false;
                Make(root,"Gacha","ガチャ",.12f,.35f,.48f,.46f,theme,oldFont,false,menu.OpenGacha);
                Make(root,"Characters","キャラクター図鑑",.52f,.35f,.88f,.46f,theme,oldFont,false,menu.OpenCharacters);
                Make(root,"Designs","デザイン",.12f,.21f,.48f,.32f,theme,oldFont,false,menu.OpenDesigns);
                Make(root,"Achievements","実績 / COMING SOON",.52f,.21f,.88f,.32f,theme,oldFont,false,null).interactable=false;
                Make(root,"Settings","設定 / COMING SOON",.12f,.07f,.48f,.17f,theme,oldFont,false,null).interactable=false;
                Make(root,"Quit","終了",.52f,.07f,.88f,.17f,theme,oldFont,false,title.QuitGame);
                var so = new SerializedObject(menu);
                if (oldMenu != null) EditorUtility.CopySerialized(oldMenu,menu);
                so.Update();
                so.FindProperty("catalog").objectReferenceValue=catalog;
                so.FindProperty("canvas").objectReferenceValue=canvas;
                so.FindProperty("coinLabel").objectReferenceValue=coin;
                so.FindProperty("font").objectReferenceValue=theme.DefaultFont ?? oldFont;
                so.FindProperty("background").colorValue=theme.Background;
                so.FindProperty("surface").colorValue=theme.Panel;
                so.FindProperty("gold").colorValue=theme.Primary;
                so.ApplyModifiedProperties();
                menu.enabled=true;
                var es = canvas.gameObject.scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<EventSystem>(true)).FirstOrDefault();
                if(es != null) { Undo.RecordObject(es,"Set initial focus"); es.firstSelectedGameObject=solo.gameObject; }
                else Debug.LogWarning("既存EventSystemがありません。InControlのEventSystemを設定してください。");
                EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
                Undo.CollapseUndoOperations(group);
                Selection.activeGameObject=root.gameObject;
            }
            catch(System.Exception e) { Undo.RevertAllDownToGroup(group); Debug.LogException(e); }
        }

        /// <summary>共有テーマを取得し、未作成なら作成する。</summary>
        private static UIThemeSettings GetTheme()
        {
            var theme=AssetDatabase.LoadAssetAtPath<UIThemeSettings>(ThemePath);
            if(theme!=null)return theme;
            if(!AssetDatabase.IsValidFolder("Assets/Data"))AssetDatabase.CreateFolder("Assets","Data");
            theme=ScriptableObject.CreateInstance<UIThemeSettings>();
            AssetDatabase.CreateAsset(theme,ThemePath);
            AssetDatabase.SaveAssets();
            return theme;
        }

        /// <summary>アンカーで配置するUIオブジェクトを作成する。</summary>
        private static RectTransform Rect(string name,Transform parent,float x,float y,float right,float top)
        {
            var go=new GameObject(name,typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go,"Create title UI");
            Undo.SetTransformParent(go.transform,parent,"Parent title UI");
            go.layer=parent.gameObject.layer;
            var rect=(RectTransform)go.transform;
            rect.localScale=Vector3.one; rect.localRotation=Quaternion.identity;
            rect.anchorMin=new Vector2(x,y); rect.anchorMax=new Vector2(right,top);
            rect.offsetMin=Vector2.zero; rect.offsetMax=Vector2.zero;
            return rect;
        }

        /// <summary>自動縮小するラベルを作成する。</summary>
        private static TMP_Text Label(RectTransform rect,string value,float size,TMP_FontAsset font,Color color)
        {
            var label=Undo.AddComponent<TextMeshProUGUI>(rect.gameObject);
            if(font!=null)label.font=font;
            label.text=value; label.color=color; label.fontSize=size;
            label.enableAutoSizing=true; label.fontSizeMin=12; label.fontSizeMax=size;
            label.alignment=TextAlignmentOptions.Center; label.raycastTarget=false;
            return label;
        }

        /// <summary>テーマ色と永続イベントを設定したボタンを作成する。</summary>
        private static Button Make(Transform parent,string name,string text,float x,float y,float right,float top,UIThemeSettings theme,TMP_FontAsset fallback,bool primary,UnityAction action)
        {
            var rect=Rect(name,parent,x,y,right,top);
            var image=Undo.AddComponent<Image>(rect.gameObject);
            image.color=Color.white;
            var button=Undo.AddComponent<Button>(rect.gameObject);
            button.targetGraphic=image;
            var colors=button.colors;
            colors.normalColor=primary?theme.Primary:theme.Panel;
            colors.highlightedColor=primary?theme.Selected:Color.Lerp(theme.Panel,theme.Selected,.22f); colors.selectedColor=colors.highlightedColor;
            colors.pressedColor=primary?theme.Primary:colors.highlightedColor; colors.disabledColor=theme.Disabled;
            button.colors=colors;
            Label(Rect("Label",rect,.03f,.05f,.97f,.95f),text,38,theme.ButtonFont??theme.DefaultFont??fallback,primary?theme.ButtonText:theme.Text);
            if(action!=null)UnityEventTools.AddPersistentListener(button.onClick,action);
            return button;
        }
    }
}
#endif
