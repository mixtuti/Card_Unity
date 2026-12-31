namespace Game.Poker
{
    /// <summary>
    /// ポーカーの役を弱い順に定義する。
    /// </summary>
    public enum PokerHandRank
    {
        /// <summary>ハイカード。</summary>
        HighCard = 0,
        /// <summary>ワンペア。</summary>
        OnePair = 1,
        /// <summary>ツーペア。</summary>
        TwoPair = 2,
        /// <summary>スリーカード。</summary>
        ThreeOfAKind = 3,
        /// <summary>ストレート。</summary>
        Straight = 4,
        /// <summary>フラッシュ。</summary>
        Flush = 5,
        /// <summary>フルハウス。</summary>
        FullHouse = 6,
        /// <summary>フォーカード。</summary>
        FourOfAKind = 7,
        /// <summary>ストレートフラッシュ。</summary>
        StraightFlush = 8,
        /// <summary>ロイヤルストレートフラッシュ。</summary>
        RoyalFlush = 9,
        /// <summary>ファイブカード。</summary>
        FiveOfAKind = 10
    }
}
