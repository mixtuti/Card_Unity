using System;
using System.Collections.Generic;
using System.Linq;
using Game.Cards;

namespace Game.Daifugo
{
    public sealed partial class DaifugoMatch
    {
        private readonly Queue<RankExchange> exchanges = new Queue<RankExchange>();
        private int startAfterExchange;
        /// <summary>都落ち確定席（なければ-1）。</summary>
        public int FallenSeat { get; private set; } = -1;
        public int LastFallenSeat { get; private set; } = -1;
        public int ActiveCount => seats.Count(s => s.Rank == 0);
        public int ExchangeHigh => exchanges.Count > 0 ? exchanges.Peek().High : -1;
        public int ExchangeLow => exchanges.Count > 0 ? exchanges.Peek().Low : -1;
        public int ExchangeCount => exchanges.Count > 0 ? exchanges.Peek().Count : 0;

        private readonly struct RankExchange
        {
            public readonly int High, Low, Count;
            public RankExchange(int high, int low, int count) { High = high; Low = low; Count = count; }
        }

        /// <summary>第2局以降、前局の階級を基準に交換を予約する。先手は前局最下位。</summary>
        private void BeginExchanges()
        {
            exchanges.Clear();
            FallenSeat = LastFallenSeat = -1;
            startAfterExchange = Turn;
            if (!rules.Exchange || Round <= 1) return;
            QueueExchange(1, SeatCount, rules.RichExchangeCount);
            QueueExchange(2, SeatCount - 1, rules.NobleExchangeCount);
            NextExchange();
        }

        private void QueueExchange(int highRank, int lowRank, int count)
        {
            int high = Array.FindIndex(seats, s => s.PreviousRank == highRank);
            int low = Array.FindIndex(seats, s => s.PreviousRank == lowRank);
            if (high < 0 || low < 0) return;
            count = Math.Min(count, Math.Min(seats[high].CardCount, seats[low].CardCount));
            if (count > 0) exchanges.Enqueue(new RankExchange(high, low, count));
        }

        private void NextExchange()
        {
            Phase = exchanges.Count > 0 ? DaifugoPhase.Exchanging : DaifugoPhase.Playing;
            if (exchanges.Count > 0) Turn = ExchangeHigh;
            else EnterTurn(startAfterExchange);
        }

        /// <summary>上位側だけが指定枚数を選択する。カードの所有と重複を検査。</summary>
        public bool CanExchange(int seat, IReadOnlyList<int> ids)
        {
            return Phase == DaifugoPhase.Exchanging && seat == ExchangeHigh && ids != null &&
                ids.Count == ExchangeCount && ids.Distinct().Count() == ids.Count &&
                ids.All(id => seats[seat].Cards.Exists(c => c.Id == id));
        }

        /// <summary>通常順で弱い札を選ぶCPU・ヒント共通の処理。</summary>
        public int[] ChooseExchange(int seat) => Phase == DaifugoPhase.Exchanging && seat == ExchangeHigh ?
            seats[seat].Cards.OrderBy(c => DaifugoCardEvaluator.NormalStrength(c.Rank)).ThenBy(c => c.Id)
                .Take(ExchangeCount).Select(c => c.Id).ToArray() : Array.Empty<int>();

        /// <summary>供出札。UIでは自分が下位側の場合のみ実カードを使用し、CPU札は公開しない。</summary>
        public int[] TributeIds()
        {
            if (Phase != DaifugoPhase.Exchanging) return Array.Empty<int>();
            return seats[ExchangeLow].Cards.OrderByDescending(c => DaifugoCardEvaluator.NormalStrength(c.Rank))
                .ThenByDescending(c => c.Id).Skip(ProtectedTributeCount(ExchangeLow, ExchangeCount))
                .Take(ExchangeCount).Select(c => c.Id).ToArray();
        }

        /// <summary>両側の交換札を先に確定してから同時に移動する。</summary>
        public bool ExchangeCards(int seat, IReadOnlyList<int> ids)
        {
            if (!CanExchange(seat, ids)) return false;
            int low = ExchangeLow;
            var fromHigh = ids.Select(CardData.FromId).ToArray();
            var fromLow = TributeIds().Select(CardData.FromId).ToArray();
            if (ProtectedTributeCount(low, ExchangeCount) > 0)
                UseAbility(low, "最強札を守りました！");
            foreach (var card in fromHigh) seats[seat].Cards.Remove(card);
            foreach (var card in fromLow) seats[low].Cards.Remove(card);
            seats[seat].Cards.AddRange(fromLow);
            seats[low].Cards.AddRange(fromHigh);
            seats[seat].Cards.Sort(DaifugoCardEvaluator.CompareCards);
            seats[low].Cards.Sort(DaifugoCardEvaluator.CompareCards);
            exchanges.Dequeue();
            NextExchange();
            return true;
        }

        /// <summary>最初の上がりが前局大富豪でなければ都落ち。残り札は捨て札へ移す。</summary>
        private void TryFall(int winner)
        {
            if (!rules.Fall || order.Count != 1 || Round <= 1 || FallenSeat >= 0) return;
            int previous = Array.FindIndex(seats, s => s.PreviousRank == 1);
            if (previous < 0 || previous == winner || seats[previous].Rank != 0) return;
            if (ProtectFall(previous)) return;
            FallenSeat = LastFallenSeat = previous;
            PublishRule(previous, "fall", "都落ち", "大貧民が確定");
            seats[previous].Fallen = true;
            seats[previous].Rank = SeatCount;
            spent.AddRange(seats[previous].Cards);
            seats[previous].Cards.Clear();
            passed.Remove(previous);
        }
    }
}
