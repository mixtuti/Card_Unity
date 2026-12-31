using System;
using Game.Cards;

namespace Game.Poker
{
    /// <summary>
    /// 判定済みの役と同役内の比較値を保持する。
    /// </summary>
    public readonly struct PokerHandValue : IComparable<PokerHandValue>
    {
        /// <summary>成立した役。</summary>
        public PokerHandRank Rank { get; }

        /// <summary>ジョーカーの代用カード。未使用なら無効値。</summary>
        public CardData WildCard { get; }

        /// <summary>役とキッカーを16進数の各桁に格納した比較値。</summary>
        private readonly int comparisonValue;

        /// <summary>役名の日本語表記を取得する。</summary>
        public string DisplayName
        {
            get
            {
                switch (Rank)
                {
                    case PokerHandRank.OnePair: return "ワンペア";
                    case PokerHandRank.TwoPair: return "ツーペア";
                    case PokerHandRank.ThreeOfAKind: return "スリーカード";
                    case PokerHandRank.Straight: return "ストレート";
                    case PokerHandRank.Flush: return "フラッシュ";
                    case PokerHandRank.FullHouse: return "フルハウス";
                    case PokerHandRank.FourOfAKind: return "フォーカード";
                    case PokerHandRank.StraightFlush: return "ストレートフラッシュ";
                    case PokerHandRank.RoyalFlush: return "ロイヤルストレートフラッシュ";
                    case PokerHandRank.FiveOfAKind: return "ファイブカード";
                    default: return "ハイカード";
                }
            }
        }

        /// <summary>役と比較する数字の列から評価値を生成する。</summary>
        /// <param name="rank">成立役</param>
        /// <param name="wildCard">ジョーカーの代用札</param>
        /// <param name="ranks">強い順に比較する数字（最大5個、Aは14）</param>
        internal PokerHandValue(PokerHandRank rank, CardData wildCard, params int[] ranks)
        {
            Rank = rank;
            WildCard = wildCard;
            int value = (int)rank;

            for (int i = 0; i < 5; i++)
            {
                value = (value << 4) | (i < ranks.Length ? ranks[i] : 0);
            }

            comparisonValue = value;
        }

        /// <summary>マークの優劣を付けずに役とキッカーを比較する。</summary>
        /// <param name="other">比較対象</param>
        /// <returns>強ければ正、同じなら0、弱ければ負</returns>
        /// <summary>役を除いた比較値。</summary>
        internal int TieValue => comparisonValue & 0xFFFFF;

        public int CompareTo(PokerHandValue other)
        {
            return comparisonValue.CompareTo(other.comparisonValue);
        }
    }
}
