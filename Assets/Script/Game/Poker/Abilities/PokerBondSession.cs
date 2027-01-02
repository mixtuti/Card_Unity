using System;
using System.Collections.Generic;
using Framework.Abilities;
using Game.Cards;

namespace Game.Poker.Abilities
{
    /// <summary>連携ペア・独立した使用残量・ポーカーの決着時の効果を管理する。</summary>
    public sealed class PokerBondSession
    {
        /// <summary>ペア単位の試合内状態。</summary>
        private sealed class State
        {
            /// <summary>試合に固定したルール。</summary>
            public PokerBondRule Rule;
            /// <summary>参加者の席と登録順。</summary>
            public int First, Second, Order;
            /// <summary>使用数と再使用可能局。</summary>
            public int Uses, NextRound = 1;
            /// <summary>初期補正の適用有無と公開説明。</summary>
            public bool StartApplied;
            public string StartDetail;
        }

        /// <summary>発動順に並んだペア一覧。</summary>
        private readonly List<State> states = new List<State>();
        /// <summary>固有能力と連携能力で共通の発動通知。</summary>
        private readonly AbilityActivationQueue activations;
        /// <summary>各席の連続敗北数。</summary>
        private readonly int[] losses = new int[PokerMatch.SeatCount];
        /// <summary>重複精算防止用の最終局番号。</summary>
        private int lastRound;
        /// <summary>直近の局の連携統計。</summary>
        public IReadOnlyList<PokerBondRoundRecord> Records { get; private set; } = Array.Empty<PokerBondRoundRecord>();

        /// <summary>席順のキャラクター設定と利用する連携一覧を受け取り、初期補正を適用する。</summary>
        public PokerBondSession(PokerAbilitySetData[] sets, PokerBondRule[] rules,
            PokerAbilitySession abilities, AbilityActivationQueue activations)
        {
            this.activations = activations;
            if (sets == null || rules == null) return;
            var ids = new string[Math.Min(sets.Length, PokerMatch.SeatCount)];
            for (int i = 0; i < ids.Length; i++) ids[i] = sets[i]?.CharacterId;
            var registered = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < rules.Length; i++)
            {
                PokerBondRule rule = rules[i];
                if (rule == null || string.IsNullOrWhiteSpace(rule.BondId) || !registered.Add(rule.BondId)) continue;
                if (!BondPairResolver.TryResolve(ids, rule.FirstCharacterId, rule.SecondCharacterId, out int first, out int second)) continue;
                states.Add(new State { Rule = rule.Copy(), First = first, Second = second, Order = i });
            }
            states.Sort((a, b) =>
            {
                int compare = a.Rule.Priority.CompareTo(b.Rule.Priority);
                return compare != 0 ? compare : a.Order.CompareTo(b.Order);
            });
            // 試合開始時の補正はアセットではなく固有能力の試合用コピーにだけ適用する。
            foreach (State state in states)
            {
                PokerBondRule rule = state.Rule;
                if (rule.Condition != PokerBondCondition.StartModifier || abilities == null) continue;
                int extra = abilities.AddUses(state.First, rule.FirstAbilityId, rule.ExtraUses);
                int reduced = abilities.ReduceCooldown(state.Second, rule.SecondAbilityId, rule.CooldownReduction);
                var details = new List<string>();
                if (extra > 0) details.Add("使用回数+" + extra);
                if (reduced > 0) details.Add("休止期間-" + reduced + "局");
                if (details.Count == 0) continue;
                state.StartApplied = true;
                state.StartDetail = string.Join(" / ", details);
                Spend(state, 1);
                Publish(state, 1, state.StartDetail);
            }
        }

        /// <summary>現在の連携の設定だけを説明用に取得する。</summary>
        internal PokerBondRule DisplayRule(string id) => states.Find(x=>"bond:"+x.Rule.BondId==id)?.Rule.Copy();

