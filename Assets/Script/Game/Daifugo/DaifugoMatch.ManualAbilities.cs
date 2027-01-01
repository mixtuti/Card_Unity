using System;
using System.Collections.Generic;
using System.Linq;
using Game.Cards;

namespace Game.Daifugo
{
    /// <summary>主能力・副能力・反応の選択を分離する。対象番号は席・数字・ルールのいずれか。</summary>
    public enum DaifugoAbilityCommand { Primary, Secondary, GemSwap, GemClear, RuleToggle, Reaction }
    public readonly struct DaifugoAbilityOption
    {
        public readonly DaifugoAbilityCommand Command;
        public readonly int Target;
        public readonly string Label;
        public DaifugoAbilityOption(DaifugoAbilityCommand command, int target, string label)
        { Command = command; Target = target; Label = label; }
    }

    public sealed partial class DaifugoMatch
    {
        /// <summary>選択済みの実カードから、現在発動可能なコマンドだけを返す。判定は副作用なし。</summary>
        public List<DaifugoAbilityOption> GetAbilityOptions(int seat, IReadOnlyList<int> ids)
        {
            var options = new List<DaifugoAbilityOption>();
            if (seat < 0 || seat >= SeatCount || Phase != DaifugoPhase.Playing || Turn != seat || abilityStates[seat] == null || ids == null) return options;
            var state = abilityStates[seat]; var rule = state.Rule;

            bool owned = TryOwned(seat, ids, out var cards);
            bool empty = ids.Count == 0;
            bool groupOk = owned && DaifugoCardEvaluator.TryGroup(cards, out _, RunEnabled);
            var group = default(DaifugoGroup);
            if (groupOk) DaifugoCardEvaluator.TryGroup(cards, out group, RunEnabled);
            bool natural = groupOk && !group.UsesJoker && !group.IsRun;
            bool legal = owned && CanPlayCards(seat, cards);
            bool legalNatural = legal && natural;
            bool permittedOverride = !globalDemand;
            int left = seats[seat].CardCount - ids.Count;
            int next = NextActive(seat);
            bool against = fieldGroup.HasValue, single = against && fieldGroup.Value.Count == 1 && !fieldGroup.Value.JokerSingle;
            bool unlocked = SuitLockMask == 0 && !RankLocked && mixedSeat != seat && demandSeat != seat;
            int power = groupOk ? DaifugoCardEvaluator.Strength(group.Rank, EffectiveReversed(seat)) : 0;
            int fieldPower = against ? DaifugoCardEvaluator.Strength(fieldGroup.Value.Rank, EffectiveReversed(seat)) : 0;
            bool stronger = against && power > fieldPower;
            bool suitAllowed = SuitLockMask == 0 || (group.SuitMask & ~SuitLockMask) == 0;
            bool clearEight = groupOk && group.Rank == CardRank.Eight && rules.EightCut && !globalDemand;
            bool naturalSelection = owned && cards.All(c => !c.IsJoker);
            int amount = Math.Max(1, rule.Amount);

            void Add(bool condition, string label, DaifugoAbilityCommand cmd = DaifugoAbilityCommand.Primary, int target = -1)
            { if (condition) options.Add(new DaifugoAbilityOption(cmd, target, label)); }

            bool targeted = demandSeat == seat;
            if (Available(seat) && !state.ActiveUsed &&
                (!targeted || rule.Effect == DaifugoAbilityEffect.Sandstorm || rule.Effect == DaifugoAbilityEffect.Purify || legal))
            {
                switch (rule.Effect)
                {
                    case DaifugoAbilityEffect.KingDiscard:
                        Add(legalNatural && group.Rank == CardRank.King && left >= Math.Max(2, rule.Threshold), "K出札 ＋ 追加捨て"); break;
                    case DaifugoAbilityEffect.StopEight: break; // 4切りは副能力、4止めは反応。
                    case DaifugoAbilityEffect.SpadeCounter:
                        Add(permittedOverride && natural && group.Count == 1 && cards[0].Suit == CardSuit.Spades && against &&
                            (fieldGroup.Value.JokerSingle || !rules.Joker && single && fieldGroup.Value.Rank == CardRank.Two), "スペードで場を流す"); break;
                    case DaifugoAbilityEffect.Swap:
                        Add(naturalSelection && ids.Count == amount && next >= 0 && seats[next].CardCount >= Math.Max(amount, rule.Threshold) &&
                            seats[seat].CardCount >= Math.Max(amount, rule.Threshold), "次の相手と交換", target: next); break;
                    case DaifugoAbilityEffect.Trick:
                        Add(naturalSelection && ids.Count == 1 && seats[seat].CardCount <= rule.Threshold && next >= 0 &&
                            seats[next].CardCount >= Math.Max(1, rule.ExtraThreshold), "次の相手と交換（強い候補）", target: next); break;
                    case DaifugoAbilityEffect.TributeGuard:
                        Add(owned && ids.Count == Math.Max(1, rule.SecondaryAmount) && next >= 0 && seats[next].CardCount >= ids.Count,
                            "次の相手と " + ids.Count + " 枚交換", target: next); break;
                    case DaifugoAbilityEffect.SwapTarget:
                        if (naturalSelection && ids.Count == 1 && seats[seat].CardCount <= rule.Threshold)
                            for (int i = 0; i < SeatCount; i++)
                                Add(i != seat && seats[i].Rank == 0 && seats[i].CardCount > 0, "指定相手と交換", target: i);
                        break;
                    case DaifugoAbilityEffect.Pair:
                        Add(permittedOverride && natural && group.Count == 2 && single && unlocked && (stronger || group.Rank == CardRank.Two), "双尾の連携"); break;
                    case DaifugoAbilityEffect.PairThree:
                        Add(permittedOverride && natural && group.Count == 3 && against && !fieldGroup.Value.JokerSingle && !fieldGroup.Value.IsRun &&
                            fieldGroup.Value.Count <= 2 && unlocked && stronger && cards.Any(c => c.Suit == CardSuit.Hearts) &&
                            cards.Any(c => c.Suit == CardSuit.Diamonds), "赤札を含む3枚組"); break;
                    case DaifugoAbilityEffect.Flip:
                        Add(empty && single && !state.Flip && DaifugoCpu.Candidates(this, seat).Any(c => TryOwned(seat, c, out var a) && CanPlayCards(seat, a, true)),
                            "自分の次の出札だけ反転"); break;
                    case DaifugoAbilityEffect.FlipStuck:
                        Add(empty && against && seats[seat].CardCount <= rule.Threshold && !state.Flip &&
                            DaifugoCpu.LegalMoves(this, seat).Count == 0 && DaifugoCpu.Candidates(this, seat).Any(c => TryOwned(seat, c, out var a) && CanPlayCards(seat, a, true)),
                            "出札の強さを反転"); break;
                    case DaifugoAbilityEffect.HeartLock:
                        Add(legalNatural && left > 0 && SuitLockMask == 0 && group.Count == 1 && cards[0].Suit == CardSuit.Hearts && !clearEight, "ハート縛り"); break;
                    case DaifugoAbilityEffect.MidLock:
                        Add(legalNatural && left > 0 && SuitLockMask == 0 && group.Count == 1 && (int)group.Rank >= rule.Threshold && (int)group.Rank <= rule.SecondaryAmount && !clearEight, "同マーク縛り"); break;
                    case DaifugoAbilityEffect.SkipFive:
                        Add(legalNatural && group.Rank == CardRank.Five && !state.SkipUsed && left > 0, "5スキップ");
                        Add(legalNatural && group.Count == 1 && (group.Rank == CardRank.Three || group.Rank == CardRank.Four) &&
                            !state.ReverseUsed && left > 0, "進行方向反転", DaifugoAbilityCommand.Secondary); break;
                    case DaifugoAbilityEffect.Sandstorm:
                        Add(permittedOverride && against && groupOk && !group.IsRun && group.Rank == CardRank.Three && group.Count >= rule.Threshold &&
                            group.Count <= rule.SecondaryAmount, "砂嵐（場を流す）"); break;
                    case DaifugoAbilityEffect.Wild:
                        Add(permittedOverride && natural && group.Count == 1 && single && !RankLocked && mixedSeat != seat && demandSeat != seat && seats[seat].CardCount >= Math.Max(2, rule.Threshold) &&
                            !seats[seat].Cards.Any(c => c.IsJoker), "ジョーカーとして出す"); break;
                    case DaifugoAbilityEffect.Demand:
                        Add(legalNatural && !globalDemand && group.Count == 1 && !clearEight && NextActive(seat, true) >= 0 && left > 0 &&
                            (seats.Where((s,i) => i != seat && s.Rank == 0).All(s => s.CardCount <= left) ||
                            seats.Any(s => s != seats[seat] && s.Rank == 0 && s.CardCount <= rule.Threshold)) &&
                            (Reversed ^ (rules.ElevenBack && group.Rank == CardRank.Jack) ? group.Rank != CardRank.Three : group.Rank != CardRank.Two), "次の相手に数字指定"); break;
                    case DaifugoAbilityEffect.Revolt:
                        Add(legalNatural && group.Count == 3 && left > 0, "3枚革命"); break;
                    case DaifugoAbilityEffect.Split:
                    case DaifugoAbilityEffect.SplitAny:
                        Add(permittedOverride && natural && group.Count == 1 && against && !fieldGroup.Value.IsRun && !fieldGroup.Value.JokerSingle &&
                            fieldGroup.Value.Count >= 2 && stronger && suitAllowed && !RankLocked && mixedSeat != seat && demandSeat != seat &&
                            (rule.Effect == DaifugoAbilityEffect.Split ? fieldGroup.Value.Count == 2 : state.Passes >= rule.Threshold),
                            "単体で組を突破"); break;
                    case DaifugoAbilityEffect.Recycle:
                        Add(naturalSelection && ids.Count == 1 && RecycleCard(false).IsValid, "捨て札最強札と交換"); break;
                    case DaifugoAbilityEffect.Peek:
                    case DaifugoAbilityEffect.PeekCards:
                        if (empty)
                            for (int i = 0; i < SeatCount; i++)
                                Add(i != seat && seats[i].Rank == 0 && seats[i].CardCount > 0 && !state.Peeked.Contains(i), "相手を確認", target: i);
                        break;
                    case DaifugoAbilityEffect.SendSeven:
                        Add(legalNatural && group.Rank == CardRank.Seven && next >= 0 &&
                            left >= (rules.SevenGive ? group.Count : 0) + Math.Max(1, rule.Amount) + 1, "7出札 ＋ 追加渡し"); break;
                    case DaifugoAbilityEffect.Reverse:
                        Add(empty && against && !fieldGroup.Value.JokerSingle && DaifugoCpu.Candidates(this, seat).Any(c => TryOwned(seat, c, out var a) && CanPlayCards(seat, a, true)), "場の強弱を反転"); break;
                    case DaifugoAbilityEffect.Step:
                        Add(permittedOverride && natural && group.Count == 1 && single && power == fieldPower - 1 && suitAllowed && !RankLocked &&
                            mixedSeat != seat && demandSeat != seat, "1段弱い数字を出す"); break;
                    case DaifugoAbilityEffect.Bomb:
                        if (legalNatural && group.Rank == CardRank.Queen && left > 0)
                            for (int rank = 1; rank <= 13; rank++) Add(true, "Qボンバー：" + RankLabel((CardRank)rank), target: rank);
                        break;
                    case DaifugoAbilityEffect.Skip:
                        Add(legal && !group.IsRun && !clearEight && group.Count >= 2 && left > 0 && left <= rule.Threshold, "次の相手を強制パス"); break;
                    case DaifugoAbilityEffect.Undo:
                        Add(empty && against && field.Count == 1 && fieldOwner >= 0 && fieldOwner != seat &&
                            seats[fieldOwner].Rank == 0 && seats[seat].CardCount <= rule.Threshold, "場札を返却して流す"); break;
                    case DaifugoAbilityEffect.GlobalDemand:
                        Add(legalNatural && left > 0 && !against && group.Count == 1 && (int)group.Rank >= rule.Threshold &&
                            (int)group.Rank <= rule.SecondaryAmount, "全員に数字指定"); break;
                    case DaifugoAbilityEffect.SixDiscard:
                        Add(legalNatural && group.Count == 2 && group.Rank == CardRank.Six && left > 1 &&
                            seats[seat].Cards.Any(c => !c.IsJoker && !ids.Contains(c.Id)), "6のペア ＋ 弱札捨て"); break;
                    case DaifugoAbilityEffect.TripleClear:
                        Add(legalNatural && group.Count == 3 && left > 0, "場を流して単体から再開"); break;
                    case DaifugoAbilityEffect.TigerDiscard:
                        Add(legalNatural && group.Count >= 2 && DaifugoCardEvaluator.NormalStrength(group.Rank) >= 10 &&
                            group.Rank != CardRank.Two && left >= rule.Threshold &&
                            seats[seat].Cards.Any(c => !ids.Contains(c.Id) && ExtraEligible(c, rule.ExtraThreshold)), "追加捨て（3〜9）"); break;
                    case DaifugoAbilityEffect.SandBarrier:
                        bool any = rules.EightCut || rules.SevenGive || rules.TenDiscard || rules.ElevenBack;
                        Add(empty && any && sandBackup == null, "場が流れるまで特殊ルール停止");
                        Add(!any && sandBackup == null && legalNatural && group.Count == 1, "同マーク縛り"); break;
                    case DaifugoAbilityEffect.Purify:
                        Add(empty && (RevolutionActive || BackActive || SuitLockMask != 0 || RankLocked || demandSeat >= 0), "状態を1つ浄化"); break;
                }
            }
            if (!state.SecondaryTurn)
            {
                Add(rule.Effect == DaifugoAbilityEffect.StopEight && state.SecondaryUsed < rule.SecondaryLimit + state.BonusSecondaryUses &&
                    legalNatural && group.Count == 1 && group.Rank == CardRank.Four, "4切り", DaifugoAbilityCommand.Secondary);
                if (rule.Effect == DaifugoAbilityEffect.PassLead && rule.ResourceLimit > 0)
                {
                    Add(naturalSelection && ids.Count == 1 && state.Resource >= Math.Max(1, rule.ResourceCost) && RecycleCard(true).IsValid,
                        "宝珠でダイヤ交換", DaifugoAbilityCommand.GemSwap);
                    Add(empty && state.Resource >= Math.Max(1, rule.SecondaryAmount) && seats[seat].CardCount >= rule.ExtraThreshold &&
                        against, "宝珠で場を流す", DaifugoAbilityCommand.GemClear);
                }
                if (rule.Effect == DaifugoAbilityEffect.GlobalDemand && empty && state.SecondaryUsed < rule.SecondaryLimit + state.BonusSecondaryUses)
                    {
                    var current = sandBackup ?? rules;
                    bool[] enabled = { current.EightCut, current.SevenGive, current.TenDiscard, current.ElevenBack, rules.Run };
                    for (int i = 0; i < ToggleNames.Length; i++)
                        Add(true, ToggleNames[i] + (enabled[i] ? "を無効" : "を有効"), DaifugoAbilityCommand.RuleToggle, i);
                }
            }
            return options;
        }

