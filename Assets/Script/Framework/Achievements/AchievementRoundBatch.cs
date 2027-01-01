using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Match;
using UnityEngine;

namespace Framework.Achievements
{
    /// <summary>人間席の局結果を一括記録する。UI再描画や同じ局の再送では増えない。</summary>
    public sealed class AchievementRoundBatch
    {
        private struct Entry { public AchievementEvent Event; public string Detail; public long Amount; }
        private readonly List<Entry> entries = new List<Entry>();
        private readonly string matchId, character;
        private readonly AchievementGame game;
        private readonly int round, plannedRounds;
        private readonly bool won;
        /// <summary>局開始時の累積点。最終局逆転を判定するためにモデルから受け取る。</summary>
        public int[] BeforeScores;
        /// <summary>引き分けは敗北連続記録から除外するため呼び出し側で指定できる。</summary>
        public bool Lost;

        /// <param name="plannedRounds">設定上の最大局数。全勝実績は全局終了時のみ判定する。</param>
        public AchievementRoundBatch(string matchId, AchievementGame game, string character, int round, int plannedRounds, bool won)
        {
            this.matchId=matchId; this.game=game; this.character=character; this.round=round; this.plannedRounds=plannedRounds; this.won=won; Lost=!won;
        }

        /// <summary>確定した操作回数・リソース量等を加算する。</summary>
        public void Add(AchievementEvent kind, string detail, long amount=1)
        {
            if(amount>0) entries.Add(new Entry { Event=kind, Detail=detail??"", Amount=amount });
        }

        /// <summary>ゲーム固有の確定イベント。条件が成立した場合のみ記録。</summary>
        public void Feature(string id, bool occurred=true) { if(occurred) Add(AchievementEvent.RuleFeature,id); }
        public void FeatureCount(string id, int count) => Add(AchievementEvent.RuleFeature,id,count);

        /// <summary>能力の実発動・獲得・消費・回復をそれぞれ別の統計として保存。</summary>
        public void Ability(string id, int used, int gained=0, int spent=0, int recovered=0)
        {
            Add(AchievementEvent.AbilityUsed,id,used);
            Add(AchievementEvent.ResourceGained,id,gained);
            Add(AchievementEvent.ResourceSpent,id,spent);
            Add(AchievementEvent.AbilityRecovered,id,recovered);
        }
        public void Bond(string id, int count) => Add(AchievementEvent.BondUsed,id,count);

        /// <summary>勝敗・局内イベント・報酬を一度のES3保存で確定。</summary>
        public void Commit()
        {
            if(string.IsNullOrEmpty(matchId)||round<=0||game==AchievementGame.Any)return;
            var notices=new List<AchievementService.Notice>();
            try
            {
                if(CoinWallet.TryUpdate(state =>
                {
                    if(!Apply(state.Progress.Achievements))return false;
                    AchievementService.Evaluate(state,AchievementService.Catalog,notices);
                    return true;
                }))AchievementService.Publish(notices);
            }
            catch(Exception e){Debug.LogError("局実績の保存失敗: "+e);}
        }

