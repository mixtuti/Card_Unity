using System;

namespace Game.Poker.Abilities
{
    /// <summary>指定値以上で適用する点数。複数一致時は最大のしきい値を選ぶ。</summary>
    [Serializable]
    public sealed class PokerAbilityThreshold
    {
        /// <summary>必要な値。</summary>
        public int Minimum;
        /// <summary>点数。</summary>
        public int Points;
    }
}