        /// <summary>連携の実際の発動を通知する。</summary>
        private void Publish(State state, int round, string detail)
        {
            activations?.Publish(new AbilityActivation(round, "bond:" + state.Rule.BondId,
                state.Rule.DisplayName, state.First, detail, state.Second,
                state.Rule.Condition == PokerBondCondition.StartModifier || state.Rule.MaxUses == 0 ? null :
                    new AbilityUsageChange(Math.Max(0, state.Rule.MaxUses - state.Uses + 1),
                        Math.Max(0, state.Rule.MaxUses - state.Uses))));
        }

        /// <summary>ペア共通の使用回数を消費する。</summary>
        private static void Spend(State state, int round)
        {
            state.Uses++;
            state.NextRound = round + state.Rule.CooldownRounds + 1;
        }

        /// <summary>固有能力の精算後、確定した勝敗を使って連携を1回だけ精算する。</summary>
        public void ApplySettlement(int round, IReadOnlyList<PokerSeat> seats)
        {
            if (round <= lastRound) return;
            lastRound = round;
            for (int i = 0; i < seats.Count && i < losses.Length; i++)
                if (seats[i].Active) losses[i] = seats[i].Won ? 0 : losses[i] + 1;
            var records = new List<PokerBondRoundRecord>();
            foreach (State state in states)
            {
                PokerSeat a = seats[state.First], b = seats[state.Second];
                PokerBondRule rule = state.Rule;
                if (!a.Active || !b.Active) continue;
                // 初期補正は1局目のみ記録し、使用回数・通知を重複消費しない。
                if (rule.Condition == PokerBondCondition.StartModifier && round != 1) continue;
                var record = new PokerBondRoundRecord
                {
                    BondId = rule.BondId, DisplayName = rule.DisplayName, FirstSeat = state.First,
                    SecondSeat = state.Second, Round = round, EitherWon = a.Won || b.Won
                };
                records.Add(record);
                if (rule.Condition == PokerBondCondition.StartModifier)
                {
                    record.Eligible = true;
                    record.Activated = state.StartApplied;
                    record.Detail = state.StartDetail;
                    continue;
                }
                record.Eligible = (!rule.RequireUnfolded || !a.Folded && !b.Folded) && IsEligible(state, a, b, seats);
                if (!record.Eligible) continue;
                record.Blocked = (rule.MaxUses > 0 && state.Uses >= rule.MaxUses) || round < state.NextRound;
                if (record.Blocked) continue;
                record.FirstDelta = AddPoints(a, rule.Points);
                record.SecondDelta = AddPoints(b, rule.Points);
                if (record.FirstDelta == 0 && record.SecondDelta == 0) continue;
                record.Activated = true;
                record.Detail = record.FirstDelta == record.SecondDelta ? "双方 +" + record.FirstDelta + "点" :
                    "第一参加者 +" + record.FirstDelta + "点 / 第二参加者 +" + record.SecondDelta + "点";
                Spend(state, round);
                Publish(state, round, record.Detail);
            }
            Records = records.AsReadOnly();
        }

        /// <summary>オーバーフローを避け、加算した実際の点数を返す。</summary>
        private static int AddPoints(PokerSeat seat, int amount)
        {
            int before = seat.Points;
            seat.Points = (int)Math.Min(int.MaxValue, (long)before + Math.Max(0, amount));
            return seat.Points - before;
        }

