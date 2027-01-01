using System;
using System.Collections.Generic;
using System.Linq;
using Game.Cards;

namespace Game.Blackjack
{
    /// <summary>通常ルールと追加ルールの独立した設定。</summary>
    [Serializable]
    public sealed class BlackjackRules
    {
        public int Rounds = 8, InitialPoints = 60, FirstDealer = 4;
        public int[] BetChoices = { 2, 4, 6 };
        public bool RandomDealerEachRound;
        public bool Double = true, Split = true, Surrender = true, Insurance = true;
        public bool Abilities = true;
    }

    // 元の列挙値を維持して新規状態を末尾に追加。
    public enum BlackjackPhase { Betting, Dealing, Player, Dealer, RoundResult, Finished, Insurance }
    public enum BlackjackHandState { Waiting, Betting, Ready, Playing, Stand, Bust, Natural, Out, Surrender, Failed }
    public enum BlackjackOutcome { None, Win, Lose, Push, Rest }

    /// <summary>Aを必要な分だけ1に下げる実点。能力の比較点とは分離する。</summary>
    public readonly struct BlackjackValue
    {
        public int Total { get; }
        public bool Soft { get; }
        public BlackjackValue(int total, bool soft) { Total = total; Soft = soft; }
        public static BlackjackValue Evaluate(IEnumerable<CardData> cards, IReadOnlyDictionary<int,int> overrides = null)
        {
            int total = 0, aces = 0;
            foreach (var card in cards)
            {
                if (!card.IsValid || card.IsJoker) throw new ArgumentException("BJでは通常札のみ使用します。");
                if (overrides != null && overrides.TryGetValue(card.Id,out int adjusted)) total += adjusted;
                else if (card.Rank == CardRank.Ace) { total += 11; aces++; }
                else total += Math.Min(10, (int)card.Rank);
            }
            while (total > 21 && aces > 0) { total -= 10; aces--; }
            return new BlackjackValue(total, aces > 0);
        }
    }

    /// <summary>スプリット後も独立で精算するハンド。所有者の点数・能力は席側に置く。</summary>
    public sealed class BlackjackHand
    {
        internal readonly List<CardData> Cards = new List<CardData>();
        internal readonly Dictionary<int,int> Overrides = new Dictionary<int,int>();
        public IReadOnlyList<CardData> Hand => Cards.AsReadOnly();
        public int Bet { get; internal set; }
        public int Delta { get; internal set; }
        public BlackjackHandState State { get; internal set; }
        public BlackjackOutcome Outcome { get; internal set; }
        public bool Split { get; internal set; }
        public bool Doubled { get; internal set; }
        public bool Modified { get; internal set; }
        public int Bonus { get; internal set; }
        public int Multiplier { get; internal set; } = 1;
        public bool WinOnlyMultiplier { get; internal set; }
        public int WinCost { get; internal set; }
        public int RiskGoal { get; internal set; }
        /// <summary>妨害後の公開状態（非公開札の内容は含めない）。</summary>
        public string Interference { get; internal set; } = "";
        public BlackjackValue Value => BlackjackValue.Evaluate(Cards, Overrides);
        public int Total => Value.Total + Bonus;
        public bool StoodBelow17 { get; internal set; }
        public bool HitFrom18Safely { get; internal set; }
        public bool RecoveredFromBust { get; internal set; }
        public bool Natural => !Split && !Modified && Cards.Count == 2 && Value.Total == 21;
        internal bool FirstAction => !Modified && !Doubled && Cards.Count == 2 && RiskGoal == 0;
        internal bool Normal => !Natural && !Split && !Doubled && Multiplier == 1;
    }

