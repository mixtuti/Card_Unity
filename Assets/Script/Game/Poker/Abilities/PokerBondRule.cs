using System;
using Game.Cards;

namespace Game.Poker.Abilities
{
    /// <summary>ペアの発動条件と効果。試合開始時にコピーして使うため、アセットを変更しない。</summary>
    [Serializable]
    public sealed class PokerBondRule
    {
        /// <summary>連携の永続ID（統計にも利用）。</summary>
        public string BondId;
        /// <summary>連携名。</summary>
        public string DisplayName;
        /// <summary>第一参加者のキャラクターID。</summary>
        public string FirstCharacterId;
        /// <summary>第二参加者のキャラクターID。</summary>
        public string SecondCharacterId;
        /// <summary>発動条件の種類。</summary>
        public PokerBondCondition Condition;
        /// <summary>発動による1人あたりの点数増加。</summary>
        public int Points = 1;
        /// <summary>ペア全体の試合中発動上限。0は無制限。</summary>
        public int MaxUses = 1;
        /// <summary>発動後の休止局数。</summary>
        public int CooldownRounds;
        /// <summary>発動優先度。小さい順、同値は登録順。</summary>
        public int Priority;
        /// <summary>両者ともフォールドしていない場合に限る。</summary>
        public bool RequireUnfolded = true;
        /// <summary>指定交換枚数。</summary>
        public int DrawMinimum = 1;
        /// <summary>指定役。条件によって最低役または完全一致に使用。</summary>
        public PokerHandRank RankMinimum = PokerHandRank.OnePair;
        /// <summary>持ち点の上限。</summary>
        public int PointsMaximum = 12;
        /// <summary>連敗数の下限。</summary>
        public int LossStreakMinimum = 2;
        /// <summary>実物札・マーク種類の数などの下限。</summary>
        public int CardMinimum = 1;
        /// <summary>いずれか片方に要求する実物札の枚数。</summary>
        public int SecondCardMinimum = 3;
        /// <summary>条件で数えるマーク。</summary>
        public CardSuit Suit = CardSuit.Diamonds;
        /// <summary>特殊上がり条件の同数字対象。</summary>
        public CardRank SpecialRank = CardRank.Two;
        /// <summary>初期補正対象の第一参加者の固有能力ID。</summary>
        public string FirstAbilityId;
        /// <summary>初期補正対象の第二参加者の固有能力ID。</summary>
        public string SecondAbilityId;
        /// <summary>第一能力の追加使用回数。</summary>
        public int ExtraUses = 1;
        /// <summary>第二能力の休止局短縮数。</summary>
        public int CooldownReduction = 1;

        /// <summary>試合専用の独立設定を作成する。</summary>
        public PokerBondRule Copy()
        {
            var copy = (PokerBondRule)MemberwiseClone();
            copy.MaxUses = Math.Max(0, MaxUses);
            copy.Points = Math.Max(0, Points);
            copy.CooldownRounds = Math.Max(0, Math.Min(100, CooldownRounds));
            copy.ExtraUses = Math.Max(0, ExtraUses);
            copy.CooldownReduction = Math.Max(0, CooldownReduction);
            return copy;
        }
    }
}
