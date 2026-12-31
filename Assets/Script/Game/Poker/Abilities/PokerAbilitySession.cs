using System;
using System.Collections.Generic;
using Game.Cards;
using Framework.Abilities;

namespace Game.Poker.Abilities
{
    /// <summary>試合中の能力状態と決定的な発動順を管理する。Unityや保存処理に依存しない。</summary>
    public sealed class PokerAbilitySession
    {
        /// <summary>各能力の試合内状態。</summary>
        private sealed class State
        {
            /// <summary>キャラクター識別子。</summary>
            public string CharacterId;
            /// <summary>使用者の席番号。</summary>
            public int Seat;
            /// <summary>アセット内の登録順。</summary>
            public int Order;
            /// <summary>試合開始時にコピーした調整値。</summary>
            public PokerAbilityRule Rule;
            /// <summary>試合中の発動回数。</summary>
            public int Uses;
            /// <summary>次に発動できる局番号。</summary>
            public int NextRound = 1;
            /// <summary>連続敗北数。</summary>
            public int Losses;
            /// <summary>連勝数。</summary>
            public int Wins;
            /// <summary>蓄積リソース数。</summary>
            public int Counters;
            /// <summary>使用可能回数の回復予定局。</summary>
            public int RecoverRound;
            /// <summary>任意能力の発動状況。</summary>
            public bool Used, Eligible, Blocked;
            /// <summary>局内で消費した蓄積リソース。</summary>
            public int ResourceSpent;
            /// <summary>局開始時に回復した回数。</summary>
            public int Recovered;
            /// <summary>対象別の再使用可能局。</summary>
            public readonly Dictionary<int, int> TargetReady = new Dictionary<int, int>();
        }

        /// <summary>優先度順の能力状態一覧。</summary>
        private readonly List<State> states = new List<State>();
        /// <summary>最後に処理した局。</summary>
        private int lastRound;
        /// <summary>固有・連携能力と共通の公開発動通知。</summary>
        private readonly AbilityActivationQueue activations;
        /// <summary>最後に処理した局の記録。</summary>
        public IReadOnlyList<PokerAbilityRoundRecord> Records { get; private set; } = Array.Empty<PokerAbilityRoundRecord>();

        /// <summary>席ごとの能力設定から試合中の状態を初期化する。</summary>
        /// <param name="sets">席順の設定。nullの席には能力なし</param>
        public PokerAbilitySession(PokerAbilitySetData[] sets, AbilityActivationQueue activations = null)
        {
            this.activations = activations;
            if (sets == null) return;
            for (int seat = 0; seat < Math.Min(sets.Length, PokerMatch.SeatCount); seat++)
            {
                PokerAbilitySetData set = sets[seat];
                if (set == null || string.IsNullOrWhiteSpace(set.CharacterId)) continue;
                HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < set.Rules.Length; i++)
                {
                    PokerAbilityRule rule = set.Rules[i];
                    if (rule == null || string.IsNullOrWhiteSpace(rule.AbilityId) || !ids.Add(rule.AbilityId)) continue;
                    states.Add(new State { CharacterId = set.CharacterId, Seat = seat, Order = i, Rule = rule.Copy() });
                }
            }
            states.Sort((a, b) =>
            {
                int comparison = a.Rule.Priority.CompareTo(b.Rule.Priority);
                if (comparison != 0) return comparison;
                comparison = a.Seat.CompareTo(b.Seat);
                return comparison != 0 ? comparison : a.Order.CompareTo(b.Order);
            });
        }

        /// <summary>局開始時に任意発動状態をリセットし、使い切った回数を回復する。</summary>
        internal void BeginRound(int round)
        {
            foreach (State state in states)
            {
                state.Used = state.Eligible = state.Blocked = false;
                state.ResourceSpent = state.Recovered = 0;
                if (state.RecoverRound > 0 && round >= state.RecoverRound)
                {
                    state.Uses = Math.Max(0, state.Rule.MaxUses - 1);
                    state.RecoverRound = 0;
                    state.Recovered = 1;
                }
            }
        }