    /// <summary>1席の試合得点・保険・ハンド・役割別の資源を保つ。</summary>
    public sealed class BlackjackSeat
    {
        internal readonly List<BlackjackHand> MutableHands = new List<BlackjackHand> { new BlackjackHand() };
        public IReadOnlyList<BlackjackHand> Hands => MutableHands.AsReadOnly();
        public int HandIndex { get; internal set; }
        public BlackjackHand Current => MutableHands[HandIndex];
        // v0.1.0互換の参照。複数ハンドの処理はHandsを使う。
        public IReadOnlyList<CardData> Hand => Current.Hand;
        public int Bet => MutableHands.Sum(h=>h.Bet);
        public BlackjackHandState State => Current.State;
        public BlackjackValue Value => Current.Value;
        public bool Natural => Current.Natural;
        public int Points { get; internal set; }
        public int Delta { get; internal set; }
        public BlackjackOutcome Outcome { get; internal set; }
        public int Insurance { get; internal set; }
        public int InsuranceDelta { get; internal set; }
        internal bool InsuranceAnswered;
        internal int? LastPlayer, LastDealer;
        internal int Training, Stars, Offerings;
        internal void Reset(bool active, bool dealer)
        {
            MutableHands.Clear(); MutableHands.Add(new BlackjackHand { State = dealer ? BlackjackHandState.Waiting :
                active ? BlackjackHandState.Betting : BlackjackHandState.Out });
            HandIndex = Delta = Insurance = InsuranceDelta = 0;
            InsuranceAnswered = false; Outcome = BlackjackOutcome.None;
        }
    }

    /// <summary>52枚の山札を共通CardDeckでシャッフルし、BJの底送り・先頭戻しを局内だけ管理する。</summary>
    internal sealed class BlackjackShoe
    {
        private readonly CardDeck source;
        private readonly List<CardData> ordered = new List<CardData>();
        public BlackjackShoe(Random random) { source = new CardDeck(false,random); }
        public int RemainingCount => ordered.Count;
        public bool IsEmpty => ordered.Count == 0;
        public void Reset() { source.Reset();source.Shuffle();ordered.Clear();ordered.AddRange(source.DrawCards(52)); }
        public CardData Draw() { var card=ordered[0];ordered.RemoveAt(0);return card; }
        public CardData[] Peek(int count)=>ordered.Take(count).ToArray();
        public void Bottom(CardData c)=>ordered.Add(c);
        public void Top(CardData c)=>ordered.Insert(0,c);
        public bool Take(int id,out CardData card)
        {
            int i=ordered.FindIndex(c=>c.Id==id);
            if(i<0){card=default(CardData);return false;}
            card=ordered[i];ordered.RemoveAt(i);return true;
        }
    }

    /// <summary>UIから独立したBJ。すべての予約・特殊操作・能力をモデル側で検証する。</summary>
    public sealed partial class BlackjackMatch
    {
        public const int SeatCount = 5;
        private readonly BlackjackSeat[] seats = Enumerable.Range(0, SeatCount).Select(_ => new BlackjackSeat()).ToArray();
        private readonly BlackjackShoe deck;
        private readonly Random random;
        private readonly int[] betChoices;
        private readonly bool randomDealer, allowDouble, allowSplit, allowSurrender, allowInsurance, abilities;
        private readonly List<int> participants = new List<int>();
        private readonly List<CardData> discard = new List<CardData>();
        private int dealIndex, forcedDealerMin;
        private bool insuranceClosed, dealerInitialNatural;
        public IReadOnlyList<BlackjackSeat> Seats => Array.AsReadOnly(seats);
        public IReadOnlyList<int> Participants => participants.AsReadOnly();
        public IReadOnlyList<CardData> Discard => discard.AsReadOnly();
        public BlackjackPhase Phase { get; private set; }
        public int Round { get; private set; }
        public int[] RoundStartScores { get; private set; }
        public int MaxRounds { get; }
        public int Dealer { get; private set; }
        public int Turn { get; private set; } = -1;
        public int RemainingCards => deck.RemainingCount;
        public bool DealerRevealed { get; private set; }
        public bool IsRoundComplete => Phase == BlackjackPhase.RoundResult || Phase == BlackjackPhase.Finished;
        public bool IsLastRound => Round >= MaxRounds || EligibleDealers().Length == 0;
        public bool DoubleEnabled => allowDouble;
        public bool SplitEnabled => allowSplit;
        public bool SurrenderEnabled => allowSurrender;
        public bool InsuranceEnabled => allowInsurance;
        public bool AbilitiesEnabled => abilities;
        public int NextDealSeat => Phase != BlackjackPhase.Dealing ? -1 :
            dealIndex % (participants.Count + 1) == participants.Count ? Dealer : participants[dealIndex % (participants.Count + 1)];

