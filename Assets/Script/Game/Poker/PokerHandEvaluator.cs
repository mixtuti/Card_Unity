using System;
using System.Collections.Generic;
using Game.Cards;

namespace Game.Poker
{
    /// <summary>
    /// 5枚の手札から最も強い役を判定する。Unity UIに依存しない。
    /// </summary>
    public static class PokerHandEvaluator
    {
        /// <summary>手札の枚数。</summary>
        public const int HandSize = 5;

        /// <summary>通常札またはジョーカー1枚を含む手札を評価する。</summary>
        /// <param name="hand">重複のない5枚のカード</param>
        /// <returns>最も強い役と比較値、ジョーカーの代用札</returns>
        public static PokerHandValue Evaluate(IReadOnlyList<CardData> hand)
        {
            if (hand == null || hand.Count != HandSize)
            {
                throw new ArgumentException("5枚の手札を指定してください。", nameof(hand));
            }

            CardData[] cards = new CardData[HandSize];
            HashSet<int> ids = new HashSet<int>();
            int jokerIndex = -1;

            for (int i = 0; i < HandSize; i++)
            {
                CardData card = hand[i];

                if (!card.IsValid || !ids.Add(card.Id))
                {
                    throw new ArgumentException("無効なカードまたは重複カードがあります。", nameof(hand));
                }

                cards[i] = card;

                if (card.IsJoker)
                {
                    jokerIndex = i;
                }
            }

            if (jokerIndex < 0)
            {
                return EvaluateNatural(cards, default(CardData));
            }

            // 同じ数字4枚の場合のみ、物理カードの重複を許したファイブカードを成立させる。
            int commonRank = 0;
            CardData commonCard = default(CardData);
            bool sameRank = true;

            foreach (CardData card in cards)
            {
                if (card.IsJoker) continue;
                int value = RankValue(card);

                if (commonRank == 0)
                {
                    commonRank = value;
                    commonCard = card;
                }
                else if (commonRank != value)
                {
                    sameRank = false;
                }
            }

            if (sameRank)
            {
                return new PokerHandValue(PokerHandRank.FiveOfAKind, commonCard, commonRank);
            }

            // 手札内で重複しない通常札すべてを試し、最強の代用を選ぶ。
            PokerHandValue best = default(PokerHandValue);
            bool found = false;

            for (int id = 0; id < CardData.StandardCardCount; id++)
            {
                if (ids.Contains(id)) continue;

                CardData wild = CardData.FromId(id);
                cards[jokerIndex] = wild;
                PokerHandValue candidate = EvaluateNatural(cards, wild);

                if (!found || candidate.CompareTo(best) > 0)
                {
                    best = candidate;
                    found = true;
                }
            }

            return best;
        }

        /// <summary>特殊上がり条件を満たす最強の役を判定する。ジョーカーは条件を満たす代用も探索する。</summary>
        /// <param name="hand">5枚の実札</param>
        /// <param name="requiredRank">役に関与させる数字</param>
        /// <param name="best">条件を満たす最強の役</param>
        /// <returns>成立する役があるか</returns>
        public static bool TryEvaluateSpecial(IReadOnlyList<CardData> hand, CardRank requiredRank, out PokerHandValue best)
        {
            // 標準評価で入力の妥当性とファイブカードを確認する。
            PokerHandValue normal = Evaluate(hand);
            best = default(PokerHandValue);
            CardData[] cards = new CardData[HandSize];
            var ids = new HashSet<int>();
            int joker = -1;
            for (int i = 0; i < cards.Length; i++) { cards[i] = hand[i]; ids.Add(cards[i].Id); if (cards[i].IsJoker) joker = i; }
            if (joker < 0)
            {
                if (!SpecialEligible(normal, cards, requiredRank)) return false;
                best = normal; return true;
            }
            bool found = false;
            if (normal.Rank == PokerHandRank.FiveOfAKind && normal.WildCard.Rank == requiredRank)
            { best = normal; return true; }
            for (int id = 0; id < CardData.StandardCardCount; id++)
            {
                if (ids.Contains(id)) continue;
                CardData wild = CardData.FromId(id);
                cards[joker] = wild;
                PokerHandValue value = EvaluateNatural(cards, wild);
                if (!SpecialEligible(value, cards, requiredRank)) continue;
                if (!found || value.CompareTo(best) > 0) { best = value; found = true; }
            }
            return found;
        }

