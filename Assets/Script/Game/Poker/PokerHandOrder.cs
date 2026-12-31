using System;
using Game.Cards;

namespace Game.Poker
{
    /// <summary>役判定や試合の状態を変えず、表示用の順序だけを作る。</summary>
    public static class PokerHandOrder
    {
        /// <summary>5枚の手札の表示用コピーを生成する。</summary>
        /// <param name="hand">配札順・交換位置順の実手札</param>
        /// <param name="mode">表示順</param>
        /// <returns>並び替え済みコピー</returns>
        public static CardData[] Sort(CardData[] hand, PokerHandSortMode mode)
        {
            CardData[] result = (CardData[])hand.Clone();
            if (result.Length == 0 || mode == PokerHandSortMode.Original) return result;

            if (mode == PokerHandSortMode.Rank || mode == PokerHandSortMode.Suit)
            {
                Array.Sort(result, (a, b) => CompareCards(a, b, mode == PokerHandSortMode.Suit));
                return result;
            }

            PokerHandValue value = PokerHandEvaluator.Evaluate(result);
            int[] counts = new int[16];
            foreach (CardData card in result) counts[EffectiveRank(card, value)]++;
            bool wheel = (value.Rank == PokerHandRank.Straight || value.Rank == PokerHandRank.StraightFlush)
                && counts[14] == 1 && counts[2] == 1 && counts[3] == 1 && counts[4] == 1 && counts[5] == 1;

            Array.Sort(result, (a, b) =>
            {
                int ar = EffectiveRank(a, value);
                int br = EffectiveRank(b, value);
                bool grouped = value.Rank == PokerHandRank.OnePair ||
                    value.Rank == PokerHandRank.TwoPair || value.Rank == PokerHandRank.ThreeOfAKind ||
                    value.Rank == PokerHandRank.FullHouse || value.Rank == PokerHandRank.FourOfAKind ||
                    value.Rank == PokerHandRank.FiveOfAKind;

                if (grouped)
                {
                    bool ag = counts[ar] > 1;
                    bool bg = counts[br] > 1;
                    if (ag != bg) return mode == PokerHandSortMode.RoleLeft ? bg.CompareTo(ag) : ag.CompareTo(bg);
                    if (ag && bg)
                    {
                        int countOrder = counts[br].CompareTo(counts[ar]);
                        if (countOrder != 0) return countOrder;
                        int rankOrder = br.CompareTo(ar);
                        if (rankOrder != 0) return rankOrder;
                    }
                }

                if (wheel)
                {
                    if (ar == 14) ar = 1;
                    if (br == 14) br = 1;
                }

                int order = ar.CompareTo(br);
                return order != 0 ? order : a.Id.CompareTo(b.Id);
            });
            return result;
        }

        /// <summary>ジョーカーを代用札の数字として扱う。</summary>
        /// <param name="card">実物のカード</param>
        /// <param name="value">手札の評価</param>
        /// <returns>役に使用される数字</returns>
        private static int EffectiveRank(CardData card, PokerHandValue value)
        {
            return PokerHandEvaluator.RankValue(card.IsJoker && value.WildCard.IsValid ? value.WildCard : card);
        }

        /// <summary>通常の数字順またはマーク順で比較する。</summary>
        /// <param name="a">比較元</param>
        /// <param name="b">比較先</param>
        /// <param name="suitFirst">マークを優先するか</param>
        /// <returns>比較結果</returns>
        private static int CompareCards(CardData a, CardData b, bool suitFirst)
        {
            if (a.IsJoker != b.IsJoker) return a.IsJoker ? 1 : -1;
            int rank = PokerHandEvaluator.RankValue(a).CompareTo(PokerHandEvaluator.RankValue(b));
            int suit = a.Suit.CompareTo(b.Suit);
            return suitFirst ? (suit != 0 ? suit : rank) : (rank != 0 ? rank : suit);
        }
    }
}
