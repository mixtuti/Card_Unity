#if UNITY_EDITOR
using System.Collections.Generic;
using Game.Characters;
using Game.Match;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>既存の対戦設定シーンに編集可能なUIを生成する。</summary>
    public static class MatchSetupUiGenerator
    {
        private static readonly Color Background = new Color32(28, 49, 40, 255);
        private static readonly Color Surface = new Color32(53, 78, 64, 255);
        private static readonly Color Gold = new Color32(220, 190, 124, 255);

        /// <summary>選択済みのコントローラーに生成したUIを接続する。</summary>
        [MenuItem("Tools/Card Games/Setup Match Selection UI")]
        public static void Generate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var controller = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<MatchSetupController>() : null;
            if (controller == null) controller = Object.FindFirstObjectByType<MatchSetupController>(FindObjectsInactive.Include);
            if (controller == null || controller.GetComponentInParent<Canvas>() == null)
            {
                EditorUtility.DisplayDialog("Match Setup", "Canvas内のMatchSetupControllerを選択してください。", "OK");
                return;
            }
            var serialized = new SerializedObject(controller);
            if (serialized.FindProperty("catalog").objectReferenceValue == null)
            {
                var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>("Assets/Data/Characters/Profiles/CharacterCatalog.asset");
                if (catalog == null) { EditorUtility.DisplayDialog("Match Setup", "先にCreate Character Catalogを実行してください。", "OK"); return; }
            }
            if (!EditorUtility.DisplayDialog("Match Setup", "新しいUIを生成し、現在の3パネルとErrorTextを非表示にします。既存オブジェクトは削除しません。", "生成", "キャンセル")) return;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Generate Match Setup UI");
            try
            {
                Undo.RecordObject(controller, "Connect Match Setup UI");
                foreach (string field in new[] { "rulesPanel", "charactersPanel", "confirmationPanel", "errorText" })
                {
                    var old = serialized.FindProperty(field).objectReferenceValue;
                    GameObject go = old as GameObject;
                    if (old is Component component) go = component.gameObject;
                    if (go != null && go != controller.gameObject && !controller.transform.IsChildOf(go.transform)) { Undo.RecordObject(go, "Hide old UI"); go.SetActive(false); }
                }
                var canvas = controller.GetComponentInParent<Canvas>();
                var previous = canvas.transform.Find("GeneratedMatchSetup");
                if (previous != null) { Undo.RecordObject(previous.gameObject, "Hide previous generated UI"); previous.gameObject.SetActive(false); Undo.RecordObject(previous.gameObject, "Rename previous UI"); previous.name = "GeneratedMatchSetup_Backup"; }
                var root = Rect("GeneratedMatchSetup", canvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                root.gameObject.AddComponent<Image>().color = Background;
                var rules = Page(root, "RulesPanel", "ルール設定");
                var characters = Page(root, "CharactersPanel", "キャラクター選択");
                var confirm = Page(root, "ConfirmationPanel", "対戦内容の確認");
                ToggleRow(rules, "CPU観戦", false, controller.SetSpectator, .83f);
                ChoiceRow(rules, "最大局数", new[] {4,8,12,16,24}, 8, controller, true, .72f);
                ChoiceRow(rules, "初期所持点", new[] {10,20,30,50}, 20, controller, false, .61f);
                ToggleRow(rules, "固有能力", true, controller.SetAbilities, .50f);
                ToggleRow(rules, "連携能力", true, controller.SetBonds, .42f);
                ToggleRow(rules, "ジョーカー", true, controller.SetJoker, .34f);
                ToggleRow(rules, "レイズ", true, controller.SetRaise, .26f);
                ToggleRow(rules, "役倍率", true, controller.SetMultiplier, .18f);
                ButtonAt(rules, "キャラクター選択へ", .55f, .95f, controller.ShowCharacters);
                var seats = new TMP_Dropdown[4];
                for (int i = 0; i < 4; i++)
                {
                    float y = .80f - i * .17f;
                    Label(Rect("SeatLabel" + i, characters, new Vector2(.08f,y-.045f), new Vector2(.34f,y+.045f), Vector2.zero, Vector2.zero), "席 " + (i+1), 30);
                    seats[i] = Dropdown(characters, "Player"+(i+1)+"Dropdown", new Vector2(.36f,y-.05f), new Vector2(.92f,y+.05f));
                }
                ButtonAt(characters, "戻る", .05f, .35f, controller.ShowRules);
                ButtonAt(characters, "対戦確認へ", .55f, .95f, controller.Confirm);
                var summary = Label(Rect("ConfirmationText", confirm, new Vector2(.08f,.19f), new Vector2(.92f,.86f), Vector2.zero, Vector2.zero), "", 34);
                summary.alignment = TextAlignmentOptions.TopLeft;
                ButtonAt(confirm, "戻る", .05f, .35f, controller.ShowCharacters);
                ButtonAt(confirm, "ゲーム開始", .55f, .95f, controller.BeginMatch);
                var error = Label(Rect("ErrorText", root, new Vector2(.05f,.005f), new Vector2(.95f,.065f), Vector2.zero, Vector2.zero), "", 26);
                error.color = new Color32(255,155,140,255);
                if (serialized.FindProperty("catalog").objectReferenceValue == null) serialized.FindProperty("catalog").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CharacterCatalog>("Assets/Data/Characters/Profiles/CharacterCatalog.asset");
                serialized.FindProperty("rulesPanel").objectReferenceValue = rules.gameObject;
                serialized.FindProperty("charactersPanel").objectReferenceValue = characters.gameObject;
                serialized.FindProperty("confirmationPanel").objectReferenceValue = confirm.gameObject;
                serialized.FindProperty("confirmationText").objectReferenceValue = summary;
                serialized.FindProperty("errorText").objectReferenceValue = error;
                var array = serialized.FindProperty("seatDropdowns");
                array.arraySize = 4;
                for (int i=0;i<4;i++) array.GetArrayElementAtIndex(i).objectReferenceValue = seats[i];
                serialized.ApplyModifiedProperties();
                characters.gameObject.SetActive(false);
                confirm.gameObject.SetActive(false);
                EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
                Undo.CollapseUndoOperations(group);
                Selection.activeGameObject = root.gameObject;
            }
            catch (System.Exception exception) { Undo.RevertAllDownToGroup(group); Debug.LogException(exception); }
        }

        // アンカー基準で配置し、解像度変更に追従させる。
        private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Create setup UI");
            Undo.SetTransformParent(go.transform, parent, "Parent setup UI");
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = offsetMin; rect.offsetMax = offsetMax;
            return rect;
        }
        private static TextMeshProUGUI Label(RectTransform rect, string text, float size)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text; label.fontSize = size; label.enableAutoSizing = true; label.fontSizeMin = 14; label.fontSizeMax = size;
            label.alignment = TextAlignmentOptions.Center; label.color = Color.white; label.raycastTarget = false;
            return label;
        }
        private static RectTransform Page(Transform parent, string name, string title)
        {
            var page = Rect(name,parent,new Vector2(.18f,.075f),new Vector2(.82f,.96f),Vector2.zero,Vector2.zero);
            page.gameObject.AddComponent<Image>().color = Surface;
            Label(Rect("Title",page,new Vector2(.05f,.89f),new Vector2(.95f,.99f),Vector2.zero,Vector2.zero),title,44).color = Gold;
            return page;
        }
        private static Button ButtonAt(RectTransform parent,string text,float left,float right,UnityAction action)
        {
            var rect = Rect(text,parent,new Vector2(left,.035f),new Vector2(right,.115f),Vector2.zero,Vector2.zero);
            var image = rect.gameObject.AddComponent<Image>(); image.color = Gold;
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            Label(Rect("Label",rect,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero),text,30).color = Background;
            UnityEventTools.AddPersistentListener(button.onClick,action);
            return button;
        }
        private static void ToggleRow(RectTransform parent,string text,bool initial,UnityAction<bool> action,float y)
        {
            var rect = Rect(text,parent,new Vector2(.12f,y-.035f),new Vector2(.88f,y+.035f),Vector2.zero,Vector2.zero);
            var toggle = rect.gameObject.AddComponent<Toggle>();
            var bg = Rect("Box",rect,new Vector2(0,.5f),new Vector2(0,.5f),new Vector2(0,-20),new Vector2(40,20)).gameObject.AddComponent<Image>(); bg.color = Background;
            var mark = Rect("Check",bg.transform,Vector2.zero,Vector2.one,new Vector2(7,7),new Vector2(-7,-7)).gameObject.AddComponent<Image>(); mark.color = Gold; mark.raycastTarget = false;
            toggle.targetGraphic = bg; toggle.graphic = mark; toggle.isOn = initial;
            var label = Label(Rect("Label",rect,Vector2.zero,Vector2.one,new Vector2(56,0),Vector2.zero),text,30); label.alignment = TextAlignmentOptions.MidlineLeft;
            UnityEventTools.AddPersistentListener(toggle.onValueChanged,action);
        }
        private static void ChoiceRow(RectTransform parent,string text,int[] values,int initial,MatchSetupController controller,bool isRounds,float y)
        {
            Label(Rect("Label",parent,new Vector2(.08f,y-.04f),new Vector2(.33f,y+.04f),Vector2.zero,Vector2.zero),text,30);
            var row = Rect(text,parent,new Vector2(.35f,y-.04f),new Vector2(.92f,y+.04f),Vector2.zero,Vector2.zero);
            var group = row.gameObject.AddComponent<ToggleGroup>();
            group.allowSwitchOff = true;
            for (int i=0;i<values.Length;i++)
            {
                var cell = Rect("Value"+values[i],row,new Vector2((float)i/values.Length,0),new Vector2((float)(i+1)/values.Length,1),new Vector2(3,0),new Vector2(-3,0));
                var bg = cell.gameObject.AddComponent<Image>(); bg.color = Background;
                var toggle = cell.gameObject.AddComponent<Toggle>(); toggle.targetGraphic = bg; toggle.group = group;
                var mark = Rect("Selected",cell,Vector2.zero,Vector2.one,new Vector2(3,3),new Vector2(-3,-3)).gameObject.AddComponent<Image>(); mark.color = new Color32(110,115,70,255); mark.raycastTarget = false; toggle.graphic = mark;
                Label(Rect("Label",cell,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero),values[i].ToString(),28);
                toggle.isOn = values[i]==initial;
                // 選択解除では設定を変更しない。専用の永続イベントを使用する。
                var binding = Undo.AddComponent<MatchSetupIntChoice>(cell.gameObject);
                binding.Configure(controller,isRounds,values[i]);
                EditorUtility.SetDirty(binding);
                UnityEventTools.AddPersistentListener(toggle.onValueChanged,binding.Apply);
            }
            group.allowSwitchOff = false;
        }
        private static TMP_Dropdown Dropdown(Transform parent,string name,Vector2 min,Vector2 max)
        {
            // TMP標準テンプレートを利用し、スクロールと選択イベントを維持する。
            var go = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
            Undo.RegisterCreatedObjectUndo(go,"Create dropdown"); Undo.SetTransformParent(go.transform,parent,"Parent dropdown");
            go.name=name; var rect=(RectTransform)go.transform; rect.localScale=Vector3.one; rect.anchorMin=min; rect.anchorMax=max; rect.offsetMin=Vector2.zero; rect.offsetMax=Vector2.zero;
            var dropdown=go.GetComponent<TMP_Dropdown>(); dropdown.ClearOptions(); dropdown.AddOptions(new List<string>{"ランダム"});
            return dropdown;
        }
    }
}
#endif
