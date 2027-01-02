using System;
using System.Collections.Generic;
using Game.Cards;
using Framework.Abilities;
using Framework.Match;
using Game.Poker.Abilities;

namespace Game.Poker
{
    /// <summary>
    /// 4人・1人操作の5枚交換ポーカーを管理する。
    /// Unityコンポーネントや外観に依存しない。将来の通信ではホスト側に配置する。
    /// </summary>
    public sealed partial class PokerMatch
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

        /// <summary>試合中の能力状態。ノーマルでは空の設定。</summary>
        public PokerAbilitySession Abilities { get; }
        /// <summary>試合中の連携能力状態。</summary>
        public PokerBondSession Bonds { get; }
        /// <summary>演出用の確定通知。ルール側は再生完了を待たない。</summary>
        public AbilityActivationQueue Activations { get; } = new AbilityActivationQueue();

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
        public bool CanFold => !AllCpu && !MustChooseAbility && (Phase == PokerPhase.Exchange || Phase == PokerPhase.Raise || Phase == PokerPhase.AfterExchange);

        /// <summary>指定したルールで試合を開始する。</summary>
        /// <param name="initialPoints">開始時のおやつ点（1〜1000）</param>
        /// <param name="maxRounds">最大局数（1〜100）</param>
        /// <param name="includeJoker">ジョーカーを使用するか</param>
        /// <param name="allowRaise">交換後のレイズを許可するか</param>
        /// <param name="useMultiplier">役倍率を使用するか</param>
        /// <param name="random">テスト用などの乱数源</param>
        /// <param name="abilitySets">席順の能力設定。未指定ならノーマルルール</param>
        /// <param name="bondRules">試合で有効な連携設定。nullなら連携なし</param>
        public PokerMatch(int initialPoints = 20, int maxRounds = 8, bool includeJoker = true,
            bool allowRaise = true, bool useMultiplier = true, Random random = null, PokerAbilitySetData[] abilitySets = null, PokerBondRule[] bondRules = null, bool allCpu = false, MatchUseScaling useScaling = null, bool[] networkCpu = null)
        {
            if (initialPoints < 1 || initialPoints > 1000) throw new ArgumentOutOfRangeException(nameof(initialPoints));
            if (maxRounds < 1 || maxRounds > 100) throw new ArgumentOutOfRangeException(nameof(maxRounds));
            this.random = random ?? new Random();
            this.includeJoker = includeJoker;
            this.allowRaise = allowRaise;
            this.useMultiplier = useMultiplier;
            MaxRounds = maxRounds;
            AllCpu = allCpu;
            onlineCpu = networkCpu == null ? null : (bool[])networkCpu.Clone();
            if (onlineCpu != null && (onlineCpu.Length != SeatCount || onlineCpu[0])) throw new ArgumentException("通信席設定が不正です。");
            if (useScaling != null)
            {
                abilitySets = ScaleAbilitySets(abilitySets, useScaling, maxRounds);
                bondRules = ScaleBondRules(bondRules, useScaling, maxRounds);
            }
            Abilities = new PokerAbilitySession(abilitySets, Activations);
            Bonds = new PokerBondSession(abilitySets, bondRules, Abilities, Activations);

            for (int i = 0; i < seats.Length; i++) seats[i] = new PokerSeat { Points = initialPoints };

            Round = 1;
            DealRound();
            if (onlineCpu != null) OnlineStartRound();
        }

        /// <summary>元アセット・他試合を変更せず、試合中の有限能力だけを補正する。</summary>
        private static PokerAbilitySetData[] ScaleAbilitySets(PokerAbilitySetData[] sets, MatchUseScaling scaling, int rounds)
        {
            if (sets == null) return null;
            var result = new PokerAbilitySetData[sets.Length];
            for (int i = 0; i < sets.Length; i++)
            {
                var set = sets[i];
                if (set == null) continue;
                var rules = new PokerAbilityRule[set.Rules.Length];
                for (int j = 0; j < rules.Length; j++)
                {
                    if (set.Rules[j] == null) continue;
                    var rule = set.Rules[j].Copy();
                    if (rule.RechargeRounds <= 0) rule.MaxUses = scaling.Resolve(rule.MaxUses, rounds);
                    rules[j] = rule;
                }
                result[i] = new PokerAbilitySetData(set.CharacterId, set.DisplayName, rules);
            }
            return result;
        }

        /// <summary>開始時の連携補正は一度だけ。それ以外の試合回数を補正する。</summary>
        private static PokerBondRule[] ScaleBondRules(PokerBondRule[] rules, MatchUseScaling scaling, int rounds)
        {
            if (rules == null) return null;
            var result = new PokerBondRule[rules.Length];
            for (int i = 0; i < rules.Length; i++)
            {
                if (rules[i] == null) continue;
                var rule = rules[i].Copy();
                if (rule.Condition != PokerBondCondition.StartModifier)
                    rule.MaxUses = scaling.Resolve(rule.MaxUses, rounds);
                result[i] = rule;
            }
            return result;
        }