        /// <summary>数値設定に基づきペアの条件を判定する。ジョーカーは実物マーク数から除く。</summary>
        private bool IsEligible(State state, PokerSeat a, PokerSeat b, IReadOnlyList<PokerSeat> seats)
        {
            PokerBondRule rule = state.Rule;
            PokerHandRank ar = PokerHandEvaluator.Evaluate(a.Cards).Rank, br = PokerHandEvaluator.Evaluate(b.Cards).Rank;
            bool anyWin = a.Won || b.Won, noWins = !anyWin, oneWin = a.Won != b.Won;
            bool bothRank = ar >= rule.RankMinimum && br >= rule.RankMinimum;
            bool eitherRank = ar >= rule.RankMinimum || br >= rule.RankMinimum;
            bool bothDraw = a.ExchangeCount >= rule.DrawMinimum && b.ExchangeCount >= rule.DrawMinimum;
            bool improves = ar > a.InitialRank || br > b.InitialRank;
            bool low = Math.Min(a.Points, b.Points) <= rule.PointsMaximum;
            bool winsRank = a.Won && ar >= rule.RankMinimum || b.Won && br >= rule.RankMinimum;
            switch (rule.Condition)
            {
                case PokerBondCondition.EitherWins: return anyWin;
                case PokerBondCondition.BothDrawEitherImproves: return bothDraw && improves;
                case PokerBondCondition.BothLoseStreakOrLow:
                    return noWins && (low || Math.Max(losses[state.First], losses[state.Second]) >= rule.LossStreakMinimum);
                case PokerBondCondition.FirstEligibleSecondRank:
                    return PokerAbilityMetrics.IsSpecialHand(a.Cards, rule.SpecialRank) && br >= rule.RankMinimum;
                case PokerBondCondition.LosingSameRoleAsWinner: return SameAsWinner(a, ar, b, br, seats);
                case PokerBondCondition.BothRed: return Red(a) >= rule.CardMinimum && Red(b) >= rule.CardMinimum;
                case PokerBondCondition.BothLose: return noWins;
                case PokerBondCondition.FirstRankSecondEligible:
                    return ar >= rule.RankMinimum && PokerAbilityMetrics.IsSpecialHand(b.Cards, rule.SpecialRank);
                case PokerBondCondition.EitherWinsWithRank: return winsRank;
                case PokerBondCondition.BothLoseLow: return noWins && low;
                case PokerBondCondition.BothDrawEitherWins: return bothDraw && anyWin;
                case PokerBondCondition.BothMixedEitherRank:
                    return Red(a) >= rule.CardMinimum && Black(a) >= rule.CardMinimum &&
                        Red(b) >= rule.CardMinimum && Black(b) >= rule.CardMinimum && eitherRank;
                case PokerBondCondition.BothSameColor:
                    return Math.Max(Red(a), Black(a)) >= rule.CardMinimum && Math.Max(Red(b), Black(b)) >= rule.CardMinimum;
                case PokerBondCondition.BothRankEitherImproves: return bothRank && improves;
                case PokerBondCondition.BothLoseSameRole: return noWins && SameAsWinner(a, ar, b, br, seats);
                case PokerBondCondition.EitherSuitsOtherRank:
                    return DistinctSuits(a) >= rule.CardMinimum && br >= rule.RankMinimum ||
                        DistinctSuits(b) >= rule.CardMinimum && ar >= rule.RankMinimum;
                case PokerBondCondition.BothDrawEitherRank: return bothDraw && eitherRank;
                case PokerBondCondition.BothLoseExactRank: return noWins && ar == rule.RankMinimum && br == rule.RankMinimum;
                case PokerBondCondition.WinnerOtherLosesRank:
                    return a.Won && !b.Won && br >= rule.RankMinimum || b.Won && !a.Won && ar >= rule.RankMinimum;
                case PokerBondCondition.BothSuitEitherLoses:
                    return !(a.Won && b.Won) && SuitCount(a, rule.Suit) >= rule.CardMinimum && SuitCount(b, rule.Suit) >= rule.CardMinimum;
                case PokerBondCondition.BothSuitEitherMore:
                    int ac = SuitCount(a, rule.Suit), bc = SuitCount(b, rule.Suit);
                    return Math.Min(ac, bc) >= rule.CardMinimum && Math.Max(ac, bc) >= rule.SecondCardMinimum;
                case PokerBondCondition.BothLoseEitherRank: return noWins && eitherRank;
                case PokerBondCondition.ExactlyOneWins: return oneWin;
                case PokerBondCondition.ExactlyOneWinsWithRank: return oneWin && winsRank;
                case PokerBondCondition.BothRankEitherLoses: return bothRank && !(a.Won && b.Won);
                case PokerBondCondition.BothSuit:
                    return SuitCount(a, rule.Suit) >= rule.CardMinimum && SuitCount(b, rule.Suit) >= rule.CardMinimum;
                default: return false;
            }
        }