        /// <summary>席の任意発動ルール（1席1種類）を取得する。</summary>
        internal PokerAbilityRule ActionRule(int seat)
        {
            State state = states.Find(x => x.Seat == seat && x.Rule.Action != PokerAbilityAction.None);
            return state?.Rule;
        }

        /// <summary>通常交換制限を適用する。</summary>
        internal int DrawLimit(int seat, int normal)
        {
            foreach (State state in states)
                if (state.Seat == seat && state.Rule.LimitNormalDraw && state.Rule.NormalDrawLimit >= 0) normal = Math.Min(normal, state.Rule.NormalDrawLimit);
            return normal;
        }

        /// <summary>特殊上がり条件を満たすか確認する。</summary>
        internal bool CanWin(int seat, CardData[] cards)
        {
            foreach (State state in states)
                if (state.Seat == seat && state.Rule.RequireSpecialHand &&
                    !PokerAbilityMetrics.IsSpecialHand(cards, state.Rule.MetricRank)) return false;
            return true;
        }

        /// <summary>特殊上がりの役を優先し、未成立なら通常役を表示用に返す。</summary>
        internal PokerHandValue EvaluateHand(int seat, CardData[] cards)
        {
            State state = states.Find(s => s.Seat == seat && s.Rule.RequireSpecialHand);
            if (state != null && PokerHandEvaluator.TryEvaluateSpecial(cards, state.Rule.MetricRank, out PokerHandValue value)) return value;
            return PokerHandEvaluator.Evaluate(cards);
        }

        /// <summary>同役内で優先される席か。</summary>
        internal bool HasRankPriority(int seat) => states.Exists(s => s.Seat == seat && s.Rule.SameRankPriority);

        /// <summary>任意発動の条件・残量を確認し、統計用に機会を記録する。</summary>
        internal bool CanAction(int seat, int round, bool condition)
        {
            State state = states.Find(x => x.Seat == seat && x.Rule.Action != PokerAbilityAction.None);
            if (state == null || !condition || state.Used || state.Counters < state.Rule.ActionCounterCost ||
                state.Losses < state.Rule.ActionLossStreak) return false;
            state.Eligible = true;
            bool available = !IsBlocked(state, round);
            state.Blocked |= !available;
            return available;
        }

        /// <summary>対象別休止制限を確認する。</summary>
        internal bool CanTarget(int seat, int target, int round)
        {
            State state = states.Find(x => x.Seat == seat && x.Rule.Action != PokerAbilityAction.None);
            return state != null && (!state.TargetReady.TryGetValue(target, out int ready) || round >= ready);
        }

        /// <summary>任意能力が実際に成功したときだけ消費する。</summary>
        internal void CommitAction(int seat, int round, int target = -1)
        {
            State state = states.Find(x => x.Seat == seat && x.Rule.Action != PokerAbilityAction.None);
            if (state == null || state.Used) return;
            state.Used = true;
            state.Eligible = true;
            state.Blocked = false;
            Spend(state, round);
            activations?.Publish(new AbilityActivation(round, state.Rule.AbilityId, state.Rule.DisplayName, state.Seat));
            int cost = Math.Min(state.Counters, Math.Max(0, state.Rule.ActionCounterCost));
            state.ResourceSpent += cost;
            state.Counters -= cost;
            if (target >= 0 && state.Rule.TargetCooldown != 0)
                state.TargetReady[target] = state.Rule.TargetCooldown < 0 ? int.MaxValue : round + state.Rule.TargetCooldown + 1;
        }

        /// <summary>指定能力の有限使用回数を増やす。連携の試合開始時補正用。</summary>
        internal int AddUses(int seat, string abilityId, int amount)
        {
            State state = states.Find(x => x.Seat == seat && x.Rule.AbilityId == abilityId);
            if (state == null || state.Rule.MaxUses == 0 || amount <= 0) return 0;
            int before = state.Rule.MaxUses;
            state.Rule.MaxUses = (int)Math.Min(int.MaxValue, (long)before + amount);
            return state.Rule.MaxUses - before;
        }

