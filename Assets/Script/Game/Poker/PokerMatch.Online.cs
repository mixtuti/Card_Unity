using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Network.Integrations.Mirror;
using Game.Cards;
using Game.Poker.Abilities;

namespace Game.Poker
{
    public sealed partial class PokerMatch
    {
        // 通信時だけ利用する席別状態。通常のソロ操作には影響させない。
        private readonly bool[] onlineCpu;
        private readonly bool[] onlineDone = new bool[SeatCount];
        private readonly bool[] onlineDeferredCpuAction = new bool[SeatCount];
        private readonly int[] onlineChoices = new int[SeatCount];
        private readonly int[] onlineOptions = new int[SeatCount];
        private readonly string[] onlinePrivate = new string[SeatCount];
        private readonly List<OnlinePokerNotice> onlineNotices = new List<OnlinePokerNotice>();
        private OnlinePokerPhase onlinePhase;
        private int onlineStep, onlineVersion, onlineActor = -1, onlineRaise, onlineRaiser = -1, onlineEntry, noticeSerial;

        private bool IsManualAbilitySeat(int seat) => onlineCpu != null ? !onlineCpu[seat] : !AllCpu && seat == HumanSeat;
        private bool OnlineContender(int i) => seats[i].Active && !seats[i].Folded;
        private int OnlineContenders => Enumerable.Range(0, SeatCount).Count(OnlineContender);
        private int OnlineRaiseLimit(int i) => Math.Min(3, Math.Min(seats[i].Points,
            Enumerable.Range(0, SeatCount).Where(j => j != i && OnlineContender(j)).Select(j => seats[j].Points).DefaultIfEmpty(0).Max()));

        /// <summary>局面を切り替え、以降の古い操作要求を無効にする。</summary>
        private void OnlineEnter(OnlinePokerPhase next)
        {
            onlinePhase = next; onlineStep++; onlineActor = -1;
            Array.Clear(onlineDone, 0, SeatCount); Array.Clear(onlineChoices, 0, SeatCount);
            Array.Clear(onlineOptions, 0, SeatCount);
            Array.Clear(onlineDeferredCpuAction, 0, SeatCount);
            switch (next)
            {
                case OnlinePokerPhase.Bet: Phase = PokerPhase.Bet; break;
                case OnlinePokerPhase.Exchange: Phase = PokerPhase.Exchange; break;
                case OnlinePokerPhase.AfterExchange: Phase = PokerPhase.AfterExchange; break;
                case OnlinePokerPhase.Raise: case OnlinePokerPhase.Call: Phase = PokerPhase.Raise; break;
                case OnlinePokerPhase.Result: Phase = PokerPhase.Result; break;
                case OnlinePokerPhase.Finished: Phase = PokerPhase.Finished; break;
            }
        }

        private void OnlineStartRound()
        {
            onlineRaise = onlineEntry = 0; onlineRaiser = -1;
            Array.Clear(onlinePrivate, 0, SeatCount);
            OnlineEnter(OnlinePokerPhase.Bet);
            for (int i = 0; i < SeatCount; i++) if (onlineCpu[i]) CpuActionSeat(i, Phase);
            OnlineProgress(); OnlineCollectNotices();
        }

        /// <summary>発動通知のみ共通配信する。先読みで確認した札は通知に含めない。</summary>
        private void OnlineCollectNotices()
        {
            while (Activations.TryTake(out var a))
                onlineNotices.Add(new OnlinePokerNotice { Serial = ++noticeSerial, Round = a.Round, Actor = a.ActorSeat,
                    Partner = a.PartnerSeat, Id = a.AbilityId, Name = a.DisplayName, Detail = a.Detail, Kind = (int)a.Kind, Usage = a.Usage?.Describe() ?? "" });
            // 長時間対戦でもパケットを肥大化させない。直近の通知を各端末が番号で重複除外する。
            if (onlineNotices.Count > 64) onlineNotices.RemoveRange(0, onlineNotices.Count - 64);
        }

        private bool OnlineNeeds(int i)
        {
            if (!OnlineContender(i) || onlineDone[i] || onlineCpu[i]) return false;
            switch (onlinePhase)
            {
                case OnlinePokerPhase.Bet: return true;
                case OnlinePokerPhase.Exchange: case OnlinePokerPhase.AfterExchange: return onlineActor == i;
                case OnlinePokerPhase.Raise: return OnlineRaiseLimit(i) > 0;
                case OnlinePokerPhase.Call: return i != onlineRaiser && seats[i].Points >= onlineRaise;
                default: return false;
            }
        }

