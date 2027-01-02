using System;
using System.Linq;
using System.Collections.Generic;
using Game.Cards;
using Game.Poker;
using Framework.Network.Integrations.Mirror;

namespace Game.Online
{
    /// <summary>ホスト専用の4人ドローポーカー。ソロの役判定・CPU判断を再利用し、通信やUIを持たない。</summary>
    public sealed class OnlinePokerMatch : IOnlinePokerSession
    {
        private const int Count=FriendNetworkManager.PokerSeats;
        public const int ExchangeLimit=3;
        public const int BetLimit=3;
        private sealed class Seat
        {
            public bool Cpu,Active,Folded,Done,Won;
            public int Points,StartPoints,Paid,Choice,ExchangeCount;
            public CardData[] Cards=Array.Empty<CardData>();
        }
        private readonly Seat[] seats;
        private readonly LobbyPokerRules rules;
        private readonly Random random;
        private CardDeck deck;
        private int step,version,round, pot,entryFee,raiseAmount,raiser=-1,prize,bonus;
        private bool foldWin;
        private OnlinePokerPhase phase;

        public OnlinePokerMatch(LobbyPokerRules rules,bool[] cpu,Random random=null)
        {
            if(!rules.Valid||rules.Abilities||rules.Bonds||cpu==null||cpu.Length!=Count||cpu[0])
                throw new ArgumentException("オンラインの通常ポーカー設定が不正です。");
            this.rules=rules;this.random=random??new Random();
            seats=cpu.Select(c=>new Seat { Cpu=c,Points=rules.InitialPoints }).ToArray();
            Deal();
        }

        private bool Contender(int i)=>seats[i].Active&&!seats[i].Folded;
        private int Contenders()=>Enumerable.Range(0,Count).Count(Contender);
        private int CommonBet=>Math.Min(BetLimit,seats.Where(s=>s.Active).Select(s=>s.Points).DefaultIfEmpty(0).Min());
        private int RaiseLimit(int actor)=>Math.Min(BetLimit,Math.Min(seats[actor].Points,
            Enumerable.Range(0,Count).Where(i=>i!=actor&&Contender(i)).Select(i=>seats[i].Points).DefaultIfEmpty(0).Max()));

        private void Enter(OnlinePokerPhase next)
        {
            phase=next;step++;
            foreach(var s in seats){s.Done=false;s.Choice=0;}
        }

        private void Deal()
        {
            round++;pot=entryFee=raiseAmount=prize=bonus=0;raiser=-1;foldWin=false;
            deck=new CardDeck(rules.Joker,random);deck.Shuffle();
            foreach(var s in seats)
            {
                s.Active=s.Points>0;s.StartPoints=s.Points;s.Folded=s.Won=false;
                s.Paid=s.ExchangeCount=0;s.Cards=s.Active?new CardData[5]:Array.Empty<CardData>();
            }
            for(int n=0;n<5;n++)foreach(var s in seats)if(s.Active)s.Cards[n]=deck.Draw();
            Enter(OnlinePokerPhase.Bet);
            Progress();
        }

        private void Pay(Seat seat,int points)
        {seat.Points-=points;seat.Paid+=points;pot+=points;}

        private void Draw(Seat seat,int[] ids)
        {
            // 受理済みの実IDだけ交換。交換した札はその局の山札へ戻さない。
            foreach(int id in ids)
            {
                int i=Array.FindIndex(seat.Cards,c=>c.Id==id);
                seat.Cards[i]=deck.Draw();
            }
            seat.ExchangeCount=ids.Length;
        }

        private bool Needs(int i)
        {
            var s=seats[i];
            if(!Contender(i)||s.Done)return false;
            switch(phase)
            {
                case OnlinePokerPhase.Bet:case OnlinePokerPhase.Exchange:return true;
                case OnlinePokerPhase.Raise:return RaiseLimit(i)>0;
                case OnlinePokerPhase.Call:return i!=raiser && s.Points>=raiseAmount;
                default:return false;
            }
        }

