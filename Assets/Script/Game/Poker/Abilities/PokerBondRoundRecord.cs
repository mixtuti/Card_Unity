namespace Game.Poker.Abilities
{
    /// <summary>ペア単位の1局の統計。固有能力とは独立して集計する。</summary>
    public sealed class PokerBondRoundRecord
    {
        /// <summary>連携ID。</summary>
        public string BondId { get; internal set; }
        /// <summary>連携名。</summary>
        public string DisplayName { get; internal set; }
        /// <summary>第一参加者の席。</summary>
        public int FirstSeat { get; internal set; }
        /// <summary>第二参加者の席。</summary>
        public int SecondSeat { get; internal set; }
        /// <summary>局番号。</summary>
        public int Round { get; internal set; }
        /// <summary>ペアのいずれかが勝ったか。</summary>
        public bool EitherWon { get; internal set; }
        /// <summary>条件を満たしたか。</summary>
        public bool Eligible { get; internal set; }
        /// <summary>使用上限・休止制限で発動できなかったか。</summary>
        public bool Blocked { get; internal set; }
        /// <summary>実際に効果が適用されたか。</summary>
        public bool Activated { get; internal set; }
        /// <summary>第一参加者への実際の増減。</summary>
        public int FirstDelta { get; internal set; }
        /// <summary>第二参加者への実際の増減。</summary>
        public int SecondDelta { get; internal set; }
        /// <summary>発動時に公開する説明。</summary>
        public string Detail { get; internal set; }
    }
}
