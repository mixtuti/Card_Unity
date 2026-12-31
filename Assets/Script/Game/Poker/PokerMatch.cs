using System;
using System.Collections.Generic;
using Game.Cards;

namespace Game.Poker
{
    /// <summary>
    /// 4人・1人操作の5枚交換ポーカーを管理する。
    /// Unityコンポーネントや外観に依存しない。将来の通信ではホスト側に配置する。
    /// </summary>
    public sealed class PokerMatch
    {
        /// <summary>固定の席数。</summary>
        public const int SeatCount = 4;
        /// <summary>操作プレイヤーの席。</summary>
        public const int HumanSeat = 0;
        /// <summary>最大交換枚数。</summary>
        public const int ExchangeLimit = 3;

        /// <summary>試合の参加者。</summary>
        private readonly PokerSeat[] seats = new PokerSeat[SeatCount];
        /// <summary>試合を通して使用する乱数生成器。</summary>
        private readonly Random random;
        /// <summary>ジョーカーを使用するか。</summary>
        private readonly bool includeJoker;
        /// <summary>追加参加料を許可するか。</summary>
        private readonly bool allowRaise;
        /// <summary>役倍率を有効にするか。</summary>
        private readonly bool useMultiplier;
        /// <summary>現在の局の山札。</summary>
        private CardDeck deck;

        /// <summary>現在の進行段階。</summary>
        public PokerPhase Phase { get; private set; }
        /// <summary>現在の局番号。</summary>
        public int Round { get; private set; }
        /// <summary>最大局数。</summary>
        public int MaxRounds { get; }
        /// <summary>現在の場のおやつ点。</summary>
        public int Pot { get; private set; }
        /// <summary>直近の局の配当（役ボーナス込み）。</summary>
        public int LastPrize { get; private set; }
        /// <summary>直近の役ボーナス。</summary>
        public int LastBonus { get; private set; }
        /// <summary>フォールドによる決着か。</summary>
        public bool FoldWin { get; private set; }
        /// <summary>山札の残り枚数。</summary>
        public int RemainingCards => deck.RemainingCount;
        /// <summary>試合中のプレイヤー情報。</summary>
        public IReadOnlyList<PokerSeat> Seats => Array.AsReadOnly(seats);
        /// <summary>今回の参加料の上限（全参加者が支払える額）。</summary>
        public int MaxBet
        {
            get
            {
                if (Phase != PokerPhase.Bet) return 0;
                int limit = 3;
                foreach (PokerSeat seat in seats)
                    if (seat.Active) limit = Math.Min(limit, seat.Points);
                return limit;
            }
        }
        /// <summary>追加参加料の上限（最大3点、支払える相手がいる額）。</summary>
        public int MaxRaise => Phase == PokerPhase.Raise ? CalculateRaiseLimit() : 0;
        /// <summary>現在の局から降りることができるか。</summary>
        public bool CanFold => Phase == PokerPhase.Exchange || Phase == PokerPhase.Raise;

        /// <summary>指定したルールで試合を開始する。</summary>
        /// <param name="initialPoints">開始時のおやつ点（1〜1000）</param>
        /// <param name="maxRounds">最大局数（1〜100）</param>
        /// <param name="includeJoker">ジョーカーを使用するか</param>
        /// <param name="allowRaise">交換後のレイズを許可するか</param>
        /// <param name="useMultiplier">役倍率を使用するか</param>
        /// <param name="random">テスト用などの乱数源</param>
        public PokerMatch(int initialPoints = 20, int maxRounds = 8, bool includeJoker = true,
            bool allowRaise = true, bool useMultiplier = true, Random random = null)
        {
            if (initialPoints < 1 || initialPoints > 1000) throw new ArgumentOutOfRangeException(nameof(initialPoints));
            if (maxRounds < 1 || maxRounds > 100) throw new ArgumentOutOfRangeException(nameof(maxRounds));
            this.random = random ?? new Random();
            this.includeJoker = includeJoker;
            this.allowRaise = allowRaise;
            this.useMultiplier = useMultiplier;
            MaxRounds = maxRounds;

            for (int i = 0; i < seats.Length; i++) seats[i] = new PokerSeat { Points = initialPoints };

            Round = 1;
            DealRound();
        }

