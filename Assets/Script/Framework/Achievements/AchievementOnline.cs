using System;
using System.Collections.Generic;
using Framework.Match;
using UnityEngine;

namespace Framework.Achievements
{
    /// <summary>将来の通信基盤がサーバー確認済みの対戦終了結果を渡すためのDTO。通信処理そのものではない。</summary>
    public sealed class AchievementOnlineResult
    {
        public string VerifiedMatchId;
        public AchievementGame Game;
        public string CharacterId;
        public int Rank, SeatCount;
        public int Rounds, RoundWins, AbilityUses, BondUses;
        public bool Ranked, FriendMatch, Rematch, FullHumanTable, WonFromLastPlace, CloseWin;
    }

    /// <summary>友人対戦の保存結果。演出からは保存を繰り返さない。</summary>
    public struct FriendMatchSaveResult
    {
        public bool Saved, AlreadyRecorded;
        public int Coins;
        public long Balance;
        public string Message;
    }

    /// <summary>オンライン専用の実績窓口。ローカル・CPU観戦・切断・未確定結果からは呼ばない。</summary>
    public static class AchievementOnline
    {
        /// <summary>将来の認証済み対戦サーバーの終了確認からのみ呼ぶ。現在は設定OFFで実績を記録しない。</summary>
        public static bool RecordVerifiedResult(AchievementOnlineResult result)
        {
            if(!AchievementService.Catalog.EnableOnlineAchievements||!Valid(result))return false;
            var notices=new List<AchievementService.Notice>();
            try
            {
                bool saved=CoinWallet.TryUpdate(state=>
                {
                    if(!Apply(state.Progress.Achievements,result))return false;
                    AchievementService.Evaluate(state,AchievementService.Catalog,notices);return true;
                });
                if(saved)AchievementService.Publish(notices);
                return saved;
            }
            catch(Exception e){Debug.LogError("オンライン実績保存失敗: "+e);return false;}
        }

        /// <summary>LAN/VPNの友人対戦を保存する。認証済みランク戦とは区別し、試合ID単位で一度だけ記録する。</summary>
        public static FriendMatchSaveResult RecordFriendResult(AchievementOnlineResult result, int coins)
        {
            if(!Valid(result)||!result.FriendMatch||result.Ranked||coins<0||result.Rounds<1||result.Rounds>100||
                result.RoundWins<0||result.RoundWins>result.Rounds||result.AbilityUses<0||result.BondUses<0||
                !Guid.TryParseExact(result.VerifiedMatchId,"N",out _))
                return new FriendMatchSaveResult { Message="通信結果が不正です。" };
            var savedResult=new FriendMatchSaveResult();
            var notices=new List<AchievementService.Notice>();
            try
            {
                bool saved=CoinWallet.TryUpdate(state=>
                {
                    savedResult.Balance=state.Balance;
                    if(!ApplyFriend(state,result,coins))
                    { savedResult.Saved=true;savedResult.AlreadyRecorded=true;savedResult.Message="記録済み";return false; }
                    AchievementService.Evaluate(state,AchievementService.Catalog,notices);
                    savedResult.Balance=state.Balance;savedResult.Coins=coins;savedResult.Saved=true;
                    return true;
                });
                if(saved)AchievementService.Publish(notices);
                return savedResult;
            }
            catch(Exception e)
            { Debug.LogError("友人対戦保存失敗: "+e); return new FriendMatchSaveResult { Message="オンライン戦績の保存に失敗しました。" }; }
        }

        /// <summary>ソロ戦績には加算せず、オンライン戦績・報酬を同一のES3トランザクションで確定する。</summary>
        internal static bool ApplyFriend(CoinWallet.State state, AchievementOnlineResult result, int coins)
        {
            var ledger=state.Progress.Achievements;
            string id="online:"+result.VerifiedMatchId;
            // 成功時だけ履歴・コインが更新される。
            if(state.Claims.Contains(id)||!Apply(ledger,result))return false;
            state.Claims.Add(id);
            state.Balance=checked(state.Balance+coins);
            if(coins>0)
                AchievementService.SetCounter(ledger,AchievementEvent.CoinsEarned,AchievementGame.Any,"",
                    checked(AchievementService.ReadCounter(ledger,AchievementEvent.CoinsEarned,AchievementGame.Any,"")+coins));
            return true;
        }

        private static bool Valid(AchievementOnlineResult r) => r!=null&&!string.IsNullOrWhiteSpace(r.VerifiedMatchId)&&
            r.Game!=AchievementGame.Any&&Enum.IsDefined(typeof(AchievementGame),r.Game)&&r.SeatCount>=2&&r.Rank>=1&&r.Rank<=r.SeatCount;

        /// <summary>純粋な保存処理。安定したサーバー試合IDにより再送を防止。</summary>
        internal static bool Apply(AchievementLedger ledger,AchievementOnlineResult result)
        {
            if(!Valid(result))return false;
            string id="online:"+result.VerifiedMatchId;
            var game=result.Game;var ch=result.CharacterId;
            if(!AchievementService.AddEvent(ledger,id,game,AchievementEvent.OnlineMatch,ch,""))return false;
            bool won=result.Rank==1;
            if(won)AchievementService.AddEvent(ledger,id+":win",game,AchievementEvent.OnlineWin,ch,"");
            void Feature(string key,bool yes)
            { if(yes)AchievementService.AddEvent(ledger,id+":"+key,game,AchievementEvent.OnlineFeature,ch,key); }
            Feature("ranked",result.Ranked);Feature("rankedWin",result.Ranked&&won);
            Feature("friend",result.FriendMatch);Feature("rematch",result.Rematch);
            Feature("fullHuman",result.FullHumanTable);Feature("comeback",won&&result.WonFromLastPlace);
            Feature("close",won&&result.CloseWin);
            // 種類別の通信戦績。通常のRoundPlayed/AbilityUsedには混ぜない。
            AchievementService.AddEvent(ledger,id+":rounds",game,AchievementEvent.OnlineFeature,ch,"rounds",result.Rounds);
            AchievementService.AddEvent(ledger,id+":roundWins",game,AchievementEvent.OnlineFeature,ch,"roundWins",result.RoundWins);
            AchievementService.AddEvent(ledger,id+":abilities",game,AchievementEvent.OnlineFeature,ch,"abilities",result.AbilityUses);
            AchievementService.AddEvent(ledger,id+":bonds",game,AchievementEvent.OnlineFeature,ch,"bonds",result.BondUses);
            foreach(var scope in new[]{AchievementGame.Any,game})
            {
                long n=won?AchievementService.ReadCounter(ledger,AchievementEvent.OnlineStreak,scope,"current")+1:0;
                AchievementService.SetCounter(ledger,AchievementEvent.OnlineStreak,scope,"current",n);
                AchievementService.SetCounter(ledger,AchievementEvent.OnlineStreak,scope,"best",Math.Max(n,AchievementService.ReadCounter(ledger,AchievementEvent.OnlineStreak,scope,"best")));
            }
            return true;
        }
    }
}