        private static readonly string[] ToggleNames = { "8切り", "7渡し", "10捨て", "11バック", "階段" };

        private CardData RecycleCard(bool diamond) => spent.Where(c => !c.IsJoker && !field.Contains(c) &&
            (!diamond || c.Suit == CardSuit.Diamonds)).OrderByDescending(c => DaifugoCardEvaluator.Strength(c.Rank, Reversed)).ThenBy(c => c.Id).FirstOrDefault();

        /// <summary>発動時に再検証し、確定時だけ消費する。無効な選択で回数・手札は変化しない。</summary>
        public bool TryAbility(int seat, IReadOnlyList<int> ids, DaifugoAbilityCommand command, int target = -1)
        {
            if (!GetAbilityOptions(seat, ids).Any(o => o.Command == command && o.Target == target)) return false;
            var state = abilityStates[seat]; var rule = state.Rule;
            var effect = rule.Effect;
            bool secondary = command == DaifugoAbilityCommand.RuleToggle ||
                effect == DaifugoAbilityEffect.StopEight && command == DaifugoAbilityCommand.Secondary;
            ResetAction(seat);
            if (command == DaifugoAbilityCommand.GemClear || command == DaifugoAbilityCommand.GemSwap)
            {
                int cost = command == DaifugoAbilityCommand.GemClear ? rule.SecondaryAmount : rule.ResourceCost;
                if (!UseResource(seat, Math.Max(1, cost), command == DaifugoAbilityCommand.GemClear ? "宝珠で場を流す" : "宝珠で札交換", false)) return false;
                state.SecondaryTurn = true;
                if (command == DaifugoAbilityCommand.GemClear) ClearField(seat);
                else SwapSpent(seat, CardData.FromId(ids[0]), RecycleCard(true));
                return true;
            }
            if (secondary)
            {
                state.SecondaryUsed++; state.SecondaryTurn = true; state.Activations++; state.Eligible++;
                Notify(seat, command == DaifugoAbilityCommand.RuleToggle ? ToggleNames[target] + " を切替" : "4切り！", AbilityRemaining(seat));
            }
            else if (!UseAbility(seat, Detail(effect, command, target))) return false;
            if (!secondary) state.ActiveUsed = true;
            var cards = ids.Select(CardData.FromId).ToArray();
            switch (effect)
            {
                case DaifugoAbilityEffect.Swap: case DaifugoAbilityEffect.Trick: case DaifugoAbilityEffect.TributeGuard: case DaifugoAbilityEffect.SwapTarget:
                    SwapHands(seat, target, cards, effect == DaifugoAbilityEffect.Trick ? Math.Max(1, rule.ExtraThreshold) : cards.Length); return true;
                case DaifugoAbilityEffect.Recycle:
                    SwapSpent(seat, cards[0], RecycleCard(false)); return true;
                case DaifugoAbilityEffect.Flip: case DaifugoAbilityEffect.FlipStuck:
                    state.Flip = true; return true;
                case DaifugoAbilityEffect.Reverse:
                    BackActive = !BackActive; return true;
                case DaifugoAbilityEffect.Undo:
                    var card = field[0]; spent.Remove(card); seats[fieldOwner].Cards.Add(card);
                    seats[fieldOwner].Cards.Sort(DaifugoCardEvaluator.CompareCards); ClearField(seat); return true;
                case DaifugoAbilityEffect.Peek: case DaifugoAbilityEffect.PeekCards:
                    state.Peeked.Add(target);
                    if (effect == DaifugoAbilityEffect.Peek)
                    {
                        bool hasMove = DaifugoCpu.Candidates(this, target).Any(c => CanPlayFor(target, c));
                        privateReports[seat] = "席 " + (target + 1) + "：" + (hasMove ? "合法札あり" : "合法札なし");
                        if (target == NextActive(seat, true) && target != fieldOwner && field.Count > 0 &&
                            seats[target].CardCount <= rule.Threshold && !GuardEffect(target, "強制パスを防御"))
                            passed.Add(target);
                    }
                    else privateReports[seat] = "席 " + (target + 1) + "：" + string.Join(" ", seats[target].Cards.OrderBy(c => random.Next())
                        .Take(Math.Max(1, rule.Amount)).Select(CardLabel));
                    return true;
                case DaifugoAbilityEffect.Purify:
                    if (RevolutionActive) RevolutionActive = false;
                    else if (BackActive) BackActive = false;
                    else if (SuitLockMask != 0) SuitLockMask = 0;
                    else { RankLocked = globalDemand = false; demandSeat = -1; }
                    return true;
                case DaifugoAbilityEffect.SandBarrier:
                    if (cards.Length == 0)
                    { sandBackup = rules.Copy(); rules.EightCut = rules.SevenGive = rules.TenDiscard = rules.ElevenBack = false; return true; }
                    break;
                case DaifugoAbilityEffect.GlobalDemand:
                    if (command == DaifugoAbilityCommand.RuleToggle)
                    {
                        var toggled = sandBackup ?? rules;
                        switch (target)
                        {
                            case 0: toggled.EightCut = !toggled.EightCut; break;
                            case 1: toggled.SevenGive = !toggled.SevenGive; break;
                            case 2: toggled.TenDiscard = !toggled.TenDiscard; break;
                            case 3: toggled.ElevenBack = !toggled.ElevenBack; break;
                            case 4: rules.Run = !rules.Run; break;
                        }
                        return true;
                    }
                    break;
            }
            DaifugoCardEvaluator.TryGroup(cards, out var group, RunEnabled);
            if (effect == DaifugoAbilityEffect.Wild) group = new DaifugoGroup(1, CardRank.Joker, true, true);
            return PlayResolved(seat, cards, group, command, true, target);
        }

