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
        public bool Ranked, FriendMatch, Rematch, FullHumanTable, WonFromLastPlace, CloseWin;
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
