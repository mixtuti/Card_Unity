namespace Game.Cards
{
    /// <summary>
    /// トランプのマークを定義する。
    /// </summary>
    public enum CardSuit
    {
        /// <summary>
        /// マークなし。ジョーカーに使用する。
        /// </summary>
        None = 0,

        /// <summary>
        /// スペード。
        /// </summary>
        Spades = 1,

        /// <summary>
        /// ハート。
        /// </summary>
        Hearts = 2,

        /// <summary>
        /// ダイヤ。
        /// </summary>
        Diamonds = 3,

        /// <summary>
        /// クラブ。
        /// </summary>
        Clubs = 4
    }
}
