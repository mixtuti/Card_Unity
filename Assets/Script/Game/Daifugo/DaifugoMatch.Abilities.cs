using System;
using System.Linq;
using Framework.Abilities;
using Game.Cards;

namespace Game.Daifugo
{
    public sealed partial class DaifugoMatch
    {
        /// <summary>局内の計測値と試合内の使用回数を分離。</summary>
        private sealed class AbilityState
        {
            public DaifugoAbilityRule Rule;
            public int Used, Activations, Eligible, Blocked, Passes, Suits, LastRank;
            public bool PreviousSingle;
        }

        private readonly AbilityState[] abilityStates = new AbilityState[SeatCount];
        public AbilityActivationQueue Activations { get; } = new AbilityActivationQueue();
        public DaifugoAbilityRule AbilityRule(int seat) => abilityStates[seat]?.Rule?.Copy();
        public int AbilityActivationCount(int seat) => abilityStates[seat]?.Activations ?? 0;
        public int AbilityEligibleCount(int seat) => abilityStates[seat]?.Eligible ?? 0;
        public int AbilityBlockedCount(int seat) => abilityStates[seat]?.Blocked ?? 0;
        public int? AbilityRemaining(int seat)
        {
            var state = abilityStates[seat];
            return state == null || state.Rule.MaxUses <= 0 ? (int?)null :
                Math.Max(0, state.Rule.MaxUses - state.Used);
        }

        private void InitializeAbilities(DaifugoAbilityRule[] definitions)
        {
            if (!rules.Abilities || definitions == null) return;
            for (int i = 0; i < SeatCount && i < definitions.Length; i++)
                if (definitions[i] != null && definitions[i].Effect != DaifugoAbilityEffect.None)
                    abilityStates[i] = new AbilityState { Rule = definitions[i].Copy() };
        }

        private void BeginAbilityRound()
        {
            foreach (var state in abilityStates)
            {
                if (state == null) continue;
                if (!state.Rule.MatchLimited) state.Used = 0;
                state.Activations = state.Eligible = state.Blocked = state.Passes = state.Suits = state.LastRank = 0;
                state.PreviousSingle = false;
            }
        }

        private bool Available(int seat) => abilityStates[seat] != null &&
            (!AbilityRemaining(seat).HasValue || AbilityRemaining(seat).Value > 0);

        private bool HasEffect(int seat, DaifugoAbilityEffect effect) => abilityStates[seat]?.Rule.Effect == effect;

        /// <summary>確定した能力だけ統計と共通カットイン通知へ反映。</summary>
        private bool UseAbility(int seat, string detail)
        {
            var state = abilityStates[seat];
            if (state == null) return false;
            state.Eligible++;
            if (!Available(seat)) { state.Blocked++; return false; }
            int? before = AbilityRemaining(seat);
            state.Used++; state.Activations++;
            Activations.Publish(new AbilityActivation(Round, "df:" + state.Rule.Effect, state.Rule.DisplayName, seat, detail,
                usage: new AbilityUsageChange(before, AbilityRemaining(seat))));
            return true;
        }

        private bool ProtectFall(int seat) => HasEffect(seat, DaifugoAbilityEffect.FallGuard) &&
            UseAbility(seat, "都落ちを免れました！");

        // 表示の確認だけでは能力の消費・統計更新を行わない。
        private int ProtectedTributeCount(int seat, int count)
        {
            if (!HasEffect(seat, DaifugoAbilityEffect.TributeGuard) || !Available(seat)) return 0;
            return Math.Max(0, Math.Min(abilityStates[seat].Rule.Amount, seats[seat].CardCount - count));
        }

        private static int SuitCount(int mask)
        {
            int count = 0;
            for (int i = 1; i <= 4; i++) if ((mask & (1 << i)) != 0) count++;
            return count;
        }

