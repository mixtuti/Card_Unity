using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Poker.Abilities;

namespace Game.Poker
{
    public sealed partial class PokerMatch
    {
        /// <summary>通常交換で公開された捨て札の順序。</summary>
        private readonly List<CardData> discards = new List<CardData>();
        /// <summary>数字と役の比較反転状態。</summary>
        public bool ReverseNumbers { get; private set; }
        /// <summary>役順反転中か。</summary>
        public bool ReverseRoles { get; private set; }
        /// <summary>全員に公開する能力発動情報。</summary>
        public string PublicAbilityInfo { get; private set; } = "";
        /// <summary>情報能力でCPUが確認した初期役の下限。</summary>
        private readonly int[] cpuKnownRank = new int[SeatCount];
        /// <summary>人間だけに表示する能力情報。</summary>
        public string AbilityPrivateInfo { get; private set; } = "";
        /// <summary>現在の能力選択肢。</summary>
        private int optionIndex;
        /// <summary>発動済みの山札上の選択・並び替え対象。</summary>
        private CardData[] privateCards = Array.Empty<CardData>();
        private bool choosingDraw;
        private bool reordering;
        /// <summary>特殊ドロー時に交換するカードID。</summary>
        private int[] pendingDraw = Array.Empty<int>();
        /// <summary>現在の操作プレイヤーの通常交換上限。</summary>
        public int HumanDrawLimit => Abilities.DrawLimit(HumanSeat, ExchangeLimit);
        /// <summary>任意発動時の選択上限。</summary>
        public int HumanSelectionLimit => Phase == PokerPhase.AfterExchange ?
            (Abilities.ActionRule(HumanSeat)?.Action == PokerAbilityAction.ExtraDraw ? Abilities.ActionRule(HumanSeat).ActionAmount : 1) : HumanDrawLimit;
        /// <summary>山札選択を完了する必要があるか。</summary>
        public bool MustChooseAbility => choosingDraw;
        /// <summary>指定席の能力込み役を表示用に評価する。</summary>
        public PokerHandValue EvaluateSeatHand(int seat) => Abilities.EvaluateHand(seat, seats[seat].Cards);
        /// <summary>指定席が特殊上がり条件を満たしているか。</summary>
        public bool CanSeatWin(int seat) => Abilities.CanWin(seat, seats[seat].Cards);
        /// <summary>現在の任意能力の名前。</summary>
        public string HumanAbilityName => Abilities.ActionRule(HumanSeat)?.DisplayName ?? "";
        /// <summary>操作プレイヤーが発動可能か。</summary>
        public bool CanUseHumanAbility => !AllCpu && (choosingDraw || CanUseAction(HumanSeat, Phase));

        /// <summary>表示専用の発動可否。統計上の発動機会を変更しない。</summary>
        public bool CanPreviewHumanAbility => !AllCpu && (choosingDraw || CanUseAction(HumanSeat, Phase, false));

        /// <summary>UIが実際の任意発動能力を特定するためのID。</summary>
        public string HumanAbilityId => Abilities.ActionRule(HumanSeat)?.AbilityId ?? "";

        /// <summary>局開始に能力の一時状態を初期化する。</summary>
        private void ResetAbilityRound()
        {
            discards.Clear();
            ReverseNumbers = ReverseRoles = choosingDraw = reordering = false;
            AbilityPrivateInfo = "";
            PublicAbilityInfo = "";
            Array.Clear(cpuKnownRank, 0, cpuKnownRank.Length);
            privateCards = Array.Empty<CardData>();
            pendingDraw = Array.Empty<int>();
            optionIndex = 0;
            Abilities.BeginRound(Round);
        }

        /// <summary>能力の対象候補を返す。山札の未公開情報は返さない。</summary>
        private List<int> Options(int seat, PokerAbilityRule rule)
        {
            var result = new List<int>();
            if (rule == null) return result;
            if (rule.Action == PokerAbilityAction.PeekRole || rule.Action == PokerAbilityAction.PeekOpponentCards || rule.Action == PokerAbilityAction.Trade)
            {
                for (int i = 0; i < seats.Length; i++)
                    if (i != seat && seats[i].Active && !seats[i].Folded && Abilities.CanTarget(seat, i, Round)) result.Add(i);
            }
            if (rule.Action == PokerAbilityAction.Recycle)
                for (int i = discards.Count - 1; i >= 0 && result.Count < rule.ActionAmount; i--)
                    if (!discards[i].IsJoker) result.Add(discards[i].Id);
            return result;
        }