        /// <summary>同時操作は同一Stepで受理し、本人の二重操作・古い局面・他人の札は拒否する。</summary>
        public bool TryAct(int seat,int expectedStep,OnlinePokerAction action,int amount,int[] ids)
        {
            if(seat<0||seat>=Count||seats[seat].Cpu||expectedStep!=step)return false;
            ids=ids??Array.Empty<int>();
            if(ids.Length>ExchangeLimit)return false;
            if(action!=OnlinePokerAction.Exchange&&ids.Length!=0)return false;
            if(action!=OnlinePokerAction.Bet&&action!=OnlinePokerAction.Raise&&amount!=0)return false;
            if(action==OnlinePokerAction.Advance)
            {
                if(seat!=0||phase!=OnlinePokerPhase.Result)return false;
                if(round>=rules.Rounds||seats.Count(s=>s.Points>0)<=1)Enter(OnlinePokerPhase.Finished);
                else Deal();
                version++;return true;
            }
            if(!Needs(seat))return false;
            var s=seats[seat];
            switch(phase)
            {
                case OnlinePokerPhase.Bet:
                    if(action!=OnlinePokerAction.Bet||amount<1||amount>CommonBet)return false;
                    s.Choice=amount;break;
                case OnlinePokerPhase.Exchange:
                    if(action==OnlinePokerAction.Fold)
                    {if(Contenders()<=1)return false;s.Folded=true;}
                    else if(action==OnlinePokerAction.Exchange)
                    {
                        if(ids.Distinct().Count()!=ids.Length||ids.Any(id=>!s.Cards.Any(c=>c.Id==id)))return false;
                        Draw(s,ids);
                    }
                    else return false;
                    break;
                case OnlinePokerPhase.Raise:
                    if(action==OnlinePokerAction.Fold)
                    {if(Contenders()<=1)return false;s.Folded=true;}
                    else if(action==OnlinePokerAction.Raise)
                    {if(amount<0||amount>RaiseLimit(seat))return false;s.Choice=amount;}
                    else return false;
                    break;
                case OnlinePokerPhase.Call:
                    if(action==OnlinePokerAction.Call)Pay(s,raiseAmount);
                    else if(action==OnlinePokerAction.Fold)s.Folded=true;
                    else return false;
                    break;
                default:return false;
            }
            s.Done=true;Progress();version++;return true;
        }

        /// <summary>確定した賭け・交換・コールを保持し、未確定の操作だけCPUで処理する。</summary>
        public bool TryTakeOver(int seat)
        {
            if(seat<=0||seat>=Count||seats[seat].Cpu)return false;
            seats[seat].Cpu=true;Progress();version++;
            return true;
        }

        /// <summary>CPUは自席の札だけで判断。人間の入力待ちまで、または局結果まで進行する。</summary>
        private void Progress()
        {
            while(phase<OnlinePokerPhase.Result)
            {
                if(Contenders()<=1){Settle();return;}
                if(phase==OnlinePokerPhase.Bet)
                {
                    // 人間の最低希望参加料を採用。人間脱落後はCPUだけで1～3点を決定。
                    if(Enumerable.Range(0,Count).Any(i=>!seats[i].Cpu&&Needs(i)))return;
                    var humans=seats.Where(s=>s.Active&&(!s.Cpu||s.Done&&s.Choice>0)).ToArray();
                    entryFee=humans.Length>0?humans.Min(s=>s.Choice):random.Next(1,CommonBet+1);
                    foreach(var s in seats)if(s.Active)Pay(s,entryFee);
                    Enter(OnlinePokerPhase.Exchange);continue;
                }
                if(phase==OnlinePokerPhase.Exchange)
                {
                    for(int i=0;i<Count;i++)if(seats[i].Cpu&&Needs(i))
                    {
                        var s=seats[i];Draw(s,PokerCpu.ChooseDiscards(s.Cards).Select(index=>s.Cards[index].Id).ToArray());s.Done=true;
                    }
                    if(Enumerable.Range(0,Count).Any(Needs))return;
                    if(!rules.Raise){Settle();return;}
                    Enter(OnlinePokerPhase.Raise);continue;
                }
                if(phase==OnlinePokerPhase.Raise)
                {
                    // 人間が残っている場合は人間が提案、CPUのみなら従来の役に基づく提案。
                    bool human=Enumerable.Range(0,Count).Any(i=>Contender(i)&&!seats[i].Cpu);
                    for(int i=0;i<Count;i++)if(seats[i].Cpu&&Needs(i))
                    {
                        var s=seats[i];
                        if(!human)
                        {
                            var rank=PokerHandEvaluator.Evaluate(s.Cards).Rank;
                            s.Choice=rank>=PokerHandRank.TwoPair?RaiseLimit(i):rank>=PokerHandRank.OnePair?Math.Min(1,RaiseLimit(i)):0;
                        }
                        s.Done=true;
                    }
                    if(Enumerable.Range(0,Count).Any(Needs))return;
                    // 同額なら局ごとに起点を回す。最高額の提案だけを採用。
                    for(int offset=0;offset<Count;offset++)
                    {
                        int i=(round-1+offset)%Count;
                        int choice=Contender(i)?Math.Min(seats[i].Choice,RaiseLimit(i)):0;
                        if(choice>raiseAmount){raiseAmount=choice;raiser=i;}
                    }
                    if(raiser<0){Settle();return;}
                    Pay(seats[raiser],raiseAmount);
                    Enter(OnlinePokerPhase.Call);continue;
                }
                if(phase==OnlinePokerPhase.Call)
                {
                    for(int i=0;i<Count;i++)
                    {
                        var s=seats[i];if(i==raiser||!Contender(i)||s.Done)continue;
                        if(s.Points<raiseAmount){s.Folded=s.Done=true;continue;}
                        if(!s.Cpu)continue;
                        if(PokerCpu.ShouldCall(PokerHandEvaluator.Evaluate(s.Cards),s.Points,raiseAmount,random))Pay(s,raiseAmount);
                        else s.Folded=true;
                        s.Done=true;
                    }
                    if(Enumerable.Range(0,Count).Any(Needs))return;
                    Settle();return;
                }
            }
        }

