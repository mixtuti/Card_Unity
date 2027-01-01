#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Game.Cards;
using Game.Daifugo;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>UnityのUIに依存しない大富豪の回帰チェック。保存データを変更しない。</summary>
    public static class DaifugoRuleChecks
    {
        [MenuItem("Tools/Card Games/Daifugo/Run Rule Checks")]
        public static void Run()
        {
            CheckGroups();
            CheckPassing();
            CheckSpecialMoves();
            CheckLocalRules();
            CheckRankRules();
            int games = 0, actions = 0;
            for (int mask = 0; mask < 16; mask++)
                for (int seed = 0; seed < 12; seed++)
                {
                    var rules = new DaifugoRules
                    {
                        Rounds = 3, Joker = (mask & 1) != 0, Revolution = (mask & 2) != 0,
                        EightCut = (mask & 4) != 0, SpadeThree = (mask & 8) != 0
                    };
                    var match = new DaifugoMatch(rules, new System.Random(seed));
                    int last = -1;
                    for (int round = 1; round <= rules.Rounds; round++)
                    {
                        Require(match.Round == round, "局数");
                        if (round == 1)
                            Require(match.Seats[match.Turn].CopyHand().Any(c => c.Rank == CardRank.Three && c.Suit == CardSuit.Diamonds), "ダイヤ3開始");
                        else Require(match.Turn == last, "前局最下位から開始");
                        Require(!match.Reversed && match.Field.Count == 0, "局の初期化");
                        CheckConservation(match);
                        int steps = 0;
                        while (match.Phase == DaifugoPhase.Playing)
                        {
                            Require(++steps <= 500, "進行が停止していない");
                            int actor = match.Turn;
                            Require(match.Seats[actor].Rank == 0 && !match.HasPassed(actor), "有効な手番");
                            int[] ids = DaifugoCpu.Choose(match, actor);
                            int before = match.Spent.Count;
                            bool reverseBefore = match.Reversed;
                            if (ids.Length == 0)
                            {
                                Require(match.CanPass(actor) && match.Pass(actor), "合法パス");
                                Require(match.Spent.Count == before, "パスの保存性");
                            }
                            else
                            {
                                Require(match.CanPlay(actor, ids), "CPU合法手");
                                Require(match.Play(actor, ids), "提出");
                                Require(match.Spent.Count == before + ids.Length, "提出枚数");
                                Require(match.Reversed == (reverseBefore ^ (rules.Revolution && ids.Length == 4)), "革命状態");
                            }
                            if (match.LastFieldCleared) Require(match.Field.Count == 0, "場クリア");
                            CheckConservation(match);
                        }
                        Require(match.Phase == DaifugoPhase.RoundResult, "局終了");
                        Require(match.FinishOrder.Count == 5 && match.FinishOrder.Distinct().Count() == 5, "順位重複なし");
                        Require(match.Seats.Select(s => s.Rank).OrderBy(r => r).SequenceEqual(new[] { 1, 2, 3, 4, 5 }), "順位確定");
                        Require(match.Seats.Sum(s => s.Points) == round * 10, "累計順位点");
                        Require(match.Seats.Sum(s => s.RoundPoints) == 10, "局順位点");
                        last = match.FinishOrder[4];
                        Require(match.Advance(), "次局");
                        actions += steps;
                    }
                    Require(match.Phase == DaifugoPhase.Finished && !match.Advance(), "終局と二重精算防止");
                    games++;
                }
            Debug.Log("Daifugo Rule Checks: PASS / " + games + " matches / " + actions + " actions");
        }

        private static CardData Card(CardSuit suit, CardRank rank) => new CardData(suit, rank);
        private static CardData Joker => CardData.FromId(CardData.JokerId);

        private static void CheckGroups()
        {
            var three = Card(CardSuit.Spades, CardRank.Three);
            var two = Card(CardSuit.Hearts, CardRank.Two);
            var ace = Card(CardSuit.Clubs, CardRank.Ace);
            Require(DaifugoCardEvaluator.TryGroup(new[] { ace }, out var field), "1枚");
            Require(DaifugoCardEvaluator.CanBeat(new[] { two }, field, false, true), "2>A");
            Require(!DaifugoCardEvaluator.CanBeat(new[] { three }, field, false, true), "3<A");
            Require(DaifugoCardEvaluator.CanBeat(new[] { three }, field, true, true), "革命3>A");
            Require(!DaifugoCardEvaluator.CanBeat(new[] { two }, field, true, true), "革命2<A");
            Require(!DaifugoCardEvaluator.TryGroup(new[] { three, ace }, out _), "異数字不可");
            Require(!DaifugoCardEvaluator.TryGroup(new[] { three, three }, out _), "同一ID不可");
            Require(!DaifugoCardEvaluator.TryGroup(new[] { Joker, Joker }, out _), "ジョーカー重複不可");
            Require(DaifugoCardEvaluator.TryGroup(new[] { three, Joker }, out var pair) &&
                pair.Count == 2 && pair.Rank == CardRank.Three && pair.UsesJoker, "ジョーカー代用");
            Require(!DaifugoCardEvaluator.CanBeat(new[] { two }, pair, false, true), "枚数一致");
            Require(DaifugoCardEvaluator.TryGroup(new[] { Joker }, out field), "単独ジョーカー");
            Require(DaifugoCardEvaluator.CanBeat(new[] { three }, field, false, true), "スペ3返し");
            Require(DaifugoCardEvaluator.CanBeat(new[] { three }, field, true, true), "革命中スペ3返し");
            Require(!DaifugoCardEvaluator.CanBeat(new[] { three }, field, false, false), "スペ3 OFF");
            Require(!DaifugoCardEvaluator.CanBeat(new[] { Card(CardSuit.Diamonds, CardRank.Three) }, field, false, true), "他の3は不可");
        }

        private static void CheckPassing()
        {
            var match = new DaifugoMatch(new DaifugoRules { EightCut = false }, new System.Random(42));
            int starter = match.Turn;
            int id = match.Seats[starter].CopyHand()[0].Id;
            Require(!match.Pass(starter), "空場パス不可");
            Require(!match.Play(starter, new[] { id, id }), "重複提出拒否");
            Require(!match.Play((starter + 1) % 5, new[] { id }), "手番外拒否");
            Require(match.Spent.Count == 0, "不正操作で状態を変えない");
            Require(match.Play(starter, new[] { id }), "開始札");
            for (int i = 0; i < 4; i++)
            {
                int seat = match.Turn;
                Require(seat != starter && match.Pass(seat), "全員パス");
                if (i < 3) Require(match.HasPassed(seat), "パス状態維持");
            }
            Require(match.Turn == starter && match.Field.Count == 0 && match.LastFieldCleared, "場の提出者から再開");
            for (int i = 0; i < 5; i++) Require(!match.HasPassed(i), "パスリセット");
        }

        /// <summary>合法な初期手札が見つかるseedを探索し、特殊ルールの実処理を直接検証する。</summary>
        private static void CheckSpecialMoves()
        {
            bool eight = false, four = false, spade = false;
            for (int seed = 0; seed < 2000 && !(eight && four && spade); seed++)
            {
                var match = new DaifugoMatch(new DaifugoRules(), new System.Random(seed));
                int actor = match.Turn;
                var hand = match.Seats[actor].CopyHand();
                if (!eight && hand.Any(c => c.Rank == CardRank.Eight))
                {
                    int id = hand.First(c => c.Rank == CardRank.Eight).Id;
                    Require(match.Play(actor, new[] { id }) && match.LastEightCut &&
                        match.LastFieldCleared && match.Turn == actor, "8切りの手番維持");
                    eight = true; continue;
                }
                var group = hand.Where(c => !c.IsJoker).GroupBy(c => c.Rank).FirstOrDefault(g => g.Count() == 4);
                if (!four && group != null)
                {
                    Require(match.Play(actor, group.Select(c => c.Id).ToArray()) &&
                        match.Reversed && match.LastRevolution, "4枚革命");
                    four = true; continue;
                }
                if (!spade && hand.Any(c => c.IsJoker))
                {
                    Require(match.Play(actor, new[] { CardData.JokerId }), "ジョーカー提出");
                    while (match.Field.Count > 0)
                    {
                        int turn = match.Turn;
                        var three = match.Seats[turn].CopyHand().FirstOrDefault(c => c.Suit == CardSuit.Spades && c.Rank == CardRank.Three);
                        if (three.IsValid)
                        {
                            Require(match.Play(turn, new[] { three.Id }) && match.LastSpadeReturn &&
                                match.LastFieldCleared && match.Turn == turn, "スペ3返しで場クリア");
                            spade = true; break;
                        }
                        Require(match.Pass(turn), "ジョーカーにパス");
                    }
                }
            }
            Require(eight && four && spade, "特殊ルールの検証ケース");
        }

        /// <summary>新規ルールの組判定と全ルール併用時のCPU進行・カード保存性を確認する。</summary>
        private static void CheckLocalRules()
        {
            var h3 = Card(CardSuit.Hearts, CardRank.Three);
            var h4 = Card(CardSuit.Hearts, CardRank.Four);
            var h5 = Card(CardSuit.Hearts, CardRank.Five);
            var h6 = Card(CardSuit.Hearts, CardRank.Six);
            var c5 = Card(CardSuit.Clubs, CardRank.Five);
            Require(!DaifugoCardEvaluator.TryGroup(new[] { h3, h4, h5 }, out _), "階段 OFF");
            Require(DaifugoCardEvaluator.TryGroup(new[] { h3, Joker, h5 }, out var run, true) &&
                run.IsRun && run.Rank == CardRank.Three, "ジョーカー階段");
            Require(DaifugoCardEvaluator.CanBeat(new[] { h4, h5, h6 }, run, false, true, true), "階段比較");
            Require(!DaifugoCardEvaluator.CanBeat(new[] { h4, h5, h6 }, run, true, true, true), "革命階段比較");
            Require(!DaifugoCardEvaluator.TryGroup(new[] { h3, h4, c5 }, out _, true), "混合マーク階段不可");
            Require(DaifugoCardEvaluator.TryGroup(new[] { h4 }, out var single), "縛りの場札");
            Require(DaifugoCardEvaluator.CanBeat(new[] { h5 }, single, false, true, true, single.SuitMask, true), "両縛り合法");
            Require(!DaifugoCardEvaluator.CanBeat(new[] { c5 }, single, false, true, true, single.SuitMask, true), "マーク縛り違反");
            Require(!DaifugoCardEvaluator.CanBeat(new[] { h6 }, single, false, true, true, single.SuitMask, true), "数字縛り違反");
            bool gave = false, discarded = false, backed = false, locked = false, rankLocked = false;
            // 旧ルールと追加ルールの組み合わせを固定seedで走らせる。
            for (int seed = 0; seed < 48; seed++)
            {
                var rules = new DaifugoRules { Rounds = 2, Run = true, SuitLock = true, RankLock = true,
                    ElevenBack = true, SevenGive = true, TenDiscard = true };
                var match = new DaifugoMatch(rules, new System.Random(seed));
                for (int round = 0; round < rules.Rounds; round++)
                {
                    int steps = 0;
                    while (match.Phase == DaifugoPhase.Playing || match.Phase == DaifugoPhase.Choosing)
                    {
                        Require(++steps < 500, "追加ルール進行停止なし");
                        int actor = match.Turn;
                        if (match.Phase == DaifugoPhase.Choosing)
                        {
                            int target = match.ExtraTarget, spent = match.Spent.Count;
                            int count = match.ExtraCount;
                            int before = target >= 0 ? match.Seats[target].CardCount : 0;
                            bool give = match.ExtraAction == DaifugoExtraAction.Give;
                            Require(!match.CanPass(actor) && !match.CanChoose(actor, Array.Empty<int>()), "追加選択中の不正入力拒否");
                            int[] ids = DaifugoCpu.ChooseExtra(match, actor);
                            Require(ids.Length == count && match.ChooseExtra(actor, ids), "追加選択確定");
                            if (give)
                            {
                                Require(match.Seats[target].CardCount == before + count && match.Spent.Count == spent, "7渡し保存");
                                gave = true;
                            }
                            else
                            {
                                Require(match.Spent.Count == spent + count, "10捨て保存");
                                discarded = true;
                            }
                        }
                        else
                        {
                            int[] ids = DaifugoCpu.Choose(match, actor);
                            Require(ids.Length == 0 ? match.Pass(actor) : match.Play(actor, ids), "追加ルールCPU合法手");
                            backed |= match.LastElevenBack; locked |= match.LastSuitLock; rankLocked |= match.LastRankLock;
                        }
                        Require(match.Reversed == (match.RevolutionActive ^ match.BackActive), "強さ反転");
                        if (match.LastFieldCleared)
                            Require(!match.BackActive && match.SuitLockMask == 0 && !match.RankLocked, "流れによる一時効果解除");
                        CheckConservation(match);
                    }
                    Require(match.Phase == DaifugoPhase.RoundResult && match.FinishOrder.Count == 5, "追加ルール局終了");
                    Require(match.Advance(), "追加ルール次局");
                }
            }
            Require(gave && discarded && backed && locked && rankLocked, "新規効果の発生ケース");
        }

        /// <summary>前局階級、交換の所有権、都落ち、能力の回数制限をゲーム進行で検査。</summary>
        private static void CheckRankRules()
        {
            bool fell = false, protectedFall = false, tributeProtected = false;
            for (int mode = 0; mode < 3; mode++)
                for (int seed = 0; seed < 16; seed++)
                {
                    var settings = new DaifugoRules { Rounds = 3, Exchange = true, Fall = true,
                        Abilities = mode != 0, SevenGive = true, TenDiscard = true, ElevenBack = true };
                    var rule = mode == 1 ? new DaifugoAbilityRule { CharacterId = "test", DisplayName = "Test",
                        Effect = DaifugoAbilityEffect.FallGuard, MaxUses = 1, MatchLimited = true, Threshold = 0 } :
                        new DaifugoAbilityRule { CharacterId = "test", DisplayName = "Test",
                        Effect = DaifugoAbilityEffect.TributeGuard, MaxUses = 1, Amount = 1 };
                    var match = new DaifugoMatch(settings, new System.Random(seed),
                        Enumerable.Repeat(rule, DaifugoMatch.SeatCount).ToArray());
                    int[] previous = null;
                    for (int round = 1; round <= settings.Rounds; round++)
                    {
                        if (previous == null) Require(match.Phase == DaifugoPhase.Playing, "初局は階級交換なし");
                        else
                        {
                            for (int i = 0; i < previous.Length; i++)
                                Require(match.Seats[previous[i]].PreviousRank == i + 1, "前局順位引き継ぎ");
                            int pair = 0;
                            while (match.Phase == DaifugoPhase.Exchanging)
                            {
                                int high = match.ExchangeHigh, low = match.ExchangeLow, count = match.ExchangeCount;
                                Require(high == previous[pair] && low == previous[4 - pair] && count == 2 - pair, "交換相手と枚数");
                                int[] selected = match.ChooseExchange(high), receipt = match.TributeIds();
                                int[] strongest = match.Seats[low].CopyHand().OrderByDescending(c => DaifugoCardEvaluator.NormalStrength(c.Rank))
                                    .ThenByDescending(c => c.Id).Select(c => c.Id).ToArray();
                                Require(receipt.SequenceEqual(strongest.Skip(mode == 2 ? 1 : 0).Take(count)), "強札供出と保護");
                                Require(!match.CanPass(high) && !match.CanPlay(high, selected) &&
                                    !match.CanExchange(low, selected), "交換中の不正操作拒否");
                                int highCount = match.Seats[high].CardCount, lowCount = match.Seats[low].CardCount;
                                Require(match.ExchangeCards(high, selected), "階級交換");
                                Require(match.Seats[high].CardCount == highCount && match.Seats[low].CardCount == lowCount &&
                                    receipt.All(id => match.Seats[high].CopyHand().Any(c => c.Id == id)) &&
                                    selected.All(id => match.Seats[low].CopyHand().Any(c => c.Id == id)), "交換後の所有権");
                                if (mode == 2)
                                {
                                    Require(match.AbilityRemaining(low) == 0 && match.AbilityActivationCount(low) == 1, "強札保護回数");
                                    tributeProtected = true;
                                }
                                CheckConservation(match);
                                pair++;
                            }
                            Require(pair == 2 && match.Turn == previous[4], "2組交換後に大貧民が先手");
                        }
                        int steps = 0;
                        while (match.Phase == DaifugoPhase.Playing || match.Phase == DaifugoPhase.Choosing)
                        {
                            Require(++steps < 600, "階級ルールで進行停止なし");
                            int actor = match.Turn;
                            if (match.Phase == DaifugoPhase.Choosing)
                                Require(match.ChooseExtra(actor, DaifugoCpu.ChooseExtra(match, actor)), "追加操作");
                            else
                            {
                                var ids = DaifugoCpu.Choose(match, actor);
                                Require(ids.Length == 0 ? match.Pass(actor) : match.Play(actor, ids), "階級ルールCPU合法手");
                            }
                            if (match.LastFallenSeat >= 0)
                            {
                                int seat = match.LastFallenSeat;
                                Require(seat == previous[0] && match.Seats[seat].Fallen && match.Seats[seat].Rank == 5 &&
                                    match.Seats[seat].CardCount == 0, "都落ち確定と捨て札移動");
                                fell = true;
                            }
                            while (match.Activations.TryTake(out var notice))
                                if (notice.Detail.Contains("都落ち"))
                                {
                                    Require(mode == 1 && match.AbilityRemaining(notice.ActorSeat) == 0 &&
                                        !match.Seats[notice.ActorSeat].Fallen, "都落ち回避と試合回数制限");
                                    protectedFall = true;
                                }
                            CheckConservation(match);
                        }
                        Require(match.FinishOrder.Count == 5 && match.FinishOrder.Distinct().Count() == 5, "都落ち込み順位");
                        if (match.FallenSeat >= 0) Require(match.FinishOrder[4] == match.FallenSeat, "都落ち最下位");
                        Require(match.Seats.Sum(x => x.RoundPoints) == 10, "順位点保存");
                        previous = match.FinishOrder.ToArray();
                        Require(match.Advance(), "階級ルール次局");
                    }
                }
            Require(fell && protectedFall && tributeProtected, "都落ち・回避・供出保護の実例");
        }

        private static void CheckConservation(DaifugoMatch match)
        {
            var ids = new HashSet<int>();
            foreach (var seat in match.Seats)
                foreach (var card in seat.CopyHand()) Require(ids.Add(card.Id), "手札の重複");
            foreach (var card in match.Spent) Require(ids.Add(card.Id), "提出済み札の重複");
            Require(ids.Count == (match.JokerEnabled ? 53 : 52), "全カードの保存");
            foreach (var card in match.Field) Require(match.Spent.Contains(card), "場札は提出済み札に含まれる");
        }

        private static void Require(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("Daifugo Rule Checks: FAIL / " + label);
        }
    }
}
#endif