        /// <summary>指定局面で能力条件が成立するか、使用回数も確認する。</summary>
        private bool CanUseAction(int seat, PokerPhase phase, bool record = true)
        {
            PokerAbilityRule rule = Abilities.ActionRule(seat);
            PokerSeat owner = seats[seat];
            if (rule == null || !owner.Active || owner.Folded) return false;
            bool condition;
            switch (rule.Action)
            {
                case PokerAbilityAction.PeekRole:
                case PokerAbilityAction.PeekOpponentCards:
                    condition = phase == PokerPhase.Bet && Options(seat, rule).Count > 0; break;
                case PokerAbilityAction.PeekDeck:
                case PokerAbilityAction.ReorderDeck:
                    condition = phase == PokerPhase.Exchange && deck.RemainingCount >= rule.ActionAmount; break;
                case PokerAbilityAction.AttractJoker:
                    condition = phase == PokerPhase.Exchange && (includeJoker ? deck.Contains(CardData.JokerId) : deck.RemainingCount >= rule.ActionAmount); break;
                case PokerAbilityAction.ChooseDraw:
                    condition = phase == PokerPhase.Exchange && deck.RemainingCount >= rule.ActionAmount &&
                        PokerAbilityMetrics.Read(PokerAbilityMetric.MinColorCount, rule, owner, seats, Round, 0, 0, 0, false) >= rule.Minimum; break;
                case PokerAbilityAction.ReverseNumbers:
                    condition = phase == PokerPhase.Exchange && !ReverseNumbers; break;
                case PokerAbilityAction.ReverseRoles:
                    condition = phase == PokerPhase.Exchange && !ReverseRoles; break;
                case PokerAbilityAction.DeclareTwo:
                    condition = phase == PokerPhase.Exchange; break;
                case PokerAbilityAction.DeclareRisk:
                    condition = phase == PokerPhase.Exchange && owner.EntryFee >= rule.SecondaryMinimum; break;
                case PokerAbilityAction.ExtraDraw:
                    condition = phase == PokerPhase.AfterExchange && deck.RemainingCount >= 1 && owner.ExchangeCount >= rule.Minimum &&
                        (!rule.ProtectRedPair || Array.Exists(owner.Cards, c => PokerAbilityMetrics.IsRedPairCard(owner.Cards,c))); break;
                case PokerAbilityAction.Recycle:
                case PokerAbilityAction.Trade:
                    condition = phase == PokerPhase.AfterExchange && Options(seat, rule).Count > 0; break;
                case PokerAbilityAction.ShuffleOthers:
                case PokerAbilityAction.ShuffleAll:
                    condition = phase == PokerPhase.AfterExchange && Array.Exists(seats, s => s != owner && s.Active && !s.Folded); break;
                default: condition = false; break;
            }
            return Abilities.CanAction(seat, Round, condition, record);
        }

        /// <summary>現在選ばれている対象のラベル。</summary>
        public string HumanAbilityOption
        {
            get
            {
                if (choosingDraw) return "選択: " + privateCards[optionIndex % privateCards.Length];
                if (reordering && Phase == PokerPhase.Exchange) return "山札順を変更";
                var rule = Abilities.ActionRule(HumanSeat);
                var options = Options(HumanSeat, rule);
                if (options.Count == 0 || !CanUseHumanAbility) return "";
                int value = options[optionIndex % options.Count];
                return rule.Action == PokerAbilityAction.Recycle ? "捨て札 " + CardData.FromId(value) : "対象: Player " + (value + 1);
            }
        }

        /// <summary>能力の対象・山札候補を切り替える。</summary>
        public void CycleAbilityOption()
        {
            if (reordering && Phase == PokerPhase.Exchange)
            {
                // 次の辞書順の順列を作る。すべての並び方を選択可能。
                int pivot = privateCards.Length - 2;
                while (pivot >= 0 && privateCards[pivot].Id >= privateCards[pivot + 1].Id) pivot--;
                if (pivot < 0) Array.Reverse(privateCards);
                else
                {
                    int j = privateCards.Length - 1;
                    while (privateCards[j].Id <= privateCards[pivot].Id) j--;
                    CardData temp = privateCards[j]; privateCards[j] = privateCards[pivot]; privateCards[pivot] = temp;
                    Array.Reverse(privateCards, pivot + 1, privateCards.Length - pivot - 1);
                }
                deck.ReorderTop(privateCards);
                AbilityPrivateInfo = "山札順: " + string.Join(" ", privateCards);
                return;
            }
            optionIndex = (optionIndex + 1) % 1000000;
        }