        /// <param name="characterIds">5席の既存キャラID。未指定なら能力なしで従来テスト可能。</param>
        /// <param name="customRules">Inspectorの上書き用能力定義。</param>
        public BlackjackMatch(BlackjackRules rules, Random random = null, string[] characterIds = null,
            BlackjackAbilityRule[] customRules = null, int scaleRounds = 8, int scaleBonus = 1)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            this.random = random ?? new Random();
            MaxRounds = Math.Max(1, Math.Min(100, rules.Rounds));
            int initial = Math.Max(3, Math.Min(100000, rules.InitialPoints));
            betChoices = (rules.BetChoices ?? Array.Empty<int>()).Where(x => x >= 2 && x <= 100000 && x % 2 == 0).Distinct().OrderBy(x => x).Take(3).ToArray();
            if (betChoices.Length == 0 || Profit(betChoices[0]) > initial) betChoices = new[] { 2 };
            foreach (var seat in seats) seat.Points = initial;
            deck = new BlackjackShoe(this.random);
            randomDealer=rules.RandomDealerEachRound;allowDouble=rules.Double;allowSplit=rules.Split;
            allowSurrender=rules.Surrender;allowInsurance=rules.Insurance;abilities=rules.Abilities;
            InitializeAbilities(characterIds,customRules,scaleRounds,scaleBonus);
            int first = rules.FirstDealer < 0 || randomDealer ? this.random.Next(SeatCount) : Math.Min(SeatCount-1,rules.FirstDealer);
            Dealer = (first + SeatCount - 1) % SeatCount;
            if (!StartRound()) throw new InvalidOperationException("BJの初期点が不足しています。");
        }

        public static int Profit(int bet) => bet + bet / 2;
        private int MinimumBet => betChoices[0];
        private int MinimumLiability => Profit(MinimumBet);
        private int[] EligibleDealers() => Enumerable.Range(0,SeatCount).Where(i=>seats[i].Points>=MinimumLiability &&
            Enumerable.Range(0,SeatCount).Any(j=>j!=i&&seats[j].Points>=MinimumBet)).ToArray();
        private int FindDealer()
        {
            int[] eligible=EligibleDealers();if(eligible.Length==0)return -1;
            if(randomDealer&&Round>0)
            {
                int[] alternate=eligible.Where(i=>i!=Dealer).ToArray();
                if(alternate.Length>0)eligible=alternate;
                return eligible[random.Next(eligible.Length)];
            }
            for(int n=1;n<=SeatCount;n++){int i=(Dealer+n)%SeatCount;if(eligible.Contains(i))return i;}
            return -1;
        }

        private bool StartRound()
        {
            int next = FindDealer();if(next<0)return false;
            RoundStartScores=seats.Select(x=>x.Points).ToArray();
            Round++;Dealer=next;DealerRevealed=false;dealIndex=0;forcedDealerMin=0;insuranceClosed=false;dealerInitialNatural=false;
            deck.Reset();discard.Clear();participants.Clear();
            int capacity=seats[Dealer].Points/MinimumLiability;
            for(int offset=1;offset<SeatCount&&participants.Count<capacity;offset++)
            {
                int i=(Dealer+offset)%SeatCount;if(seats[i].Points>=MinimumBet)participants.Add(i);
            }
            for(int i=0;i<SeatCount;i++)seats[i].Reset(participants.Contains(i),i==Dealer);
            ResetRoundAbilities();
            Turn=participants[0];Phase=BlackjackPhase.Betting;return true;
        }