        /// <summary>指定能力の休止局数を短縮する。アセットの値は変更しない。</summary>
        internal int ReduceCooldown(int seat, string abilityId, int amount)
        {
            State state = states.Find(x => x.Seat == seat && x.Rule.AbilityId == abilityId);
            if (state == null || amount <= 0) return 0;
            int before = state.Rule.CooldownRounds;
            state.Rule.CooldownRounds = Math.Max(0, before - amount);
            return before - state.Rule.CooldownRounds;
        }

        /// <summary>使用制限または休止中か。</summary>
        private static bool IsBlocked(State state, int round) =>
            (state.Rule.MaxUses > 0 && state.Uses >= state.Rule.MaxUses) || round < state.NextRound;

        /// <summary>実際の発動回数を消費して、必要なら回復を予約する。</summary>
        private static void Spend(State state, int round)
        {
            state.Uses++;
            state.NextRound = round + state.Rule.CooldownRounds + 1;
            if (state.Rule.RechargeRounds > 0 && state.Rule.MaxUses > 0 && state.Uses >= state.Rule.MaxUses)
                state.RecoverRound = round + state.Rule.RechargeRounds + 1;
        }

        /// <summary>通常配当後、脱落判定前に能力を一度だけ精算する。</summary>
        /// <param name="round">現在の局番号</param>
        /// <param name="seats">参加者の状態</param>
        public void ApplySettlement(int round, IReadOnlyList<PokerSeat> seats)
        {
            if (round <= lastRound) return;
            lastRound = round;
            List<PokerAbilityRoundRecord> records = new List<PokerAbilityRoundRecord>();
            foreach (State state in states)
            {
                PokerSeat owner = seats[state.Seat];
                if (!owner.Active) continue;
                state.Losses = owner.Won ? 0 : state.Losses + 1;
                state.Wins = owner.Won ? state.Wins + 1 : 0;
                PokerAbilityRule rule = state.Rule;
                int metric = ReadMetric(state, rule.Metric, owner, seats, round);
                bool settle = rule.Action == PokerAbilityAction.None || rule.SettleAfterAction;
                bool eligible = settle && IsEligible(state, owner, seats, round, metric);
                var record = new PokerAbilityRoundRecord
                {
                    CharacterId = state.CharacterId, AbilityId = rule.AbilityId, DisplayName = rule.DisplayName,
                    SeatIndex = state.Seat, Round = round, OwnerWon = owner.Won,
                    Eligible = state.Eligible || eligible, Blocked = state.Blocked, Activated = state.Used,
                    ResourceSpent = state.ResourceSpent, Recovered = state.Recovered
                };
                records.Add(record);
                // 任意発動と同じ能力の精算効果は1回分の統計として扱う。
                bool blocked = eligible && !state.Used && IsBlocked(state, round);
                if (blocked) record.Blocked = true;
                if (eligible && !blocked)
                {
                    bool changed = false;
                    foreach (PokerAbilityEffect effect in rule.Effects)
                    {
                        if (effect.Type == PokerAbilityEffectType.TransferWinner)
                        {
                            int targetSeat = -1;
                            for (int i = 0; i < seats.Count; i++)
                                if (seats[i].Won && i != state.Seat && (targetSeat < 0 || seats[i].Points > seats[targetSeat].Points)) targetSeat = i;
                            if (targetSeat < 0) continue;
                            int amount = Math.Min(seats[targetSeat].Points, Math.Max(0, effect.Points - metric));
                            seats[targetSeat].Points -= amount;
                            owner.Points += amount;
                            record.SelfDelta += amount;
                            record.OtherDelta -= amount;
                            changed |= amount > 0;
                            continue;
                        }
                        int target = FindTarget(effect.Target, state.Seat, seats);
                        if (target < 0) continue;
                        int delta = ApplyEffect(effect, owner, seats[target], IsSoleLast(state.Seat, seats), metric);
                        changed |= delta != 0;
                        if (target == state.Seat) record.SelfDelta += delta;
                        else record.OtherDelta += delta;
                    }
                    if (changed)
                    {
                        record.Activated = true;
                        record.Blocked = false;
                        if (!state.Used)
                        {
                            Spend(state, round);
                            string detail = "自身 " + record.SelfDelta.ToString("+0;-0;0") + "点";
                            if (record.OtherDelta != 0) detail += " / 他者 " + record.OtherDelta.ToString("+0;-0;0") + "点";
                            activations?.Publish(new AbilityActivation(round, rule.AbilityId, rule.DisplayName, state.Seat, detail));
                        }
                        if (rule.Condition == PokerAbilityCondition.LossStreak) state.Losses = 0;
                    }
                    if (rule.SpendCounterOnSettlement && (changed || rule.Effects.Length > 0))
                    { record.ResourceSpent += state.Counters; state.Counters = 0; }
                }
                // 蓄積は精算後。貯まった資源を同じ局に再消費しない。
                if (!owner.Won && rule.CounterLimit > 0 && (!owner.Folded || rule.CounterMinRole == 0) &&
                    (rule.CounterMinRole == 0 || (int)PokerHandEvaluator.Evaluate(owner.Cards).Rank >= rule.CounterMinRole))
                {
                    int before = state.Counters;
                    state.Counters = Math.Min(rule.CounterLimit, state.Counters + Math.Max(0, rule.CounterGain));
                    record.ResourceGained = state.Counters - before;
                }
            }
            Records = records.AsReadOnly();
        }

