using System;
using System.Linq;
using Framework.Abilities;
using Game.Cards;
using Framework.Match;

namespace Game.Daifugo
{
    public sealed partial class DaifugoMatch
    {
        /// <summary>局内の計測値と試合内の使用回数を分離。</summary>
        private sealed class AbilityState
        {
            public DaifugoAbilityRule Rule;
            public int BonusUses, BonusSecondaryUses;
            public int Used, Activations, Eligible, Blocked, Passes, Suits, LastRank;
            public bool PreviousSingle, ActiveUsed, SecondaryTurn, Flip, SkipUsed, ReverseUsed;
            public int Resource, Gained, SpentResource, Recovered, RechargeAt, SecondaryUsed, Turns, DarkUntil;
            public int ReservedId = -1, ReservedTurn;
            public readonly System.Collections.Generic.HashSet<int> Peeked = new System.Collections.Generic.HashSet<int>();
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
                Math.Max(0, state.Rule.MaxUses - state.Used) + state.BonusUses;
        }

        private void InitializeAbilities(DaifugoAbilityRule[] definitions, MatchUseScaling scaling)
        {
            if (!rules.Abilities || definitions == null) return;
            for (int i = 0; i < SeatCount && i < definitions.Length; i++)
                if (definitions[i] != null && definitions[i].Effect != DaifugoAbilityEffect.None)
                    {
                    var rule = definitions[i].Copy();
                    // 毎局回復・休息による再使用がある能力は長期戦補正の対象外。
                    if (scaling != null && rule.MatchLimited && rule.RechargeRounds <= 0)
                        rule.MaxUses = scaling.Resolve(rule.MaxUses, MaxRounds);
                    abilityStates[i] = new AbilityState { Rule = rule };
                }
        }

        private void BeginAbilityRound()
        {
            for (int seat = 0; seat < SeatCount; seat++)
            {
                var state = abilityStates[seat];
                if (state == null) continue;
                var rule = state.Rule;
                state.Activations = state.Eligible = state.Blocked = state.Passes = state.Suits = state.LastRank = 0;
                state.Resource = state.Gained = state.SpentResource = state.Recovered = state.SecondaryUsed = state.Turns = state.DarkUntil = 0;
                state.PreviousSingle = state.Flip = state.ActiveUsed = state.SecondaryTurn = state.SkipUsed = state.ReverseUsed = false;
                state.ReservedId = -1; state.Peeked.Clear();
                state.BonusUses = state.BonusSecondaryUses = 0;
                if (rule.RechargeRounds > 0)
                {
                    if (state.RechargeAt > 0 && Round >= state.RechargeAt)
                    {
                        int? before = AbilityRemaining(seat);
                        state.Used = Math.Max(0, rule.MaxUses - 1); state.RechargeAt = 0; state.Recovered++;
                        Notify(seat, "能力を1回回復", before, kind: AbilityNotificationKind.Recovery);
                    }
                }
                else if (!rule.MatchLimited) state.Used = 0;
            }
        }

        public int AbilityResource(int seat) => abilityStates[seat]?.Resource ?? 0;
        public int AbilityGained(int seat) => abilityStates[seat]?.Gained ?? 0;
        public int AbilityResourceSpent(int seat) => abilityStates[seat]?.SpentResource ?? 0;
        public int AbilityRecovered(int seat) => abilityStates[seat]?.Recovered ?? 0;
        public string AbilityResourceLabel(int seat) => HasEffect(seat, DaifugoAbilityEffect.Star) ? "星" : "宝珠";
        public int AbilityRest(int seat) => Math.Max(0, (abilityStates[seat]?.RechargeAt ?? 0) - Round);
        public bool IsDarkened(int seat) => abilityStates[seat] != null && abilityStates[seat].DarkUntil > 0 &&
            abilityStates[seat].Turns <= abilityStates[seat].DarkUntil;