        /// <summary>各ハンドの最大支払いを予約。バースト・サレンダー確定後はディーラー支払枠を解放。</summary>
        private int Liability(BlackjackHand h)
        {
            if(h.State==BlackjackHandState.Bust||h.State==BlackjackHandState.Surrender||h.State==BlackjackHandState.Failed)return 0;
            return (Phase==BlackjackPhase.Betting||Phase==BlackjackPhase.Dealing||h.Natural?Profit(h.Bet):h.Bet)*h.Multiplier;
        }
        public int ReservedDealer => participants.Sum(i=>seats[i].Hands.Sum(Liability)+(insuranceClosed?0:seats[i].Insurance*2));
        public int Committed(int actor)=>seats[actor].Hands.Sum(h=>h.Bet*(h.WinOnlyMultiplier?1:h.Multiplier))+seats[actor].Insurance;
        private int SpareDealer=>Math.Max(0,seats[Dealer].Points-ReservedDealer);
        private int Available(int actor)=>Math.Max(0,seats[actor].Points-Committed(actor));

        public int[] LegalBets()
        {
            if(Phase!=BlackjackPhase.Betting)return Array.Empty<int>();
            int future=participants.Count(i=>i!=Turn&&seats[i].State==BlackjackHandState.Betting);
            return betChoices.Where(x=>x<=seats[Turn].Points&&ReservedDealer+Profit(x)+future*MinimumLiability<=seats[Dealer].Points).ToArray();
        }
        public bool Bet(int actor,int amount)
        {
            if(actor!=Turn||!LegalBets().Contains(amount))return false;
            ClearActionNotices();seats[actor].Current.Bet=amount;seats[actor].Current.State=BlackjackHandState.Ready;
            int next=participants.FindIndex(i=>seats[i].State==BlackjackHandState.Betting);
            if(next>=0)Turn=participants[next];else{Turn=-1;Phase=BlackjackPhase.Dealing;}return true;
        }
        public bool DealNext(out int actor)
        {
            actor=NextDealSeat;if(actor<0)return false;ClearActionNotices();
            seats[actor].Current.Cards.Add(deck.Draw());dealIndex++;
            if(dealIndex==(participants.Count+1)*2)
            {
                foreach(int i in participants)seats[i].Current.State=seats[i].Natural?BlackjackHandState.Natural:BlackjackHandState.Playing;
                dealerInitialNatural=seats[Dealer].Natural;
                if(allowInsurance&&seats[Dealer].Hand[0].Rank==CardRank.Ace){Phase=BlackjackPhase.Insurance;Turn=participants[0];}
                else ResolveInitial();
            }
            return true;
        }

        /// <summary>保険は元の賭け点の半額まで。ディーラーBJに対する最大2倍の利益も予約。</summary>
        public int MaxInsurance(int actor)=>Phase==BlackjackPhase.Insurance&&Turn==actor&&!seats[actor].InsuranceAnswered?
            Math.Max(0,Math.Min(seats[actor].Bet/2,Math.Min(Available(actor),SpareDealer/2))):0;
        public bool Insure(int actor,int amount)
        {
            if(Phase!=BlackjackPhase.Insurance||Turn!=actor||amount<0||amount>MaxInsurance(actor)||seats[actor].InsuranceAnswered)return false;
            ClearActionNotices();seats[actor].Insurance=amount;seats[actor].InsuranceAnswered=true;
            int index=participants.FindIndex(i=>!seats[i].InsuranceAnswered);
            if(index>=0)Turn=participants[index];else ResolveInitial();
            return true;
        }
        private void ResolveInitial()
        {
            if(dealerInitialNatural)BeginDealer();
            else{insuranceClosed=true;AdvancePlayer(-1);}
        }