        private static string Detail(DaifugoAbilityEffect effect, DaifugoAbilityCommand command, int target)
        {
            switch (effect)
            {
                case DaifugoAbilityEffect.Flip: case DaifugoAbilityEffect.FlipStuck: return "次の自分の出札だけ強弱反転";
                case DaifugoAbilityEffect.Swap: case DaifugoAbilityEffect.Trick: case DaifugoAbilityEffect.TributeGuard:
                case DaifugoAbilityEffect.SwapTarget: return "手札交換";
                case DaifugoAbilityEffect.Peek: case DaifugoAbilityEffect.PeekCards: return "相手の情報を確認（本人のみ）";
                case DaifugoAbilityEffect.Revolt: return "3枚革命！";
                case DaifugoAbilityEffect.Wild: return "実物札をジョーカーとして出す";
                case DaifugoAbilityEffect.SkipFive: return command == DaifugoAbilityCommand.Secondary ? "進行方向反転" : "5スキップ";
                case DaifugoAbilityEffect.Demand: case DaifugoAbilityEffect.GlobalDemand: return "数字指定";
                case DaifugoAbilityEffect.Purify: return "状態を1つ解除";
                case DaifugoAbilityEffect.KingDiscard: return "K出札後に追加捨て";
                case DaifugoAbilityEffect.SpadeCounter: return "スペードで切り札を撃破";
                case DaifugoAbilityEffect.Pair: return "単体の場に同数字の2枚組";
                case DaifugoAbilityEffect.PairThree: return "単体・2枚組の場に赤札を含む3枚組";
                case DaifugoAbilityEffect.HeartLock: return "ハート縛り";
                case DaifugoAbilityEffect.MidLock: return "マーク縛り";
                case DaifugoAbilityEffect.Sandstorm: return "砂嵐で場を流す";
                case DaifugoAbilityEffect.Split: case DaifugoAbilityEffect.SplitAny: return "組の場に実物単体で対抗";
                case DaifugoAbilityEffect.Recycle: return "公開済みの最強捨て札と交換";
                case DaifugoAbilityEffect.SendSeven: return "次の相手に追加渡し";
                case DaifugoAbilityEffect.Reverse: return "場が流れるまで強弱反転";
                case DaifugoAbilityEffect.Step: return "1段弱い数字で割り込み";
                case DaifugoAbilityEffect.Bomb: return "Qボンバー：" + RankLabel((CardRank)target) + "を爆食";
                case DaifugoAbilityEffect.Skip: return "次の相手を強制パス";
                case DaifugoAbilityEffect.Undo: return "場札を返却し場を流す";
                case DaifugoAbilityEffect.SixDiscard: return "6のペアで弱い実物札を追加捨て";
                case DaifugoAbilityEffect.TripleClear: return "場を流し、次は単体から開始";
                case DaifugoAbilityEffect.TigerDiscard: return "3〜9の実物札を追加捨て";
                case DaifugoAbilityEffect.SandBarrier: return "特殊ルール停止／マーク縛り";
                default: return "能力発動！";
            }
        }