        private void Settle()
        {
            var contenders=Enumerable.Range(0,Count).Where(Contender).ToArray();
            if(contenders.Length==0)throw new InvalidOperationException("勝負対象が存在しません。");
            foldWin=contenders.Length==1;
            // コールが1人もいないレイズの未受諾分は返す。
            if(foldWin&&phase==OnlinePokerPhase.Call&&raiser>=0)
            {seats[raiser].Points+=raiseAmount;seats[raiser].Paid-=raiseAmount;pot-=raiseAmount;}
            var winners=new List<int>();
            PokerHandValue best=default;
            foreach(int i in contenders)
            {
                var value=PokerHandEvaluator.Evaluate(seats[i].Cards);
                int comparison=winners.Count==0?1:value.CompareTo(best);
                if(comparison>0){winners.Clear();best=value;}
                if(comparison>=0)winners.Add(i);
            }
            int multiplier=rules.Multiplier&&!foldWin?MultiplierQuarters(best.Rank):4;
            bonus=pot*(multiplier-4)/4;prize=pot+bonus;
            for(int i=0;i<winners.Count;i++)
            {
                var s=seats[winners[i]];s.Won=true;s.Points+=prize/winners.Count+(i<prize%winners.Count?1:0);
            }
            pot=0;Enter(OnlinePokerPhase.Result);
        }

        // ソロ版と同じ1/4単位の役倍率。通常ルールの配当を維持。
        private static int MultiplierQuarters(PokerHandRank rank)
        {
            switch(rank)
            {
                case PokerHandRank.TwoPair:return 5;
                case PokerHandRank.ThreeOfAKind:return 6;
                case PokerHandRank.Straight:return 7;
                case PokerHandRank.Flush:return 8;
                case PokerHandRank.FullHouse:return 9;
                case PokerHandRank.FourOfAKind:return 10;
                case PokerHandRank.StraightFlush:return 12;
                case PokerHandRank.RoyalFlush:return 16;
                case PokerHandRank.FiveOfAKind:return 20;
                default:return 4;
            }
        }

        /// <summary>未公開札を除外した、その接続専用の新しいスナップショットを生成する。</summary>
        public OnlinePokerSnapshot Snapshot(int viewer)
        {
            if(viewer<0||viewer>=Count||seats[viewer].Cpu)throw new ArgumentOutOfRangeException(nameof(viewer));
            bool result=phase>=OnlinePokerPhase.Result;
            var view=new OnlinePokerSeatState[Count];
            for(int i=0;i<Count;i++)
            {
                var s=seats[i];
                bool visible=s.Active&&(i==viewer||(result&&!foldWin&&!s.Folded));
                view[i]=new OnlinePokerSeatState {
                    Points=s.Points,Active=s.Active,Folded=s.Folded,Submitted=!Needs(i),Won=result&&s.Won,
                    CardCount=s.Cards.Length,ExchangeCount=s.ExchangeCount,Delta=result?s.Points-s.StartPoints:0,
                    Cards=visible?s.Cards.Select(c=>c.Id).ToArray():Array.Empty<int>(),
                    HandName=visible?PokerHandEvaluator.Evaluate(s.Cards).DisplayName:"",AbilityStatus=""
                };
            }
            return new OnlinePokerSnapshot { Phase=phase,Step=step,Version=version,Round=round,MaxRounds=rules.Rounds,
                Pot=pot,EntryFee=entryFee,RaiseAmount=raiseAmount,Raiser=raiser,Prize=prize,Bonus=bonus,FoldWin=foldWin,
                Viewer=viewer,CanAct=Needs(viewer),SelectionLimit=ExchangeLimit,AbilityName="",AbilityOption="",PrivateInfo="",Notices=Array.Empty<OnlinePokerNotice>(),Limit=phase==OnlinePokerPhase.Bet?CommonBet:phase==OnlinePokerPhase.Raise?RaiseLimit(viewer):0,
                Seats=view };
        }
    }
}
