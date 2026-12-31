#if UNITY_EDITOR
using Game.Characters;
using Game.Progression;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>既存タイトルに編集可能なガチャ・図鑑ボタンとコインラベルを追加する。</summary>
    public static class ProgressionEditorTools
    {
        private const string CatalogPath = "Assets/Data/Characters/Profiles/CharacterCatalog.asset";

        /// <summary>既存カタログのInspectorを開き、順番やガチャ設定を編集する。</summary>
        [MenuItem("Tools/Card Games/Open Character Catalog")]
        public static void OpenCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CatalogPath);
            if (catalog == null) { EditorUtility.DisplayDialog("Character Catalog","先にCreate Character Catalogを実行してください。","OK"); return; }
            Selection.activeObject = catalog;
            EditorGUIUtility.PingObject(catalog);
        }

        /// <summary>開いているタイトルシーンのCanvasへ補助UIを一度だけ生成する。</summary>
        [MenuItem("Tools/Card Games/Setup Progression UI")]
        public static void Generate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var canvas = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<Canvas>() : null;
            if (canvas == null)
            {
                EditorUtility.DisplayDialog("Progression","タイトルシーンのCanvasをHierarchyで選択してください。","OK");
                return;
            }
            if (canvas.transform.Find("GeneratedProgressionMenu") != null)
            {
                Selection.activeGameObject = canvas.transform.Find("GeneratedProgressionMenu").gameObject;
                Debug.Log("Progression UIは作成済みです。");
                return;
            }
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CatalogPath);
            if (catalog == null)
            {
                EditorUtility.DisplayDialog("Progression","先にCreate Character Catalogを実行してください。","OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("Progression","既存のタイトルは変更せず、右側にガチャ・図鑑・デザインとコイン表示を追加します。","生成","キャンセル")) return;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Progression UI");
            try
            {
                var existingText = canvas.GetComponentInChildren<TMP_Text>(true);
                TMP_FontAsset font = existingText != null ? existingText.font : null;
                var root = Rect("GeneratedProgressionMenu",canvas.transform,new Vector2(.73f,.32f),new Vector2(.97f,.78f));
                var controller = Undo.AddComponent<ProgressionMenu>(root.gameObject);
                var label = Label(Rect("Coin",root,new Vector2(0,.76f),Vector2.one),"COIN  0",34,font,Color.white);
                // 文字の背面は別オブジェクトにし、既存タイトルの配色を妨げない。
                var bg = Rect("CoinBackground",root,new Vector2(0,.76f),Vector2.one);
                bg.SetAsFirstSibling();
                bg.gameObject.AddComponent<Image>().color = new Color32(28,49,40,255);
                ButtonAt(root,"ガチャ",.50f,.71f,controller.OpenGacha,font);
                ButtonAt(root,"キャラクター図鑑",.25f,.46f,controller.OpenCharacters,font);
                ButtonAt(root,"デザイン",0,.21f,controller.OpenDesigns,font);
                var serialized = new SerializedObject(controller);
                serialized.FindProperty("catalog").objectReferenceValue = catalog;
                serialized.FindProperty("canvas").objectReferenceValue = canvas;
                serialized.FindProperty("coinLabel").objectReferenceValue = label;
                serialized.FindProperty("font").objectReferenceValue = font;
                serialized.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
                Undo.CollapseUndoOperations(group);
                Selection.activeGameObject = root.gameObject;
            }
            catch (System.Exception exception)
            {
                Undo.RevertAllDownToGroup(group);
                Debug.LogException(exception);
            }
        }

        private static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max)
        {
            var go=new GameObject(name,typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go,"Create Progression UI");
            Undo.SetTransformParent(go.transform,parent,"Parent Progression UI");
            go.layer=parent.gameObject.layer;
            var rect=(RectTransform)go.transform;
            rect.localScale=Vector3.one;rect.localRotation=Quaternion.identity;
            rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=Vector2.zero;rect.offsetMax=Vector2.zero;
            return rect;
        }

        private static TMP_Text Label(RectTransform rect,string text,float size,TMP_FontAsset font,Color color)
        {
            var label=Undo.AddComponent<TextMeshProUGUI>(rect.gameObject);
            if(font!=null)label.font=font;
            label.text=text;label.fontSize=size;label.enableAutoSizing=true;label.fontSizeMin=12;label.fontSizeMax=size;
            label.color=color;label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;
            return label;
        }

        private static void ButtonAt(Transform parent,string text,float min,float max,UnityAction action,TMP_FontAsset font)
        {
            var rect=Rect(text,parent,new Vector2(0,min),new Vector2(1,max));
            var image=Undo.AddComponent<Image>(rect.gameObject);image.color=new Color32(220,190,124,255);
            var button=Undo.AddComponent<Button>(rect.gameObject);button.targetGraphic=image;
            Label(Rect("Label",rect,Vector2.zero,Vector2.one),text,30,font,new Color32(28,49,40,255));
            UnityEventTools.AddPersistentListener(button.onClick,action);
        }

        /// <summary>明示的な確認後にのみ、開発用コインを現在のセーブへ追加する。</summary>
        [MenuItem("Tools/Card Games/Add Test Coins (Writes Save)")]
        public static void AddTestCoins()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CatalogPath);
            if(catalog==null||catalog.DebugCoinGrant<=0)
            { EditorUtility.DisplayDialog("Test Coins","CharacterCatalogのDebug Coin Grantを確認してください。","OK"); return; }
            if(!EditorUtility.DisplayDialog("Test Coins",
                "現在のplayer-progress.es3に "+catalog.DebugCoinGrant+" コインを追加します。実セーブを変更してよいですか？",
                "追加","キャンセル"))return;
            try
            {
                long balance=Framework.Match.CoinWallet.Claim("debug:"+System.Guid.NewGuid().ToString("N"),catalog.DebugCoinGrant);
                foreach(var menu in Object.FindObjectsByType<ProgressionMenu>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                    if(Application.isPlaying)menu.RefreshWallet();
                Debug.Log("Test coins added. Balance: "+balance);
            }
            catch(System.Exception exception){Debug.LogException(exception);}
        }

        /// <summary>セーブを書き換えずに純粋な抽選・表示順ロジックをテストする。</summary>
        [MenuItem("Tools/Card Games/Test Progression (No Save)")]
        public static void Test() => ProgressionSelfTest.Run();
    }
}
#endif