        private int OnlineSelectionLimit(int i)
        {
            if (onlinePhase == OnlinePokerPhase.AfterExchange)
            {
                var rule = Abilities.ActionRule(i);
                return rule?.Action == PokerAbilityAction.ExtraDraw ? Math.Min(5, rule.ActionAmount) : 1;
            }
            return Math.Min(5, Abilities.DrawLimit(i, ExchangeLimit));
        }

        private bool OnlineDraw(int seat, int[] ids, int forced = -1)
        {
            if (ids.Length > OnlineSelectionLimit(seat) || ids.Length > deck.RemainingCount ||
                !TryIndices(seats[seat], ids, out int[] indices) ||
                (forced >= 0 && (indices.Length == 0 || !deck.Contains(forced)))) return false;
            seats[seat].ExchangeLimitAtAction = OnlineSelectionLimit(seat);
            Draw(seats[seat], indices, true, forced);
            return true;
        }

        private void OnlineFinishSeat(int seat)
        {
            onlineDone[seat] = true;
            if (onlineActor == seat)
            {
                onlineActor = -1; choosingDraw = reordering = false;
                privateCards = Array.Empty<CardData>(); pendingDraw = Array.Empty<int>(); optionIndex = 0;
                onlinePrivate[seat] = ""; AbilityPrivateInfo = "";
            }
        }

        /// <summary>任意能力を本人の席と選択に対して実行。情報はその席のみに保存する。</summary>
        private bool OnlineAbility(int seat, int[] ids)
        {
            if (choosingDraw)
            {
                if (!OnlineDraw(seat, pendingDraw, privateCards[optionIndex % privateCards.Length].Id)) return false;
                OnlineFinishSeat(seat); return true;
            }
            if (!CanUseAction(seat, Phase, false) || !TryIndices(seats[seat], ids, out _)) return false;
            var rule = Abilities.ActionRule(seat);
            if (rule.Action == PokerAbilityAction.ChooseDraw || rule.Action == PokerAbilityAction.AttractJoker)
            {
                if (ids.Length == 0 || ids.Length > OnlineSelectionLimit(seat) || ids.Length > deck.RemainingCount ||
                    !TryIndices(seats[seat], ids, out _)) return false;
                if (rule.Action == PokerAbilityAction.AttractJoker && includeJoker)
                {
                    if (!OnlineDraw(seat, ids, CardData.JokerId)) return false;
                    Abilities.CommitAction(seat, Round); OnlineFinishSeat(seat); return true;
                }
                var candidates = deck.Peek(rule.ActionAmount, ids.Length - 1);
                if (candidates.Length == 0) return false;
                pendingDraw = (int[])ids.Clone(); privateCards = candidates; optionIndex = 0; choosingDraw = true;
                Abilities.CommitAction(seat, Round);
                onlinePrivate[seat] = "最後に引く札を選択: " + string.Join(" ", privateCards);
                return true;
            }
            AbilityPrivateInfo = "";
            if (!UseAction(seat, rule, ids, onlineOptions[seat])) return false;
            if (!string.IsNullOrEmpty(AbilityPrivateInfo)) onlinePrivate[seat] = AbilityPrivateInfo;
            AbilityPrivateInfo = "";
            if (onlinePhase == OnlinePokerPhase.AfterExchange) OnlineFinishSeat(seat);
            return true;
        }

        private string OnlineOption(int seat)
        {
            if (!OnlineNeeds(seat)) return "";
            if (choosingDraw && onlineActor == seat) return "選択: " + privateCards[optionIndex % privateCards.Length];
            if (reordering && onlineActor == seat) return "山札順を変更";
            if (!CanUseAction(seat, Phase, false)) return "";
            var rule = Abilities.ActionRule(seat);
            var list = Options(seat, rule);
            if (list.Count == 0) return "";
            int id = list[onlineOptions[seat] % list.Count];
            return rule.Action == PokerAbilityAction.Recycle ? "捨て札 " + CardData.FromId(id) : "対象: 席 " + (id + 1);
        }

