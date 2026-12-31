using System;
using System.Collections.Generic;
using Game.Cards;

namespace Game.Poker.Abilities
{
    /// <summary>能力条件で使う実物札・役・局開始時の情報を集計する。</summary>
    internal static class PokerAbilityMetrics
    {
        /// <summary>指定した指標を取得する。</summary>
        internal static int Read(PokerAbilityMetric metric, PokerAbilityRule rule, PokerSeat owner,
            IReadOnlyList<PokerSeat> seats, int round, int wins, int losses, int counters, bool used)
        {
            CardData[] hand = owner.Cards;
            int final = hand.Length == PokerHandEvaluator.HandSize ? (int)PokerHandEvaluator.Evaluate(hand).Rank : 0;
            switch (metric)
            {
                case PokerAbilityMetric.None: return 0;
                case PokerAbilityMetric.FinalRank: return final;
                case PokerAbilityMetric.InitialRank: return (int)owner.InitialRank;
                case PokerAbilityMetric.ImprovedRank: return final - (int)owner.InitialRank;
                case PokerAbilityMetric.SuitCount: return Array.FindAll(hand, c => !c.IsJoker && c.Suit == rule.MetricSuit).Length;
                case PokerAbilityMetric.RankCount: return Array.FindAll(hand, c => !c.IsJoker && c.Rank == rule.MetricRank).Length;
                case PokerAbilityMetric.DistinctSuits:
                    var suits = new HashSet<CardSuit>(); foreach (CardData c in hand) if (!c.IsJoker) suits.Add(c.Suit); return suits.Count;
                case PokerAbilityMetric.ConsecutiveRanks: return LongestRun(hand);
                case PokerAbilityMetric.MinColorCount:
                    int red = 0, black = 0; foreach (CardData c in hand) if (!c.IsJoker) { if (c.IsRed) red++; else black++; } return Math.Min(red, black);
                case PokerAbilityMetric.RedPair: return Array.Exists(hand, c => IsRedPairCard(hand,c)) ? 1 : 0;
                case PokerAbilityMetric.ExchangeCount: return owner.ExchangeCount;
                case PokerAbilityMetric.OpeningGap:
                    int gap = 0; foreach (PokerSeat s in seats) if (s.Active) gap = Math.Max(gap, s.RoundStartPoints - owner.RoundStartPoints); return gap;
                case PokerAbilityMetric.OpeningLast:
                    bool higher = false; foreach (PokerSeat s in seats) if (s.Active) { if (s.RoundStartPoints < owner.RoundStartPoints) return 0; higher |= s.RoundStartPoints > owner.RoundStartPoints; } return higher ? 1 : 0;
                case PokerAbilityMetric.Paid: return owner.EntryFee;
                case PokerAbilityMetric.RoundParity: return round % 2;
                case PokerAbilityMetric.WinStreak: return wins;
                case PokerAbilityMetric.LossStreak: return losses;
                case PokerAbilityMetric.Counters: return counters;
                case PokerAbilityMetric.WinnerRankDifference:
                    int difference = int.MaxValue;
                    foreach (PokerSeat s in seats) if (s.Won && s.Cards.Length == PokerHandEvaluator.HandSize)
                        difference = Math.Min(difference, Math.Abs(final - (int)s.FinalRank));
                    return difference;
                case PokerAbilityMetric.SpecialHand: return IsSpecialHand(hand, rule.MetricRank) ? 1 : 0;
                case PokerAbilityMetric.ActionUsed: return used ? 1 : 0;
                default: return 0;
            }
        }

        /// <summary>赤の同数字ペアを構成する札か。</summary>
        internal static bool IsRedPairCard(CardData[] hand, CardData card)
            => card.IsRed && Array.Exists(hand, c => c.IsRed && c.Suit != card.Suit && c.Rank == card.Rank);

        /// <summary>実物札の連続数字数。Aは両端に対応する。</summary>
        private static int LongestRun(CardData[] hand)
        {
            bool[] present = new bool[15];
            foreach (CardData c in hand) if (!c.IsJoker) { present[(int)c.Rank] = true; if (c.Rank == CardRank.Ace) present[14] = true; }
            int best = 0, count = 0;
            for (int i = 1; i < present.Length; i++) { count = present[i] ? count + 1 : 0; best = Math.Max(best, count); }
            return best;
        }

        /// <summary>ツーペア、または指定数字がペア・セット・連番を構成する条件。</summary>
        internal static bool IsSpecialHand(CardData[] hand, CardRank rank)
        {
            return hand.Length == PokerHandEvaluator.HandSize && PokerHandEvaluator.TryEvaluateSpecial(hand, rank, out _);
        }
    }
}
