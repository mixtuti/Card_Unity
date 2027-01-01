using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Abilities;
using Game.Cards;
using Framework.Match;

namespace Game.Daifugo
{
    public sealed partial class DaifugoMatch
    {
        private sealed class BondState
        {
            public DaifugoBondRule Rule;
            public int First, Second, SharedUsed;
            public readonly int[] Used = new int[2], Count = new int[2], Eligible = new int[2],
                Blocked = new int[2], Points = new int[2];
            public int Index(int seat) => seat == First ? 0 : 1;
            public int Partner(int seat) => seat == First ? Second : First;
            public bool Contains(int seat) => seat == First || seat == Second;
            public int Remaining(int seat) => Math.Max(0, Rule.MaxUses - (Rule.Shared ? SharedUsed : Used[Index(seat)]));
        }
        private readonly List<BondState> bonds = new List<BondState>();
        private readonly int[] bondPasses = new int[SeatCount], bondPlays = new int[SeatCount], bondSuits = new int[SeatCount];
        private readonly HashSet<int>[] bondPeeked = Enumerable.Range(0, SeatCount).Select(_ => new HashSet<int>()).ToArray();
        private static int Diamond => 1 << (int)CardSuit.Diamonds;
        private static int Hearts => 1 << (int)CardSuit.Hearts;

        /// <summary>参加キャラから成立ペアを構築。能力無効の通常ルールには影響しない。</summary>
        private void InitializeBonds(DaifugoBondRule[] definitions, string[] ids, DaifugoAbilityRule[] abilities, MatchUseScaling scaling)
        {
            if (!rules.Abilities || !rules.Bonds) return;
            ids = ids ?? Enumerable.Range(0, SeatCount).Select(i => abilities != null && i < abilities.Length ? abilities[i]?.CharacterId : null).ToArray();
            foreach (var rule in definitions ?? DaifugoBondRule.Defaults())
            {
                if (rule == null || rule.MaxUses <= 0 || rule.Amount <= 0 || string.IsNullOrEmpty(rule.Id) || bonds.Any(b => b.Rule.Id == rule.Id)) continue;
                if (BondPairResolver.TryResolve(ids, rule.FirstCharacterId, rule.SecondCharacterId, out int first, out int second) &&
                    first < SeatCount && second < SeatCount)
                    {
                    var copy = rule.Copy();
                    // 加点は常に共有、出札・防御は個別。Inspectorで誤って変更されても統計を壊さない。
                    copy.Shared = IsSharedEffect(copy.Effect);
                    if (copy.Effect == DaifugoBondEffect.KnightBoost || copy.Effect == DaifugoBondEffect.FriendsBoost)
                        copy.MaxUses = 1;
                    else if (scaling != null) copy.MaxUses = scaling.Resolve(copy.MaxUses, MaxRounds);
                    bonds.Add(new BondState { Rule = copy, First = first, Second = second });
                }
            }
        }

        private static bool IsSharedEffect(DaifugoBondEffect effect)
        {
            switch (effect)
            {
                case DaifugoBondEffect.KnightBoost:
                case DaifugoBondEffect.Reunion:
                case DaifugoBondEffect.BothAbilities:
                case DaifugoBondEffect.BothDiamond:
                case DaifugoBondEffect.Hospitality:
                case DaifugoBondEffect.EitherFirst:
                case DaifugoBondEffect.Uncle:
                case DaifugoBondEffect.DiamondTop:
                case DaifugoBondEffect.PassTop:
                case DaifugoBondEffect.SafePass:
                case DaifugoBondEffect.AbilityTop:
                case DaifugoBondEffect.SafeFirst:
                case DaifugoBondEffect.PassFirst:
                case DaifugoBondEffect.FirstLast:
                case DaifugoBondEffect.SafeDiamond: return true;
                default: return false;
            }
        }

        /// <summary>個別型と共有型の残量、局統計を更新して共通の二人カットイン通知を送る。</summary>
        private bool SpendBond(BondState bond, int actor, string detail, int points = 0)
        {
            int index = bond.Index(actor), other = 1 - index;
            bond.Eligible[index]++;
            if (bond.Rule.Shared) bond.Eligible[other]++;
            int before = bond.Remaining(actor);
            if (before <= 0)
            {
                bond.Blocked[index]++;
                if (bond.Rule.Shared) bond.Blocked[other]++;
                return false;
            }
            if (bond.Rule.Shared) { bond.SharedUsed++; bond.Count[other]++; bond.Points[other] += points; }
            else bond.Used[index]++;
            bond.Count[index]++; bond.Points[index] += points;
            Activations.Publish(new AbilityActivation(Round, "bond:" + bond.Rule.Id, bond.Rule.DisplayName,
                actor, detail, bond.Partner(actor), new AbilityUsageChange(before, bond.Remaining(actor))));
            return true;
        }