        private void AdvancePlayer(int previous)
        {
            if(previous>=0)
            {
                var s=seats[previous];
                for(int h=s.HandIndex+1;h<s.Hands.Count;h++)if(s.Hands[h].State==BlackjackHandState.Playing)
                {s.HandIndex=h;Turn=previous;Phase=BlackjackPhase.Player;return;}
            }
            int start=previous<0?0:participants.IndexOf(previous)+1;
            for(int k=start;k<participants.Count;k++)
            {
                int i=participants[k];int h=seats[i].MutableHands.FindIndex(x=>x.State==BlackjackHandState.Playing);
                if(h>=0){seats[i].HandIndex=h;Turn=i;Phase=BlackjackPhase.Player;return;}
            }
            BeginDealer();
        }
        private void BeginDealer()
        {
            Turn=Dealer;Phase=BlackjackPhase.Dealer;DealerRevealed=true;
            seats[Dealer].Current.State=seats[Dealer].Natural?BlackjackHandState.Natural:BlackjackHandState.Playing;
        }
        private bool IsPlayerTurn(int actor)=>actor>=0&&actor==Turn&&Phase==BlackjackPhase.Player&&seats[actor].State==BlackjackHandState.Playing;
        private bool IsDealerTurn(int actor)=>actor>=0&&actor==Turn&&Phase==BlackjackPhase.Dealer;
        private bool MustDealerHit=>forcedDealerMin>0&&seats[Dealer].Value.Total>=forcedDealerMin&&seats[Dealer].Value.Total<=20&&!deck.IsEmpty;
        private bool AnyLivePlayer=>participants.Any(i=>seats[i].Hands.Any(h=>h.State!=BlackjackHandState.Bust&&h.State!=BlackjackHandState.Surrender&&h.State!=BlackjackHandState.Failed));
        public bool CanHit(int actor)=>!deck.IsEmpty&&(IsPlayerTurn(actor)&&seats[actor].Current.Total<21||
            IsDealerTurn(actor)&&!seats[Dealer].Natural&&AnyLivePlayer&&(seats[Dealer].Value.Total<17||MustDealerHit));
        public bool CanStand(int actor)=>IsPlayerTurn(actor)&&(seats[actor].Current.RiskGoal==0||
            seats[actor].Current.Total>=seats[actor].Current.RiskGoal||deck.IsEmpty)||IsDealerTurn(actor)&&!CanHit(actor);

