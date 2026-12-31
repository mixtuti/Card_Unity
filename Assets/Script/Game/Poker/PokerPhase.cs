namespace Game.Poker
{
    /// <summary>通常ポーカーの進行段階。</summary>
    public enum PokerPhase
    {
        /// <summary>参加料の確定待ち。</summary>
        Bet,
        /// <summary>カード交換待ち。</summary>
        Exchange,
        /// <summary>追加参加料の選択待ち。</summary>
        Raise,
        /// <summary>局結果。</summary>
        Result,
        /// <summary>総合結果。</summary>
        Finished,
        /// <summary>通常交換後の任意能力の操作待ち。</summary>
        AfterExchange
    }
}
