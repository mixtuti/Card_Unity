namespace Game.Poker.Abilities
{
    /// <summary>1能力・1局の判定記録。演出と統計に共用する。</summary>
    public sealed class PokerAbilityRoundRecord
    {
        /// <summary>キャラクターID。</summary>
        public string CharacterId { get; internal set; }
        /// <summary>能力ID。</summary>
        public string AbilityId { get; internal set; }
        /// <summary>能力名。</summary>
        public string DisplayName { get; internal set; }
        /// <summary>使用者の席番号。</summary>
        public int SeatIndex { get; internal set; }
        /// <summary>局番号。</summary>
        public int Round { get; internal set; }
        /// <summary>条件を満たしたか。</summary>
        public bool Eligible { get; internal set; }
        /// <summary>回数または休止制限で発動しなかったか。</summary>
        public bool Blocked { get; internal set; }
        /// <summary>実際の点数変動を発生させたか。</summary>
        public bool Activated { get; internal set; }
        /// <summary>使用者の局勝利。</summary>
        public bool OwnerWon { get; internal set; }
        /// <summary>この局で獲得した蓄積リソース数。</summary>
        public int ResourceGained { get; internal set; }
        public bool ResourceAtCapacity { get; internal set; }
        /// <summary>この局で消費した蓄積リソース数。</summary>
        public int ResourceSpent { get; internal set; }
        /// <summary>この局で回復した発動回数。</summary>
        public int Recovered { get; internal set; }
        /// <summary>自身への実際の増減。</summary>
        public int SelfDelta { get; internal set; }
        /// <summary>他者への実際の増減合計。</summary>
        public int OtherDelta { get; internal set; }
    }
}
