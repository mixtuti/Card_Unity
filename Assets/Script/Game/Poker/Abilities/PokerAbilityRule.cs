using System;
using Game.Cards;

namespace Game.Poker.Abilities
{
    /// <summary>能力の条件、回数制限、効果をまとめた調整データ。</summary>
    [Serializable]
    public sealed class PokerAbilityRule
    {
        /// <summary>統計に使用する永続ID。公開後は変更しない。</summary>
        public string AbilityId;
        /// <summary>能力の表示名。</summary>
        public string DisplayName;
        /// <summary>小さい値から発動する。同値は席順・登録順。</summary>
        public int Priority;
        /// <summary>発動条件。</summary>
        public PokerAbilityCondition Condition;
        /// <summary>指定間隔・連敗数・所持点上限など条件に使用する値。</summary>
        public int ConditionValue = 1;
        /// <summary>試合中の発動上限。0なら無制限。</summary>
        public int MaxUses;
        /// <summary>発動後に使用できない局数。</summary>
        public int CooldownRounds;
        /// <summary>休止中の外観。Automaticは既存の荔枝アセットとの互換用。</summary>
        public PokerCooldownVisual CooldownVisual;
        /// <summary>数値条件に使用する指標。</summary>
        public PokerAbilityMetric Metric;
        /// <summary>指標の最小値。</summary>
        public int Minimum;
        /// <summary>指標の最大値。負数なら上限なし。</summary>
        public int Maximum = -1;
        /// <summary>追加の指標条件。</summary>
        public PokerAbilityMetric SecondaryMetric;
        /// <summary>追加指標の最小値。</summary>
        public int SecondaryMinimum;
        /// <summary>追加指標の最大値。負数なら無制限。</summary>
        public int SecondaryMaximum = -1;
        /// <summary>勝敗条件。</summary>
        public PokerAbilityOutcome Outcome;
        /// <summary>数えるマーク。</summary>
        public CardSuit MetricSuit = CardSuit.Hearts;
        /// <summary>数える数字。</summary>
        public CardRank MetricRank = CardRank.Seven;
        /// <summary>通常交換の上限。負数は通常通り。</summary>
        public int NormalDrawLimit = -1;
        /// <summary>通常交換制限を有効にする。旧アセットへの互換用。</summary>
        public bool LimitNormalDraw;
        /// <summary>専用の上がり条件を課すか。</summary>
        public bool RequireSpecialHand;
        /// <summary>同役比較で優先するか。</summary>
        public bool SameRankPriority;
        /// <summary>敗北時の蓄積上限。0で蓄積なし。</summary>
        public int CounterLimit;
        /// <summary>敗北時に蓄積する量。</summary>
        public int CounterGain = 1;
        /// <summary>蓄積に必要な最低役（0なら制約なし）。</summary>
        public int CounterMinRole;
        /// <summary>自動発動時に蓄積値を消費するか。</summary>
        public bool SpendCounterOnSettlement;
        /// <summary>任意発動の種類。</summary>
        public PokerAbilityAction Action;
        /// <summary>任意発動時に選ぶ枚数・公開枚数等。</summary>
        public int ActionAmount = 1;
        /// <summary>回数切れ後、1回復するまでに休む局数。0なら回復なし。</summary>
        public int RechargeRounds;
        /// <summary>任意発動に必要な蓄積数。</summary>
        public int ActionCounterCost;
        /// <summary>任意発動に必要な連敗数。</summary>
        public int ActionLossStreak;
        /// <summary>同じ対象への再使用までの休止局数。-1なら再使用不可。</summary>
        public int TargetCooldown;
        /// <summary>追加交換で赤いペアを保持するか。</summary>
        public bool ProtectRedPair;
        /// <summary>任意発動後、同じ局に点数効果も精算するか。</summary>
        public bool SettleAfterAction;
        /// <summary>発動時の効果一覧。上から順に適用する。</summary>
        public PokerAbilityEffect[] Effects = Array.Empty<PokerAbilityEffect>();

        /// <summary>試合用に効果を含めた設定のコピーを生成する。</summary>
        /// <returns>独立した設定</returns>
        public PokerAbilityRule Copy()
        {
            PokerAbilityRule copy = (PokerAbilityRule)MemberwiseClone();
            copy.MaxUses = Math.Max(0, MaxUses);
            copy.CooldownRounds = Math.Max(0, Math.Min(100, CooldownRounds));
            copy.ConditionValue = Math.Max(Condition == PokerAbilityCondition.PointsAtMost ? 0 : 1, ConditionValue);
            copy.RechargeRounds = Math.Max(0, Math.Min(100, RechargeRounds));
            copy.ActionAmount = Math.Max(1, Math.Min(5, ActionAmount));
            copy.Effects = Array.FindAll(Effects ?? Array.Empty<PokerAbilityEffect>(), effect => effect != null);
            for (int i = 0; i < copy.Effects.Length; i++) copy.Effects[i] = copy.Effects[i].Copy();
            return copy;
        }
    }
}
