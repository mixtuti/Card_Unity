#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Achievements;
using Framework.Customization;
using Game.Progression;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>季節の文字スタンプと称号、既存実績に対応する報酬を一括登録する。</summary>
    public static class SeasonCollectionEditor
    {
        [MenuItem("Tools/Card Games/Customization Setup/10. Generate Seasonal and Game Rewards")]
        public static void Generate()
        {
            var catalog = Resources.Load<CustomizationCatalog>(CustomizationCatalog.ResourcePath);
            var achievements = Resources.Load<AchievementCatalog>(AchievementCatalog.ResourceName);
            if(catalog == null || achievements == null) { Debug.LogError("カスタマイズと実績カタログを先に作成してください。"); return; }
            var items = new List<CustomizationItemData>(catalog.Items ?? Array.Empty<CustomizationItemData>());
            var definitions = new List<AchievementDefinition>(achievements.Definitions ?? Array.Empty<AchievementDefinition>());
            var existing = AssetDatabase.FindAssets("t:CustomizationItemData").Select(g=>AssetDatabase.LoadAssetAtPath<CustomizationItemData>(AssetDatabase.GUIDToAssetPath(g))).Where(x=>x!=null).ToList();
            const string folder = "Assets/Data/Customization/SeasonRewards";
            Ensure(folder);
            Undo.RecordObject(catalog,"Season rewards");
            Undo.RecordObject(achievements,"Game rewards");
            int added=0;
            CustomizationItemData Add(string id,string name,string theme,CustomizationCategory category,bool gacha,CustomizationRarity rarity)
            {
                var item=items.Find(x=>x!=null&&x.Id==id) ?? existing.Find(x=>x.Id==id);
                if(item==null)
                {
                    item=ScriptableObject.CreateInstance<CustomizationItemData>();
                    item.Id=id; item.DisplayName=name; item.Theme=theme; item.Category=category; item.Rarity=rarity;
                    item.GachaEligible=gacha; item.TicketEligible=gacha; item.AcquisitionHint=gacha?"ガチャ・選択権":"実績報酬";
                    item.TitleColor=new Color32(255,218,145,255); if(category==CustomizationCategory.Stamp)item.StampText=name;
                    AssetDatabase.CreateAsset(item,AssetDatabase.GenerateUniqueAssetPath(folder+"/"+id+".asset"));
                }
                if(!items.Contains(item)){items.Add(item);added++;}
                return item;
            }
            string[] prefixes={"","新春","甘い恋","花咲く","星降る","夏祭り","月夜","いたずら","聖夜","年の瀬"};
            string[] suffixes={"訪問者","勝負師","贈り物","神獣","奇跡","守護者","常連","伝説"};
            string[][] stamps={null,new[]{"あけましておめでとう！","今年もよろしく！","お年玉！","初勝負！"},new[]{"チョコどうぞ！","ありがとう！","甘い勝負！","大好き！"},new[]{"お花見しよう","春だね！","満開！","ぽかぽか"},new[]{"願いが叶いますように","星がきれい！","天の川！","きらきら"},new[]{"お祭りだ！","花火！","暑いね！","かき氷！"},new[]{"お月見しよう","お団子！","満月だ！","いい夜だね"},new[]{"お菓子をちょうだい！","いたずらするぞ！","びっくり！","ハッピーハロウィン"},new[]{"メリークリスマス！","プレゼント！","雪だ！","聖夜の奇跡！"},new[]{"よいお年を！","今年もありがとう","最後の勝負！","また来年！"}};
            for(int i=1;i<prefixes.Length;i++)
            {
                for(int j=0;j<suffixes.Length;j++) Add("season."+i+".title."+j,prefixes[i]+"の"+suffixes[j],SeasonGacha.Names[i],CustomizationCategory.Title,true,(CustomizationRarity)Math.Min(3,j/2));
                for(int j=0;j<stamps[i].Length;j++) Add("season."+i+".stamp."+j,stamps[i][j],SeasonGacha.Names[i],CustomizationCategory.Stamp,true,CustomizationRarity.Rare);
            }
            // 収集実績に対応する限定称号。元実績を解除済みでも再評価で取得できる。
            for (int i=1;i<prefixes.Length;i++)
            {
                foreach (string tier in new[]{"half","complete"})
                {
                    string source="gacha.collection."+i+"."+tier;
                    var parent=definitions.Find(d=>d!=null&&d.Id==source);
                    if(!AchievementTitleMergeEditor.CanAttach(parent)) continue;
                    string id="title.collection."+i+"."+tier;
                    if(definitions.Exists(d=>d!=null&&d.Id=="reward."+id) || parent.TitleRewardIds().Contains(id)) continue;
                    var item=Add(id,prefixes[i]+(tier=="half"?"のコレクター":"を極めし者"),SeasonGacha.Names[i],CustomizationCategory.Title,false,tier=="half"?CustomizationRarity.Epic:CustomizationRarity.Legendary);
                    if(item.Category!=CustomizationCategory.Title) continue;
                    AchievementTitleMergeEditor.Attach(parent,item,"reward."+id);
                    var rarity=tier=="half"?AchievementRarity.Gold:AchievementRarity.Legend;
                    if(parent.Rarity<rarity) parent.Rarity=rarity;
                }
            }
            var developer=Add("title.developer.secret","鹿人店の創造主","特別",CustomizationCategory.Title,false,CustomizationRarity.Legendary);
            developer.AcquisitionHint="特別配布";
            EditorUtility.SetDirty(developer);
            foreach(var d in definitions.ToArray())
            {
                if(d==null || d.Game==AchievementGame.Any || d.RewardKind!=AchievementRewardKind.None || d.HiddenUntilUnlocked || string.IsNullOrEmpty(d.Id))continue;
                if(d.Event!=AchievementEvent.RuleFeature && d.Event!=AchievementEvent.MatchFeature && d.Event!=AchievementEvent.MatchWon && d.Event!=AchievementEvent.PokerHand)continue;
                string safe=string.Concat(d.Id.Select(c=>char.IsLetterOrDigit(c)||c=='.'||c=='_'||c=='-'?c:'_'));
                string id="title.game."+safe;
                string rewardId="reward."+id;
                if(definitions.Exists(x=>x!=null&&(x.Id==rewardId||
                    x.RewardKind==AchievementRewardKind.Title&&x.Event==AchievementEvent.RequiredAchievements&&x.RequiredIds!=null&&x.RequiredIds.Length==1&&x.RequiredIds[0]==d.Id)))continue;
                var item=Add(id,d.Title,AchievementCatalog.GameName(d.Game),CustomizationCategory.Title,false,(CustomizationRarity)Math.Min(3,(int)d.Rarity));
                if(item.Category==CustomizationCategory.Title) AchievementTitleMergeEditor.Attach(d,item,rewardId);
            }
            string[] common={"よろしく！","いい勝負！","お見事！","もう一回！","まさか！","やったー！","悔しい！","考え中…","おやつ休憩","ありがとう！","革命だ！","リーチ！","あと一枚！","運命の一枚！","勝負！","おつかれさま！"};
            for(int i=0;i<common.Length;i++) Add("stamp.game."+i,common[i],"対戦",CustomizationCategory.Stamp,true,CustomizationRarity.Normal);
            catalog.Items=items.ToArray(); achievements.Definitions=definitions.ToArray();
            EditorUtility.SetDirty(catalog); EditorUtility.SetDirty(achievements); AssetDatabase.SaveAssets();
            Debug.Log("Season Collection: "+added+"素材追加。既存設定維持。",catalog);
        }
        [MenuItem("Tools/Card Games/Customization Setup/Developer/Grant Secret Title")]
        public static void GrantDeveloperTitle()
        {
            if (!EditorUtility.DisplayDialog("開発者称号", "現在のローカルセーブに開発者称号を付与しますか？", "付与", "キャンセル")) return;
            Debug.Log(CustomizationService.TryGrant("title.developer.secret") ? "開発者称号を付与しました。" : "既に所持、または未登録です。");
        }
        private static void Ensure(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return;
            int slash=path.LastIndexOf('/'); Ensure(path.Substring(0,slash)); AssetDatabase.CreateFolder(path.Substring(0,slash),path.Substring(slash+1));
        }
    }
}
#endif