        /// <summary>ツーペア、または指定数字が役を構成するか。</summary>
        private static bool SpecialEligible(PokerHandValue value, CardData[] cards, CardRank requiredRank)
        {
            if (value.Rank == PokerHandRank.TwoPair) return true;
            int count = Array.FindAll(cards, c => c.Rank == requiredRank).Length;
            if (value.Rank == PokerHandRank.Straight || value.Rank == PokerHandRank.Flush ||
                value.Rank == PokerHandRank.StraightFlush || value.Rank == PokerHandRank.RoyalFlush) return count > 0;
            return value.Rank != PokerHandRank.HighCard && count >= 2;
        }

        /// <summary>通常札の強さを取得する。Aは最強の14として扱う。</summary>
        /// <param name="card">通常カード</param>
        /// <returns>2〜14の強さ</returns>
        public static int RankValue(CardData card)
        {
            return card.Rank == CardRank.Ace ? 14 : (int)card.Rank;
        }

        /// <summary>置換済みの5枚から役とキッカーを計算する。</summary>
        /// <param name="cards">通常札5枚</param>
        /// <param name="wild">使用した代用札</param>
        /// <returns>役の評価値</returns>
        private static PokerHandValue EvaluateNatural(CardData[] cards, CardData wild)
        {
            int[] counts = new int[15];
            int[] ranks = new int[HandSize];
            bool flush = true;

            for (int i = 0; i < HandSize; i++)
            {
                ranks[i] = RankValue(cards[i]);
                counts[ranks[i]]++;
                flush &= cards[i].Suit == cards[0].Suit;
            }

            Array.Sort(ranks);
            Array.Reverse(ranks);

            List<int> groups = new List<int>();

            // 枚数が多いグループを先にし、同枚数なら数字の降順に並べる。
            for (int count = 4; count >= 1; count--)
            {
                for (int rank = 14; rank >= 2; rank--)
                {
                    if (counts[rank] == count) groups.Add(rank);
                }
            }

            int straight = 0;

            if (groups.Count == HandSize)
            {
                if (ranks[0] - ranks[4] == 4) straight = ranks[0];
                else if (ranks[0] == 14 && ranks[1] == 5 && ranks[4] == 2) straight = 5;
            }

            if (flush && straight > 0)
            {
                return new PokerHandValue(straight == 14 ? PokerHandRank.RoyalFlush :
                    PokerHandRank.StraightFlush, wild, straight);
            }

            int major = groups[0];

            if (counts[major] == 4) return new PokerHandValue(PokerHandRank.FourOfAKind, wild, major, groups[1]);
            if (counts[major] == 3 && counts[groups[1]] == 2) return new PokerHandValue(PokerHandRank.FullHouse, wild, major, groups[1]);
            if (flush) return new PokerHandValue(PokerHandRank.Flush, wild, ranks);
            if (straight > 0) return new PokerHandValue(PokerHandRank.Straight, wild, straight);
            if (counts[major] == 3) return new PokerHandValue(PokerHandRank.ThreeOfAKind, wild, groups.ToArray());
            if (counts[major] == 2 && counts[groups[1]] == 2) return new PokerHandValue(PokerHandRank.TwoPair, wild, groups.ToArray());
            if (counts[major] == 2) return new PokerHandValue(PokerHandRank.OnePair, wild, groups.ToArray());
            return new PokerHandValue(PokerHandRank.HighCard, wild, ranks);
        }
    }
}