        /// <summary>操作プレイヤーの任意能力を発動する。選択は実カードIDで渡す。</summary>
        public bool UseHumanAbility(IReadOnlyCollection<int> selected)
        {
            if (AllCpu) return false;
            if (choosingDraw)
            {
                int id = privateCards[optionIndex % privateCards.Length].Id;
                choosingDraw = false;
                AbilityPrivateInfo = "";
                return ExchangeInternal(pendingDraw, id);
            }
            if (!CanUseHumanAbility) return false;
            var rule = Abilities.ActionRule(HumanSeat);
            if (rule == null) return false;
            if (rule.Action == PokerAbilityAction.ChooseDraw || rule.Action == PokerAbilityAction.AttractJoker)
            {
                if (selected == null || selected.Count == 0 || selected.Count > HumanDrawLimit ||
                    !TryIndices(seats[HumanSeat], selected, out _)) return false;
                pendingDraw = new List<int>(selected).ToArray();
                if (rule.Action == PokerAbilityAction.AttractJoker && includeJoker)
                {
                    Abilities.CommitAction(HumanSeat, Round);
                    PublicAbilityInfo = "Player 1：ジョーカーを引き寄せた！";
                    return ExchangeInternal(pendingDraw, CardData.JokerId);
                }
                privateCards = deck.Peek(rule.ActionAmount, pendingDraw.Length - 1);
                if (privateCards.Length == 0) return false;
                optionIndex = 0;
                choosingDraw = true;
                Abilities.CommitAction(HumanSeat, Round);
                AbilityPrivateInfo = "最後に引く札を選択: " + string.Join(" ", privateCards);
                return true;
            }
            bool success = UseAction(HumanSeat, rule, selected, optionIndex);
            if (success && Phase == PokerPhase.AfterExchange) FinishExchange();
            return success;
        }

        /// <summary>任意能力の処理本体。成功時だけ使用回数を消費する。</summary>
        private bool UseAction(int seat, PokerAbilityRule rule, IReadOnlyCollection<int> selected, int option)
        {
            PokerSeat owner = seats[seat];
            List<int> choices = Options(seat, rule);
            int target = choices.Count == 0 ? -1 : choices[option % choices.Count];
            switch (rule.Action)
            {
                case PokerAbilityAction.PeekDeck:
                case PokerAbilityAction.ReorderDeck:
                    if (IsManualAbilitySeat(seat))
                    {
                        privateCards = deck.Peek(rule.ActionAmount);
                        reordering = rule.Action == PokerAbilityAction.ReorderDeck;
                        AbilityPrivateInfo = "山札: " + string.Join(" ", privateCards);
                    }
                    break;
                case PokerAbilityAction.ReverseNumbers: ReverseNumbers = true; break;
                case PokerAbilityAction.ReverseRoles: ReverseRoles = true; break;
                case PokerAbilityAction.DeclareTwo:
                case PokerAbilityAction.DeclareRisk: break;
                case PokerAbilityAction.PeekRole:
                    if (target < 0) return false;
                    PokerHandValue known = PokerHandEvaluator.Evaluate(seats[target].Cards);
                    if (IsManualAbilitySeat(seat)) AbilityPrivateInfo = "Player " + (target + 1) + ": " + known.DisplayName;
                    else cpuKnownRank[seat] = (int)known.Rank;
                    break;
                case PokerAbilityAction.PeekOpponentCards:
                    if (target < 0) return false;
                    CardData[] copy = seats[target].CopyHand();
                    for (int i = copy.Length - 1; i > 0; i--) { int j = random.Next(i + 1); CardData c = copy[i]; copy[i] = copy[j]; copy[j] = c; }
                    var seen = new List<CardData>(copy).GetRange(0, Math.Min(rule.ActionAmount, copy.Length));
                    if (IsManualAbilitySeat(seat)) AbilityPrivateInfo = "Player " + (target + 1) + ": " + string.Join(" ", seen);
                    else
                    {
                        var counts = new Dictionary<CardRank, int>();
                        foreach (CardData c in seen) if (!c.IsJoker) { counts.TryGetValue(c.Rank, out int count); counts[c.Rank] = count + 1; }
                        foreach (int n in counts.Values) if (n >= 2) cpuKnownRank[seat] = Math.Max(cpuKnownRank[seat], n >= 3 ? (int)PokerHandRank.ThreeOfAKind : (int)PokerHandRank.OnePair);
                    }
                    break;
                case PokerAbilityAction.ExtraDraw:
                case PokerAbilityAction.Trade:
                case PokerAbilityAction.Recycle:
                    if (selected == null || selected.Count < 1 || selected.Count > (rule.Action == PokerAbilityAction.ExtraDraw ? rule.ActionAmount : 1) ||
                        !TryIndices(owner, selected, out int[] indices)) return false;
                    if (rule.ProtectRedPair && Array.Exists(indices, i => PokerAbilityMetrics.IsRedPairCard(owner.Cards, owner.Cards[i]))) return false;
                    if (rule.Action == PokerAbilityAction.ExtraDraw)
                    {
                        if (indices.Length > deck.RemainingCount) return false;
                        Draw(owner, indices, false);
                    }
                    else if (rule.Action == PokerAbilityAction.Recycle)
                    {
                        if (target < 0) return false;
                        int index = discards.FindIndex(c => c.Id == target);
                        if (index < 0) return false;
                        CardData card = discards[index]; discards.RemoveAt(index);
                        discards.Add(owner.Cards[indices[0]]); owner.Cards[indices[0]] = card; owner.TotalDrawn++;
                    }
                    else
                    {
                        if (target < 0) return false;
                        int j = random.Next(seats[target].Cards.Length);
                        CardData card = owner.Cards[indices[0]];
                        owner.Cards[indices[0]] = seats[target].Cards[j]; seats[target].Cards[j] = card; owner.TotalDrawn++;
                    }
                    break;
                case PokerAbilityAction.ShuffleOthers:
                case PokerAbilityAction.ShuffleAll:
                    ShuffleHands(seat, rule);
                    break;
                default: return false;
            }
            Abilities.CommitAction(seat, Round,
                rule.Action == PokerAbilityAction.PeekRole || rule.Action == PokerAbilityAction.PeekOpponentCards ? target : -1);
            return true;
        }