        /// <summary>全員の共通参加料を確定する。</summary>
        /// <param name="amount">1〜MaxBet点</param>
        /// <returns>確定できたか</returns>
        public bool Bet(int amount)
        {
            if (Phase != PokerPhase.Bet || amount < 1 || amount > MaxBet) return false;

            foreach (PokerSeat seat in seats)
                if (seat.Active) Pay(seat, amount);

            Phase = PokerPhase.Exchange;
            return true;
        }

        /// <summary>操作プレイヤーの交換を確定し、CPUの交換も一度だけ処理する。</summary>
        /// <param name="discardIds">交換する実カードID。0〜3枚、重複なし</param>
        /// <returns>確定できたか</returns>
        public bool Exchange(IReadOnlyCollection<int> discardIds)
        {
            if (Phase != PokerPhase.Exchange || discardIds == null || discardIds.Count > ExchangeLimit) return false;

            List<int> indices = new List<int>();
            HashSet<int> unique = new HashSet<int>();
            CardData[] cards = seats[HumanSeat].Cards;

            foreach (int id in discardIds)
            {
                int index = Array.FindIndex(cards, card => card.Id == id);
                if (index < 0 || !unique.Add(id)) return false;
                indices.Add(index);
            }

            // HashSetの列挙順序に交換結果が左右されないよう、手札順に処理する。
            indices.Sort();
            Draw(seats[HumanSeat], indices.ToArray());
            DrawCpuHands();

            if (allowRaise && CalculateRaiseLimit() > 0) Phase = PokerPhase.Raise;
            else Settle();
            return true;
        }

        /// <summary>追加参加料または追加なしで公開・決着へ進む。</summary>
        /// <param name="amount">0〜MaxRaise点</param>
        /// <returns>確定できたか</returns>
        public bool Raise(int amount)
        {
            if (Phase != PokerPhase.Raise || amount < 0 || amount > MaxRaise) return false;

            if (amount > 0)
            {
                PokerSeat player = seats[HumanSeat];
                Pay(player, amount);
                int callers = 0;

                for (int i = 1; i < seats.Length; i++)
                {
                    PokerSeat cpu = seats[i];
                    if (!cpu.Active || cpu.Folded) continue;

                    if (PokerCpu.ShouldCall(PokerHandEvaluator.Evaluate(cpu.Cards), cpu.Points, amount, random))
                    {
                        Pay(cpu, amount);
                        callers++;
                    }
                    else cpu.Folded = true;
                }

                // 全員が降りた場合、誰もコールしていない追加分を返す。
                if (callers == 0)
                {
                    player.Points += amount;
                    player.Paid -= amount;
                    Pot -= amount;
                }
            }

            Settle();
            return true;
        }

        /// <summary>この局を降りる。既払いの参加料は場に残す。</summary>
        /// <returns>フォールドに成功したか</returns>
        public bool Fold()
        {
            if (!CanFold) return false;
            seats[HumanSeat].Folded = true;

            if (Phase == PokerPhase.Exchange) DrawCpuHands();

            Settle();
            return true;
        }

        /// <summary>局結果から次の配札、または総合結果へ進む。</summary>
        /// <returns>進行できたか</returns>
        public bool Advance()
        {
            if (Phase != PokerPhase.Result) return false;
            int survivors = 0;
            foreach (PokerSeat seat in seats) if (seat.Points > 0) survivors++;

            if (Round >= MaxRounds || seats[HumanSeat].Points == 0 || survivors <= 1)
            {
                Phase = PokerPhase.Finished;
            }
            else
            {
                Round++;
                DealRound();
            }

            return true;
        }

        /// <summary>保有点が最も多い席を取得する。同点は同時優勝。</summary>
        /// <returns>総合優勝席の番号</returns>
        public int[] GetLeaders()
        {
            int best = -1;
            List<int> leaders = new List<int>();

            for (int i = 0; i < seats.Length; i++)
            {
                if (seats[i].Points > best)
                {
                    leaders.Clear();
                    best = seats[i].Points;
                }
                if (seats[i].Points == best) leaders.Add(i);
            }

            return leaders.ToArray();
        }