        public IReadOnlyList<DaifugoBondStatus> BondStatus(int seat) =>
            bonds.Where(b => b.Contains(seat)).Select(b => new DaifugoBondStatus
            {
                Id = b.Rule.Id, DisplayName = b.Rule.DisplayName, Description = b.Rule.Description,
                PartnerSeat = b.Partner(seat), Shared = b.Rule.Shared, Remaining = b.Remaining(seat), Maximum = b.Rule.MaxUses,
                Activations = b.Count[b.Index(seat)], Eligible = b.Eligible[b.Index(seat)],
                Blocked = b.Blocked[b.Index(seat)], Points = b.Points[b.Index(seat)],
                Amount = b.Rule.Amount, Threshold = b.Rule.Threshold, SecondaryThreshold = b.Rule.SecondaryThreshold
            }).ToArray();
        public int BondPoints(int seat) => BondStatus(seat).Sum(b => b.Points);

        /// <summary>局単位の計測を初期化。試合全体の消費回数は保持。</summary>
        private void BeginBondRound()
        {
            Array.Clear(bondPasses, 0, SeatCount); Array.Clear(bondPlays, 0, SeatCount); Array.Clear(bondSuits, 0, SeatCount);
            foreach (var peek in bondPeeked) peek.Clear();
            foreach (var bond in bonds)
            {
                Array.Clear(bond.Count, 0, 2); Array.Clear(bond.Eligible, 0, 2);
                Array.Clear(bond.Blocked, 0, 2); Array.Clear(bond.Points, 0, 2);
                if (Round != 1) continue;
                if (bond.Rule.Effect == DaifugoBondEffect.KnightBoost && abilityStates[bond.First]?.Rule.Effect == DaifugoAbilityEffect.StopEight)
                {
                    if (SpendBond(bond, bond.First, "第1局の4切り +" + bond.Rule.Amount + "回 / 黒化短縮"))
                        abilityStates[bond.First].BonusSecondaryUses += bond.Rule.Amount;
                }
                if (bond.Rule.Effect == DaifugoBondEffect.FriendsBoost)
                    foreach (int seat in new[] { bond.First, bond.Second })
                    {
                        var state = abilityStates[seat];
                        if (state != null && state.Rule.MaxUses > 0 && SpendBond(bond, seat, "第1局の固有能力 +" + bond.Rule.Amount + "回"))
                            state.BonusUses += bond.Rule.Amount;
                    }
            }
        }

        private int BondDarkReduction(int seat) => bonds.Where(b => b.Rule.Effect == DaifugoBondEffect.KnightBoost && b.Second == seat)
            .Sum(b => Math.Max(0, b.Rule.Amount));

        private void RecordBondPlay(int seat, CardData[] cards)
        {
            if (bonds.Count == 0) return;
            bondPlays[seat]++;
            foreach (var card in cards) if (!card.IsJoker) bondSuits[seat] |= 1 << (int)card.Suit;
        }

        /// <summary>通常の追加選択が全て終了した後、一度だけ出札連携を評価。</summary>
        private void ApplyBondPlay(int seat)
        {
            if (!fieldGroup.HasValue || fieldOwner != seat || seats[seat].CardCount == 0) return;
            var group = fieldGroup.Value;
            bool single = group.Count == 1 && !group.UsesJoker && !group.IsRun;
            bool canClear = !globalDemand && !RankLocked && !clearAfterExtra;
            foreach (var bond in bonds.Where(b => b.Contains(seat)))
            {
                var rule = bond.Rule;
                int hand = seats[seat].CardCount;
                bool discard = false, clear = false;
                switch (rule.Effect)
                {
                    case DaifugoBondEffect.HighSingleDiscard:
                        discard = single && DaifugoCardEvaluator.NormalStrength(group.Rank) >= rule.Threshold; break;
                    case DaifugoBondEffect.PassDiscard: discard = bondPasses[seat] >= rule.Threshold; break;
                    case DaifugoBondEffect.PairDiscard: discard = !group.UsesJoker && !group.IsRun && group.Count == rule.Threshold; break;
                    case DaifugoBondEffect.RedSingleClear:
                        clear = single && (bondSuits[seat] & (Diamond | Hearts)) == (Diamond | Hearts); break;
                    case DaifugoBondEffect.RoyalPassClear:
                        clear = single && (int)group.Rank >= (int)CardRank.Jack && (int)group.Rank <= (int)CardRank.King &&
                            bondPasses[seat] >= rule.Threshold && hand <= rule.SecondaryThreshold; break;
                    case DaifugoBondEffect.GroupSkip:
                        if (group.Count >= rule.Threshold && !clearAfterExtra && skipCountAfter == 0 && NextActive(seat, true) >= 0 &&
                            SpendBond(bond, seat, "次の " + rule.Amount + " 手番を飛ばす")) skipCountAfter = rule.Amount;
                        break;
                    case DaifugoBondEffect.Reverse:
                        if (SuitCount(bondSuits[seat]) >= rule.Threshold && ActiveCount >= rule.SecondaryThreshold &&
                            SpendBond(bond, seat, "進行方向を反転")) Direction = -Direction;
                        break;
                    case DaifugoBondEffect.Watch:
                        int target = NextActive(seat, true);
                        if (bondPlays[seat] >= rule.Threshold && target >= 0 && seats[target].CardCount <= rule.SecondaryThreshold &&
                            !bondPeeked[seat].Contains(target) && !(abilityStates[seat]?.Peeked.Contains(target) ?? false) &&
                            SpendBond(bond, seat, "次の相手の手札を本人のみ確認"))
                        {
                            bondPeeked[seat].Add(target); abilityStates[seat]?.Peeked.Add(target);
                            string report = "席 " + (target + 1) + "：" + string.Join(" ", seats[target].Cards.Select(CardLabel));
                            privateReports[seat] = string.IsNullOrEmpty(privateReports[seat]) ? report : privateReports[seat] + "\n" + report;
                        }
                        break;
                }
                if (discard && hand >= Math.Max(2, rule.SecondaryThreshold))
                {
                    var weak = seats[seat].Cards.Where(c => !c.IsJoker)
                        .OrderBy(c => DaifugoCardEvaluator.Strength(c.Rank, EffectiveReversed(seat))).ThenBy(c => c.Id)
                        .Take(Math.Min(rule.Amount, hand - 1)).ToArray();
                    if (weak.Length > 0 && SpendBond(bond, seat, weak.Length + "枚を追加捨て"))
                        foreach (var card in weak) { seats[seat].Cards.Remove(card); spent.Add(card); }
                }
                if (clear && canClear && !clearAfterExtra && SpendBond(bond, seat, "場を流す！")) clearAfterExtra = true;
            }
        }

