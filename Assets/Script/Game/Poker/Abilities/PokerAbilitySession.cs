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
        /// <summary>説明表示用の能力設定コピーを取得する。非公開の試合状態は含めない。</summary>
        /// <param name="seat">使用者の席番号。</param>
        /// <param name="id">能力の識別子。</param>
        /// <returns>能力設定のコピー。該当する能力がなければnull。</returns>
        internal PokerAbilityRule DisplayRule(int seat, string id)
        {
            return states.Find(x => x.Seat == seat && x.Rule.AbilityId == id)?.Rule.Copy();
        }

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
                    int usesBefore = state.Uses;
                    state.Uses = Math.Max(0, state.Rule.MaxUses - 1);
                    state.RecoverRound = 0;
                    state.Recovered = 1;
                    // 実際に残量が回復した場合だけ通知。能力発動統計は増やさない。
                    if (state.Uses < usesBefore)
                        activations?.Publish(new AbilityActivation(round, state.Rule.AbilityId, state.Rule.DisplayName,
                            state.Seat, "使用回数が回復！", usage: UsageChange(state, usesBefore, state.Counters),
                            kind: AbilityNotificationKind.Recovery));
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
        internal bool CanAction(int seat, int round, bool condition, bool record = true)
        {
            State state = states.Find(x => x.Seat == seat && x.Rule.Action != PokerAbilityAction.None);
            if (state == null || !condition || state.Used || state.Counters < state.Rule.ActionCounterCost ||
                state.Losses < state.Rule.ActionLossStreak) return false;
            bool available = !IsBlocked(state, round);
            if (record)
            {
                state.Eligible = true;
                state.Blocked |= !available;
            }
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
            int usesBefore = state.Uses, countersBefore = state.Counters;
            Spend(state, round);
            int cost = Math.Min(state.Counters, Math.Max(0, state.Rule.ActionCounterCost));
            state.ResourceSpent += cost;
            state.Counters -= cost;
            activations?.Publish(new AbilityActivation(round, state.Rule.AbilityId, state.Rule.DisplayName,
                state.Seat, AppendBlackenedNotice(DescribeAction(state.Rule), state, round), usage: UsageChange(state, usesBefore, countersBefore)));
            if (target >= 0 && state.Rule.TargetCooldown != 0)
                state.TargetReady[target] = state.Rule.TargetCooldown < 0 ? int.MaxValue : round + state.Rule.TargetCooldown + 1;
        }

        /// <summary>公開可能な能力の効果を説明する。非公開のカード内容は含めない。</summary>
        internal static string DescribeAction(PokerAbilityRule rule)
        {
            switch (rule.Action)
            {
                case PokerAbilityAction.ExtraDraw: return "最大" + rule.ActionAmount + "枚を追加交換";
                case PokerAbilityAction.PeekDeck: return "山札の情報を確認";
                case PokerAbilityAction.ReorderDeck: return "山札の順序を操作";
                case PokerAbilityAction.AttractJoker: return "ジョーカー獲得能力";
                case PokerAbilityAction.ChooseDraw: return "交換候補からカードを選択";
                case PokerAbilityAction.ShuffleOthers: return "他者の手札を再配布";
                case PokerAbilityAction.ShuffleAll: return "全員の手札を再配布";
                case PokerAbilityAction.ReverseNumbers: return "数字の強さを反転";
                case PokerAbilityAction.ReverseRoles: return "役の強さを反転";
                case PokerAbilityAction.Recycle: return "捨て札からカードを回収";
                case PokerAbilityAction.PeekRole: return "相手の役情報を確認";
                case PokerAbilityAction.PeekOpponentCards: return "相手の手札情報を確認";
                case PokerAbilityAction.Trade: return "相手とカードを交換";
                case PokerAbilityAction.DeclareTwo: return "役の条件を宣言";
                case PokerAbilityAction.DeclareRisk:
                    foreach (var effect in rule.Effects)
                        return "賭けを宣言：勝利時 " + (effect.Points + effect.WinBonus).ToString("+0;-0;0") + "点 / 敗北時 " + effect.Points.ToString("+0;-0;0") + "点（条件成立時）";
                    return "賭けを宣言";
                default: return "能力を発動";
            }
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
                    string activationDetail = null;
                    int usesBefore = state.Uses, countersBefore = state.Counters;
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
                            activationDetail = detail;
                        }
                        if (rule.Condition == PokerAbilityCondition.LossStreak) state.Losses = 0;
                    }
                    if (rule.SpendCounterOnSettlement && (changed || rule.Effects.Length > 0))
                    { record.ResourceSpent += state.Counters; state.Counters = 0; }
                    // 消費確定後、当局の新規蓄積前の値をカットインに保存する。
                    if (activationDetail != null)
                        activations?.Publish(new AbilityActivation(round, rule.AbilityId, rule.DisplayName,
                            state.Seat, AppendBlackenedNotice(activationDetail, state, round), usage: UsageChange(state, usesBefore, countersBefore)));
                }
                // 蓄積は精算後。貯まった資源を同じ局に再消費しない。
                if (!owner.Won && rule.CounterLimit > 0 && (!owner.Folded || rule.CounterMinRole == 0) &&
                    (rule.CounterMinRole == 0 || (int)PokerHandEvaluator.Evaluate(owner.Cards).Rank >= rule.CounterMinRole))
                {
                    int before = state.Counters;
                    state.Counters = Math.Min(rule.CounterLimit, state.Counters + Math.Max(0, rule.CounterGain));
                    record.ResourceGained = state.Counters - before;
                    record.ResourceAtCapacity=state.Counters>=rule.CounterLimit&&record.ResourceGained>0;
                    // 上限に達して変化しなかった場合は演出しない。
                    if (record.ResourceGained > 0)
                        activations?.Publish(new AbilityActivation(round, rule.AbilityId, rule.DisplayName, state.Seat,
                            ResourceName(state) + "を獲得！ +" + record.ResourceGained,
                            usage: UsageChange(state, state.Uses, before), kind: AbilityNotificationKind.ResourceGain));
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

        /// <summary>この能力の休止状態が黒化表示に対応しているか。</summary>
        private static bool HasBlackenedVisual(State state)
        {
            if (state.Rule.CooldownVisual == PokerCooldownVisual.Blackened) return true;
            if (state.Rule.CooldownVisual == PokerCooldownVisual.Normal) return false;
            // 新フィールドのない既存アセットを再生成せずに利用する。
            return state.CharacterId == "lizhi" && state.Rule.AbilityId == "purify";
        }

        /// <summary>実発動後の次回使用可能局を参照する。0局休止の場合は黒化しない。</summary>
        private static int BlackenedUntil(State state, int round) =>
            HasBlackenedVisual(state) && state.Rule.CooldownRounds > 0 && round >= 1 && round < state.NextRound
                ? state.NextRound : 0;

        /// <summary>現在の席の黒化解除予定局。黒化していなければ0。UI参照で統計を変更しない。</summary>
        public int GetBlackenedUntilRound(int seat, int round)
        {
            int until = 0;
            foreach (State state in states)
                if (state.Seat == seat) until = Math.Max(until, BlackenedUntil(state, round));
            return until;
        }

        /// <summary>発動通知用の黒化状態を実際の解除予定局から作る。</summary>
        private static string BlackenedNotice(State state, int round)
        {
            int until = BlackenedUntil(state, round);
            return until > 0 ? "黒化中・第" + until + "局に回復" : "";
        }

        /// <summary>既存効果に黒化の説明を追記する。通常の休止では変更しない。</summary>
        private static string AppendBlackenedNotice(string detail, State state, int round)
        {
            string notice = BlackenedNotice(state, round);
            return string.IsNullOrEmpty(notice) ? detail : string.IsNullOrEmpty(detail) ? notice : detail + " / " + notice;
        }

        /// <summary>実際の使用残量を取得する。無制限の場合はnull。</summary>
        private static int? Remaining(State state, int uses) =>
            state.Rule.MaxUses > 0 ? (int?)Math.Max(0, state.Rule.MaxUses - uses) : null;

        /// <summary>蓄積の表示名。数値はルールと試合状態から取得する。</summary>
        private static string ResourceName(State state)
        {
            switch (state.CharacterId)
            {
                case "tubaoshu": return "宝珠";
                case "liuxing": return "星";
                case "mu": return "お供え";
                default: return "蓄積";
            }
        }

        /// <summary>発動前後の数値を独立した通知データに保存する。</summary>
        private static AbilityUsageChange UsageChange(State state, int usesBefore, int countersBefore) =>
            new AbilityUsageChange(Remaining(state, usesBefore), Remaining(state, state.Uses),
                state.Rule.CounterLimit > 0 ? (int?)countersBefore : null,
                state.Rule.CounterLimit > 0 ? (int?)state.Counters : null, ResourceName(state));

        /// <summary>公開済みの連勝・連敗・蓄積・周期だけを表示する。手札や山札の情報は取得しない。</summary>
        private static string Progress(State state, int round, IReadOnlyList<PokerSeat> seats)
        {
            PokerAbilityRule rule = state.Rule;
            var labels = new List<string>();
            if (rule.CounterLimit > 0)
                labels.Add(ResourceName(state) + " " + state.Counters + "/" + rule.CounterLimit);
            if (rule.ActionCounterCost > 0)
                labels.Add("任意発動に" + rule.ActionCounterCost + "必要");
            if (rule.Condition == PokerAbilityCondition.LossStreak)
                labels.Add("連敗 " + state.Losses + "/" + rule.ConditionValue);
            else if (rule.Metric == PokerAbilityMetric.LossStreak || rule.SecondaryMetric == PokerAbilityMetric.LossStreak || rule.ActionLossStreak > 0)
            {
                int target = rule.Metric == PokerAbilityMetric.LossStreak ? rule.Minimum :
                    rule.SecondaryMetric == PokerAbilityMetric.LossStreak ? rule.SecondaryMinimum : rule.ActionLossStreak;
                labels.Add("連敗 " + state.Losses + "/" + target);
            }
            if (rule.Condition == PokerAbilityCondition.LossStreak && rule.ActionLossStreak > 0)
                labels.Add("任意発動: " + rule.ActionLossStreak + "連敗");
            if (rule.Metric == PokerAbilityMetric.WinStreak || rule.SecondaryMetric == PokerAbilityMetric.WinStreak)
                labels.Add("連勝 " + state.Wins + "/" + (rule.Metric == PokerAbilityMetric.WinStreak ? rule.Minimum : rule.SecondaryMinimum));
            if (rule.Metric == PokerAbilityMetric.Counters && rule.Condition == PokerAbilityCondition.Metric)
                labels.Add("条件 " + rule.Minimum + "以上");
            if (rule.Condition == PokerAbilityCondition.EveryNthRound)
                labels.Add(rule.ConditionValue + "局ごと");
            if (rule.Metric == PokerAbilityMetric.RoundParity && rule.Condition == PokerAbilityCondition.Metric)
                labels.Add(round % 2 >= rule.Minimum && (rule.Maximum < 0 || round % 2 <= rule.Maximum) ? "今局の周期対象" : "今局は周期対象外");
            if (seats != null && state.Seat < seats.Count && rule.Metric == PokerAbilityMetric.OpeningLast)
            {
                bool active = seats[state.Seat].Active, higher = false, lower = false;
                int points = seats[state.Seat].RoundStartPoints;
                foreach (PokerSeat seat in seats)
                {
                    if (!seat.Active) continue;
                    higher |= seat.RoundStartPoints > points;
                    lower |= seat.RoundStartPoints < points;
                }
                if (active) labels.Add(higher && !lower ? "開始時単独最下位" : "開始時最下位条件未達");
            }
            return string.Join(" / ", labels);
        }

        /// <summary>指定席の能力の実値を読み取る。統計・発動条件・アセットを変更しない。</summary>
        public IReadOnlyList<AbilityStatusSnapshot> GetStatuses(int seat, int round, bool settled, IReadOnlyList<PokerSeat> seats = null)
        {
            var result = new List<AbilityStatusSnapshot>();
            foreach (State state in states)
            {
                if (state.Seat != seat) continue;
                bool used = state.Used;
                if (settled && lastRound == round)
                    foreach (PokerAbilityRoundRecord record in Records)
                        if (record.SeatIndex == seat && record.AbilityId == state.Rule.AbilityId && record.Activated)
                        { used = true; break; }
                int rest = Math.Max(0, state.NextRound - round - (settled || used ? 1 : 0));
                var rule = state.Rule;
                string note = used ? "今局使用済み" : state.Recovered > 0 ? "今局回復" : "";
                note = AppendBlackenedNotice(note, state, round);
                result.Add(new AbilityStatusSnapshot(rule.AbilityId, rule.DisplayName, seat, -1,
                    rule.MaxUses, state.Uses, rest, state.RecoverRound,
                    rule.Action == PokerAbilityAction.None ? "自動" : "任意",
                    Progress(state, round, seats), note));
            }
            return result.AsReadOnly();
        }

        /// <summary>旧ログとの互換用。スナップショットから表示文字列を作る。</summary>
        public string Describe(int seat, int round, bool settled)
        {
            var labels = new List<string>();
            foreach (AbilityStatusSnapshot status in GetStatuses(seat, round, settled))
                labels.Add(status.Name + " " + status.Describe(false));
            return string.Join(" / ", labels);
        }
    }
}
