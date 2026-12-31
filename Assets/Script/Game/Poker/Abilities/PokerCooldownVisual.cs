namespace Game.Poker.Abilities
{
    /// <summary>休止中の見た目。休止の長さや能力判定自体は変更しない。</summary>
    public enum PokerCooldownVisual
    {
        /// <summary>従来のアセット互換。荔枝の厄払いだけ黒化。</summary>
        Automatic = 0,
        /// <summary>通常の休止として表示する。</summary>
        Normal = 1,
        /// <summary>休止中に黒化状態として表示する。</summary>
        Blackened = 2
    }
}
