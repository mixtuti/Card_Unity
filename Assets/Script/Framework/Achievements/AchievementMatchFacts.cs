using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Framework.Match;
using UnityEngine;

namespace Framework.Achievements
{
    /// <summary>対戦終了時の公開結果。人間席は0、観戦は全席の優勝者を送信。</summary>
    public sealed class AchievementMatchFacts
    {
        public int[] Scores;
        public int[] Winners;
        public string[] Characters;
        public bool AbilitiesOff, AllRules;
        public int PlannedRounds;
        // 設定の初期点を持つゲームのみ使用する。
        public int InitialPoints;
        public int Rank;
        public int Rounds;
        public bool IsSpectator;
        public readonly List<string> Features = new List<string>();

        /// <summary>公開済みの最終スコアから優勝者を求める。同点順位が別ルールの場合は指定する。</summary>
        public static AchievementMatchFacts Create(int rounds,int planned,int[] scores,string[] characters,bool abilitiesOff,bool allRules,
            int initial=0,int[] winners=null)
        {
            return new AchievementMatchFacts{Rounds=rounds,PlannedRounds=planned,Scores=scores,Characters=characters,
                AbilitiesOff=abilitiesOff,AllRules=allRules,InitialPoints=initial,
                Winners=winners??Enumerable.Range(0,scores.Length).Where(i=>scores[i]==scores.Max()).ToArray()};
        }

        /// <summary>実際のゲーム結果で成立した試合条件を追加する。</summary>
        public AchievementMatchFacts Feature(string id, bool yes)
        { if(yes&&!string.IsNullOrEmpty(id))Features.Add(id); return this; }

        /// <summary>試合内の人間席履歴。局未記録・途中退出時には全局条件を成立させない。</summary>
        internal static void ApplyHuman(AchievementLedger ledger,string matchId,AchievementGame game,string actor,
            int rank, AchievementMatchFacts facts, AchievementCatalog settings, DateTime now)
        {
            if(game==AchievementGame.Any)return;
            RecordDay(ledger,game,now);
            int hour=now.Hour, start=Math.Max(0,Math.Min(23,settings.NightStartHour)), end=Math.Max(0,Math.Min(23,settings.NightEndHour));
            bool night=start==end?false:start<end?hour>=start&&hour<end:hour>=start||hour<end;
            if(night) AchievementService.AddEvent(ledger,matchId+":calendar:night",game,AchievementEvent.CalendarFeature,actor,"night");
            if(now.Month==1&&now.Day<=3)AchievementService.AddEvent(ledger,matchId+":calendar:newyear",game,AchievementEvent.CalendarFeature,actor,"newyear");
            foreach(var scope in new[]{AchievementGame.Any,game})
            {
                long prev=AchievementService.ReadCounter(ledger,AchievementEvent.MatchLossStreak,scope,"current");
                if(scope==AchievementGame.Any&&rank==1&&prev>=5)AchievementService.AddEvent(ledger,matchId+":recovery5",game,AchievementEvent.MatchFeature,actor,"recover5");
                if(scope==AchievementGame.Any&&rank==1&&prev>=10)AchievementService.AddEvent(ledger,matchId+":recovery10",game,AchievementEvent.MatchFeature,actor,"recover10");
                long n=rank==1?0:prev+1;
                AchievementService.SetCounter(ledger,AchievementEvent.MatchLossStreak,scope,"current",n);
                AchievementService.SetCounter(ledger,AchievementEvent.MatchLossStreak,scope,"best",
                    Math.Max(n,AchievementService.ReadCounter(ledger,AchievementEvent.MatchLossStreak,scope,"best")));
            }
            if(facts==null||facts.IsSpectator||facts.Rounds<=0)return;
            var t=ledger.MatchTracks.Find(x=>x!=null&&x.Game==game&&x.MatchId==matchId);
            bool full=t!=null&&t.Rounds==facts.Rounds&&t.LastRound==facts.Rounds;
            bool won=rank==1;
            bool sole=won&&facts.Winners!=null&&facts.Winners.Length==1&&facts.Winners[0]==0;
            var features=new HashSet<string>(facts.Features);
            void Add(string id,bool yes){if(yes)features.Add(id);}
            long N(string id)=>t?.Features.Find(x=>x.Detail==id)?.Count??0;
            Add("pureWin",won&&facts.AbilitiesOff);
            Add("allRules",facts.AllRules&&facts.Rounds==facts.PlannedRounds);
            Add("longWin",won&&facts.Rounds>=13);
            Add("noRoundWins",full&&t.Wins==0);
            Add("crownWithoutRound",full&&t.Wins==0&&won);
            Add("allLast",full&&facts.Rounds>=4&&N("lastPlace")==facts.Rounds);
            Add("allDrop",full&&facts.Rounds>=4&&N("selfOut")==facts.Rounds);
            Add("lastPlaceComeback",full&&sole&&t.BeforeRank==t.SeatCount&&t.SeatCount>1);
            Add("lastRoundComeback",full&&sole&&t.BeforeScore<t.BeforeBest&&t.LastWon);
            Add("lowPointsComeback",full&&sole&&N("lowBalance")>0);
            Add("lostThenWin",full&&won&&N("lastPlace")>0);
            if(game==AchievementGame.Daifugo)
                Add("peaceWin",full&&won&&N("anyRevolution")==0&&facts.Rounds>=4);
            Add("noRoundWin13",full&&facts.Rounds==13&&t.Wins==0);
            Add("noRemaining",full&&facts.Rounds>=4&&N("zeroRemaining")==facts.Rounds);
            Add("bothTwins",full&&N("twinGold")>0&&N("twinSilver")>0);
            long previousRank=AchievementService.ReadCounter(ledger,AchievementEvent.MatchLossStreak,game,"previousRank");
            long previousSeats=AchievementService.ReadCounter(ledger,AchievementEvent.MatchLossStreak,game,"previousSeats");
            Add("revenge",won&&previousSeats>=2&&previousRank==previousSeats);
            AchievementService.SetCounter(ledger,AchievementEvent.MatchLossStreak,game,"previousRank",rank);
            AchievementService.SetCounter(ledger,AchievementEvent.MatchLossStreak,game,"previousSeats",facts.Scores?.Length??0);
            Add("bondTriple",full&&t.Features.Any(x=>x.Event==AchievementEvent.BondUsed&&x.Count>=3));
            if(sole&&facts.Scores!=null&&facts.Scores.Length>1)
                Add("closeWin",facts.Scores[0]-facts.Scores.Skip(1).Max()==1);
            foreach(string id in features)
                AchievementService.AddEvent(ledger,matchId+":match-feature:"+id,game,AchievementEvent.MatchFeature,actor,id);
            if(t!=null)ledger.MatchTracks.Remove(t);
        }