        /// <summary>全員の共通参加料を確定する。</summary>
        /// <param name="amount">1〜MaxBet点</param>
        /// <returns>確定できたか</returns>
        public bool Bet(int amount)
        {
            if (Phase != PokerPhase.Bet || amount < 1 || amount > MaxBet) return false;

            foreach (PokerSeat seat in seats)
                if (seat.Active) { seat.EntryFee = amount; Pay(seat, amount); }

            Phase = PokerPhase.Exchange;
            CpuActions(PokerPhase.Exchange);
            return true;
        }

        /// <summary>操作プレイヤーの交換を確定し、CPUの交換も一度だけ処理する。</summary>
        /// <param name="discardIds">交換する実カードID。0〜3枚、重複なし</param>
        /// <returns>確定できたか</returns>
        public bool Exchange(IReadOnlyCollection<int> discardIds)
        {
            if (AllCpu || MustChooseAbility) return false;
            return ExchangeInternal(discardIds, -1);
        }

        /// <summary>選択したカードを通常交換し、必要なら最後の札を能力で指定する。</summary>
        private bool ExchangeInternal(IReadOnlyCollection<int> discardIds, int forcedId)
        {
            if (Phase != PokerPhase.Exchange || discardIds == null || discardIds.Count > HumanDrawLimit ||
                !TryIndices(seats[HumanSeat], discardIds, out int[] indices)) return false;
            if (forcedId >= 0 && (indices.Length == 0 || !deck.Contains(forcedId))) return false;
            seats[HumanSeat].ExchangeLimitAtAction = HumanDrawLimit;
            Draw(seats[HumanSeat], indices, true, forcedId);
            reordering = false;
            AbilityPrivateInfo = "";
            DrawCpuHands();
            Phase = PokerPhase.AfterExchange;
            if (!CanUseHumanAbility) FinishExchange();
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
                int actor = AllCpu ? CpuRoundActor : HumanSeat;
                PokerSeat player = seats[actor];
                player.RaiseLimitAtAction=MaxRaise;player.RaiseAmount=amount;
                Pay(player, amount);
                int callers = 0;

                for (int i = 0; i < seats.Length; i++)
                {
                    if (i == actor) continue;
                    PokerSeat cpu = seats[i];
                    if (!cpu.Active || cpu.Folded) continue;

                    if (PokerCpu.ShouldCall(PokerHandEvaluator.Evaluate(cpu.Cards), cpu.Points, amount, random) &&
                        (cpuKnownRank[i] == 0 || (int)PokerHandEvaluator.Evaluate(cpu.Cards).Rank >= cpuKnownRank[i] || amount == 1))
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

            if (Phase == PokerPhase.Exchange) { DrawCpuHands(); CpuActions(PokerPhase.AfterExchange); }
            else if (Phase == PokerPhase.AfterExchange) CpuActions(PokerPhase.AfterExchange);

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

            if (Round >= MaxRounds || (!AllCpu && seats[HumanSeat].Points == 0) || survivors <= 1)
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
            ResetAbilityRound();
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
                seat.EntryFee = 0;
                seat.Folded = false;
                seat.Won = false;
                seat.ExchangeCount = seat.ExchangeLimitAtAction = seat.TotalDrawn = seat.RaiseAmount = seat.RaiseLimitAtAction = 0;
                seat.ExtraDrawImproved=false;
                seat.BeforeExchangeRank=seat.AfterExchangeRank=PokerHandRank.HighCard;
                // 前局の役が特殊上がり条件未達の局に持ち越されないよう初期化。
                seat.FinalRank = PokerHandRank.HighCard;
                seat.Cards = seat.Active ? new CardData[5] : Array.Empty<CardData>();
            }

            for (int i = 0; i < 5; i++)
                foreach (PokerSeat seat in seats)
                    if (seat.Active) seat.Cards[i] = deck.Draw();

            foreach (PokerSeat seat in seats) if (seat.Active) seat.InitialRank = PokerHandEvaluator.Evaluate(seat.Cards).Rank;
            Phase = PokerPhase.Bet;
            if (onlineCpu == null) CpuActions(PokerPhase.Bet);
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
            for (int step = AllCpu ? 0 : 1; step < seats.Length; step++)
            {
                int i = AllCpu ? (CpuRoundActor + step) % seats.Length : step;
                DrawCpuSeat(i);
            }
        }