        /// <summary>接続元から解決された席の要求だけを検証し、ホスト側で確定する。</summary>
        internal bool OnlineTryAct(int seat, int step, OnlinePokerAction action, int amount, int[] ids)
        {
            if (onlineCpu == null || seat < 0 || seat >= SeatCount || onlineCpu[seat] || step != onlineStep) return false;
            ids = ids ?? Array.Empty<int>();
            if (ids.Length > 5 || (action != OnlinePokerAction.Exchange && action != OnlinePokerAction.Ability && ids.Length > 0) ||
                (action != OnlinePokerAction.Bet && action != OnlinePokerAction.Raise && amount != 0)) return false;
            if (action == OnlinePokerAction.Advance)
            {
                if (seat != 0 || onlinePhase != OnlinePokerPhase.Result) return false;
                if (Round >= MaxRounds || seats.Count(s => s.Points > 0) <= 1) OnlineEnter(OnlinePokerPhase.Finished);
                else { Round++; DealRound(); OnlineStartRound(); }
                onlineVersion++; return true;
            }
            if (!OnlineNeeds(seat)) return false;
            if (action == OnlinePokerAction.Ability)
            {
                if (onlinePhase != OnlinePokerPhase.Bet && onlinePhase != OnlinePokerPhase.Exchange && onlinePhase != OnlinePokerPhase.AfterExchange) return false;
                if (!OnlineAbility(seat, ids)) return false;
                OnlineProgress(); OnlineCollectNotices(); onlineVersion++; return true;
            }
            if (action == OnlinePokerAction.CycleOption)
            {
                if (string.IsNullOrEmpty(OnlineOption(seat))) return false;
                if (onlineActor == seat && (choosingDraw || reordering))
                {
                    CycleAbilityOption();
                    if (reordering) onlinePrivate[seat] = AbilityPrivateInfo;
                    AbilityPrivateInfo = "";
                }
                else onlineOptions[seat] = (onlineOptions[seat] + 1) % 1000000;
                onlineVersion++; return true;
            }
            if (choosingDraw && onlineActor == seat) return false;
            var s = seats[seat];
            switch (onlinePhase)
            {
                case OnlinePokerPhase.Bet:
                    if (action != OnlinePokerAction.Bet || amount < 1 || amount > MaxBet) return false;
                    onlineChoices[seat] = amount; break;
                case OnlinePokerPhase.Exchange:
                    if (action == OnlinePokerAction.Exchange) { if (!OnlineDraw(seat, ids)) return false; }
                    else if (action == OnlinePokerAction.Fold && OnlineContenders > 1) s.Folded = true;
                    else return false;
                    break;
                case OnlinePokerPhase.AfterExchange:
                    if (action == OnlinePokerAction.Fold && OnlineContenders > 1) s.Folded = true;
                    else if (action != OnlinePokerAction.FinishAbilities) return false;
                    break;
                case OnlinePokerPhase.Raise:
                    if (action == OnlinePokerAction.Raise)
                    { if (amount < 0 || amount > OnlineRaiseLimit(seat)) return false; onlineChoices[seat] = amount; }
                    else if (action == OnlinePokerAction.Fold && OnlineContenders > 1) s.Folded = true;
                    else return false;
                    break;
                case OnlinePokerPhase.Call:
                    if (action == OnlinePokerAction.Call) Pay(s, onlineRaise);
                    else if (action == OnlinePokerAction.Fold) s.Folded = true;
                    else return false;
                    break;
                default: return false;
            }
            OnlineFinishSeat(seat); OnlineProgress(); OnlineCollectNotices(); onlineVersion++; return true;
        }

        /// <summary>ゲスト退出時、消費済みの能力と確定操作を保持してCPUへ引き継ぐ。</summary>
        internal bool OnlineTryTakeOver(int seat)
        {
            if(onlineCpu==null||seat<=0||seat>=SeatCount||onlineCpu[seat])return false;
            onlineCpu[seat]=true;
            if(onlineActor==seat)
            {
                bool resolved=false;
                // 選択ドローが消費済みなら、現在の候補を確定して二重交換を避ける。
                if(choosingDraw&&privateCards.Length>0)
                    resolved=OnlineDraw(seat,pendingDraw,privateCards[optionIndex%privateCards.Length].Id);
                OnlineFinishSeat(seat);
                onlineDone[seat]=resolved;
                onlineStep++;
            }
            onlinePrivate[seat]="";
            if(!onlineDone[seat]&&onlinePhase==OnlinePokerPhase.Bet)CpuActionSeat(seat,Phase);
            if(!onlineDone[seat]&&onlinePhase==OnlinePokerPhase.Exchange)onlineDeferredCpuAction[seat]=true;
            OnlineProgress();OnlineCollectNotices();onlineVersion++;
            return true;
        }

        /// <summary>山札を操作する局面は一席ずつ進め、先読み・並び替えの結果を保証する。</summary>
        private bool OnlineNextHuman(bool after)
        {
            if (onlineActor >= 0) return true;
            for (int i = 0; i < SeatCount; i++)
            {
                if (onlineCpu[i] || !OnlineContender(i) || onlineDone[i]) continue;
                if (after && !CanUseAction(i, Phase)) { onlineDone[i] = true; continue; }
                onlineActor = i; onlineStep++; return true;
            }
            return false;
        }

