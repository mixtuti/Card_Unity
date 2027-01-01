using System;
using System.Collections.Generic;
using System.Linq;
using Game.Cards;

namespace Game.Daifugo
{
    public sealed partial class DaifugoMatch
    {
        /// <summary>手番限定・場限定の能力状態。局初期化と場クリアを分ける。</summary>
        public int Direction { get; private set; } = 1;
        private int mixedSeat = -1, demandSeat = -1;
        private CardRank demandRank, demandRankAfter;
        private bool mixedAfter;
        private bool globalDemand, singleLead, singleLeadAfterClear;
        private DaifugoRules sandBackup;
        private int reactionLeader = -1;
        private readonly Queue<ExtraTask> extraTasks = new Queue<ExtraTask>();
        private int extraFilter, skipCountAfter;
        private readonly HashSet<int> extraProtected = new HashSet<int>();
        private readonly string[] privateReports = new string[SeatCount];
        public string ExtraCaption { get; private set; }
        public bool SandBarrierActive => sandBackup != null;
        public bool SingleLeadOnly => singleLead;
        public int MixedTarget => mixedSeat;
        public int DemandTarget => demandSeat;
        public CardRank DemandRank => demandRank;
        public bool GlobalDemandActive => globalDemand;
        public bool FieldIsJoker => fieldGroup.HasValue && fieldGroup.Value.JokerSingle;
        public bool IsFlipped(int seat) => abilityStates[seat]?.Flip ?? false;
        public string AbilityStatus(int seat)
        {
            var state = abilityStates[seat];
            if (state == null) return "";
            string value = AbilityRemaining(seat).HasValue ? "能力 " + AbilityRemaining(seat) + "回" : "能力 ∞";
            if (state.Rule.ResourceLimit > 0) value += " / " + AbilityResourceLabel(seat) + " " + state.Resource + "/" + state.Rule.ResourceLimit;
            if (AbilityRest(seat) > 0) value += " / 第" + state.RechargeAt + "局回復";
            if (IsDarkened(seat)) value += " / 黒化";
            if (state.ReservedId >= 0) value += " / 予約 " + CardLabel(CardData.FromId(state.ReservedId));
            if (state.Flip) value += " / 強弱反転";
            if (state.Rule.Effect == DaifugoAbilityEffect.StopEight || state.Rule.Effect == DaifugoAbilityEffect.GlobalDemand)
                value += " / 副 " + Math.Max(0, state.Rule.SecondaryLimit + state.BonusSecondaryUses - state.SecondaryUsed) + "回";
            return value;
        }
        public bool EffectiveReversed(int seat) => Reversed ^ (abilityStates[seat]?.Flip ?? false);
        public string TakePrivateReport(int seat)
        { string report = privateReports[seat]; privateReports[seat] = null; return report; }

        private void ResetAbilityField(bool round)
        {
            if (!round && sandBackup != null)
            {
                rules.EightCut = sandBackup.EightCut; rules.SevenGive = sandBackup.SevenGive;
                rules.TenDiscard = sandBackup.TenDiscard; rules.ElevenBack = sandBackup.ElevenBack;
            }
            sandBackup = null; demandSeat = mixedSeat = -1; globalDemand = false;
            singleLead = !round && singleLeadAfterClear; singleLeadAfterClear = false;
            reactionLeader = -1;
            if (round) { Direction = 1; extraTasks.Clear(); Array.Clear(privateReports, 0, privateReports.Length); }
        }

        private void EnterTurn(int seat)
        {
            Turn = seat;
            var state = abilityStates[seat];
            if (state == null) return;
            bool darkBefore = IsDarkened(seat);
            state.Turns++; state.ActiveUsed = state.SecondaryTurn = false;
            if (darkBefore && !IsDarkened(seat))
                Notify(seat, "黒化解除", AbilityRemaining(seat), kind: Framework.Abilities.AbilityNotificationKind.Recovery);
            if (state.ReservedTurn < state.Turns) state.ReservedId = -1;
        }

        private void ResetTurnEffects(int seat, bool passing = false)
        {
            var state = abilityStates[seat];
            if (state != null)
            {
                state.Flip = false;
                if (state.ReservedTurn <= state.Turns) state.ReservedId = -1;
            }
            if (mixedSeat == seat) mixedSeat = -1;
            if (demandSeat == seat) demandSeat = -1;
            if (!passing) singleLead = false;
        }