        /// <summary>他の手札と山札を混ぜる。保持枚数は設定値（ShuffleAllは全員対象）。</summary>
        private void ShuffleHands(int owner, PokerAbilityRule rule)
        {
            var pool = new List<CardData>();
            var positions = new List<KeyValuePair<PokerSeat,int>>();
            foreach (PokerSeat s in seats)
            {
                if (!s.Active || s.Folded || (rule.Action == PokerAbilityAction.ShuffleOthers && s == seats[owner])) continue;
                int keep = rule.Action == PokerAbilityAction.ShuffleOthers ? rule.ActionAmount : 0;
                int[] order = new int[s.Cards.Length];
                for (int i = 0; i < order.Length; i++) order[i] = i;
                Array.Sort(order, (a,b) => PokerHandEvaluator.RankValue(s.Cards[b]).CompareTo(PokerHandEvaluator.RankValue(s.Cards[a])));
                for (int i = Math.Min(keep, order.Length); i < order.Length; i++)
                { pool.Add(s.Cards[order[i]]); positions.Add(new KeyValuePair<PokerSeat,int>(s,order[i])); }
            }
            deck.ReturnAndShuffle(pool);
            foreach (var position in positions)
            {
                position.Key.Cards[position.Value] = deck.Draw();
                if(position.Key==seats[owner])position.Key.TotalDrawn++;
            }
        }

        /// <summary>有効なカードID集合を配札添字に変換する。</summary>
        private static bool TryIndices(PokerSeat seat, IReadOnlyCollection<int> ids, out int[] indices)
        {
            var unique = new HashSet<int>();
            var result = new List<int>();
            foreach (int id in ids)
            {
                int index = Array.FindIndex(seat.Cards, c => c.Id == id);
                if (index < 0 || !unique.Add(id)) { indices = Array.Empty<int>(); return false; }
                result.Add(index);
            }
            result.Sort(); indices = result.ToArray(); return true;
        }

        /// <summary>CPUが任意能力を使う。情報系は自分の判断に必要な場合のみ発動する。</summary>
        private void CpuActions(PokerPhase phase)
        {
            for (int step = AllCpu ? 0 : 1; step < seats.Length; step++)
            {
                int i = AllCpu ? (CpuRoundActor + step) % seats.Length : step;
                CpuActionSeat(i, phase);
            }
        }