        private void OnlineProgress()
        {
            while (onlinePhase < OnlinePokerPhase.Result)
            {
                if (OnlineContenders <= 1)
                {
                    // ソロと同様、交換段階で最後の人間が降りても残ったCPUの交換と能力を処理する。
                    if (onlinePhase == OnlinePokerPhase.Exchange || onlinePhase == OnlinePokerPhase.AfterExchange)
                    {
                        if (onlinePhase == OnlinePokerPhase.Exchange)
                            for (int i = 0; i < SeatCount; i++) if (onlineCpu[i] && !onlineDone[i] && OnlineContender(i))
                            {
                                if (onlineDeferredCpuAction[i]) CpuActionSeat(i, Phase);
                                seats[i].ExchangeLimitAtAction = Abilities.DrawLimit(i, ExchangeLimit);
                                DrawCpuSeat(i);
                            }
                        Phase = PokerPhase.AfterExchange;
                        for (int i = 0; i < SeatCount; i++) if (onlineCpu[i] && (onlinePhase == OnlinePokerPhase.Exchange || !onlineDone[i])) CpuActionSeat(i, Phase);
                    }
                    OnlineSettle(); return;
                }
                switch (onlinePhase)
                {
                    case OnlinePokerPhase.Bet:
                        if (Enumerable.Range(0, SeatCount).Any(OnlineNeeds)) return;
                        var human = Enumerable.Range(0, SeatCount).Where(i => (!onlineCpu[i] || onlineDone[i] && onlineChoices[i] > 0) && OnlineContender(i)).ToArray();
                        onlineEntry = human.Length > 0 ? human.Min(i => onlineChoices[i]) : random.Next(1, MaxBet + 1);
                        foreach (var s in seats) if (s.Active) { s.EntryFee = onlineEntry; Pay(s, onlineEntry); }
                        OnlineEnter(OnlinePokerPhase.Exchange);
                        for (int i = 0; i < SeatCount; i++) if (onlineCpu[i]) CpuActionSeat(i, Phase);
                        continue;
                    case OnlinePokerPhase.Exchange:
                        if (OnlineNextHuman(false)) return;
                        for (int i = 0; i < SeatCount; i++) if (onlineCpu[i] && !onlineDone[i] && OnlineContender(i))
                        {
                            if (onlineDeferredCpuAction[i]) CpuActionSeat(i, Phase);
                            seats[i].ExchangeLimitAtAction = Abilities.DrawLimit(i, ExchangeLimit); DrawCpuSeat(i);
                        }
                        OnlineEnter(OnlinePokerPhase.AfterExchange); continue;
                    case OnlinePokerPhase.AfterExchange:
                        if (OnlineNextHuman(true)) return;
                        for (int i = 0; i < SeatCount; i++) if (onlineCpu[i] && !onlineDone[i]) CpuActionSeat(i, Phase);
                        if (!allowRaise) { OnlineSettle(); return; }
                        OnlineEnter(OnlinePokerPhase.Raise); continue;
                    case OnlinePokerPhase.Raise:
                        if (Enumerable.Range(0, SeatCount).Any(OnlineNeeds)) return;
                        if (!Enumerable.Range(0, SeatCount).Any(i => !onlineCpu[i] && OnlineContender(i)))
                            for (int i = 0; i < SeatCount; i++) if (OnlineContender(i) && !onlineDone[i])
                            {
                                var rank = PokerHandEvaluator.Evaluate(seats[i].Cards).Rank;
                                onlineChoices[i] = rank >= PokerHandRank.TwoPair ? OnlineRaiseLimit(i) :
                                    rank >= PokerHandRank.OnePair ? Math.Min(1, OnlineRaiseLimit(i)) : 0;
                            }
                        for (int offset = 0; offset < SeatCount; offset++)
                        {
                            int i = (Round - 1 + offset) % SeatCount;
                            int choice = OnlineContender(i) ? Math.Min(onlineChoices[i], OnlineRaiseLimit(i)) : 0;
                            if (choice > onlineRaise) { onlineRaise = choice; onlineRaiser = i; }
                        }
                        if (onlineRaiser < 0) { OnlineSettle(); return; }
                        seats[onlineRaiser].RaiseLimitAtAction = OnlineRaiseLimit(onlineRaiser);
                        seats[onlineRaiser].RaiseAmount = onlineRaise;
                        Pay(seats[onlineRaiser], onlineRaise); OnlineEnter(OnlinePokerPhase.Call); continue;
                    case OnlinePokerPhase.Call:
                        for (int i = 0; i < SeatCount; i++)
                        {
                            var s = seats[i];
                            if (i == onlineRaiser || !OnlineContender(i) || onlineDone[i]) continue;
                            if (s.Points < onlineRaise) { s.Folded = true; onlineDone[i] = true; continue; }
                            if (!onlineCpu[i]) continue;
                            var rank = PokerHandEvaluator.Evaluate(s.Cards);
                            if (PokerCpu.ShouldCall(rank, s.Points, onlineRaise, random) &&
                                (cpuKnownRank[i] == 0 || (int)rank.Rank >= cpuKnownRank[i] || onlineRaise == 1)) Pay(s, onlineRaise);
                            else s.Folded = true;
                            onlineDone[i] = true;
                        }
                        if (Enumerable.Range(0, SeatCount).Any(OnlineNeeds)) return;
                        OnlineSettle(); return;
                    default: return;
                }
            }
        }

