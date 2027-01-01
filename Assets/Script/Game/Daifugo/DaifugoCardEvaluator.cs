using System.Collections.Generic;
using Game.Cards;

namespace Game.Daifugo
{
    /// <summary>同数字の組の判定結果。ジョーカー単独は通常数字から独立する。</summary>
    public readonly struct DaifugoGroup
    {
        public int Count { get; }
        public CardRank Rank { get; }
        public bool JokerSingle { get; }
        public bool UsesJoker { get; }
        public bool IsRun { get; }
        public int SuitMask { get; }

        public DaifugoGroup(int count, CardRank rank, bool jokerSingle, bool usesJoker, bool isRun = false, int suitMask = 0)
        {
            Count = count; Rank = rank; JokerSingle = jokerSingle; UsesJoker = usesJoker; IsRun = isRun; SuitMask = suitMask;
        }
    }

    /// <summary>札の強さ・提出可否を純粋なロジックで判定する。UIや乱数に依存しない。</summary>
    public static class DaifugoCardEvaluator
    {
        /// <summary>通常順の3〜2を3〜15に変換する。ジョーカーは別扱い。</summary>
        public static int NormalStrength(CardRank rank) =>
            rank == CardRank.Two ? 15 : rank == CardRank.Ace ? 14 : rank == CardRank.Joker ? 99 : (int)rank;

        /// <summary>革命時の数字の比較値。ジョーカー単独は常に最強。</summary>
        public static int Strength(CardRank rank, bool reversed) =>
            rank == CardRank.Joker ? 99 : (reversed ? -1 : 1) * NormalStrength(rank);

        /// <summary>1〜4枚の同数字組を認識する。ジョーカーは自然札と同じ数字を代用する。</summary>
        public static bool TryGroup(IReadOnlyList<CardData> cards, out DaifugoGroup group, bool allowRun = false)
        {
            group = default(DaifugoGroup);
            if (cards == null || cards.Count < 1 || cards.Count > 13) return false;
            var ids = new HashSet<int>();
            var values = new HashSet<int>();
            int mask = 0, natural = 0;
            bool joker = false;
            CardRank rank = CardRank.None;
            bool sameRank = true;
            foreach (CardData card in cards)
            {
                if (!card.IsValid || !ids.Add(card.Id)) return false;
                if (card.IsJoker) { joker = true; continue; }
                natural++;
                mask |= 1 << (int)card.Suit;
                values.Add(NormalStrength(card.Rank));
                if (rank != CardRank.None && rank != card.Rank) sameRank = false;
                rank = card.Rank;
            }
            // 同じスートの連続数字。曖昧なジョーカー補完はHTMLと同じ最小開始値。
            if (allowRun && cards.Count >= 3 && natural >= 2 && values.Count == natural && (mask & (mask - 1)) == 0)
                for (int start = 3; start + cards.Count - 1 <= 15; start++)
                {
                    bool fits = true;
                    foreach (int v in values) if (v < start || v >= start + cards.Count) { fits = false; break; }
                    if (fits)
                    {
                        group = new DaifugoGroup(cards.Count, RankFromStrength(start), false, joker, true, mask);
                        return true;
                    }
                }
            if (cards.Count > 4 || !sameRank) return false;
            group = new DaifugoGroup(cards.Count, natural == 0 ? CardRank.Joker : rank, natural == 0, joker, false, mask);
            return true;
        }

        public static CardRank RankFromStrength(int value) => value == 15 ? CardRank.Two : value == 14 ? CardRank.Ace : (CardRank)value;

        /// <summary>場札と枚数が一致し、数字がより強い組だけを許可する。</summary>
        public static bool CanBeat(IReadOnlyList<CardData> cards, DaifugoGroup? field, bool reversed, bool spadeThree, bool allowRun = false, int suitLock = 0, bool rankLock = false)
        {
            if (!TryGroup(cards, out DaifugoGroup group, allowRun)) return false;
            if (!field.HasValue) return true;
            DaifugoGroup previous = field.Value;
            if (group.Count != previous.Count || group.IsRun != previous.IsRun) return false;
            if (previous.JokerSingle)
                return spadeThree && cards.Count == 1 && cards[0].Suit == CardSuit.Spades && cards[0].Rank == CardRank.Three;
            if (rankLock && (group.Count != 1 || group.JokerSingle ||
                Strength(group.Rank, reversed) != Strength(previous.Rank, reversed) + 1)) return false;
            if (group.JokerSingle) return true;
            if (suitLock != 0 && (group.SuitMask & ~suitLock) != 0) return false;
            return Strength(group.Rank, reversed) > Strength(previous.Rank, reversed);
        }

        /// <summary>表示用の通常順。革命の有無にかかわらず手札位置を安定させる。</summary>
        public static int CompareCards(CardData a, CardData b)
        {
            int cmp = NormalStrength(a.Rank).CompareTo(NormalStrength(b.Rank));
            return cmp != 0 ? cmp : a.Id.CompareTo(b.Id);
        }
    }
}
