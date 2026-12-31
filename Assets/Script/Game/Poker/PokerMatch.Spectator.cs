using System;

namespace Game.Poker
{
    public sealed partial class PokerMatch
    {
        /// <summary>全席をCPUで操作するか。</summary>
        public bool AllCpu { get; }

        /// <summary>局ごとに交代する代表席。脱落席は飛ばす。</summary>
        private int CpuRoundActor
        {
            get
            {
                for (int offset = 0; offset < SeatCount; offset++)
                {
                    int index = (Round - 1 + offset) % SeatCount;
                    if (seats[index].Active && !seats[index].Folded) return index;
                }
                return 0;
            }
        }

        /// <summary>全CPU対戦を現在の局面から一段階進める。</summary>
        /// <returns>進行した場合はtrue。</returns>
        public bool StepCpu()
        {
            if (!AllCpu) return false;
            switch (Phase)
            {
                case PokerPhase.Bet:
                    return MaxBet > 0 && Bet(random.Next(1, MaxBet + 1));
                case PokerPhase.Exchange:
                    DrawCpuHands();
                    Phase = PokerPhase.AfterExchange;
                    return true;
                case PokerPhase.AfterExchange:
                    return FinishExchange();
                case PokerPhase.Raise:
                    int limit = MaxRaise;
                    int rank = (int)Abilities.EvaluateHand(CpuRoundActor, seats[CpuRoundActor].Cards).Rank;
                    int amount = rank >= (int)PokerHandRank.TwoPair ? limit :
                        rank >= (int)PokerHandRank.OnePair ? Math.Min(1, limit) : 0;
                    return Raise(amount);
                case PokerPhase.Result:
                    return Advance();
                default:
                    return false;
            }
        }
    }
}