        private int NextActive(int seat, bool unpassed = false)
        {
            for (int i = 1; i < SeatCount; i++)
            {
                int next = (seat + Direction * i + SeatCount * 2) % SeatCount;
                if (seats[next].Rank == 0 && seats[next].CardCount > 0 && (!unpassed || !passed.Contains(next))) return next;
            }
            return -1;
        }

        private static bool IsMixed(DaifugoGroup group) =>
            (group.SuitMask & ((1 << (int)CardSuit.Hearts) | (1 << (int)CardSuit.Diamonds))) != 0 &&
            (group.SuitMask & ((1 << (int)CardSuit.Spades) | (1 << (int)CardSuit.Clubs))) != 0;

        public static string CardLabel(CardData card) => card.IsJoker ? "JOKER" : card.SuitSymbol + RankLabel(card.Rank);
        public static string RankLabel(CardRank rank) => rank == CardRank.Ace ? "A" : rank == CardRank.Jack ? "J" :
            rank == CardRank.Queen ? "Q" : rank == CardRank.King ? "K" : rank == CardRank.Joker ? "JOKER" : ((int)rank).ToString();

        private bool GuardReady(int target) => target >= 0 && Available(target) &&
            (HasEffect(target, DaifugoAbilityEffect.ReturnGuard) || HasEffect(target, DaifugoAbilityEffect.Guard) && !IsDarkened(target));

        private bool GuardEffect(int target, string detail, bool demand = false) =>
            TryMainGuard(target, detail, demand) || TryBondGuard(target, demand ? BondGuardKind.Demand : BondGuardKind.Pass, 1, detail) > 0;

        private bool TryMainGuard(int target, string detail, bool demand = false)
        {
            if (!GuardReady(target) || demand && !HasEffect(target, DaifugoAbilityEffect.Guard)) return false;
            if (!UseAbility(target, detail)) return false;
            var state = abilityStates[target];
            if (HasEffect(target, DaifugoAbilityEffect.Guard)) state.DarkUntil = state.Turns + Math.Max(0, state.Rule.ExtraThreshold - BondDarkReduction(target));
            return true;
        }

        private int GuardReceipt(int actor, int target, int count)
        {
            if (count <= 0) return 0;
            int blocked = 0;
            if (GuardReady(target))
            {
                int main = Math.Min(count, Math.Max(1, abilityStates[target].Rule.Amount));
                string detail = main + "枚の受取を防御";
                if (HasEffect(target, DaifugoAbilityEffect.ReturnGuard))
                {
                    var protectedCards = seats[actor].Cards.OrderBy(c => DaifugoCardEvaluator.NormalStrength(c.Rank))
                        .ThenBy(c => c.Id).Take(main).ToArray();
                    detail += " / 返却札：" + string.Join(" ", protectedCards.Select(CardLabel));
                    foreach (var card in protectedCards) extraProtected.Add(card.Id);
                }
                if (TryMainGuard(target, detail)) blocked = main;
            }
            return blocked + TryBondGuard(target, BondGuardKind.Receipt, count - blocked, "");
        }

        /// <summary>5スキップはこの巡回の手番だけを飛ばす。場が流れるまでの強制パスと区別する。</summary>
        private void MoveSkipping(int actor, int count)
        {
            for (int i = 1; i < SeatCount; i++)
            {
                int next = (actor + Direction * i + SeatCount * 2) % SeatCount;
                if (seats[next].Rank != 0 || passed.Contains(next)) continue;
                if (count <= 0 || GuardEffect(next, "5スキップを防御")) { EnterTurn(next); return; }
                count--;
            }
            ClearField(actor);
        }

        private void ForceSkip(int actor, int count)
        {
            for (int i = 1; i < SeatCount && count > 0; i++)
            {
                int next = (actor + Direction * i + SeatCount * 2) % SeatCount;
                if (seats[next].Rank != 0 || passed.Contains(next)) continue;
                count--;
                if (!GuardEffect(next, "強制パスを防御")) passed.Add(next);
            }
        }

        private readonly struct ExtraTask
        {
            public readonly DaifugoExtraAction Action;
            public readonly int Count, Target, Filter;
            public readonly bool ProtectLast;
            public ExtraTask(DaifugoExtraAction action, int count, int target, bool protectLast, int filter)
            { Action = action; Count = count; Target = target; ProtectLast = protectLast; Filter = filter; }
        }