        /// <summary>能力条件を判定する。</summary>
        /// <param name="state">能力状態</param>
        /// <param name="owner">使用者</param>
        /// <param name="round">局番号</param>
        /// <returns>条件成立状況</returns>
        private static bool IsEligible(State state, PokerSeat owner, IReadOnlyList<PokerSeat> seats, int round, int metric)
        {
            PokerAbilityRule rule = state.Rule;
            if (rule.Action != PokerAbilityAction.None && rule.SettleAfterAction && state.Used &&
                rule.Condition == PokerAbilityCondition.LossStreak) return false;
            if (rule.Outcome == PokerAbilityOutcome.Win && !owner.Won ||
                rule.Outcome == PokerAbilityOutcome.Loss && owner.Won) return false;
            if (rule.Condition == PokerAbilityCondition.Metric)
            {
                int secondary = ReadMetric(state, rule.SecondaryMetric, owner, seats, round);
                return metric >= rule.Minimum && (rule.Maximum < 0 || metric <= rule.Maximum) &&
                    (rule.SecondaryMetric == PokerAbilityMetric.None || (secondary >= rule.SecondaryMinimum &&
                    (rule.SecondaryMaximum < 0 || secondary <= rule.SecondaryMaximum)));
            }
            switch (state.Rule.Condition)
            {
                case PokerAbilityCondition.Win: return owner.Won;
                case PokerAbilityCondition.Loss: return !owner.Won;
                case PokerAbilityCondition.Participation: return true;
                case PokerAbilityCondition.EveryNthRound: return round % state.Rule.ConditionValue == 0;
                case PokerAbilityCondition.LossStreak: return state.Losses >= state.Rule.ConditionValue;
                case PokerAbilityCondition.PointsAtMost: return owner.Points <= state.Rule.ConditionValue;
                default: return false;
            }
        }

        /// <summary>条件・効果で使う指標を取得する。</summary>
        private static int ReadMetric(State state, PokerAbilityMetric metric, PokerSeat owner, IReadOnlyList<PokerSeat> seats, int round)
            => PokerAbilityMetrics.Read(metric, state.Rule, owner, seats, round, state.Wins, state.Losses, state.Counters, state.Used);

