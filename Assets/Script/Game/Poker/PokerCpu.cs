using System;
using System.Collections.Generic;
using Game.Cards;

namespace Game.Poker
{
    /// <summary>
    /// 自分の手札だけで交換とコールを判断する基本CPU。
    /// </summary>
    public static class PokerCpu
    {
        /// <summary>交換するカードの添字を最大3つ決める。</summary>
        /// <param name="hand">CPU自身の5枚の手札</param>
        /// <returns>交換対象の添字</returns>
        public static int[] ChooseDiscards(IReadOnlyList<CardData> hand)
        {
            PokerHandValue value = PokerHandEvaluator.Evaluate(hand);
            if (value.Rank >= PokerHandRank.Straight) return Array.Empty<int>();

            int[] ranks = new int[15];
            int[] suits = new int[5];
            bool[] keep = new bool[5];
            bool hasJoker = false;

            foreach (CardData card in hand)
            {
                if (card.IsJoker) hasJoker = true;
                else
                {
                    ranks[PokerHandEvaluator.RankValue(card)]++;
                    suits[(int)card.Suit]++;
                }
            }

            if (hasJoker)
            {
                int bestRank = 2;
                for (int rank = 2; rank <= 14; rank++)
                    if (ranks[rank] >= ranks[bestRank]) bestRank = rank;

                for (int i = 0; i < 5; i++)
                    keep[i] = hand[i].IsJoker || PokerHandEvaluator.RankValue(hand[i]) == bestRank;
            }
            else
            {
                int kept = 0;

                for (int i = 0; i < 5; i++)
                {
                    keep[i] = ranks[PokerHandEvaluator.RankValue(hand[i])] >= 2;
                    if (keep[i]) kept++;
                }

                if (kept == 0)
                {
                    // 4枚同じマークならフラッシュ候補、それ以外は上位2枚を保持する。
                    int flushSuit = Array.IndexOf(suits, 4);

                    if (flushSuit >= 1)
                    {
                        for (int i = 0; i < 5; i++) keep[i] = (int)hand[i].Suit == flushSuit;
                    }
                    else
                    {
                        int[] indices = { 0, 1, 2, 3, 4 };
                        Array.Sort(indices, (a, b) => PokerHandEvaluator.RankValue(hand[b])
                            .CompareTo(PokerHandEvaluator.RankValue(hand[a])));
                        keep[indices[0]] = true;
                        keep[indices[1]] = true;
                    }
                }
            }

            List<int> discard = new List<int>(3);
            for (int i = 0; i < 5 && discard.Count < 3; i++)
                if (!keep[i]) discard.Add(i);

            return discard.ToArray();
        }

        /// <summary>追加参加料へのコールを判定する。</summary>
        /// <param name="value">CPU自身の役</param>
        /// <param name="points">CPUの残りおやつ点</param>
        /// <param name="amount">追加参加料</param>
        /// <param name="random">試合共通の乱数源</param>
        /// <returns>コールする場合はtrue</returns>
        public static bool ShouldCall(PokerHandValue value, int points, int amount, Random random)
        {
            if (points < amount) return false;
            return value.Rank >= PokerHandRank.TwoPair ||
                (value.Rank == PokerHandRank.OnePair &&
                    (amount == 1 || (amount == 2 && random.NextDouble() < 0.35)));
        }
    }
}
