using System;

namespace Game.Daifugo
{
    /// <summary>今回実装した自動発動の効果を識別する。その他の能力は段階追加。</summary>
    public enum DaifugoAbilityEffect
    {
        None, FallGuard, TributeGuard, FinishBonus, AllSuitsClear, PassCountClear,
        MixedClear, RedClear, RunClear, RoyalClear, SameFollowDiscard, PassLead
    }

    /// <summary>ゲーム固有能力の調整データ。卓のInspectorで変更できる。</summary>
    [Serializable]
    public sealed class DaifugoAbilityRule
    {
        public string CharacterId, DisplayName;
        public DaifugoAbilityEffect Effect;
        /// <summary>0は無制限。MatchLimitedなら試合全体で制限。</summary>
        public int MaxUses;
        public bool MatchLimited;
        /// <summary>パス能力の手札枚数条件を下限にする場合true、上限ならfalse。</summary>
        public bool RequireMinimumHand;
        /// <summary>効果に応じた条件値・追加点・保護枚数。各既定値は下の一覧を参照。</summary>
        public int Threshold, Amount = 1, SecondaryAmount = 2;

        public DaifugoAbilityRule Copy() => (DaifugoAbilityRule)MemberwiseClone();

        private static DaifugoAbilityRule Rule(string id, string name, DaifugoAbilityEffect effect, int uses = 0,
            int threshold = 0, int amount = 1, int secondary = 2, bool match = false, bool minimumHand = false)
            => new DaifugoAbilityRule { CharacterId = id, DisplayName = name, Effect = effect,
                MaxUses = uses, Threshold = threshold, Amount = amount, SecondaryAmount = secondary, MatchLimited = match, RequireMinimumHand = minimumHand };

        /// <summary>HTML版に沿った自動発動の第一陣。未実装の副能力や任意発動は含まない。</summary>
        public static DaifugoAbilityRule[] Defaults() => new[]
        {
            Rule("maomaolei", "永生・再起", DaifugoAbilityEffect.FallGuard, 1, 4, match: true),
            Rule("kingin", "紫金と羊脂の宝物", DaifugoAbilityEffect.TributeGuard, 1, amount: 1),
            Rule("fuzai", "豊穣の福徳", DaifugoAbilityEffect.FinishBonus, threshold: 2, amount: 1, secondary: 2),
            Rule("panhu", "五色の神光", DaifugoAbilityEffect.AllSuitsClear, threshold: 4),
            Rule("suanni", "香煙の静坐", DaifugoAbilityEffect.PassCountClear, threshold: 2),
            Rule("yongye", "彩花のめぐり", DaifugoAbilityEffect.MixedClear, 1),
            Rule("xiangtai", "おそろいのしるし", DaifugoAbilityEffect.RedClear),
            Rule("yingzhao", "庭園の一本道", DaifugoAbilityEffect.RunClear, 1, 3),
            Rule("fenghuang", "百鳥の翔", DaifugoAbilityEffect.RoyalClear, 1),
            Rule("bibi", "片翼の連なり", DaifugoAbilityEffect.SameFollowDiscard, 1, amount: 1),
            Rule("tubaoshu", "摩尼宝珠", DaifugoAbilityEffect.PassLead, 1, 5, minimumHand: true),
            Rule("jiazhutao", "諦めない心", DaifugoAbilityEffect.PassLead, 1, 4)
        };
    }
}
