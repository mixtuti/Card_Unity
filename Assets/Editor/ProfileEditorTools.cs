#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Achievements;
using Framework.Audio;
using Framework.Customization;
using Game.Characters;
using Game.Progression;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>既存タイトル・実績カタログを破壊せずプロフィール導線とキャラ別称号を追加。</summary>
    public static class ProfileEditorTools
    {
        private const string Menu="Tools/Card Games/Profile/";
        private const string ItemFolder="Assets/Data/Customization/Items/CharacterTitles";

        [MenuItem(Menu+"1. Generate Character Title Rewards")]
        public static void GenerateTitles()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            var achievements=Resources.Load<AchievementCatalog>(AchievementCatalog.ResourceName);
            var characters=achievements!=null?achievements.Characters:null;
            if(achievements==null||characters==null)
            {
                Debug.LogError("CardGameAchievements の Characters に CharacterCatalog を登録してください。");return;
            }
            var list=characters.GetOrderedCharacters();
            if(list.Count==0){Debug.LogWarning("キャラが未登録です。");return;}
            if(!EditorUtility.DisplayDialog("キャラクター称号",
                list.Count+"キャラに最大"+(list.Count*6)+"件の称号を登録します。同じ条件の実績がある場合は直接報酬に設定します。","追加","キャンセル"))return;
            var custom=Resources.Load<CustomizationCatalog>(CustomizationCatalog.ResourcePath);
            if(custom==null)
            {
                EnsureFolder("Assets/Resources/Customization");
                custom=ScriptableObject.CreateInstance<CustomizationCatalog>();
                AssetDatabase.CreateAsset(custom,"Assets/Resources/Customization/CustomizationCatalog.asset");
            }
            EnsureFolder(ItemFolder);
            var definitions=new List<AchievementDefinition>(achievements.Definitions??Array.Empty<AchievementDefinition>());
            var items=new List<CustomizationItemData>(custom.Items??Array.Empty<CustomizationItemData>());
            var known=AssetDatabase.FindAssets("t:CustomizationItemData")
                .Select(g=>AssetDatabase.LoadAssetAtPath<CustomizationItemData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(x=>x!=null&&!string.IsNullOrEmpty(x.Id)).GroupBy(x=>x.Id).ToDictionary(g=>g.Key,g=>g.Distinct().ToList());
            int addedItems=0,addedDefinitions=0,skipped=0;
            Undo.RecordObject(custom,"Add Character Titles");
            Undo.RecordObject(achievements,"Add Character Title Achievements");
            foreach(var character in list)
            foreach(var spec in Specs(character))
            {
                string id="title.character."+character.CharacterId+"."+spec.Key;
                string achievementId="character.title."+character.CharacterId+"."+spec.Key;
                var matching=definitions.Where(d=>d!=null&&d.Id==achievementId).ToArray();
                if(matching.Length>1||(matching.Length==1&&(matching[0].RewardKind!=AchievementRewardKind.Title||matching[0].RewardId!=id)))
                {skipped++;Debug.LogWarning("実績ID競合: "+achievementId);continue;}
                known.TryGetValue(id,out var assets);
                var registered=items.Where(x=>x!=null&&x.Id==id).ToArray();
                if(registered.Length>1||(assets!=null&&assets.Count>1)){skipped++;Debug.LogWarning("称号ID重複: "+id);continue;}
                var item=registered.FirstOrDefault()??assets?.FirstOrDefault();
                if(item!=null&&(item.Category!=CustomizationCategory.Title||
                    (!string.IsNullOrEmpty(item.RelatedCharacterId)&&item.RelatedCharacterId!=character.CharacterId)))
                {skipped++;Debug.LogWarning("称号ID競合: "+id);continue;}
                if(item==null)
                {
                    item=ScriptableObject.CreateInstance<CustomizationItemData>();
                    item.Id=id;item.Category=CustomizationCategory.Title;item.RelatedCharacterId=character.CharacterId;
                    item.DisplayName=spec.Name;item.Theme="キャラクター称号";
                    item.Description=spec.Description;item.AcquisitionHint="実績報酬："+spec.Description;
                    item.Rarity=spec.Rarity;item.InitiallyOwned=false;item.GachaEligible=false;item.TicketEligible=false;
                    Color accent=character.Appearance!=null?character.Appearance.AccentColor:new Color32(220,190,124,255);
                    item.TitleColor=Color.Lerp(accent,Color.white,.35f);item.TitleColor.a=1;
                    if(spec.Rarity==CustomizationRarity.Legendary)
                    {
                        item.UseTitleGradient=true;item.TitleGradient=new Gradient();
                        item.TitleGradient.SetKeys(new[]{new GradientColorKey(item.TitleColor,0),new GradientColorKey(new Color32(255,220,125,255),1)},
                            new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(1,1)});
                    }
                    string safe=string.Concat(id.Select(c=>char.IsLetterOrDigit(c)||c=='.'||c=='_'||c=='-'?c:'_'));
                    AssetDatabase.CreateAsset(item,AssetDatabase.GenerateUniqueAssetPath(ItemFolder+"/"+safe+".asset"));
                }
                // 既存の表示名、色、条件、取得可否は変更しない。関連IDだけ未設定なら補完。
                if(string.IsNullOrEmpty(item.RelatedCharacterId))
                {Undo.RecordObject(item,"Link Character Title");item.RelatedCharacterId=character.CharacterId;EditorUtility.SetDirty(item);}
                if(!items.Contains(item)){items.Add(item);addedItems++;}
                if(matching.Length==0)
                {
                    var definition = new AchievementDefinition {
                        Id=achievementId,Title=spec.Name,Description=spec.Description,
                        Event=spec.Event,Game=AchievementGame.Any,CharacterId=character.CharacterId,Target=spec.Target,
                        Coins=0,RewardKind=AchievementRewardKind.Title,RewardId=id,
                        RewardLabel=item.DisplayName,Rarity=spec.AchievementRarity,Category=AchievementCategory.Character,
                        Icon=character.Appearance!=null?character.Appearance.NormalIcon:null
                    };
                    var source=AchievementTitleMergeEditor.CharacterSource(definitions,character.CharacterId,spec.Key);
                    if(AchievementTitleMergeEditor.CanAttach(source)&&AchievementTitleMergeEditor.SameCondition(source,definition))
                    {
                        if(!source.TitleRewardIds().Contains(id) || !(source.LegacyIds??Array.Empty<string>()).Contains(achievementId))
                        {
                            AchievementTitleMergeEditor.Attach(source,item,achievementId);
                            if(source.Rarity<definition.Rarity)source.Rarity=definition.Rarity;
                            if(source.Icon==null)source.Icon=definition.Icon;
                            addedDefinitions++;
                        }
                    }
                    else if(!definitions.Any(d=>d!=null&&(d.LegacyIds??Array.Empty<string>()).Contains(achievementId)))
                    {
                        definitions.Add(definition);
                        addedDefinitions++;
                    }
                }
            }
            custom.Items=items.ToArray();achievements.Definitions=definitions.ToArray();
            EditorUtility.SetDirty(custom);EditorUtility.SetDirty(achievements);
            AssetDatabase.SaveAssets();
            Debug.Log("Character Titles: "+addedItems+"称号 / "+addedDefinitions+"実績追加 / "+skipped+"競合スキップ。既存の手動調整は維持。",custom);
            Selection.activeObject=achievements;
        }

        private sealed class Spec
        {
            public string Key,Name,Description;
            public AchievementEvent Event;
            public int Target;
            public CustomizationRarity Rarity;
            public AchievementRarity AchievementRarity;
        }

        /// <summary>初回自動生成用の6段階。生成後は実績カタログのTarget等を調整可能。</summary>
        private static IEnumerable<Spec> Specs(CharacterData c)
        {
            string n=string.IsNullOrWhiteSpace(c.DisplayName)?c.CharacterId:c.DisplayName;
            yield return New("first",n+"と初勝負",n+"で1試合完了する",AchievementEvent.MatchCompleted,1,CustomizationRarity.Normal,AchievementRarity.Bronze);
            yield return New("play10",n+"の相棒",n+"で10試合完了する",AchievementEvent.MatchCompleted,10,CustomizationRarity.Rare,AchievementRarity.Silver);
            yield return New("win10",n+"の勝負仲間",n+"で10回優勝する",AchievementEvent.MatchWon,10,CustomizationRarity.Epic,AchievementRarity.Gold);
            yield return New("skill50",n+"の力を知る者",n+"の固有能力を50回発動する",AchievementEvent.AbilityUsed,50,CustomizationRarity.Epic,AchievementRarity.Gold);
            yield return New("play50",n+"と歩む者",n+"で50試合完了する",AchievementEvent.MatchCompleted,50,CustomizationRarity.Legendary,AchievementRarity.Platinum);
            yield return New("allwins",n+"の六冠",n+"で6種類のゲームすべてで優勝する",AchievementEvent.CharacterGameWins,6,CustomizationRarity.Legendary,AchievementRarity.Legend);
        }
        private static Spec New(string key,string name,string desc,AchievementEvent ev,int target,CustomizationRarity rarity,AchievementRarity ar)
            =>new Spec{Key=key,Name=name,Description=desc,Event=ev,Target=target,Rarity=rarity,AchievementRarity=ar};

        /// <summary>既存のタイトルCanvasに専用ボタンを追加。再実行時は既存ボタンを選択。</summary>
        [MenuItem(Menu+"2. Add Profile Button to Selected Title")]
        public static void AddProfileButton()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            var selected=Selection.activeGameObject;
            var canvas=selected!=null?selected.GetComponentInParent<Canvas>():null;
            var menu=selected!=null?selected.GetComponentInParent<ProgressionMenu>():null;
            if(menu==null&&canvas!=null)
            {
                var candidates=canvas.GetComponentsInChildren<ProgressionMenu>(true).Where(x=>x.gameObject.activeInHierarchy&&x.enabled).ToArray();
                if(candidates.Length==1)menu=candidates[0];
            }
            if(menu==null||!(menu.transform is RectTransform)){Debug.LogWarning("タイトルの有効なProgressionMenuを選択してください。");return;}
            var existing=menu.transform.Find("ProfileButton");
            if(existing!=null){Selection.activeGameObject=existing.gameObject;return;}
            var source=menu.GetComponentInChildren<TMP_Text>(true);
            var menuSettings=new SerializedObject(menu);
            var primary=menuSettings.FindProperty("gold").colorValue;
            var background=menuSettings.FindProperty("background").colorValue;
            var go=new GameObject("ProfileButton",typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go,"Add Profile Button");
            Undo.SetTransformParent(go.transform,menu.transform,"Parent Profile Button");
            go.layer=menu.gameObject.layer;
            var rect=(RectTransform)go.transform;
            rect.anchorMin=new Vector2(.03f,.925f);rect.anchorMax=new Vector2(.20f,.985f);rect.offsetMin=rect.offsetMax=Vector2.zero;
            rect.localScale=Vector3.one;rect.localRotation=Quaternion.identity;
            var image=Undo.AddComponent<Image>(go);image.color=primary;
            var button=Undo.AddComponent<Button>(go);button.targetGraphic=image;
            UnityEventTools.AddPersistentListener(button.onClick,menu.OpenProfile);
            Undo.AddComponent<UIButtonSound>(go);
            var labelGo=new GameObject("Label",typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(labelGo,"Add Profile Label");Undo.SetTransformParent(labelGo.transform,go.transform,"Parent Profile Label");
            labelGo.layer=go.layer;
            var labelRect=(RectTransform)labelGo.transform;labelRect.anchorMin=Vector2.zero;labelRect.anchorMax=Vector2.one;labelRect.offsetMin=labelRect.offsetMax=Vector2.zero;labelRect.localScale=Vector3.one;
            var label=Undo.AddComponent<TextMeshProUGUI>(labelGo);
            if(source!=null)label.font=source.font;
            label.text="プロフィール";label.color=background;label.fontSize=28;label.enableAutoSizing=true;label.fontSizeMin=12;label.fontSizeMax=28;
            label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;
            EditorSceneManager.MarkSceneDirty(go.scene);Selection.activeGameObject=go;
        }

        [MenuItem(Menu+"3. Test Profile Logic (No Save)")]
        public static void Test() => ProfileSelfTest.Run();

        private static void EnsureFolder(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return;
            int slash=path.LastIndexOf('/');
            EnsureFolder(path.Substring(0,slash));AssetDatabase.CreateFolder(path.Substring(0,slash),path.Substring(slash+1));
        }
    }
}
#endif
