#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using Framework.Achievements;
using Framework.Achievements.UI;
using Framework.UI;
using Game.Characters;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>既存のタイトル・カタログを壊さず実績UIを導入するEditorツール。</summary>
    public static class AchievementEditorTools
    {
        private const string Root = "Tools/Card Games/Achievements/";
        private const string AssetPath = "Assets/Resources/CardGameAchievements.asset";
        private const string CharacterPath = "Assets/Data/Characters/Profiles/CharacterCatalog.asset";
        private const string ThemePath = "Assets/Data/UIThemeSettings.asset";

        /// <summary>実績カタログの作成と不足した既定実績の追加。既存IDの設定は変更しない。</summary>
        [MenuItem(Root+"Create or Add Default Achievements")]
        public static void CreateDefaults()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var catalog = GetOrCreate();
            Undo.RecordObject(catalog,"Add default achievements");
            if (catalog.Characters==null) catalog.Characters=AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CharacterPath);
            if (catalog.Theme==null) catalog.Theme=AssetDatabase.LoadAssetAtPath<UIThemeSettings>(ThemePath);
            var list=(catalog.Definitions??System.Array.Empty<AchievementDefinition>()).ToList();
            var ids=new HashSet<string>(list.Where(x=>x!=null).Select(x=>x.Id));
            int added=0;
            foreach(var d in AchievementCatalog.BuildDefaults(catalog.Characters))
                if(ids.Add(d.Id)) { list.Add(d); added++; }
            // 旧版の固定説明だけ修正。ユーザーが編集した文言・報酬・IDは上書きしない。
            var oldDraw=list.Find(d=>d!=null&&d.Id=="advanced.Poker.fiveDraw.1"&&d.Description=="通常交換で5枚すべてを交換する");
            if(oldDraw!=null)oldDraw.Description="通常交換・自分の交換系能力で合計5枚以上交換する";
            catalog.Definitions=list.ToArray();
            EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets();
            Selection.activeObject=catalog; EditorGUIUtility.PingObject(catalog);
            Debug.Log("実績カタログ: "+added+" 件追加 / 合計 "+list.Count+" 件");
            if(catalog.Characters==null) Debug.LogWarning("CharacterCatalogをInspectorで登録し、再度このメニューを実行してください。キャラ別実績が追加されます。");
        }

        private static AchievementCatalog GetOrCreate()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<AchievementCatalog>(AssetPath);
            if(catalog!=null)return catalog;
            if(!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets","Resources");
            catalog=ScriptableObject.CreateInstance<AchievementCatalog>();
            catalog.Characters=AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CharacterPath);
            catalog.Theme=AssetDatabase.LoadAssetAtPath<UIThemeSettings>(ThemePath);
            AssetDatabase.CreateAsset(catalog,AssetPath);
            return catalog;
        }

        /// <summary>選択した実績ボタンだけ有効化。選択がCanvasなら既存のAchievementsを検索する。</summary>
        [MenuItem(Root+"Setup Selected Title Button")]
        public static void SetupButton()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var selected=Selection.activeGameObject;
            var button=selected!=null?selected.GetComponent<Button>():null;
            if(button==null && selected!=null)
            {
                var canvas=selected.GetComponentInParent<Canvas>();
                if(canvas!=null)
                {
                    var candidates=canvas.GetComponentsInChildren<Button>(true).Where(b=>b.gameObject.name=="Achievements" && b.gameObject.activeInHierarchy).ToArray();
                    if(candidates.Length==1)button=candidates[0];
                }
            }
            if(button==null) { Debug.LogWarning("タイトルのAchievements（実績）ボタンをHierarchyで直接選択してください。"); return; }
            if(button.onClick.GetPersistentEventCount()>0 && !EditorUtility.DisplayDialog("実績ボタン",
                "このボタンには既存OnClickがあります。既存イベントは削除しません。実績を開く機能を追加しますか？","追加","中止")) return;
            var existing=AssetDatabase.LoadAssetAtPath<AchievementCatalog>(AssetPath);
            if(existing==null) { CreateDefaults(); existing=AssetDatabase.LoadAssetAtPath<AchievementCatalog>(AssetPath); }
            if(existing==null)return;
            Undo.RecordObject(button,"Enable achievement button");
            button.interactable=true;
            var launcher=button.GetComponent<AchievementMenuLauncher>();
            if(launcher==null)launcher=Undo.AddComponent<AchievementMenuLauncher>(button.gameObject);
            var label=button.GetComponentInChildren<TMP_Text>(true);
            if(label!=null)
            {
                Undo.RecordObject(label,"Achievement label"); label.text="実績";
                var so=new SerializedObject(launcher);
                so.FindProperty("fallbackFont").objectReferenceValue=label.font; so.ApplyModifiedProperties();
                if(existing.Font==null && label.font!=null)
                { Undo.RecordObject(existing,"Achievement font"); existing.Font=label.font; EditorUtility.SetDirty(existing); AssetDatabase.SaveAssets(); }
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(button);
            if(label!=null)PrefabUtility.RecordPrefabInstancePropertyModifications(label);
            EditorSceneManager.MarkSceneDirty(button.gameObject.scene);
            Selection.activeGameObject=button.gameObject;
            Debug.Log("実績UIの接続完了。既存タイトルのレイアウトは変更していません。シーンを保存してください。");
        }

        /// <summary>設定の重複、報酬ID、進捗閾値を確認する。実セーブは変更しない。</summary>
        [MenuItem(Root+"Validate Catalog (No Save)")]
        public static void Validate()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<AchievementCatalog>(AssetPath);
            if(catalog==null) { Debug.LogError("実績カタログがありません。");return; }
            var ids=new HashSet<string>(); int errors=0;
            foreach(var d in catalog.Definitions??System.Array.Empty<AchievementDefinition>())
            {
                if(d==null || string.IsNullOrWhiteSpace(d.Id) || !ids.Add(d.Id) || d.Target<=0 || d.Coins<0 ||
                    !AchievementService.TryRewardText(catalog,d,out _))
                { errors++; Debug.LogError("実績設定を確認してください: "+(d!=null?d.Id:"null"),catalog); }
            }
            foreach(var d in (catalog.Definitions??System.Array.Empty<AchievementDefinition>()).Where(d=>d!=null&&d.Event==AchievementEvent.RequiredAchievements))
            {
                var required=d.RequiredIds??System.Array.Empty<string>();
                if(required.Distinct().Count()!=d.Target||required.Any(x=>x==d.Id||!ids.Contains(x)))
                {errors++;Debug.LogError("前提実績に不足・重複があります: "+d.Id,catalog);}
            }
            var legacy=new HashSet<string>();
            foreach(var d in (catalog.Definitions??System.Array.Empty<AchievementDefinition>()).Where(d=>d!=null))
            {
                foreach(string id in d.LegacyIds??System.Array.Empty<string>())
                    if(string.IsNullOrWhiteSpace(id)||ids.Contains(id)||!legacy.Add(id)||d.RewardKind!=AchievementRewardKind.Title)
                    {errors++;Debug.LogError("統合済み旧IDの競合: "+id+" / "+d.Id,catalog);}
                if((d.AdditionalTitleRewardIds?.Length??0)>0 && d.RewardKind!=AchievementRewardKind.Title)
                {errors++;Debug.LogError("追加称号の設定が不正です: "+d.Id,catalog);}
            }
            if(errors==0)Debug.Log("Achievement Catalog Check: PASS");
        }

        [MenuItem(Root+"Test Logic (No Save)")]
        public static void Test() => AchievementSelfTest.Run();

        [MenuItem(Root+"Preview Toast (No Save)")]
        public static void Preview()
        {
            if(!Application.isPlaying) { Debug.LogWarning("Play Modeで実行してください。");return; }
            AchievementToast.Preview();
        }
    }
}
#endif
