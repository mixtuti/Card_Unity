using System;
using Game.Cards;

namespace Game.Poker
{
    /// <summary>1席の試合中の状態。外観・キャラクター設定とは独立する。</summary>
    public sealed class PokerSeat
    {
        /// <summary>残りおやつ点。</summary>
        public int Points { get; internal set; }

        /// <summary>その局の配札時の点数。</summary>
        public int RoundStartPoints { get; internal set; }

        /// <summary>通常参加料。レイズの追加料を含まない。</summary>
        public int EntryFee { get; internal set; }

        /// <summary>その局に支払った参加料。</summary>
        public int Paid { get; internal set; }

        /// <summary>その局の参加資格。支払い後に0点でも局終了までは有効。</summary>
        public bool Active { get; internal set; }

        /// <summary>この局から降りたか。</summary>
        public bool Folded { get; internal set; }

        /// <summary>配牌直後の役。</summary>
        public PokerHandRank InitialRank { get; internal set; }

        /// <summary>決着時の能力込み役。</summary>
        public PokerHandRank FinalRank { get; internal set; }

        /// <summary>交換した枚数。</summary>
        public int ExchangeCount { get; internal set; }
        /// <summary>通常交換時点の許容枚数と交換前後の素の役。</summary>
        public int ExchangeLimitAtAction { get; internal set; }
        public PokerHandRank BeforeExchangeRank { get; internal set; }
        public PokerHandRank AfterExchangeRank { get; internal set; }
        public int TotalDrawn { get; internal set; }
        public bool ExtraDrawImproved { get; internal set; }
        public int RaiseAmount { get; internal set; }
        public int RaiseLimitAtAction { get; internal set; }

        /// <summary>局勝利したか。</summary>
        public bool Won { get; internal set; }

        /// <summary>手札（試合内部のみ変更）。</summary>
        internal CardData[] Cards { get; set; } = Array.Empty<CardData>();

        /// <summary>手札の枚数。</summary>
        public int CardCount => Cards.Length;

        /// <summary>公開時などに手札のコピーを取得する。</summary>
        /// <returns>元の配列を変更できないコピー</returns>
        public CardData[] CopyHand()
        {
            return (CardData[])Cards.Clone();
        }
    }
}
