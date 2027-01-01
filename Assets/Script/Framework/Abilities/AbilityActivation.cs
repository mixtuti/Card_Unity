namespace Framework.Abilities
{
    /// <summary>発動と残量変化を区別する表示通知種別。</summary>
    public enum AbilityNotificationKind { Activation, ResourceGain, Recovery }

    /// <summary>能力の確定通知。ゲームルール、UnityのUI、セーブ処理に依存しない。</summary>
    public sealed class AbilityActivation
    {
        /// <summary>発動した局・ターン番号。</summary>
        public int Round { get; }
        /// <summary>永続的な能力識別子。</summary>
        public string AbilityId { get; }
        /// <summary>表示用能力名。</summary>
        public string DisplayName { get; }
        /// <summary>使用者の席番号。</summary>
        public int ActorSeat { get; }
        /// <summary>連携相手の席番号。固有能力の場合は-1。</summary>
        public int PartnerSeat { get; }
        /// <summary>公開してよい効果説明。非公開情報を渡さないこと。</summary>
        public string Detail { get; }
        /// <summary>発動による使用残量の変化（任意）。</summary>
        public AbilityUsageChange Usage { get; }
        /// <summary>連携能力の通知か。</summary>
        public bool IsBond => PartnerSeat >= 0;
        /// <summary>発動・蓄積・回復の区分。統計の発動回数とは独立する。</summary>
        public AbilityNotificationKind Kind { get; }
        public bool IsProgress => Kind != AbilityNotificationKind.Activation;

        /// <summary>確定済みの発動情報を生成する。</summary>
        public AbilityActivation(int round, string abilityId, string displayName, int actorSeat,
            string detail = "", int partnerSeat = -1, AbilityUsageChange usage = null,
            AbilityNotificationKind kind = AbilityNotificationKind.Activation)
        {
            Round = round;
            AbilityId = abilityId;
            DisplayName = displayName;
            ActorSeat = actorSeat;
            Detail = detail;
            PartnerSeat = partnerSeat;
            Usage = usage;
            Kind = kind;
        }
    }
}
