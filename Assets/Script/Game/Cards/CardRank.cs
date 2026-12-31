namespace Game.Cards
{
    /// <summary>
    /// トランプの額面を定義する。
    /// </summary>
    /// <remarks>
    /// 数値はカードそのものの数字であり、ゲーム内の強さではない。
    /// ポーカーでAを14として扱う処理などはゲーム側で実装する。
    /// </remarks>
    public enum CardRank
    {
        /// <summary>未設定の数字。</summary>
        None = 0,

        /// <summary>エース。</summary>
        Ace = 1,

        /// <summary>2。</summary>
        Two = 2,

        /// <summary>3。</summary>
        Three = 3,

        /// <summary>4。</summary>
        Four = 4,

        /// <summary>5。</summary>
        Five = 5,

        /// <summary>6。</summary>
        Six = 6,

        /// <summary>7。</summary>
        Seven = 7,

        /// <summary>8。</summary>
        Eight = 8,

        /// <summary>9。</summary>
        Nine = 9,

        /// <summary>10。</summary>
        Ten = 10,

        /// <summary>ジャック。</summary>
        Jack = 11,

        /// <summary>クイーン。</summary>
        Queen = 12,

        /// <summary>キング。</summary>
        King = 13,

        /// <summary>ジョーカー。通常の数字とは別に扱う。</summary>
        Joker = 15
    }
}