        private void OnlineSettle()
        {
            if (OnlineContenders == 1 && onlinePhase == OnlinePokerPhase.Call && onlineRaiser >= 0)
            { seats[onlineRaiser].Points += onlineRaise; seats[onlineRaiser].Paid -= onlineRaise; Pot -= onlineRaise; }
            Settle();
            // 特殊上がり不成立でもフォールドした札が公開されないようにする。
            if (OnlineContenders == 1) FoldWin = true;
            Array.Clear(onlinePrivate, 0, SeatCount);
            OnlineEnter(OnlinePokerPhase.Result);
        }

        /// <summary>公開札と本人専用の能力情報を分離して送信する。表示取得では統計を変更しない。</summary>
        internal OnlinePokerSnapshot OnlineSnapshot(int viewer)
        {
            if (onlineCpu == null || viewer < 0 || viewer >= SeatCount || onlineCpu[viewer]) throw new ArgumentOutOfRangeException(nameof(viewer));
            bool result = onlinePhase >= OnlinePokerPhase.Result;
            bool can = OnlineNeeds(viewer);
            bool mustChoose = can && onlineActor == viewer && choosingDraw;
            var view = new OnlinePokerSeatState[SeatCount];
            var bondStatuses = Bonds.GetStatuses(seats, Round, result);
            for (int i = 0; i < SeatCount; i++)
            {
                var s = seats[i];
                bool visible = s.Active && (i == viewer || (result && !FoldWin && !s.Folded));
                view[i] = new OnlinePokerSeatState { Points = s.Points, Active = s.Active, Folded = s.Folded, Won = result && s.Won,
                    Submitted = onlineDone[i] || !s.Active || s.Folded || onlineCpu[i], CardCount = s.Cards.Length, ExchangeCount = s.ExchangeCount,
                    Delta = result ? s.Points - s.RoundStartPoints : 0,
                    Cards = visible ? s.Cards.Select(c => c.Id).ToArray() : Array.Empty<int>(),
                    HandName = visible ? Abilities.EvaluateHand(i, s.Cards).DisplayName : "",
                    AbilityStatus = Abilities.Describe(i, Round, result) + string.Concat(bondStatuses.Where(b => b.Seat == i || b.PartnerSeat == i).Select(b => " / " + b.Name + " " + b.Describe(false))), Blackened = s.Active && Abilities.GetBlackenedUntilRound(i, Round) > 0 };
            }
            return new OnlinePokerSnapshot { Phase = onlinePhase, Step = onlineStep, Version = onlineVersion, Round = Round, MaxRounds = MaxRounds,
                Viewer = viewer, Pot = Pot, EntryFee = onlineEntry, RaiseAmount = onlineRaise, Raiser = onlineRaiser, Prize = LastPrize, Bonus = LastBonus,
                FoldWin = FoldWin, Seats = view, CanAct = can, Limit = onlinePhase == OnlinePokerPhase.Bet ? MaxBet : onlinePhase == OnlinePokerPhase.Raise ? OnlineRaiseLimit(viewer) : 0,
                SelectionLimit = OnlineSelectionLimit(viewer), AbilityCanUse = can && (mustChoose || CanUseAction(viewer, Phase, false)),
                AbilityMustChoose = mustChoose, AbilityOption = can ? OnlineOption(viewer) : "", AbilityName = Abilities.ActionRule(viewer)?.DisplayName ?? "",
                PrivateInfo = onlinePrivate[viewer] ?? "", ReverseNumbers = ReverseNumbers, ReverseRoles = ReverseRoles, Notices = onlineNotices.ToArray() };
        }
    }
}
