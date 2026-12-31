namespace Game.Poker.Abilities
{
    /// <summary>Unityへの依存を持たない、試合開始時の能力設定。</summary>
    public sealed class PokerAbilitySetData
    {
        /// <summary>統計およびキャラクター選択に使用するID。</summary>
        public string CharacterId { get; }
        /// <summary>キャラクター表示名。</summary>
        public string DisplayName { get; }
        /// <summary>能力設定のセット。</summary>
        internal PokerAbilityRule[] Rules { get; }

        /// <summary>試合用設定を生成する。</summary>
        /// <param name="characterId">キャラクターID</param>
        /// <param name="displayName">表示名</param>
        /// <param name="rules">能力設定</param>
        public PokerAbilitySetData(string characterId, string displayName, PokerAbilityRule[] rules)
        {
            CharacterId = characterId;
            DisplayName = displayName;
            Rules = rules ?? System.Array.Empty<PokerAbilityRule>();
        }
    }
}
