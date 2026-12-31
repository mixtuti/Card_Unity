using System;

namespace Game.Statistics
{
    /// <summary>ゲーム・キャラクター・能力・操作種別ごとの累積統計。</summary>
    [Serializable]
    public sealed class AbilityStatisticEntry
    {
        /// <summary>ゲームの永続ID。</summary>
        public string GameId;
        /// <summary>バランス調整のバージョン。同じIDの性能変更前後を分離する。</summary>
        public string BalanceVersion;
        /// <summary>キャラクターの永続ID。</summary>
        public string CharacterId;
        /// <summary>能力の永続ID。</summary>
        public string AbilityId;
        /// <summary>操作プレイヤーならtrue、CPUならfalse。</summary>
        public bool IsHuman;
        /// <summary>参加した局数。</summary>
        public long ParticipatingRounds;
        /// <summary>局勝利数。</summary>
        public long RoundWins;
        /// <summary>条件成立数。</summary>
        public long EligibleCount;
        /// <summary>回数制限や休止によって発動できなかった回数。</summary>
        public long BlockedCount;
        /// <summary>実際に効果が発生した回数。</summary>
        public long ActivatedCount;
        /// <summary>発動した局の勝利数。</summary>
        public long ActivatedWinCount;
        /// <summary>獲得した宝珠・星・賽銭等の合計。</summary>
        public long ResourceGained;
        /// <summary>消費した蓄積リソースの合計。</summary>
        public long ResourceSpent;
        /// <summary>回復した能力発動回数。</summary>
        public long Recovered;
        /// <summary>自身の得点増減合計。</summary>
        public long SelfPointsDelta;
        /// <summary>他者の得点増減合計。</summary>
        public long OtherPointsDelta;
    }
}