        private void Notify(int seat, string detail, int? before, int? resourceBefore = null,
            AbilityNotificationKind kind = AbilityNotificationKind.Activation)
        {
            var state = abilityStates[seat];
            Activations.Publish(new AbilityActivation(Round, "df:" + state.Rule.Effect, state.Rule.DisplayName, seat, detail,
                usage: new AbilityUsageChange(before, AbilityRemaining(seat), resourceBefore,
                    resourceBefore.HasValue ? (int?)state.Resource : null, AbilityResourceLabel(seat)), kind: kind));
        }

        private void GainResource(int seat, int count)
        {
            var state = abilityStates[seat];
            int before = state.Resource;
            state.Resource = Math.Min(Math.Max(0, state.Rule.ResourceLimit), before + Math.Max(0, count));
            if (state.Resource == before) return;
            state.Gained += state.Resource - before;
            if(seat==0&&state.Rule.ResourceLimit>0&&state.Resource>=state.Rule.ResourceLimit)HumanResourceFull=true;
            Notify(seat, AbilityResourceLabel(seat) + "獲得", AbilityRemaining(seat), before, AbilityNotificationKind.ResourceGain);
        }

        private bool UseResource(int seat, int cost, string detail, bool useMain)
        {
            var state = abilityStates[seat];
            if (cost <= 0 || state.Resource < cost || (useMain && !Available(seat))) return false;
            int? before = AbilityRemaining(seat); int resource = state.Resource;
            state.Resource -= cost; state.SpentResource += cost;
            if (useMain) ConsumeUse(seat);
            state.Eligible++; state.Activations++;
            Notify(seat, detail, before, resource);
            return true;
        }

        private void ConsumeUse(int seat)
        {
            var state = abilityStates[seat];
            if (state.BonusUses > 0) state.BonusUses--;
            else state.Used++;
            if (state.Rule.RechargeRounds > 0 && AbilityRemaining(seat) == 0)
                state.RechargeAt = Round + state.Rule.RechargeRounds + 1;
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
            ConsumeUse(seat); state.Activations++;
            Notify(seat, detail, before);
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
            if (HasEffect(seat, DaifugoAbilityEffect.PassLead) && cards.Any(c => c.Suit == CardSuit.Diamonds))
                GainResource(seat, Math.Max(1, state.Rule.Amount));
            if (HasEffect(seat, DaifugoAbilityEffect.Star) && !group.IsRun &&
                seats[seat].CardCount > 1)
            {
                var same = seats[seat].Cards.FirstOrDefault(c => !c.IsJoker && c.Rank == group.Rank);
                if (same.IsValid && UseResource(seat, Math.Max(1, state.Rule.ResourceCost), "同数字を追加捨て", true))
                { seats[seat].Cards.Remove(same); spent.Add(same); }
            }
            if (HasEffect(seat, DaifugoAbilityEffect.MixedDemand) && !group.UsesJoker && !group.IsRun &&
                IsMixed(group) && seats[seat].CardCount > 0 && !clearAfterExtra && NextActive(seat, true) >= 0 && UseAbility(seat, "次の相手は赤黒混合の組のみ"))
                mixedAfter = true;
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
            bool stuck = DaifugoCpu.LegalMoves(this, seat).Count == 0;
            if (stuck && HasEffect(seat, DaifugoAbilityEffect.Star)) GainResource(seat, Math.Max(1, state.Rule.Amount));
            if (stuck && HasEffect(seat, DaifugoAbilityEffect.Reserve))
            {
                var reserved = seats[seat].Cards.Where(c => !c.IsJoker).OrderBy(c => DaifugoCardEvaluator.Strength(c.Rank, Reversed)).FirstOrDefault();
                if (reserved.IsValid && UseAbility(seat, "予約札：" + CardLabel(reserved)))
                { state.ReservedId = reserved.Id; state.ReservedTurn = state.Turns + 1; }
            }
            bool fallGuard = state.Rule.Effect == DaifugoAbilityEffect.FallGuard;
            if (!fallGuard && state.Rule.Effect != DaifugoAbilityEffect.PassLead) return false;
            bool minimum = state.Rule.RequireMinimumHand;
            int hand = seats[seat].CardCount;
            if ((minimum ? hand < state.Rule.Threshold : hand > state.Rule.Threshold) ||
                !stuck) return false;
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
