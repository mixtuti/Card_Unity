using System;
using UnityEngine;

namespace Game.Poker
{
    /// <summary>役ごとのカットイン演出設定。</summary>
    [Serializable]
    public sealed class PokerHandCutinStyle
    {
        public PokerHandRank Rank = PokerHandRank.Straight;
        public Color Highlight = new Color(1f, 0.85f, 0.45f);
        [Min(0f)] public float HoldSeconds = 1f;
        public AudioClip Sound;

        /// <summary>個別設定がない役の標準強調色。</summary>
        public static Color DefaultColor(PokerHandRank rank)
        {
            switch (rank)
            {
                case PokerHandRank.Straight: return new Color(0.65f, 0.85f, 1f);
                case PokerHandRank.Flush: return new Color(0.65f, 1f, 0.75f);
                case PokerHandRank.FullHouse: return new Color(0.87f, 0.72f, 1f);
                case PokerHandRank.FourOfAKind: return new Color(1f, 0.65f, 0.60f);
                default: return new Color(1f, 0.85f, 0.45f);
            }
        }
    }
}