        /// <summary>指定CPU席の交換をソロ・通信で共用する。</summary>
        private void DrawCpuSeat(int i)
        {
            if (!seats[i].Active || seats[i].Folded) return;
            int[] indices = PokerCpu.ChooseDiscards(seats[i].Cards);
            Array.Resize(ref indices, Math.Min(indices.Length, Abilities.DrawLimit(i, ExchangeLimit)));
            indices = CpuPeekDiscards(i, indices);
            Array.Resize(ref indices, Math.Min(indices.Length, deck.RemainingCount));
            int forced = -1;
            PokerAbilityRule rule = Abilities.ActionRule(i);
            if (indices.Length > 0 && rule != null &&
                (rule.Action == PokerAbilityAction.AttractJoker || rule.Action == PokerAbilityAction.ChooseDraw) &&
                CanUseAction(i, PokerPhase.Exchange))
            {
                if (rule.Action == PokerAbilityAction.AttractJoker && includeJoker) forced = CardData.JokerId;
                else
                {
                    CardData[] choices = deck.Peek(rule.ActionAmount, indices.Length - 1);
                    if (choices.Length > 0)
                    {
                        CardData best = choices[0];
                        foreach (CardData c in choices) if (c.IsJoker || PokerHandEvaluator.RankValue(c) > PokerHandEvaluator.RankValue(best)) best = c;
                        forced = best.Id;
                    }
                }
                if (forced >= 0) { Abilities.CommitAction(i, Round); if (forced == CardData.JokerId) PublicAbilityInfo = "Player " + (i + 1) + "：ジョーカーを引き寄せた！"; }
            }
            Draw(seats[i], indices, true, forced);
        }

        /// <summary>指定された位置の札を交換する。追加交換は通常交換枚数を変更しない。</summary>
        private void Draw(PokerSeat seat, int[] indices, bool normal = true, int forcedId = -1)
        {
            var beforeDraw=PokerHandEvaluator.Evaluate(seat.Cards).Rank;
            if(normal)seat.BeforeExchangeRank=beforeDraw;
            seat.TotalDrawn+=indices.Length;
            CardData forced = default(CardData);
            if (forcedId >= 0 && !deck.TryTake(forcedId, out forced)) throw new InvalidOperationException("指定札が山札にありません。");
            CardData[] replacements = deck.DrawCards(indices.Length - (forced.IsValid ? 1 : 0));
            for (int i = 0; i < indices.Length; i++)
            {
                discards.Add(seat.Cards[indices[i]]);
                seat.Cards[indices[i]] = i < replacements.Length ? replacements[i] : forced;
            }
            if (normal) {seat.ExchangeCount = indices.Length;seat.AfterExchangeRank=PokerHandEvaluator.Evaluate(seat.Cards).Rank;}
            else if(indices.Length>0&&PokerHandEvaluator.Evaluate(seat.Cards).Rank>beforeDraw)seat.ExtraDrawImproved=true;
        }

        /// <summary>現在追加できる参加料を計算する。</summary>
        /// <returns>0〜3点</returns>
        private int CalculateRaiseLimit()
        {
            int actor = AllCpu ? CpuRoundActor : HumanSeat;
            int maxOpponent = 0;
            for (int i = 0; i < seats.Length; i++)
                if (i != actor && seats[i].Active && !seats[i].Folded) maxOpponent = Math.Max(maxOpponent, seats[i].Points);
            return Math.Min(3, Math.Min(seats[actor].Points, maxOpponent));
        }

        /// <summary>公開対象の役を比較し、同点分配と役倍率を一度だけ適用する。</summary>
        private void Settle()
        {
            List<PokerSeat> winners = new List<PokerSeat>();
            PokerHandValue best = default(PokerHandValue);
            int contenders = 0;

            int bestSeat = -1;
            for (int i = 0; i < seats.Length; i++)
            {
                PokerSeat seat = seats[i];
                if (!seat.Active || seat.Folded) continue;
                contenders++;
                if (!Abilities.CanWin(i, seat.Cards)) continue;
                PokerHandValue value = Abilities.EvaluateHand(i, seat.Cards);
                seat.FinalRank = value.Rank;
                int comparison = bestSeat < 0 ? 1 : CompareAbilityHands(i, value, bestSeat, best);
                if (comparison > 0)
                {
                    best = value;
                    bestSeat = i;
                    winners.Clear();
                }
                if (comparison >= 0) winners.Add(seat);
            }

            // 全員が特殊上がり条件を満たさない場合は参加料を返却し、勝者なしで精算する。
            if (winners.Count == 0)
            {
                foreach (PokerSeat seat in seats) if (seat.Active) { seat.Points += seat.Paid; seat.Paid = 0; }
                Pot = LastPrize = LastBonus = 0;
                Abilities.ApplySettlement(Round, seats);
                Bonds.ApplySettlement(Round, seats);
                Phase = PokerPhase.Result;
                return;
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
            // 通常の役判定・配当は変更せず、能力精算後に結果を公開する。
            Abilities.ApplySettlement(Round, seats);
            Bonds.ApplySettlement(Round, seats);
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