        /// <summary>一日一種のゲームを一度だけ数える。日時はローカル端末の暦日。</summary>
        internal static void RecordDay(AchievementLedger ledger, AchievementGame game, DateTime now)
        {
            string key=now.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            var day=ledger.PlayDays.Find(x=>x!=null&&x.Day==key);
            if(day==null){day=new AchievementPlayDay{Day=key};ledger.PlayDays.Add(day);}
            day.Games|=1<<((int)game-1);
        }

        /// <summary>CPU観戦の正式な試合終了のみを記録する。通常試合や通常コインの記録には入らない。</summary>
        public static void RecordSpectated(string matchId, AchievementGame game, int rounds, int[] scores,
            string[] characters, int[] winners)
        {
            if(string.IsNullOrWhiteSpace(matchId)||game==AchievementGame.Any||rounds<=0||scores==null||scores.Length<2)return;
            var notices=new List<AchievementService.Notice>();
            try
            {
                if(CoinWallet.TryUpdate(state=>
                {
                    var ledger=state.Progress.Achievements;
                    string id=matchId+":spectated";
                    if(!AchievementService.AddEvent(ledger,id,game,AchievementEvent.SpectatedMatch,"",""))return false;
                    if(rounds>=13)AchievementService.AddEvent(ledger,id+":long",game,AchievementEvent.SpectatedFeature,"","long");
                    var sorted=scores.OrderByDescending(x=>x).ToArray();
                    if(sorted[0]-sorted[1]==1)AchievementService.AddEvent(ledger,id+":close",game,AchievementEvent.SpectatedFeature,"","close");
                    if(characters!=null&&winners!=null)
                    {
                        foreach(var ch in winners.Where(i=>i>=0&&i<characters.Length).Select(i=>characters[i]).Where(c=>!string.IsNullOrEmpty(c)).Distinct())
                            AchievementService.AddEvent(ledger,id+":winner:"+ch,game,AchievementEvent.SpectatedWinner,ch,"");
                    }
                    AchievementService.Evaluate(state,AchievementService.Catalog,notices);return true;
                }))AchievementService.Publish(notices);
            }
            catch(Exception e){Debug.LogError("観戦実績保存失敗: "+e);}
        }

        /// <summary>観戦局の珍しい結果だけを集計。CPUの通常能力・役・プレイ回数には触れない。</summary>
        public static void RecordSpectatedRound(string matchId, AchievementGame game,int round,params string[] features)
        {
            if(string.IsNullOrWhiteSpace(matchId)||game==AchievementGame.Any||round<=0||features==null||!features.Any(x=>!string.IsNullOrEmpty(x)))return;
            var notices=new List<AchievementService.Notice>();
            try
            {
                if(CoinWallet.TryUpdate(state=>
                {
                    bool changed=false;
                    foreach(var id in features.Where(x=>!string.IsNullOrEmpty(x)).Distinct())
                        changed|=AchievementService.AddEvent(state.Progress.Achievements,matchId+":spectated-round:"+round+":"+id,game,AchievementEvent.SpectatedFeature,"",id);
                    if(!changed)return false;
                    AchievementService.Evaluate(state,AchievementService.Catalog,notices);return true;
                }))AchievementService.Publish(notices);
            }
            catch(Exception e){Debug.LogError("観戦局実績保存失敗: "+e);}
        }
    }
}
