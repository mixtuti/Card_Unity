using System;

namespace Game.Poker.Abilities
{
    /// <summary>Inspectorで調整する単一効果。</summary>
    [Serializable]
    public sealed class PokerAbilityEffect
    {
        /// <summary>効果の適用対象。</summary>
        public PokerAbilityTarget Target;
        /// <summary>効果種別。</summary>
        public PokerAbilityEffectType Type;
        /// <summary>通常の点数増減。負数で減点。</summary>
        public int Points;
        /// <summary>単独最下位の場合の点数増減。</summary>
        public int SoleLastPoints;
        /// <summary>支払った参加料に対する返還率（百分率）。</summary>
        public int RefundPercent = 100;

        /// <summary>勝利した場合の加算分。</summary>
        public int WinBonus;
        /// <summary>MetricPointsで参照する段階設定。</summary>
        public PokerAbilityThreshold[] Thresholds = Array.Empty<PokerAbilityThreshold>();
        /// <summary>返還や参加料追加の上限。</summary>
        public int MaximumPoints;
        /// <summary>試合用に独立した設定を取得する。</summary>
        /// <returns>設定のコピー</returns>
        public PokerAbilityEffect Copy()
        {
            var copy = (PokerAbilityEffect)MemberwiseClone();
            copy.Thresholds = Array.ConvertAll(Array.FindAll(Thresholds ?? Array.Empty<PokerAbilityThreshold>(), x => x != null),
                x => new PokerAbilityThreshold { Minimum = x.Minimum, Points = x.Points });
            return copy;
        }
    }
}