        private enum BondGuardKind { Pass, Demand, Receipt }

        /// <summary>固有防御が足りない時だけ、該当する連携防御を順番に試す。</summary>
        private int TryBondGuard(int target, BondGuardKind kind, int count, string detail)
        {
            if (target < 0 || target >= SeatCount || count <= 0) return 0;
            foreach (var bond in bonds.Where(b => b.Contains(target)))
            {
                var effect = bond.Rule.Effect;
                if (effect != DaifugoBondEffect.GuardAll &&
                    !(kind == BondGuardKind.Pass && effect == DaifugoBondEffect.GuardPass) &&
                    !(kind == BondGuardKind.Receipt && effect == DaifugoBondEffect.GuardReceipt)) continue;
                int blocked = Math.Min(count, bond.Rule.Amount);
                if (SpendBond(bond, target, kind == BondGuardKind.Receipt ? blocked + "枚の受取を防御" : detail))
                    return blocked;
            }
            return 0;
        }

        /// <summary>順位確定後、加点前に双方の連携条件を一度だけ評価。</summary>
        private void ApplyBondSettlement()
        {
            foreach (var bond in bonds)
            {
                var rule = bond.Rule;
                int a = bond.First, b = bond.Second;
                int ar = seats[a].Rank, br = seats[b].Rank;
                bool first = Math.Min(ar, br) == 1, top = Math.Min(ar, br) <= rule.Threshold;
                bool safe = ar < SeatCount && br < SeatCount && !seats[a].Fallen && !seats[b].Fallen;
                bool diamond = (bondSuits[a] & Diamond) != 0 && (bondSuits[b] & Diamond) != 0;
                bool passes = bondPasses[a] > 0 && bondPasses[b] > 0;
                bool used = AbilityActivationCount(a) > 0 && AbilityActivationCount(b) > 0;
                bool condition;
                switch (rule.Effect)
                {
                    case DaifugoBondEffect.Reunion: condition = !first && Math.Max(ar, br) > SeatCount - rule.Threshold; break;
                    case DaifugoBondEffect.BothAbilities: condition = used; break;
                    case DaifugoBondEffect.BothDiamond: condition = diamond; break;
                    case DaifugoBondEffect.Hospitality: condition = passes && ar < SeatCount && br < SeatCount; break;
                    case DaifugoBondEffect.EitherFirst: condition = first; break;
                    case DaifugoBondEffect.Uncle: condition = first && safe; break;
                    case DaifugoBondEffect.DiamondTop: condition = diamond && top; break;
                    case DaifugoBondEffect.PassTop: condition = passes && top; break;
                    case DaifugoBondEffect.SafePass: condition = safe && (bondPasses[a] > 0 || bondPasses[b] > 0); break;
                    case DaifugoBondEffect.AbilityTop: condition = used && top; break;
                    case DaifugoBondEffect.SafeFirst: condition = safe && first; break;
                    case DaifugoBondEffect.PassFirst: condition = passes && first; break;
                    case DaifugoBondEffect.FirstLast: condition = first && (Math.Max(ar, br) == SeatCount || seats[a].Fallen || seats[b].Fallen); break;
                    case DaifugoBondEffect.SafeDiamond: condition = safe && diamond; break;
                    default: continue;
                }
                if (condition && SpendBond(bond, a, "双方 +" + rule.Amount + "点", rule.Amount))
                { seats[a].BonusPoints += rule.Amount; seats[b].BonusPoints += rule.Amount; }
            }
        }
    }
}
