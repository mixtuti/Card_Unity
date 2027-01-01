#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using Game.Blackjack;
using Game.Cards;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>UIとセーブを変更せず、通常・特殊ルール・能力の整合性を検査する。</summary>
    public static class BlackjackMatchChecks
    {
        private static int doubles, splits, surrenders, insurance, activations;
        [MenuItem("Tools/Card Games/Blackjack/Run Rule Checks")]
        public static void Run()
        {
            doubles=splits=surrenders=insurance=activations=0;
            CheckValues();
            var definitions=BlackjackAbilityRule.Defaults();
            Require(definitions.Length==96&&definitions.All(r=>r.Implemented)&&
                definitions.Select(r=>r.CharacterId+":"+r.Dealer).Distinct().Count()==96,"役割別能力定義");
            var ids=definitions.Where(r=>!r.Dealer).Select(r=>r.CharacterId).ToArray();
            int rounds=0;
            var firsts=new HashSet<int>();
            for(int seed=0;seed<120;seed++)
            {
                var normal=new BlackjackRules{InitialPoints=seed%2==0?5:60,Rounds=8,FirstDealer=4,
                    Double=false,Split=false,Surrender=false,Insurance=false,Abilities=false};
                rounds+=Simulate(normal,seed,null);
                var special=new BlackjackRules{InitialPoints=100,Rounds=16,FirstDealer=-1,RandomDealerEachRound=seed%2==0,Abilities=false};
                rounds+=Simulate(special,seed,null,firsts);
                var skills=new BlackjackRules{InitialPoints=60,Rounds=12,FirstDealer=-1,RandomDealerEachRound=true,Abilities=true};
                rounds+=Simulate(skills,seed,Enumerable.Range(0,5).Select(i=>ids[(seed*5+i)%ids.Length]).ToArray());
            }
            Require(firsts.Count==5,"初回ディーラーのランダム選出");
            Require(doubles>0&&splits>0&&surrenders>0&&insurance>0&&activations>0,"各追加操作と能力の実行");
            Debug.Log("Blackjack Rule Checks: PASS / 360試合・"+rounds+"局 / DOUBLE="+doubles+" SPLIT="+splits+
                " SURRENDER="+surrenders+" INSURANCE="+insurance+" ABILITY="+activations);
        }

        private static CardData Card(int rank,int suit=0)=>CardData.FromId(suit*13+rank-1);
        private static void CheckValues()
        {
            var v=BlackjackValue.Evaluate(new[]{Card(1),Card(6)});
            Require(v.Total==17&&v.Soft,"A+6はSoft17");
            v=BlackjackValue.Evaluate(new[]{Card(1),Card(1,1),Card(9)});
            Require(v.Total==21&&v.Soft,"A+A+9は21");
            v=BlackjackValue.Evaluate(new[]{Card(1),Card(13),Card(8)});
            Require(v.Total==19&&!v.Soft,"Aを1に下げる");
            Require(BlackjackMatch.ResolveDelta(6,21,true,20,false)==9,"ナチュラル1.5倍");
            Require(BlackjackMatch.ResolveDelta(6,21,true,21,true)==0,"BJ同士");
            Require(BlackjackMatch.ResolveDelta(6,21,false,21,true)==-6,"ディーラーBJ優先");
            Require(BlackjackMatch.ResolveDelta(6,22,false,23,false)==-6,"両者BUST");
            Require(BlackjackMatch.ResolveDelta(6,20,false,20,false)==0,"同点");
        }
        private static int Simulate(BlackjackRules rules,int seed,string[] roles,HashSet<int> firsts=null)
        {
            var match=new BlackjackMatch(rules,new System.Random(seed),roles);
            firsts?.Add(match.Dealer);
            if(rules.FirstDealer>=0&&!rules.RandomDealerEachRound)Require(match.Dealer==rules.FirstDealer,"初回固定");
            int total=rules.InitialPoints*BlackjackMatch.SeatCount,guard=0,previousRound=1;
            while(match.Phase!=BlackjackPhase.Finished&&guard++<10000)
            {
                string where=" / seed="+seed+" / round="+match.Round+" / phase="+match.Phase;
                Require(match.Seats.All(s=>s.Points>=0)&&match.Seats.Sum(s=>s.Points)==total,"資金保存"+where);
                var cards=match.Seats.SelectMany(s=>s.Hands).SelectMany(h=>h.Hand).Concat(match.Discard).ToArray();
                Require(cards.Select(c=>c.Id).Distinct().Count()==cards.Length&&
                    cards.All(c=>c.IsValid&&!c.IsJoker)&&cards.Length+match.RemainingCards==52,"カード保存"+where);
                if(!match.IsRoundComplete)
                {
                    Require(match.ReservedDealer<=match.Seats[match.Dealer].Points,"ディーラー支払予約"+where);
                    Require(match.Participants.All(i=>match.Committed(i)<=match.Seats[i].Points),"プレイヤー支払予約"+where);
                }
                switch(match.Phase)
                {
                    case BlackjackPhase.Betting:
                        Require(!match.Advance()&&!match.Hit(match.Turn)&&!match.Bet((match.Turn+1)%5,2),"無効操作");
                        var bets=match.LegalBets();Require(bets.Length>0&&match.Bet(match.Turn,bets[0]),"賭け点予約"+where);
                        break;
                    case BlackjackPhase.Dealing:
                        int expected=match.NextDealSeat;Require(match.DealNext(out int actor)&&actor==expected,"配札順");break;
                    case BlackjackPhase.Insurance:
                        Require(rules.Insurance&&!match.DealerRevealed,"保険中の伏せ札");
                        int max=match.MaxInsurance(match.Turn);
                        Require(!match.Insure(match.Turn,max+1),"保険余力超過");
                        Require(match.Insure(match.Turn,max),"保険操作"+where);if(max>0)insurance++;break;
                    case BlackjackPhase.Player:
                        Require(!match.DealerRevealed,"プレイヤー手番の伏せ札");
                        int turn=match.Turn;
                        if(!rules.Split)Require(!match.CanSplit(turn),"SPLIT OFF");
                        if(!rules.Double)Require(match.MaxDouble(turn)==0,"DOUBLE OFF");
                        if(!rules.Surrender)Require(!match.CanSurrender(turn),"SURRENDER OFF");
                        if(!rules.Abilities)Require(match.AbilityOptions(turn).Length==0,"能力OFF");
                        if(roles==null&&match.CanSplit(turn))
                        {
                            Require(match.Split(turn)&&match.Seats[turn].Hands.Count==2&&match.Seats[turn].Hands.All(h=>!h.Natural),"スプリット");splits++;
                        }
                        else if(roles==null&&match.MaxDouble(turn)>0&&match.Seats[turn].Value.Total>=9&&match.Seats[turn].Value.Total<=11)
                        {Require(match.Double(turn,match.MaxDouble(turn)),"ダブル");doubles++;}
                        else if(roles==null&&match.CanSurrender(turn)&&match.Seats[turn].Value.Total==16)
                        {Require(match.Surrender(turn),"サレンダー");surrenders++;}
                        else Require(match.StepCpu(),"CPU操作"+where);
                        break;
                    case BlackjackPhase.Dealer:
                        Require(match.DealerRevealed&&match.Turn==match.Dealer,"伏せ札公開");
                        Require(match.StepCpu(),"ディーラー操作"+where);break;
                    case BlackjackPhase.RoundResult:
                        Require(match.Seats.Sum(s=>s.Delta)==0,"精算収支"+where);
                        activations+=Enumerable.Range(0,5).Sum(i=>match.AbilityActivations(i));
                        int prev=match.Dealer;previousRound=match.Round;
                        Require(match.Advance(),"次局");
                        if(!match.IsRoundComplete)
                        {
                            Require(match.Round==previousRound+1,"局数");
                            if(rules.RandomDealerEachRound&&match.Seats.Where((s,i)=>i!=prev).Any(s=>s.Points>=3)&&
                                match.Seats.Count(s=>s.Points>=2)>=2)
                                Require(match.Dealer!=prev,"連続ディーラー回避");
                        }
                        break;
                }
            }
            Require(match.Phase==BlackjackPhase.Finished&&match.Round<=rules.Rounds&&!match.Advance()&&!match.StepCpu(),"有限手数・終局後操作");
            Require(match.Seats.Sum(s=>s.Points)==total&&match.Seats.All(s=>s.Points>=0),"最終資金保存");
            return match.Round;
        }
        private static void Require(bool value,string label)
        {if(!value)throw new InvalidOperationException("Blackjack Rule Checks: FAIL / "+label);}
    }
}
#endif