        /// <summary>指定CPU席の任意発動をソロ・通信で共用する。</summary>
        private void CpuActionSeat(int i, PokerPhase phase)
        {
            if (!CanUseAction(i, phase)) return;
            var rule = Abilities.ActionRule(i);
            if (rule.Action == PokerAbilityAction.AttractJoker || rule.Action == PokerAbilityAction.ChooseDraw) return;
            if (rule.Action == PokerAbilityAction.PeekDeck || rule.Action == PokerAbilityAction.ReorderDeck) return;
            // CPUの基礎手札戦略は通常ルールのものを再利用する。
            var ids = new List<int>();
            foreach (int index in PokerCpu.ChooseDiscards(seats[i].Cards))
            {
                if (rule.ProtectRedPair && PokerAbilityMetrics.IsRedPairCard(seats[i].Cards, seats[i].Cards[index])) continue;
                ids.Add(seats[i].Cards[index].Id);
                if (ids.Count >= (rule.Action == PokerAbilityAction.ExtraDraw ? rule.ActionAmount : 1)) break;
            }
            if (rule.Action == PokerAbilityAction.DeclareTwo && PokerCpu.ChooseDiscards(seats[i].Cards).Length != 2) return;
            UseAction(i, rule, ids, 0);
        }

        /// <summary>先読みで確認した山札だけを使って、CPUの交換候補を選ぶ。</summary>
        private int[] CpuPeekDiscards(int seat, int[] normal)
        {
            PokerAbilityRule rule = Abilities.ActionRule(seat);
            if (rule == null || (rule.Action != PokerAbilityAction.PeekDeck && rule.Action != PokerAbilityAction.ReorderDeck) ||
                !CanUseAction(seat, PokerPhase.Exchange) || normal.Length == 0) return normal;
            CardData[] peek = deck.Peek(rule.ActionAmount);
            CardData[] original = seats[seat].CopyHand();
            PokerHandValue best = PokerHandEvaluator.Evaluate(original);
            int[] bestIndices = Array.Empty<int>();
            CardData[] bestOrder = (CardData[])peek.Clone();
            // 確認した範囲のみの全交換パターンを比較する。未確認札は参照しない。
            var permutations = new List<CardData[]> { peek };
            if (rule.Action == PokerAbilityAction.ReorderDeck)
            {
                for (int a = 0; a < peek.Length; a++)
                    for (int b = 0; b < peek.Length; b++)
                    {
                        var order = (CardData[])peek.Clone(); CardData t = order[a]; order[a] = order[b]; order[b] = t;
                        permutations.Add(order);
                    }
            }
            foreach (CardData[] order in permutations)
                for (int mask = 1; mask < (1 << original.Length); mask++)
                {
                    var indices = new List<int>();
                    for (int i = 0; i < original.Length; i++) if ((mask & (1 << i)) != 0) indices.Add(i);
                    if (indices.Count > Math.Min(order.Length, Abilities.DrawLimit(seat, ExchangeLimit))) continue;
                    CardData[] hand = (CardData[])original.Clone();
                    for (int i = 0; i < indices.Count; i++) hand[indices[i]] = order[i];
                    PokerHandValue value = PokerHandEvaluator.Evaluate(hand);
                    if (value.CompareTo(best) > 0) { best = value; bestIndices = indices.ToArray(); bestOrder = order; }
                }
            if (rule.Action == PokerAbilityAction.ReorderDeck) deck.ReorderTop(bestOrder);
            Abilities.CommitAction(seat, Round);
            return bestIndices;
        }

        /// <summary>役の順序・同役優先・数字の逆転を反映して比較する。</summary>
        private int CompareAbilityHands(int a, PokerHandValue av, int b, PokerHandValue bv)
        {
            if (av.Rank != bv.Rank)
            {
                int comparison = av.Rank.CompareTo(bv.Rank);
                return ReverseRoles && av.Rank != PokerHandRank.HighCard && bv.Rank != PokerHandRank.HighCard ? -comparison : comparison;
            }
            int priority = Abilities.HasRankPriority(a).CompareTo(Abilities.HasRankPriority(b));
            if (priority != 0) return priority;
            int tie = av.TieValue.CompareTo(bv.TieValue);
            return ReverseNumbers ? -tie : tie;
        }

        /// <summary>通常交換後の任意発動を終了する。</summary>
        public bool FinishExchange()
        {
            if (Phase != PokerPhase.AfterExchange) return false;
            CpuActions(PokerPhase.AfterExchange);
            if (allowRaise && CalculateRaiseLimit() > 0) Phase = PokerPhase.Raise;
            else Settle();
            return true;
        }
    }
}