        /// <summary>現在の保有点を比較して対象を取得する。同点は席順。</summary>
        /// <param name="target">対象条件</param>
        /// <param name="owner">使用者の席</param>
        /// <param name="seats">参加者</param>
        /// <returns>対象席。対象がいない場合は-1</returns>
        private static int FindTarget(PokerAbilityTarget target, int owner, IReadOnlyList<PokerSeat> seats)
        {
            if (target == PokerAbilityTarget.Self) return owner;
            int best = -1;
            for (int i = 0; i < seats.Count; i++)
            {
                if (i == owner || !seats[i].Active) continue;
                if (best < 0 || (target == PokerAbilityTarget.HighestOther
                    ? seats[i].Points > seats[best].Points : seats[i].Points < seats[best].Points)) best = i;
            }
            return best;
        }

        /// <summary>使用者が単独最下位であるか判定する。</summary>
        /// <param name="owner">使用者の席</param>
        /// <param name="seats">参加者</param>
        /// <returns>他の参加者全員より点数が低いか</returns>
        private static bool IsSoleLast(int owner, IReadOnlyList<PokerSeat> seats)
        {
            bool hasOther = false;
            for (int i = 0; i < seats.Count; i++)
            {
                if (i == owner || !seats[i].Active) continue;
                hasOther = true;
                if (seats[i].Points <= seats[owner].Points) return false;
            }
            return hasOther;
        }

        /// <summary>点数を変更して実際の増減を返す。0点未満にはしない。</summary>
        /// <param name="effect">効果設定</param>
        /// <param name="owner">使用者</param>
        /// <param name="target">対象者</param>
        /// <param name="soleLast">使用者が単独最下位か</param>
        /// <returns>実際の増減点</returns>
        private static int ApplyEffect(PokerAbilityEffect effect, PokerSeat owner, PokerSeat target, bool soleLast, int metric)
        {
            long delta = effect.Points;
            if (effect.Type == PokerAbilityEffectType.RefundPaid)
                delta = (long)owner.Paid * Math.Max(0, effect.RefundPercent) / 100;
            else if (effect.Type == PokerAbilityEffectType.SoleLastBonus)
                delta = soleLast ? effect.SoleLastPoints : effect.Points;
            else if (effect.Type == PokerAbilityEffectType.MetricPoints)
            {
                delta = 0;
                int best = int.MinValue;
                foreach (PokerAbilityThreshold threshold in effect.Thresholds)
                    if (metric >= threshold.Minimum && threshold.Minimum >= best) { best = threshold.Minimum; delta = threshold.Points; }
            }
            else if (effect.Type == PokerAbilityEffectType.RefundCapped) delta = Math.Min(owner.Paid, Math.Max(0, effect.MaximumPoints));
            else if (effect.Type == PokerAbilityEffectType.PaidBonus) delta = Math.Min(effect.MaximumPoints, owner.EntryFee + (long)effect.Points);
            if (owner.Won) delta += effect.WinBonus;
            int before = target.Points;
            target.Points = (int)Math.Max(0L, Math.Min(int.MaxValue, before + delta));
            return target.Points - before;
        }

        /// <summary>指定席の能力と残り回数・休止局数を表示用に取得する。</summary>
        /// <param name="seat">席番号</param>
        /// <param name="round">現在の局番号</param>
        /// <param name="settled">精算済みの場合、次局を基準にする</param>
        /// <returns>表示文字列</returns>
        public string Describe(int seat, int round, bool settled)
        {
            List<string> labels = new List<string>();
            foreach (State state in states)
            {
                if (state.Seat != seat) continue;
                int rest = Math.Max(0, state.NextRound - (round + (settled ? 1 : 0)));
                string label = state.Rule.DisplayName;
                if (state.Rule.MaxUses > 0) label += " 残" + Math.Max(0, state.Rule.MaxUses - state.Uses);
                if (rest > 0) label += " 休" + rest + "局";
                if (state.RecoverRound > 0) label += " 回復:" + state.RecoverRound + "局";
                if (state.Rule.CounterLimit > 0) label += " 蓄積:" + state.Counters + "/" + state.Rule.CounterLimit;
                labels.Add(label);
            }
            return string.Join(" / ", labels);
        }
    }
}
