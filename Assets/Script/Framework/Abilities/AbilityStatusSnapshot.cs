using System;
using System.Collections.Generic;

namespace Framework.Abilities
{
    /// <summary>公開可能な能力残量の読み取り専用スナップショット。ゲームやUIに依存しない。</summary>
    public sealed class AbilityStatusSnapshot
    {
        /// <summary>能力の識別子・表示名。</summary>
        public string Id { get; }
        /// <summary>表示用の能力名。</summary>
        public string Name { get; }
        /// <summary>使用者と連携相手の席。固有能力なら相手は-1。</summary>
        public int Seat { get; }
        /// <summary>連携相手の席番号。固有能力のときは-1。</summary>
        public int PartnerSeat { get; }
        /// <summary>使用上限。0は無制限、nullは回数管理のない開始時補正。</summary>
        public int? MaxUses { get; }
        /// <summary>現在の残り回数。無制限・対象外の場合はnull。</summary>
        public int? RemainingUses { get; }
        /// <summary>発動できない残り局数（使用した当局は除く）。</summary>
        public int CooldownRemaining { get; }
        /// <summary>回復予定局。0は予約なし。</summary>
        public int RecoveryRound { get; }
        /// <summary>任意・自動・連携などの表示区分。</summary>
        public string Mode { get; }
        /// <summary>蓄積および公開条件の進捗。</summary>
        public string Progress { get; }
        /// <summary>当局の使用済み、初期補正などの補足状態。</summary>
        public string Note { get; }

        /// <summary>実際の試合状態から、独立した表示データを生成する。</summary>
        public AbilityStatusSnapshot(string id, string name, int seat, int partnerSeat,
            int? maxUses, int used, int cooldownRemaining, int recoveryRound,
            string mode, string progress = "", string note = "")
        {
            Id = id;
            Name = string.IsNullOrEmpty(name) ? id : name;
            Seat = seat;
            PartnerSeat = partnerSeat;
            MaxUses = maxUses;
            RemainingUses = maxUses.HasValue && maxUses.Value > 0
                ? (int?)Math.Max(0, maxUses.Value - used) : null;
            CooldownRemaining = Math.Max(0, cooldownRemaining);
            RecoveryRound = recoveryRound;
            Mode = mode;
            Progress = progress;
            Note = note;
        }

        /// <summary>回数・休止・回復・進捗を短い日本語で取得する。</summary>
        public string Describe(bool includeMode = true)
        {
            var parts = new List<string>();
            if (includeMode && !string.IsNullOrEmpty(Mode)) parts.Add(Mode);
            if (MaxUses == 0) parts.Add("無制限");
            else if (RemainingUses.HasValue) parts.Add("残 " + RemainingUses.Value + "/" + MaxUses.Value + "回");
            if (CooldownRemaining > 0) parts.Add("休止 " + CooldownRemaining + "局");
            if (RecoveryRound > 0) parts.Add("第" + RecoveryRound + "局回復");
            if (!string.IsNullOrEmpty(Progress)) parts.Add(Progress);
            if (!string.IsNullOrEmpty(Note)) parts.Add(Note);
            return string.Join(" · ", parts);
        }
    }
}