        /// <summary>ダブルは最初の2枚のみ、追加1〜元賭け点まで。引いた後は強制終了。</summary>
        public int MaxDouble(int actor)
        {
            if(!allowDouble||!IsPlayerTurn(actor)||!seats[actor].Current.FirstAction||deck.IsEmpty)return 0;
            var h=seats[actor].Current;return Math.Max(0,Math.Min(h.Bet,Math.Min(Available(actor),SpareDealer)));
        }
        public bool Double(int actor,int amount)
        {
            if(amount<1||amount>MaxDouble(actor))return false;ClearActionNotices();
            var h=seats[actor].Current;h.Bet+=amount;h.Doubled=true;h.Cards.Add(deck.Draw());AfterDraw(actor,true);return true;
        }
        /// <summary>同数字の初手を2ハンドへ分離。同額の追加予約・2枚の山札が必要。再スプリットなし。</summary>
        public bool CanSplit(int actor)=>allowSplit&&IsPlayerTurn(actor)&&seats[actor].Hands.Count==1&&seats[actor].Current.FirstAction&&
            seats[actor].Hand[0].Rank==seats[actor].Hand[1].Rank&&deck.RemainingCount>=2&&
            seats[actor].Bet<=Available(actor)&&seats[actor].Bet<=SpareDealer;
        public bool Split(int actor)
        {
            if(!CanSplit(actor))return false;ClearActionNotices();var s=seats[actor];var original=s.Current;
            CardData a=original.Cards[0],b=original.Cards[1];int bet=original.Bet;
            s.MutableHands.Clear();
            foreach(var c in new[]{a,b})
            {
                var h=new BlackjackHand{Bet=bet,Split=true,State=BlackjackHandState.Playing};
                h.Cards.Add(c);h.Cards.Add(deck.Draw());
                if(c.Rank==CardRank.Ace||h.Value.Total==21)h.State=BlackjackHandState.Stand;
                s.MutableHands.Add(h);
            }
            s.HandIndex=0;if(s.Current.State!=BlackjackHandState.Playing)AdvancePlayer(actor);return true;
        }
        public bool CanSurrender(int actor)=>allowSurrender&&IsPlayerTurn(actor)&&seats[actor].Hands.Count==1&&
            seats[actor].Current.FirstAction&&!seats[actor].Current.Split;
        public bool Surrender(int actor)
        {
            if(!CanSurrender(actor))return false;ClearActionNotices();
            seats[actor].Current.State=BlackjackHandState.Surrender;AdvancePlayer(actor);return true;
        }
        public bool Hit(int actor)
        {
            if(!CanHit(actor))return false;ClearActionNotices();
            if(IsDealerTurn(actor)&&MustDealerHit)forcedDealerMin=0;
            var hand=seats[actor].Current;
            bool risky=IsPlayerTurn(actor)&&hand.Total>=18;
            hand.Cards.Add(deck.Draw());
            if(risky&&hand.Total<=21)hand.HitFrom18Safely=true;
            AfterDraw(actor,false);return true;
        }
        private void AfterDraw(int actor,bool forceStand)
        {
            var h=seats[actor].Current;
            if(h.Total>21){TryRecoverBust(actor,ref forceStand);if(h.Total<=21)h.RecoveredFromBust=true;}
            if(h.Total>21)h.State=BlackjackHandState.Bust;
            else if(forceStand||h.Total==21||h.RiskGoal>0&&(h.Total>=h.RiskGoal||deck.IsEmpty))h.State=BlackjackHandState.Stand;
            if(IsDealerTurn(actor))
            {
                if(h.State==BlackjackHandState.Bust||forceStand||h.State==BlackjackHandState.Stand&&h.Total==21)Settle();
            }
            else if(h.State!=BlackjackHandState.Playing||deck.IsEmpty)
            {
                if(h.State==BlackjackHandState.Playing)h.State=BlackjackHandState.Stand;
                AdvancePlayer(actor);
            }
        }
        private void FinishHand(int actor)
        {
            var h=seats[actor].Current;
            if(h.State!=BlackjackHandState.Natural&&h.State!=BlackjackHandState.Bust)h.State=BlackjackHandState.Stand;
            if(IsDealerTurn(actor))Settle();else AdvancePlayer(actor);
        }
        public bool Stand(int actor)
        {
            if(!CanStand(actor))return false;ClearActionNotices();
            if(IsPlayerTurn(actor)&&seats[actor].Current.Total<17)seats[actor].Current.StoodBelow17=true;
            FinishHand(actor);return true;
        }