        private void QueueExtra(DaifugoExtraAction action, int count, int target, bool protectLast, int filter)
        {
            if (count > 0 && (action != DaifugoExtraAction.Give || target >= 0))
                extraTasks.Enqueue(new ExtraTask(action, count, target, protectLast, filter));
        }

        private bool ExtraEligible(CardData card, int filter) => filter <= 0 ||
            !card.IsJoker && (int)card.Rank >= 3 && (int)card.Rank <= filter;

        public bool CanChooseCard(int seat, int id) => Phase == DaifugoPhase.Choosing && Turn == seat &&
            !extraProtected.Contains(id) && seats[seat].Cards.Any(c => c.Id == id && ExtraEligible(c, extraFilter));

        private bool StartNextExtra(int actor)
        {
            while (extraTasks.Count > 0)
            {
                var task = extraTasks.Dequeue();
                int count = Math.Min(task.Count, Math.Min(seats[actor].Cards.Count(c => ExtraEligible(c, task.Filter)),
                    Math.Max(0, seats[actor].CardCount - (task.ProtectLast ? 1 : 0))));
                extraProtected.Clear();
                if (task.Action == DaifugoExtraAction.Give) count -= GuardReceipt(actor, task.Target, count);
                if (count <= 0) continue;
                ExtraAction = task.Action; ExtraTarget = task.Target; ExtraCount = count; extraFilter = task.Filter;
                ExtraCaption = task.ProtectLast ? "能力による追加操作" : task.Action == DaifugoExtraAction.Give ? "7渡し" : "10捨て";
                // 防御後に渡す枚数・捨てる枚数が確定してから発動を通知する。
                if (!task.ProtectLast)
                    PublishRule(actor, task.Action == DaifugoExtraAction.Give ? "seven" : "ten", ExtraCaption,
                        task.Action == DaifugoExtraAction.Give ? "手札から " + count + "枚を次の相手に渡す" :
                        "手札から " + count + "枚を捨てる");
                Phase = DaifugoPhase.Choosing; return true;
            }
            return false;
        }

        private bool OfferReaction(int actor)
        {
            for (int i = 1; i < SeatCount; i++)
            {
                int next = (actor + Direction * i + SeatCount * 2) % SeatCount;
                if (seats[next].Rank == 0 && HasEffect(next, DaifugoAbilityEffect.StopEight) && Available(next) &&
                    seats[next].Cards.Any(c => c.Rank == CardRank.Four))
                { reactionLeader = actor; Phase = DaifugoPhase.Reaction; Turn = next; return true; }
            }
            return false;
        }

        public int ReactionLeader => reactionLeader;

        public bool CanReact(int seat, IReadOnlyList<int> ids) => Phase == DaifugoPhase.Reaction && Turn == seat &&
            HasEffect(seat, DaifugoAbilityEffect.StopEight) && Available(seat) &&
            TryOwned(seat, ids, out var cards) && cards.Length <= Math.Max(1, abilityStates[seat].Rule.Threshold) &&
            cards.All(c => c.Rank == CardRank.Four && !c.IsJoker);

        public int[] ReactionHint(int seat) => Phase == DaifugoPhase.Reaction && Turn == seat ?
            seats[seat].Cards.Where(c => c.Rank == CardRank.Four).Take(Math.Max(1, abilityStates[seat].Rule.Threshold)).Select(c => c.Id).ToArray() :
            Array.Empty<int>();

        public bool React(int seat, IReadOnlyList<int> ids)
        {
            if (Phase != DaifugoPhase.Reaction || Turn != seat || ids == null) return false;
            int leader = reactionLeader;
            if (ids.Count == 0)
            {
                ResetAction(seat); Phase = DaifugoPhase.Playing; ClearField(leader); return true;
            }
            if (!CanReact(seat, ids) || !TryOwned(seat, ids, out var cards)) return false;
            if(seat==0)CountHumanRule("fourStop");
            UseAbility(seat, "4止め！ 8切りを阻止");
            passed.Clear(); SuitLockMask = 0; RankLocked = globalDemand = false; demandSeat = mixedSeat = -1;
            reactionLeader = -1; Phase = DaifugoPhase.Playing;
            DaifugoCardEvaluator.TryGroup(cards, out var group);
            return PlayResolved(seat, cards, group, DaifugoAbilityCommand.Reaction, true, -1);
        }
    }
}
