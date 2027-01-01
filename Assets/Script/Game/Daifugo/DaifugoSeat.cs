using System.Collections.Generic;
using Game.Cards;

namespace Game.Daifugo
{
    /// <summary>1席の手札・順位・累計点。実手札の更新は試合ロジックのみ。</summary>
    public sealed class DaifugoSeat
    {
        internal readonly List<CardData> Cards = new List<CardData>();
        /// <summary>上がり順位。0は未確定。</summary>
        public int Rank { get; internal set; }
        /// <summary>配札時の前局階級（初局は0）。</summary>
        public int PreviousRank { get; internal set; }
        /// <summary>今回の都落ちによる脱落。</summary>
        public bool Fallen { get; internal set; }
        /// <summary>能力により獲得した局内の追加点。</summary>
        public int BonusPoints { get; internal set; }
        /// <summary>前の局までの累計順位点を含む得点。</summary>
        public int Points { get; internal set; }
        /// <summary>最後に精算した局の獲得点。</summary>
        public int RoundPoints { get; internal set; }
        /// <summary>手札枚数。</summary>
        public int CardCount => Cards.Count;
        /// <summary>手札の独立した配列を取得する。</summary>
        public CardData[] CopyHand() => Cards.ToArray();
    }
}
