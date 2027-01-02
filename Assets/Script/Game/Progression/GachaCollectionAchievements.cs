using System.Collections.Generic;
using Framework.Achievements;
using Framework.Match;
using Game.Characters;

namespace Game.Progression
{
    /// <summary>通常・季節ガチャの収集実績。現実の所有権と抽選候補から進捗を再計算する。</summary>
    public static class GachaCollectionAchievements
    {
        internal static bool Sync(CharacterCatalog catalog, PlayerProgress progress)
        {
            var registered = GachaService.GetRegisteredPrizes(catalog);
            var settings = catalog.Gacha ?? new GachaSettings();
            var ledger = progress.Achievements;
            bool changed = false;
            void Set(string detail, long count)
            {
                if (AchievementService.ReadCounter(ledger,AchievementEvent.GachaCollection,AchievementGame.Any,detail)==count) return;
                AchievementService.SetCounter(ledger,AchievementEvent.GachaCollection,AchievementGame.Any,detail,count);
                changed=true;
            }
            int variety=0, completedSeasons=0, almost=0;
            for(int season=0;season<SeasonGacha.Names.Length;season++)
            {
                var pool=GachaService.BuildPool(settings,registered,season,out _);
                int owned=pool.FindAll(x=>GachaService.IsOwned(catalog,progress,x.Prize)).Count;
                bool complete=pool.Count>0 && owned==pool.Count;
                Set("pool."+season+".percent",pool.Count==0?0:100L*owned/pool.Count);
                if(season>0 && owned>0) variety++;
                if(season>0 && complete) completedSeasons++;
                if(pool.Count>1 && owned==pool.Count-1) almost=1;
            }
            Set("season.variety",variety);
            Set("season.complete",completedSeasons);
            Set("almost",almost);
            return changed;
        }

        /// <summary>既存カタログにID単位で追記する既定実績。報酬・条件はInspectorで変更可能。</summary>
        public static IEnumerable<AchievementDefinition> BuildDefaults()
        {
            AchievementDefinition Make(string id,string title,string description,string detail,int target,int coins,
                AchievementRarity rarity,AchievementEvent ev=AchievementEvent.GachaCollection)
                => new AchievementDefinition
                {
                    Id="gacha.collection."+id,Title=title,Description=description,Detail=detail,
                    Event=ev,Game=AchievementGame.Any,Target=target,Coins=coins,
                    Category=AchievementCategory.Collection,Rarity=rarity
                };

            for(int season=0;season<SeasonGacha.Names.Length;season++)
            {
                string name=SeasonGacha.Names[season]+"ガチャ";
                string key="pool."+season+".percent";
                yield return Make(season+".half",name+"コレクター",name+"の排出景品を50%以上所持する",key,50,150,AchievementRarity.Silver);
                yield return Make(season+".complete",name+"制覇",name+"の排出景品をすべて所持する（空のガチャは対象外）",key,100,season==0?1000:500,AchievementRarity.Gold);
            }
            yield return Make("four.seasons","季節をめぐる収集家","4種類の季節ガチャの排出景品をそれぞれ1種類以上所持する","season.variety",4,400,AchievementRarity.Gold);
            yield return Make("all.seasons","四季の思い出","9種類の季節ガチャの排出景品をそれぞれ1種類以上所持する","season.variety",9,800,AchievementRarity.Platinum);
            yield return Make("all.complete","季節の宝箱","9種類すべての季節ガチャの全排出景品を所持する","season.complete",9,3000,AchievementRarity.Legend);
            yield return Make("almost","あとひとつ！","いずれかの2種類以上あるガチャの未所持景品が残り1種類になる","almost",1,100,AchievementRarity.Silver);
            yield return Make("legendary2","伝説の二重奏","10連で新規Legendary景品を2種類以上獲得する","legendary2",1,800,AchievementRarity.Platinum,AchievementEvent.GachaDrawFeature);
            yield return Make("allnew","奇跡の10連","10連すべてで新しい景品を取得する","allnew",1,1500,AchievementRarity.Legend,AchievementEvent.GachaDrawFeature);
        }
    }
}
