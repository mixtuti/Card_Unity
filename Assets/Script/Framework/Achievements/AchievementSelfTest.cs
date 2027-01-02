#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Match;
using Framework.Customization;
using Game.Characters;
using Game.Cards.Design;
using UnityEngine;

namespace Framework.Achievements
{
    /// <summary>実セーブを変更せずに、集計・報酬・重複防止・JSON移行を確認する。</summary>
    public static class AchievementSelfTest
    {
        public static void Run()
        {
            var settings=ScriptableObject.CreateInstance<AchievementCatalog>();
            var characters=ScriptableObject.CreateInstance<CharacterCatalog>();
            var character=ScriptableObject.CreateInstance<CharacterData>();
            var back=ScriptableObject.CreateInstance<CardBackDesign>();
            try
            {
                // カードデザインとキャラの所有IDを既存進行と同じ形式で保存する。
                // CardBackDesignの固定IDは既存アセット形式を模したJSONで設定。
                JsonUtility.FromJsonOverwrite("{\"designId\":\"achievement-test-back\"}",back);
                character.CharacterId="achievement-test-character";
                characters.Characters=new[]{character};
                characters.Gacha.BackRewards=new[]{back};
                settings.Characters=characters;
                settings.Definitions=new[]
                {
                    new AchievementDefinition { Id="test", Event=AchievementEvent.MatchCompleted,
                        Game=AchievementGame.Poker, Target=2, Coins=200, CharacterId="tianlu" },
                    new AchievementDefinition { Id="all", Event=AchievementEvent.MatchCompleted,
                        Game=AchievementGame.Any, Target=3, Coins=50 },
                    new AchievementDefinition { Id="costume", Event=AchievementEvent.PokerHand,
                        Game=AchievementGame.Poker, Detail="RoyalFlush", Coins=1000,
                        RewardKind=AchievementRewardKind.Costume, RewardId="test-coat" },
                    new AchievementDefinition { Id="character", Event=AchievementEvent.PokerHand,
                        Game=AchievementGame.Poker, Detail="RoyalFlush", Coins=0,
                        RewardKind=AchievementRewardKind.Character, RewardId=character.CharacterId },
                    new AchievementDefinition { Id="back", Event=AchievementEvent.PokerHand,
                        Game=AchievementGame.Poker, Detail="RoyalFlush", Coins=0,
                        RewardKind=AchievementRewardKind.Back, RewardId=back.DesignId },
                    new AchievementDefinition { Id="invalid", Event=AchievementEvent.PokerHand,
                        Game=AchievementGame.Poker, Detail="RoyalFlush", Coins=9000,
                        RewardKind=AchievementRewardKind.Board, RewardId="missing" }
                };
                var state=new CoinWallet.State { Balance=10 };
                var ledger=state.Progress.Achievements;
                var notices=new List<AchievementService.Notice>();
                Require(AchievementService.AddEvent(ledger,"m1",AchievementGame.Poker,AchievementEvent.MatchCompleted,"tianlu",""),"初回");
                Require(!AchievementService.AddEvent(ledger,"m1",AchievementGame.Poker,AchievementEvent.MatchCompleted,"tianlu",""),"再送");
                AchievementService.AddEvent(ledger,"m2",AchievementGame.Seven,AchievementEvent.MatchCompleted,"tianlu","");
                AchievementService.Evaluate(state,settings,notices);
                Require(state.Balance==10 && notices.Count==0,"他ゲームと再送を除外");
                AchievementService.AddEvent(ledger,"m3",AchievementGame.Poker,AchievementEvent.MatchCompleted,"tianlu","");
                AchievementService.Evaluate(state,settings,notices);
                Require(state.Balance==260 && notices.Count==2,"二つ同時に解除");
                AchievementService.Evaluate(state,settings,notices);
                Require(state.Balance==260 && notices.Count==2,"再配布なし");
                AchievementService.AddEvent(ledger,"m3:hand",AchievementGame.Poker,AchievementEvent.PokerHand,"tianlu","RoyalFlush");
                AchievementService.Evaluate(state,settings,notices);
                Require(state.Balance==1260 && ledger.CostumeIds.Contains("test-coat"),"レア役と衣装");
                Require(state.Progress.CharacterIds.Contains(character.CharacterId),"キャラ解放");
                Require(state.Progress.DesignIds.Contains("Back:"+back.DesignId),"カード裏面解放");
                Require(!ledger.Unlocks.Any(x=>x.Id=="invalid"),"未登録報酬は付与しない");
                var loaded=JsonUtility.FromJson<CoinWallet.State>(JsonUtility.ToJson(state));
                loaded.Progress.Normalize();
                Require(loaded.Balance==1260 && loaded.Progress.Achievements.Unlocks.Count==5 &&
                    loaded.Progress.Achievements.EventIds.Count==4,"JSON往復");
                var old=JsonUtility.FromJson<CoinWallet.State>("{\"Balance\":432,\"Claims\":[],\"Progress\":{\"CharacterIds\":[\"tianlu\"],\"DesignIds\":[]}}");
                old.Progress.Normalize();
                Require(old.Balance==432 && old.Progress.CharacterIds.Contains("tianlu") &&
                    old.Progress.Achievements.Unlocks.Count==0,"旧セーブ移行");
                var rounds=new AchievementLedger();
                var round1=new AchievementRoundBatch("test-match",AchievementGame.Daifugo,"tianlu",1,4,true);
                round1.FeatureCount("eight",3);
                round1.Ability("ability",2,5,1,1);
                Require(round1.Apply(rounds)&&!round1.Apply(rounds),"局の重複防止");
                long Count(AchievementEvent ev,string detail="") => AchievementService.Count(rounds,new AchievementDefinition
                    {Event=ev,Game=AchievementGame.Daifugo,Detail=detail});
                Require(Count(AchievementEvent.RuleFeature,"eight")==3&&Count(AchievementEvent.AbilityUsed)==2&&Count(AchievementEvent.ResourceGained)==5,"複数発動・獲得量");
                for(int r=2;r<=4;r++) new AchievementRoundBatch("test-match",AchievementGame.Daifugo,"tianlu",r,4,true).Apply(rounds);
                Require(Count(AchievementEvent.RoundStreak)==4&&Count(AchievementEvent.RuleFeature,"perfect")==1,"全局勝利");
                new AchievementRoundBatch("next-match",AchievementGame.Daifugo,"tianlu",1,4,true).Apply(rounds);
                new AchievementRoundBatch("next-match",AchievementGame.Daifugo,"tianlu",2,4,false).Apply(rounds);
                Require(rounds.RoundStreaks[0].Current==0&&Count(AchievementEvent.RoundStreak)==4,"連勝リセット・最高記録");
                // 特殊敗北・観戦用統計・日付・通信の再送を実セーブなしで検証。
                var seven=new Game.Seven.SevenMatch(new Game.Seven.SevenRules{Rounds=4,PassLimit=0,Abilities=false,Bonds=false},new System.Random(21));
                for(int i=0;i<5&&seven.Turn!=0&&seven.Phase==Game.Seven.SevenPhase.Playing;i++)
                {
                    int actor=seven.Turn;var legal=seven.LegalCards(actor);
                    if(legal.Length==0)seven.Pass(actor);else seven.Play(actor,legal[0]);
                }
                Require(seven.Turn==0&&seven.Pass(0)&&seven.Seats[0].Eliminated&&seven.HumanPlacements==0&&
                    seven.HumanRemainingAtElimination>0,"7並べの実際の未出札脱落");
                var rare=new AchievementLedger();
                var loss=new AchievementRoundBatch("seven-loss",AchievementGame.Seven,"tianlu",1,4,false);
                loss.Feature("noPlaceLoss");loss.Feature("selfOut");
                Require(loss.Apply(rare)&&!loss.Apply(rare),"一度も置けない敗北の再送");
                Require(AchievementService.Count(rare,new AchievementDefinition{Event=AchievementEvent.RuleFeature,
                    Game=AchievementGame.Seven,Detail="noPlaceLoss"})==1,"特殊敗北の記録");
                var firstDay=new DateTime(2027,1,2,2,0,0);
                foreach(AchievementGame g in Enum.GetValues(typeof(AchievementGame)))
                    if(g!=AchievementGame.Any)AchievementMatchFacts.RecordDay(rare,g,firstDay);
                AchievementMatchFacts.RecordDay(rare,AchievementGame.Poker,firstDay);
                AchievementMatchFacts.RecordDay(rare,AchievementGame.Poker,firstDay.AddDays(2));
                Require(AchievementService.Count(rare,new AchievementDefinition{Event=AchievementEvent.PlayDays})==2&&
                    AchievementService.Count(rare,new AchievementDefinition{Event=AchievementEvent.DailyGames})==6,"暦日と全ゲーム");
                var online=new AchievementOnlineResult{VerifiedMatchId="test-server-1",Game=AchievementGame.Poker,Rank=1,SeatCount=4,Ranked=true};
                Require(AchievementOnline.Apply(rare,online)&&!AchievementOnline.Apply(rare,online),"オンライン再送排除");
                Require(AchievementService.Count(rare,new AchievementDefinition{Event=AchievementEvent.OnlineMatch})==1&&
                    AchievementService.Count(rare,new AchievementDefinition{Event=AchievementEvent.MatchCompleted})==0,"通信と通常を分離");
                online.VerifiedMatchId="test-server-2";online.Rank=2;
                Require(AchievementOnline.Apply(rare,online)&&AchievementService.ReadCounter(rare,AchievementEvent.OnlineStreak,AchievementGame.Any,"current")==0,"通信連勝リセット");
                var onlineState=new CoinWallet.State{Balance=42};
                onlineState.Progress.Achievements=rare;
                var previousDefinitions=settings.Definitions;
                bool previousFriend=settings.EnableFriendOnlineAchievements;
                settings.EnableFriendOnlineAchievements=false;
                settings.Definitions=new[]{new AchievementDefinition{Id="test-online",Title="test",Event=AchievementEvent.OnlineMatch,Target=1,Coins=100}};
                settings.EnableOnlineAchievements=false;
                AchievementService.Evaluate(onlineState,settings,new List<AchievementService.Notice>());
                Require(onlineState.Balance==42,"通信機能未実装時の解除禁止");
                settings.EnableOnlineAchievements=true;
                AchievementService.Evaluate(onlineState,settings,new List<AchievementService.Notice>());
                Require(onlineState.Balance==142,"将来の通信実績報酬");
                settings.Definitions=previousDefinitions;settings.EnableOnlineAchievements=false;settings.EnableFriendOnlineAchievements=previousFriend;
                var defaults=AchievementCatalog.BuildDefaults(characters);
                Require(defaults.Select(x=>x.Id).Distinct().Count()==defaults.Length &&
                    defaults.Any(x=>x.CharacterId==character.CharacterId),"初期定義");
                var ids=new HashSet<string>(defaults.Select(x=>x.Id));
                Require(defaults.Count(x=>AchievementService.IsOnline(x.Event))==87,"通信予約87件");
                Require(defaults.Where(x=>x.Event==AchievementEvent.RequiredAchievements).All(x=>x.RequiredIds.All(ids.Contains)),"前提実績IDの存在");
                Debug.Log("Achievement Checks: PASS (No Save)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(back); UnityEngine.Object.DestroyImmediate(character);
                UnityEngine.Object.DestroyImmediate(characters); UnityEngine.Object.DestroyImmediate(settings);
            }
        }
        /// <summary>実セーブに触れずに、旧IDの4パターンと新規称号の移行を検証する。</summary>
        public static void RunTitleMigration()
        {
            var custom=ScriptableObject.CreateInstance<CustomizationCatalog>();
            var settings=ScriptableObject.CreateInstance<AchievementCatalog>();
            var first=ScriptableObject.CreateInstance<CustomizationItemData>();
            var second=ScriptableObject.CreateInstance<CustomizationItemData>();
            try
            {
                first.Id="test-title-1"; first.DisplayName="称号1"; first.Category=CustomizationCategory.Title;
                second.Id="test-title-2"; second.DisplayName="称号2"; second.Category=CustomizationCategory.Title;
                custom.Items=new[]{first,second};
                var d=new AchievementDefinition{Id="canonical",RewardKind=AchievementRewardKind.Title,RewardId=first.Id,
                    AdditionalTitleRewardIds=new[]{second.Id},LegacyIds=new[]{"old-reward"},Coins=0,Target=2};
                settings.Definitions=new[]{d};
                for(int mask=0;mask<4;mask++)
                {
                    var state=new CoinWallet.State{Balance=1234};
                    var ledger=state.Progress.Achievements;
                    ledger.Unlocks.Add(new AchievementUnlock{Id="unrelated",Coins=123,RewardText="unchanged"});
                    ledger.EventIds.Add("saved-event");
                    ledger.Counters.Add(new AchievementCounter{Event=AchievementEvent.MatchCompleted,Count=1});
                    if((mask&1)!=0)ledger.Unlocks.Add(new AchievementUnlock{Id=d.Id,Coins=100,UnlockedUtc="2026-01-01T00:00:00.0000000Z"});
                    if((mask&2)!=0)ledger.Unlocks.Add(new AchievementUnlock{Id="old-reward",Coins=0,UnlockedUtc="2026-02-01T00:00:00.0000000Z"});
                    bool changed=AchievementTitleMigration.Apply(state,settings.Definitions,custom);
                    Require(changed==(mask!=0),"旧実績の有無 "+mask);
                    Require(state.Balance==1234&&ledger.EventIds.Single()=="saved-event"&&ledger.Counters.Single().Count==1,"残高・進捗維持");
                    Require(ledger.Unlocks.Count==(mask==0?1:2)&&ledger.Unlocks.All(u=>u.Id!="old-reward"),"解除ID統合");
                    if(mask!=0)
                    {
                        var unlock=ledger.Unlocks.Single(u=>u.Id==d.Id);
                        Require(unlock.Coins==((mask&1)!=0?100:0)&&unlock.UnlockedUtc.StartsWith((mask&1)!=0?"2026-01":"2026-02"),"報酬履歴・解除日");
                        Require(state.Progress.Customization.Owned.Contains(first.Id)&&state.Progress.Customization.Owned.Contains(second.Id),"称号所有権");
                    }
                    else Require(state.Progress.Customization.Owned.Count==0,"未解除の報酬は未付与");
                    Require(!AchievementTitleMigration.Apply(state,settings.Definitions,custom),"移行の再実行");
                    var roundtrip=JsonUtility.FromJson<CoinWallet.State>(JsonUtility.ToJson(state));
                    roundtrip.Progress.Normalize();
                    Require(!AchievementTitleMigration.Apply(roundtrip,settings.Definitions,custom),"保存後の再移行");
                }
                // 称号カタログの不備は解除履歴を消さず保留する。
                var missing=new CoinWallet.State{Balance=1};
                missing.Progress.Achievements.Unlocks.Add(new AchievementUnlock{Id="old-reward"});
                custom.Items=new[]{first};
                Require(!AchievementTitleMigration.Apply(missing,settings.Definitions,custom)&&missing.Progress.Achievements.Unlocks.Single().Id=="old-reward","未登録称号を保留");
                Debug.Log("Title Migration Check: PASS (No Save)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(first); UnityEngine.Object.DestroyImmediate(second);
                UnityEngine.Object.DestroyImmediate(custom); UnityEngine.Object.DestroyImmediate(settings);
            }
        }
        private static void Require(bool ok,string name)
        { if(!ok)throw new InvalidOperationException("Achievement Checks: FAIL / "+name); }
    }
}
#endif