        private void SwapHands(int from, int to, CardData[] cards, int sampleCount)
        {
            var candidates = seats[to].Cards.OrderBy(c => random.Next()).Take(sampleCount).ToList();
            var incoming = candidates.OrderByDescending(c => DaifugoCardEvaluator.Strength(c.Rank, Reversed)).Take(cards.Length).ToArray();
            foreach (var card in cards) seats[from].Cards.Remove(card);
            foreach (var card in incoming) seats[to].Cards.Remove(card);
            seats[from].Cards.AddRange(incoming); seats[to].Cards.AddRange(cards);
            seats[from].Cards.Sort(DaifugoCardEvaluator.CompareCards); seats[to].Cards.Sort(DaifugoCardEvaluator.CompareCards);
        }

        private void SwapSpent(int seat, CardData offered, CardData received)
        {
            seats[seat].Cards.Remove(offered); spent.Remove(received); spent.Add(offered);
            seats[seat].Cards.Add(received); seats[seat].Cards.Sort(DaifugoCardEvaluator.CompareCards);
        }

        /// <summary>出札後の効果を処理。追加札選択は共通のキューへ登録する。</summary>
        private void ApplyManualPlay(int seat, DaifugoGroup group, CardData[] cards, DaifugoAbilityCommand command, int target)
        {
            var state = abilityStates[seat]; var rule = state.Rule;
            int left = seats[seat].CardCount;
            int next = NextActive(seat, true);
            switch (rule.Effect)
            {
                case DaifugoAbilityEffect.KingDiscard:
                    QueueExtra(DaifugoExtraAction.Discard, rule.Amount, -1, true, 0); break;
                case DaifugoAbilityEffect.StopEight:
                    if (command == DaifugoAbilityCommand.Secondary) clearAfterExtra = true; break;
                case DaifugoAbilityEffect.SpadeCounter: case DaifugoAbilityEffect.Sandstorm:
                    clearAfterExtra = true; break;
                case DaifugoAbilityEffect.Pair:
                    if (group.Rank == CardRank.Two) clearAfterExtra = true; break;
                case DaifugoAbilityEffect.HeartLock: case DaifugoAbilityEffect.MidLock: case DaifugoAbilityEffect.SandBarrier:
                    SuitLockMask = group.SuitMask; LastSuitLock = true; break;
                case DaifugoAbilityEffect.SkipFive:
                    if (command == DaifugoAbilityCommand.Secondary)
                    {
                        state.ReverseUsed = true;
                        if (ActiveCount > 2) Direction = -Direction; else skipCountAfter = 1;
                    }
                    else { state.SkipUsed = true; skipCountAfter = group.Count; }
                    break;
                case DaifugoAbilityEffect.Demand:
                    if (next >= 0)
                    {
                        int value = DaifugoCardEvaluator.NormalStrength(group.Rank) + (Reversed ? -1 : 1);
                        demandRankAfter = value >= 3 && value <= 15 ? DaifugoCardEvaluator.RankFromStrength(value) : CardRank.None;
                    }
                    break;
                case DaifugoAbilityEffect.Revolt:
                    RevolutionActive = !RevolutionActive; LastRevolution = true;
                    if (left <= rule.Threshold) clearAfterExtra = true; break;
                case DaifugoAbilityEffect.SplitAny:
                    state.Passes = 0; break;
                case DaifugoAbilityEffect.SendSeven:
                    QueueExtra(DaifugoExtraAction.Give, rule.Amount, NextActive(seat), true, 0); break;
                case DaifugoAbilityEffect.Bomb:
                    for (int i = 0; i < SeatCount; i++)
                    {
                        if (seats[i].Rank != 0 || i != seat && seats[i].CardCount <= rule.Threshold) continue;
                        var discarded = seats[i].Cards.Where(c => (int)c.Rank == target && !c.IsJoker)
                            .Take(Math.Max(0, seats[i].CardCount - 1)).ToArray();
                        foreach (var discard in discarded) { seats[i].Cards.Remove(discard); spent.Add(discard); }
                    }
                    break;
                case DaifugoAbilityEffect.Skip:
                    ForceSkip(seat, Math.Max(1, rule.Amount)); break;
                case DaifugoAbilityEffect.GlobalDemand:
                    globalDemand = RankLocked = true; LastRankLock = true; break;
                case DaifugoAbilityEffect.SixDiscard:
                    var weak = seats[seat].Cards.Where(c => !c.IsJoker).OrderBy(c => DaifugoCardEvaluator.Strength(c.Rank, Reversed))
                        .Take(Math.Min(Math.Max(0, left - 1), Math.Max(0, rule.Amount))).ToArray();
                    foreach (var discard in weak) { seats[seat].Cards.Remove(discard); spent.Add(discard); }
                    break;
                case DaifugoAbilityEffect.TripleClear:
                    singleLeadAfterClear = clearAfterExtra = true; break;
                case DaifugoAbilityEffect.TigerDiscard:
                    QueueExtra(DaifugoExtraAction.Discard, rule.Amount, -1, true, Math.Max(3, rule.ExtraThreshold)); break;
            }
        }
    }
}