        public static int ResolveDelta(int bet,int playerTotal,bool playerNatural,int dealerTotal,bool dealerNatural)
        {
            if(playerTotal>21)return -bet;if(dealerNatural)return playerNatural?0:-bet;if(playerNatural)return Profit(bet);
            if(dealerTotal>21||playerTotal>dealerTotal)return bet;return playerTotal==dealerTotal?0:-bet;
        }
        private void Settle()
        {
            if(Phase!=BlackjackPhase.Dealer)return;
            var dealer=seats[Dealer];int sum=0;
            PrepareSettlementAbilities();
            foreach(int i in participants)
            {
                var p=seats[i];int handSum=0;
                foreach(var h in p.Hands)
                {
                    int delta=h.State==BlackjackHandState.Surrender?-h.Bet/2:h.State==BlackjackHandState.Failed?-h.Bet:
                        ResolveDelta(h.Bet,h.Total,h.Natural,dealer.Current.Total,dealer.Natural);
                    delta=ApplySettlementAbility(i,h,delta);
                    if(h.Multiplier>1&&(!h.WinOnlyMultiplier||delta>0))delta*=h.Multiplier;
                    if(delta>0)delta=Math.Max(0,delta-h.WinCost);
                    h.Delta=delta;h.Outcome=Outcome(delta);handSum+=delta;
                }
                p.InsuranceDelta=dealerInitialNatural?p.Insurance*2:-p.Insurance;
                p.LastPlayer=handSum;p.Delta=handSum+p.InsuranceDelta;p.Outcome=Outcome(p.Delta);sum+=p.Delta;
            }
            dealer.Delta=-sum;dealer.LastDealer=dealer.Delta;dealer.Outcome=Outcome(dealer.Delta);
            dealer.Current.Delta=dealer.Delta;dealer.Current.Outcome=dealer.Outcome;
            for(int i=0;i<SeatCount;i++){seats[i].Points+=seats[i].Delta;if(seats[i].State==BlackjackHandState.Out)seats[i].Outcome=BlackjackOutcome.Rest;}
            ResolveResources();forcedDealerMin=0;insuranceClosed=true;Turn=-1;Phase=BlackjackPhase.RoundResult;
        }
        private static BlackjackOutcome Outcome(int delta)=>delta>0?BlackjackOutcome.Win:delta<0?BlackjackOutcome.Lose:BlackjackOutcome.Push;
        public bool Advance()
        {
            if(Phase!=BlackjackPhase.RoundResult)return false;ClearActionNotices();
            if(IsLastRound)Phase=BlackjackPhase.Finished;else StartRound();return true;
        }

        /// <summary>通常CPUは公開札だけで判断。許可された能力だけ専用情報を参照。</summary>
        public bool StepCpu()
        {
            if(Phase==BlackjackPhase.Betting){int[] o=LegalBets();return o.Length>0&&Bet(Turn,o[o.Length/2]);}
            if(Phase==BlackjackPhase.Insurance)
            {
                // CPUは公開済みのカードだけで保険の期待値を推定する。
                var visible=participants.SelectMany(i=>seats[i].Hand).Concat(seats[Dealer].Hand.Take(1)).ToArray();
                int unseen=52-visible.Length,ten=16-visible.Count(c=>(int)c.Rank>=10);
                return Insure(Turn,ten*3>unseen?MaxInsurance(Turn):0);
            }
            if(Phase!=BlackjackPhase.Player&&Phase!=BlackjackPhase.Dealer)return false;
            if(TryCpuAbility(Turn))return true;
            // 自分の先読みで得た情報だけを、次の1手に使用する。
            if(knownNext[Turn]>=0)
            {
                var current=seats[Turn].Current;
                int next=BlackjackValue.Evaluate(current.Cards.Concat(new[]{CardData.FromId(knownNext[Turn])}),current.Overrides).Total+current.Bonus;
                if(CanHit(Turn)&&next<=21&&next>current.Total)return Hit(Turn);
                if(CanStand(Turn))return Stand(Turn);
            }
            if(Phase==BlackjackPhase.Dealer)return CanHit(Turn)?Hit(Turn):Stand(Turn);
            var h=seats[Turn].Current;var value=h.Value;int up=BlackjackValue.Evaluate(new[]{seats[Dealer].Hand[0]}).Total;
            if(CanSplit(Turn)&&(h.Hand[0].Rank==CardRank.Ace||h.Hand[0].Rank==CardRank.Eight))return Split(Turn);
            if(CanSurrender(Turn)&&!value.Soft&&value.Total==16&&up>=9)return Surrender(Turn);
            int add=MaxDouble(Turn);if(add>0&&!value.Soft&&value.Total==11&&up<11)return Double(Turn,add);
            bool hit=value.Soft?value.Total<18||value.Total==18&&up>=9:value.Total<12||value.Total<17&&up>=7||value.Total==12&&up<=3;
            return CanHit(Turn)&&(hit||!CanStand(Turn))?Hit(Turn):Stand(Turn);
        }
    }
}
