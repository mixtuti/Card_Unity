using System;

namespace Game.Cards
{
    /// <summary>
    /// トランプ1枚の不変データを保持する。
    /// </summary>
    /// <remarks>
    /// Unityの表示コンポーネントに依存しない。
    /// 同じマークと数字の組み合わせを同じカードとして扱う。
    /// 現時点では通常札52枚とジョーカー1枚の構成を対象とする。
    /// 複数組の山札で同一絵柄の物理カードを区別する用途には未対応。
    /// </remarks>
    public readonly struct CardData : IEquatable<CardData>
    {
        /// <summary>
        /// 通常カードの総数。
        /// </summary>
        public const int StandardCardCount = 52;

        /// <summary>
        /// ジョーカーに割り当てる固定ID。
        /// </summary>
        public const int JokerId = 52;

        /// <summary>
        /// 不正・未設定カードに割り当てるID。
        /// </summary>
        public const int InvalidId = -1;

        /// <summary>
        /// カードのマーク。
        /// </summary>
        public CardSuit Suit { get; }

        /// <summary>
        /// カードの額面。
        /// </summary>
        public CardRank Rank { get; }

        /// <summary>
        /// ジョーカーかどうかを取得する。
        /// </summary>
        public bool IsJoker => Suit == CardSuit.None && Rank == CardRank.Joker;

        /// <summary>
        /// カードが有効なマークと数字の組み合わせを持つかを取得する。
        /// </summary>
        public bool IsValid => IsJoker
            || ((int)Suit >= (int)CardSuit.Spades && (int)Suit <= (int)CardSuit.Clubs
                && (int)Rank >= (int)CardRank.Ace && (int)Rank <= (int)CardRank.King);

        /// <summary>
        /// ハートまたはダイヤの赤札であるかを取得する。
        /// </summary>
        public bool IsRed => IsValid && (Suit == CardSuit.Hearts || Suit == CardSuit.Diamonds);

        /// <summary>
        /// 1組の山札内でカードを一意に識別できる固定IDを取得する。
        /// </summary>
        /// <remarks>
        /// 通常札は0～51、ジョーカーは52、未設定値は-1。
        /// 保存・通信では、この定義を維持したIDを用いることができる。
        /// </remarks>
        public int Id
        {
            get
            {
                if (!IsValid)
                {
                    return InvalidId;
                }

                return IsJoker ? JokerId : ((int)Suit - 1) * 13 + ((int)Rank - 1);
            }
        }

        /// <summary>
        /// マークと額面を指定してカードを生成する。
        /// </summary>
        /// <param name="suit">カードのマーク。ジョーカーの場合はNone</param>
        /// <param name="rank">カードの額面</param>
        /// <exception cref="ArgumentException">マークと額面の組み合わせが不正な場合</exception>
        public CardData(CardSuit suit, CardRank rank)
        {
            Suit = suit;
            Rank = rank;

            if (!IsValid)
            {
                throw new ArgumentException("カードのマークと額面の組み合わせが不正です。");
            }
        }

        /// <summary>
        /// カードIDからカードを復元する。
        /// </summary>
        /// <param name="id">カードID（0～52）</param>
        /// <returns>復元したカード</returns>
        /// <exception cref="ArgumentOutOfRangeException">IDが0～52の範囲外の場合</exception>
        public static CardData FromId(int id)
        {
            if (id == JokerId)
            {
                return new CardData(CardSuit.None, CardRank.Joker);
            }

            if (id < 0 || id >= StandardCardCount)
            {
                throw new ArgumentOutOfRangeException(nameof(id));
            }

            return new CardData((CardSuit)(id / 13 + 1), (CardRank)(id % 13 + 1));
        }

        /// <summary>
        /// 額面の表示文字を取得する。
        /// </summary>
        public string RankLabel
        {
            get
            {
                if (!IsValid)
                {
                    return string.Empty;
                }

                switch (Rank)
                {
                    case CardRank.Ace:
                        return "A";
                    case CardRank.Jack:
                        return "J";
                    case CardRank.Queen:
                        return "Q";
                    case CardRank.King:
                        return "K";
                    case CardRank.Joker:
                        return "JOKER";
                    default:
                        return ((int)Rank).ToString();
                }
            }
        }

        /// <summary>
        /// マークの表示文字を取得する。
        /// </summary>
        public string SuitSymbol
        {
            get
            {
                if (!IsValid)
                {
                    return string.Empty;
                }

                switch (Suit)
                {
                    case CardSuit.Spades:
                        return "♠";
                    case CardSuit.Hearts:
                        return "♥";
                    case CardSuit.Diamonds:
                        return "♦";
                    case CardSuit.Clubs:
                        return "♣";
                    default:
                        return string.Empty;
                }
            }
        }

        /// <summary>
        /// 指定カードとマーク・数字が等しいかを判定する。
        /// </summary>
        /// <param name="other">比較対象カード</param>
        /// <returns>等しい場合はtrue</returns>
        public bool Equals(CardData other)
        {
            return Suit == other.Suit && Rank == other.Rank;
        }

        /// <summary>
        /// 指定オブジェクトが同じカードデータであるかを判定する。
        /// </summary>
        /// <param name="obj">比較対象</param>
        /// <returns>等しい場合はtrue</returns>
        public override bool Equals(object obj)
        {
            return obj is CardData other && Equals(other);
        }

        /// <summary>
        /// カードデータのハッシュ値を取得する。
        /// </summary>
        /// <returns>カードIDに基づくハッシュ値</returns>
        public override int GetHashCode()
        {
            return Id;
        }

        /// <summary>
        /// カードをログ表示用の文字列に変換する。
        /// </summary>
        /// <returns>マークと額面、またはJOKER</returns>
        public override string ToString()
        {
            return IsValid ? SuitSymbol + RankLabel : "Invalid";
        }
    }
}
