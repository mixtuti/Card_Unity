namespace Game.Poker
{
    /// <summary>手札の表示順。試合の実カード配列は変更しない。</summary>
    public enum PokerHandSortMode
    {
        /// <summary>配札・交換位置の順。</summary>
        Original,
        /// <summary>2からA、ジョーカーの順。</summary>
        Rank,
        /// <summary>マークごとの数字順。</summary>
        Suit,
        /// <summary>成立役を左側に集める。</summary>
        RoleLeft,
        /// <summary>成立役を右側に集める。</summary>
        RoleRight
    }
}