        private void ApplyPlayAbility(int seat, DaifugoGroup group, CardData[] cards)
        {
            var state = abilityStates[seat];
            if (state == null) return;
            state.Suits |= group.SuitMask;
            var rule = state.Rule;
            bool clear = false, discard = false;
            int red = (1 << (int)CardSuit.Hearts) | (1 << (int)CardSuit.Diamonds);
            int black = (1 << (int)CardSuit.Spades) | (1 << (int)CardSuit.Clubs);
            if (seats[seat].CardCount > 0)
            {
                switch (rule.Effect)
                {
                    case DaifugoAbilityEffect.AllSuitsClear:
                        clear = !group.IsRun && SuitCount(state.Suits) >= Math.Max(1, rule.Threshold); break;
                    case DaifugoAbilityEffect.PassCountClear:
                        clear = !group.IsRun && state.Passes >= Math.Max(1, rule.Threshold); break;
                    case DaifugoAbilityEffect.MixedClear:
                        clear = !group.IsRun && (group.SuitMask & red) != 0 && (group.SuitMask & black) != 0; break;
                    case DaifugoAbilityEffect.RedClear:
                        clear = !group.IsRun && (group.SuitMask & red) == red; break;
                    case DaifugoAbilityEffect.RunClear:
                        clear = !group.UsesJoker && group.Count >= Math.Max(3, rule.Threshold) &&
                            (rules.Run ? group.IsRun : !group.IsRun && group.Count == Math.Max(3, rule.Threshold)); break;
                    case DaifugoAbilityEffect.RoyalClear:
                        clear = !group.UsesJoker && (rules.Run ? group.IsRun && group.Count == 3 &&
                            cards.Any(c => c.Rank == CardRank.Jack) && cards.Any(c => c.Rank == CardRank.Queen) &&
                            cards.Any(c => c.Rank == CardRank.King) : group.Count == 2 && group.Rank == CardRank.King); break;
                    case DaifugoAbilityEffect.SameFollowDiscard:
                        discard = !group.UsesJoker && group.Count == 1 && state.PreviousSingle &&
                            state.LastRank == (int)group.Rank && seats[seat].CardCount >= 2; break;
                }
            }
            if (clear && !clearAfterExtra && UseAbility(seat, "場を流す！"))
            {
                clearAfterExtra = true;
                if (rule.Effect == DaifugoAbilityEffect.AllSuitsClear) state.Suits = 0;
                if (rule.Effect == DaifugoAbilityEffect.PassCountClear) state.Passes = 0;
            }
            if (discard)
            {
                var weak = seats[seat].Cards.Where(c => !c.IsJoker).OrderBy(c => DaifugoCardEvaluator.Strength(c.Rank, Reversed))
                    .Take(Math.Max(0, Math.Min(rule.Amount, seats[seat].CardCount - 1))).ToArray();
                if (weak.Length > 0 && UseAbility(seat, weak.Length + "枚を追加捨て！"))
                    foreach (var card in weak) { seats[seat].Cards.Remove(card); spent.Add(card); }
            }
            state.PreviousSingle = group.Count == 1 && !group.UsesJoker;
            state.LastRank = (int)group.Rank;
        }

        private bool ApplyPassAbility(int seat)
        {
            var state = abilityStates[seat];
            if (state == null) return false;
            state.Passes++;
            bool fallGuard = state.Rule.Effect == DaifugoAbilityEffect.FallGuard;
            if (!fallGuard && state.Rule.Effect != DaifugoAbilityEffect.PassLead) return false;
            bool minimum = state.Rule.RequireMinimumHand;
            int hand = seats[seat].CardCount;
            if ((minimum ? hand < state.Rule.Threshold : hand > state.Rule.Threshold) ||
                DaifugoCpu.LegalMoves(this, seat).Count > 0) return false;
            if (!UseAbility(seat, "場を流して自分から再開！")) return false;
            ClearField(seat);
            return true;
        }

        private void ApplyFinishAbility(int seat)
        {
            if (!HasEffect(seat, DaifugoAbilityEffect.FinishBonus)) return;
            var state = abilityStates[seat];
            if (seats[seat].Rank > state.Rule.Threshold || SuitCount(state.Suits) < 3) return;
            int points = Math.Max(0, SuitCount(state.Suits) == 4 ? state.Rule.SecondaryAmount : state.Rule.Amount);
            if (points > 0 && UseAbility(seat, "順位点に加えて +" + points + "点！"))
                seats[seat].BonusPoints += points;
        }
    }
}
