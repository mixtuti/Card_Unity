#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Game.Blackjack;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>再配牌8能力の対象、保護、カード保存、支払い余力を実際のモデルで確認する。</summary>
    public static class BlackjackGroupChecks
    {
        private sealed class Snapshot
        {
            public BlackjackHand Hand;
            public int Seat,Bet,Multiplier;
            public int[] Cards;
            public bool Natural;
            public BlackjackHandState State;
        }

        [MenuItem("Tools/Card Games/Blackjack/Run Group Ability Checks")]
        public static void Run()
        {
            var rules=BlackjackAbilityRule.Defaults().Where(r=>r.Effect==BlackjackEffect.Reset||
                r.Effect==BlackjackEffect.Scramble||r.Effect==BlackjackEffect.Chaos).ToArray();
            Require(rules.Length==8&&rules.All(r=>r.Implemented),"全体能力定義");
            // v0.2.0のInspectorに保存された未実装定義も新しい効果に移行する。
            var legacy=rules.Select(r=>{var old=r.Copy();old.Implemented=false;old.MinTotal=0;old.MaxTotal=21;return old;}).ToArray();
            Require(BlackjackAbilityRule.MergeDefaults(legacy).Where(r=>rules.Any(x=>x.CharacterId==r.CharacterId&&x.Dealer==r.Dealer))
                .All(r=>r.Implemented),"旧Inspector定義の移行");

            int allEvents=0,allProtected=0;
            foreach(var rule in rules)
            {
                int events=0,mutated=0,protectedCount=0;
                for(int seed=0;seed<240;seed++)
                    Simulate(rule,seed,ref events,ref mutated,ref protectedCount);
                Require(events>0&&mutated>0,rule.CharacterId+"/"+(rule.Dealer?"D":"P")+" の発動・実変更");
                allEvents+=events;allProtected+=protectedCount;
                Debug.Log("BJ Group: "+rule.CharacterId+"/"+(rule.Dealer?"D":"P")+" 発動 "+events+" / 変更 "+mutated+" / 防御 "+protectedCount);
            }
            Require(allProtected>0,"全体妨害の防御発動");
            Debug.Log("Blackjack Group Ability Checks: PASS / 8能力・"+allEvents+"発動・"+allProtected+"防御");
        }

        private static void Simulate(BlackjackAbilityRule rule,int seed,ref int events,ref int mutated,ref int protectedCount)
        {
            var ids=new[]{"", "suanni", "", "", ""};
            int actor=rule.Dealer?4:0;
            ids[actor]=rule.CharacterId;
            // P再配牌ではディーラーの防壁も検査。隔回は防壁なしで再配牌を成立させる。
            if(!rule.Dealer&&rule.Effect==BlackjackEffect.Reset&&seed%2==0)ids[4]="zhuangzhuang";
            var match=new BlackjackMatch(new BlackjackRules{Rounds=1,FirstDealer=4,InitialPoints=100,
                Double=false,Split=false,Surrender=false,Insurance=true,Abilities=true},
                new System.Random(seed),ids);
            bool used=false;int guard=0;
            while(match.Phase!=BlackjackPhase.Finished&&guard++<500)
            {
                CheckInvariant(match);
                if(match.Phase==BlackjackPhase.Dealing){Require(match.DealNext(out _),"配札");continue;}
                if(match.Phase==BlackjackPhase.RoundResult){Require(match.Advance(),"終局");continue;}
                if(!used&&match.Turn==actor&&(match.Phase==BlackjackPhase.Player||match.Phase==BlackjackPhase.Dealer))
                {
                    var options=match.AbilityOptions(actor);
                    if(options.Length>0)
                    {
                        int activations=match.AbilityActivations(actor);
                        var before=TakeSnapshot(match);int deck=match.RemainingCards,discard=match.Discard.Count;
                        Require(!match.TryAbility(actor,new BlackjackAbilityOption("無効",target:999))&&
                            match.AbilityActivations(actor)==activations,"不正選択を拒否");
                        var option=options[seed%options.Length];
                        Require(match.TryAbility(actor,option),"候補の実行");
                        used=true;events++;
                        Require(match.AbilityActivations(actor)==activations+1,"発動回数");
                        foreach(var row in before)
                        {
                            var h=row.Hand;
                            Require(h.Bet==row.Bet&&h.Multiplier==row.Multiplier&&h.Hand.Count==row.Cards.Length,"賭け点・枚数維持");
                            if(h.Interference=="妨害防御")
                            {
                                Require(h.Hand.Select(c=>c.Id).SequenceEqual(row.Cards)&&h.State==row.State&&h.Natural==row.Natural,"防御対象を保存");
                                protectedCount++;continue;
                            }
                            if(string.IsNullOrEmpty(h.Interference))continue;
                            mutated++;
                            Require(h.Modified&&!h.Natural,"新しい21を通常21として扱う");
                            if(row.State==BlackjackHandState.Bust&&h.State!=BlackjackHandState.Bust)
                                Require(h.State==BlackjackHandState.Stand,"BUST復活はSTAND");
                            if(row.State==BlackjackHandState.Stand||row.State==BlackjackHandState.Natural)
                                Require(h.State!=BlackjackHandState.Playing,"終了済みハンドを再開しない");
                            if(rule.Effect==BlackjackEffect.Scramble)
                            {
                                Require(h.Hand.Take(h.Hand.Count-1).Select(c=>c.Id).SequenceEqual(row.Cards.Take(row.Cards.Length-1))&&
                                    h.Hand[h.Hand.Count-1].Id!=row.Cards[row.Cards.Length-1],"末尾札のみ変更");
                            }
                        }
                        if(rule.Effect==BlackjackEffect.Reset)
                        {
                            Require(deck-match.RemainingCards==match.Discard.Count-discard,"山札と捨て札の差分一致");
                            if(!rule.Dealer)Require(!match.DealerRevealed,"ディーラーの札を再配牌しても非公開");
                        }
                        else Require(match.RemainingCards==deck&&match.Discard.Count==discard,"シャッフルで山札・捨て札を変えない");
                        CheckInvariant(match);
                        continue;
                    }
                }
                Require(match.StepCpu(),"CPU進行");
            }
            Require(match.Phase==BlackjackPhase.Finished,"有限手数");CheckInvariant(match);
        }

        private static Snapshot[] TakeSnapshot(BlackjackMatch match)
            =>Enumerable.Range(0,match.Seats.Count).SelectMany(i=>match.Seats[i].Hands.Select(h=>new Snapshot{
                Seat=i,Hand=h,Cards=h.Hand.Select(c=>c.Id).ToArray(),Bet=h.Bet,Multiplier=h.Multiplier,Natural=h.Natural,State=h.State})).ToArray();

        private static void CheckInvariant(BlackjackMatch match)
        {
            Require(match.Seats.All(s=>s.Points>=0)&&match.Seats.Sum(s=>s.Points)==500,"点数保存");
            var cards=match.Seats.SelectMany(s=>s.Hands).SelectMany(h=>h.Hand).Concat(match.Discard).ToArray();
            Require(cards.Select(c=>c.Id).Distinct().Count()==cards.Length&&cards.Length+match.RemainingCards==52,"物理カード保存");
            if(!match.IsRoundComplete)
            {
                Require(match.ReservedDealer<=match.Seats[match.Dealer].Points,"ディーラー支払い予約");
                Require(match.Participants.All(i=>match.Committed(i)<=match.Seats[i].Points),"プレイヤー支払い予約");
            }
        }

        private static void Require(bool ok,string detail)
        {if(!ok)throw new InvalidOperationException("Blackjack Group Ability Checks: FAIL / "+detail);}
    }
}
#endif