        /// <summary>新しい山札で局を開始し、脱落していない人に5枚ずつ配る。</summary>
        private void DealRound()
        {
            deck = new CardDeck(includeJoker, random);
            deck.Shuffle();
            Pot = 0;
            LastPrize = 0;
            LastBonus = 0;
            FoldWin = false;

            foreach (PokerSeat seat in seats)
            {
                seat.Active = seat.Points > 0;
                seat.RoundStartPoints = seat.Points;
                seat.Paid = 0;
                seat.Folded = false;
                seat.Won = false;
                seat.ExchangeCount = 0;
                seat.Cards = seat.Active ? new CardData[5] : Array.Empty<CardData>();
            }

            for (int i = 0; i < 5; i++)
                foreach (PokerSeat seat in seats)
                    if (seat.Active) seat.Cards[i] = deck.Draw();

            Phase = PokerPhase.Bet;
        }

        /// <summary>点数を場に移す。</summary>
        /// <param name="seat">支払う席</param>
        /// <param name="amount">支払額</param>
        private void Pay(PokerSeat seat, int amount)
        {
            seat.Points -= amount;
            seat.Paid += amount;
            Pot += amount;
        }

        /// <summary>CPUをそれぞれ自身の手札だけで交換する。</summary>
        private void DrawCpuHands()
        {
            for (int i = 1; i < seats.Length; i++)
                if (seats[i].Active && !seats[i].Folded)
                    Draw(seats[i], PokerCpu.ChooseDiscards(seats[i].Cards));
        }

        /// <summary>指定された位置の札を山札から交換する。捨て札は山へ戻さない。</summary>
        /// <param name="seat">交換する席</param>
        /// <param name="indices">有効な交換添字</param>
        private void Draw(PokerSeat seat, int[] indices)
        {
            CardData[] replacements = deck.DrawCards(indices.Length);
            for (int i = 0; i < indices.Length; i++) seat.Cards[indices[i]] = replacements[i];
            seat.ExchangeCount = indices.Length;
        }

        /// <summary>現在追加できる参加料を計算する。</summary>
        /// <returns>0〜3点</returns>
        private int CalculateRaiseLimit()
        {
            int maxOpponent = 0;
            for (int i = 1; i < seats.Length; i++)
                if (seats[i].Active && !seats[i].Folded) maxOpponent = Math.Max(maxOpponent, seats[i].Points);
            return Math.Min(3, Math.Min(seats[HumanSeat].Points, maxOpponent));
        }

        /// <summary>公開対象の役を比較し、同点分配と役倍率を一度だけ適用する。</summary>
        private void Settle()
        {
            List<PokerSeat> winners = new List<PokerSeat>();
            PokerHandValue best = default(PokerHandValue);
            int contenders = 0;

            foreach (PokerSeat seat in seats)
            {
                if (!seat.Active || seat.Folded) continue;
                contenders++;
                PokerHandValue value = PokerHandEvaluator.Evaluate(seat.Cards);
                int comparison = winners.Count == 0 ? 1 : value.CompareTo(best);

                if (comparison > 0)
                {
                    best = value;
                    winners.Clear();
                }

                if (comparison >= 0) winners.Add(seat);
            }

            FoldWin = contenders == 1;
            int multiplier = useMultiplier && !FoldWin ? MultiplierQuarters(best.Rank) : 4;
            // 倍率を1/4単位の整数で計算し、小数切り捨てを正確に行う。
            LastBonus = Pot * (multiplier - 4) / 4;
            LastPrize = Pot + LastBonus;
            int share = LastPrize / winners.Count;
            int remainder = LastPrize % winners.Count;

            for (int i = 0; i < winners.Count; i++)
            {
                winners[i].Won = true;
                winners[i].Points += share + (i < remainder ? 1 : 0);
            }

            Pot = 0;
            Phase = PokerPhase.Result;
        }

        /// <summary>ブラウザ版と同じ役倍率を4倍した整数で取得する。</summary>
        /// <param name="rank">勝利役</param>
        /// <returns>倍率×4</returns>
        private int MultiplierQuarters(PokerHandRank rank)
        {
            switch (rank)
            {
                case PokerHandRank.TwoPair: return 5;
                case PokerHandRank.ThreeOfAKind: return 6;
                case PokerHandRank.Straight: return 7;
                case PokerHandRank.Flush: return 8;
                case PokerHandRank.FullHouse: return 9;
                case PokerHandRank.FourOfAKind: return 10;
                case PokerHandRank.StraightFlush: return 12;
                case PokerHandRank.RoyalFlush: return 16;
                case PokerHandRank.FiveOfAKind: return 20;
                default: return 4;
            }
        }
    }
}