        /// <summary>敗者が勝者と同じ種類の役を持つか。</summary>
        private static bool SameAsWinner(PokerSeat a, PokerHandRank ar, PokerSeat b, PokerHandRank br, IReadOnlyList<PokerSeat> seats)
        {
            foreach (PokerSeat winner in seats)
                if (winner.Won && (!a.Won && ar == winner.FinalRank || !b.Won && br == winner.FinalRank)) return true;
            return false;
        }

        /// <summary>ジョーカー以外の指定マークの枚数。</summary>
        private static int SuitCount(PokerSeat seat, CardSuit suit)
            => Array.FindAll(seat.Cards, c => c.IsValid && !c.IsJoker && c.Suit == suit).Length;
        /// <summary>赤札の枚数。</summary>
        private static int Red(PokerSeat seat) => Array.FindAll(seat.Cards, c => c.IsRed).Length;
        /// <summary>黒札の枚数。</summary>
        private static int Black(PokerSeat seat) => Array.FindAll(seat.Cards, c => c.IsValid && !c.IsJoker && !c.IsRed).Length;
        /// <summary>実物札の異なるマーク数。</summary>
        private static int DistinctSuits(PokerSeat seat)
        {
            var suits = new HashSet<CardSuit>();
            foreach (CardData c in seat.Cards) if (c.IsValid && !c.IsJoker) suits.Add(c.Suit);
            return suits.Count;
        }

        /// <summary>連携の共有残量を取得する。1ペアにつき1件、脱落後も状態を保持する。</summary>
        public IReadOnlyList<AbilityStatusSnapshot> GetStatuses(IReadOnlyList<PokerSeat> seats, int round, bool settled)
        {
            var result = new List<AbilityStatusSnapshot>();
            foreach (State state in states)
            {
                PokerBondRule rule = state.Rule;
                bool start = rule.Condition == PokerBondCondition.StartModifier;
                bool inactive = !seats[state.First].Active || !seats[state.Second].Active;
                bool used = !start && state.Uses > 0 && state.NextRound == round + rule.CooldownRounds + 1;
                int rest = start ? 0 : Math.Max(0, state.NextRound - round - (settled || used ? 1 : 0));
                string note = start ? (state.StartApplied ? "適用済み" : "補正なし") :
                    used ? "今局使用済み" : "";
                if (inactive) note += (note.Length > 0 ? " / " : "") + "参加者脱落";
                result.Add(new AbilityStatusSnapshot("bond:" + rule.BondId, rule.DisplayName, state.First, state.Second,
                    start ? (int?)null : rule.MaxUses, state.Uses, rest, 0, start ? "開始時補正" : "連携",
                    start ? state.StartDetail : "", note));
            }
            return result.AsReadOnly();
        }

        /// <summary>旧ログ用に、参加中のペアの状態を表示する。</summary>
        public string[] Describe(IReadOnlyList<PokerSeat> seats, int round, bool settled, IReadOnlyList<string> names = null)
        {
            var lines = new List<string>();
            foreach (AbilityStatusSnapshot status in GetStatuses(seats, round, settled))
            {
                if (!seats[status.Seat].Active || !seats[status.PartnerSeat].Active) continue;
                string first = names != null && names.Count > status.Seat ? names[status.Seat] : (status.Seat + 1).ToString();
                string second = names != null && names.Count > status.PartnerSeat ? names[status.PartnerSeat] : (status.PartnerSeat + 1).ToString();
                lines.Add(status.Name + "（" + first + " × " + second + "） " + status.Describe());
            }
            return lines.ToArray();
        }
    }
}