        /// <summary>純粋な集計処理。観戦の除外は各ゲームの呼び出し側で保証。</summary>
        internal bool Apply(AchievementLedger ledger)
        {
            string prefix=matchId+":round-ach:"+round;
            if(!AchievementService.AddEvent(ledger,prefix,game,AchievementEvent.RoundPlayed,character,""))return false;
            if(won)AchievementService.AddEvent(ledger,prefix+":win",game,AchievementEvent.RoundWon,character,"");
            // 保存済みの能力発動数から複合実績を判定する。CPUの発動は集計されない。
            long used=0, bonds=0, spent=0;
            foreach(var entry in entries)
            {
                if(entry.Event==AchievementEvent.AbilityUsed)used+=entry.Amount;
                if(entry.Event==AchievementEvent.BondUsed)bonds+=entry.Amount;
                if(entry.Event==AchievementEvent.ResourceSpent)spent+=entry.Amount;
            }
            if(won&&used>0) AchievementService.AddEvent(ledger,prefix+":ability-win",game,AchievementEvent.RuleFeature,character,"abilityWin");
            if(won&&bonds>0) AchievementService.AddEvent(ledger,prefix+":bond-win",game,AchievementEvent.RuleFeature,character,"bondWin");
            if(won&&spent>0) AchievementService.AddEvent(ledger,prefix+":spent-win",game,AchievementEvent.RuleFeature,character,"spentWin");
            if(won&&used>0&&bonds>0) AchievementService.AddEvent(ledger,prefix+":combined-win",game,AchievementEvent.RuleFeature,character,"combinedWin");
            if(won&&used>0) AchievementService.AddEvent(ledger,prefix+":ability-success",game,AchievementEvent.CharacterAbilitySuccess,character,"",used);
            if(entries.Where(e=>e.Event==AchievementEvent.BondUsed&&e.Amount>0&&e.Detail!="").Select(e=>e.Detail).Distinct().Count()>1)
                AchievementService.AddEvent(ledger,prefix+":multi-bond",game,AchievementEvent.RuleFeature,character,"multiBond");
            if(used>0&&character=="kingin"&&(game==AchievementGame.Poker||game==AchievementGame.Seven||game==AchievementGame.Blackjack||game==AchievementGame.Snack))
            {
                string form=round%2==1?"twinGold":"twinSilver";
                Add(AchievementEvent.RuleFeature,form,used);
            }
            TrackMatch(ledger,prefix);
            // Applyは再送時に冒頭で終了するため、同じ実績を追加し直すことはない。
            for(int i=0;i<entries.Count;i++)
            {
                var e=entries[i];
                AchievementService.AddEvent(ledger,prefix+":e:"+i,game,e.Event,character,e.Detail,e.Amount);
            }
            var streak=ledger.RoundStreaks.Find(s=>s!=null&&s.Game==game);
            if(streak==null){streak=new AchievementRoundStreak{Game=game};ledger.RoundStreaks.Add(streak);}
            if(streak.MatchId!=matchId || streak.LastRound+1!=round)streak.Current=0;
            streak.MatchId=matchId;streak.LastRound=round;
            streak.Current=won?streak.Current+1:0;
            foreach(var scope in new[]{AchievementGame.Any,game})
                AchievementService.SetCounter(ledger,AchievementEvent.RoundStreak,scope,"best",
                    Math.Max(streak.Current,AchievementService.ReadCounter(ledger,AchievementEvent.RoundStreak,scope,"best")));
            if(round==plannedRounds&&round>=4&&streak.Current==round)
                AchievementService.AddEvent(ledger,prefix+":perfect",game,AchievementEvent.RuleFeature,character,"perfect");
            return true;
        }

        /// <summary>局終了時のみ集計し、同じ試合の連続条件を判定する。</summary>
        private void TrackMatch(AchievementLedger ledger,string prefix)
        {
            var t=ledger.MatchTracks.Find(x=>x!=null&&x.Game==game);
            if(t==null||t.MatchId!=matchId)
            {
                if(t!=null)ledger.MatchTracks.Remove(t);
                t=new AchievementMatchTrack{Game=game,MatchId=matchId};ledger.MatchTracks.Add(t);
            }
            if(t.LastRound+1!=round){t.LossRun=t.RaisedWinRun=t.HighCardRun=t.CollisionRun=0;}
            t.LastRound=round;t.Rounds++;if(won)t.Wins++;t.LastWon=won;
            if(BeforeScores!=null&&BeforeScores.Length>1)
            {
                t.BeforeScore=BeforeScores[0];t.BeforeBest=BeforeScores.Max();
                t.BeforeRank=1+BeforeScores.Count(v=>v>BeforeScores[0]);t.SeatCount=BeforeScores.Length;
            }
            t.LossRun=Lost?t.LossRun+1:0;
            bool Has(string detail)=>entries.Any(e=>e.Event==AchievementEvent.RuleFeature&&e.Detail==detail);
            t.RaisedWinRun=Has("raisedWin")?t.RaisedWinRun+1:0;
            t.HighCardRun=Has("highCard")?t.HighCardRun+1:0;
            t.CollisionRun=Has("collisionRound")?t.CollisionRun+1:0;
            if(t.CollisionRun==3)AchievementService.AddEvent(ledger,prefix+":collision-streak",game,AchievementEvent.RuleFeature,character,"collision3");
            if(t.RaisedWinRun==3)AchievementService.AddEvent(ledger,prefix+":raise-streak",game,AchievementEvent.RuleFeature,character,"raisedWin3");
            if(t.HighCardRun==3)AchievementService.AddEvent(ledger,prefix+":high-streak",game,AchievementEvent.RuleFeature,character,"highCard3");
            foreach(var scope in new[]{AchievementGame.Any,game})
                AchievementService.SetCounter(ledger,AchievementEvent.RoundLossStreak,scope,"best",
                    Math.Max(t.LossRun,AchievementService.ReadCounter(ledger,AchievementEvent.RoundLossStreak,scope,"best")));
            foreach(var e in entries)
            {
                if(e.Event!=AchievementEvent.RuleFeature&&e.Event!=AchievementEvent.BondUsed)continue;
                var c=t.Features.Find(x=>x.Event==e.Event&&x.Detail==e.Detail);
                if(c==null){c=new AchievementCounter{Event=e.Event,Detail=e.Detail};t.Features.Add(c);}
                c.Count+=e.Amount;
            }
        }
    }
}
