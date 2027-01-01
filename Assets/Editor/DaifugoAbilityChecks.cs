#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Framework.Abilities;
using Game.Cards;
using Game.Daifugo;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>大富豪の能力、局面遷移、カード保存則を検査する。EasySaveデータは変更しない。</summary>
    public static class DaifugoAbilityChecks
    {
        [MenuItem("Tools/Card Games/Daifugo/Run Ability Checks")]
        public static void Run()
        {
            var defs = DaifugoAbilityRule.Defaults();
            Require(defs.Length == 48 && defs.Select(d => d.CharacterId).Distinct().Count() == 48 &&
                defs.All(d => d.Effect != DaifugoAbilityEffect.None && !string.IsNullOrEmpty(d.Description)), "48キャラ定義");
            CheckManualDiscard();
            CheckStopEight();
            CheckSwap();
            CheckResource();
            CheckGuard();
            CheckSkip();
            CheckPrivatePeek();
            CheckRuleToggle();
            CheckMigration();
            int actions = 0, games = 0;
            var activated = new HashSet<string>();
            var rng = new System.Random(16031);
            // 各キャラを順に出場させ、ルールON/OFFを切り替えながらCPUの全局進行を検査する。
            for (int seed = 0; seed < 72; seed++)
            {
                var rules = new DaifugoRules { Abilities = true, Rounds = 4, Joker = (seed & 1) == 0,
                    Run = (seed & 2) == 0, SuitLock = (seed & 4) == 0, RankLock = (seed & 8) == 0,
                    Exchange = true, Fall = true, ElevenBack = (seed & 16) == 0,
                    SevenGive = true, TenDiscard = true, EightCut = (seed & 32) == 0 };
                var others = defs.Where(d => d.CharacterId != defs[seed % defs.Length].CharacterId)
                    .OrderBy(d => rng.Next()).Take(4);
                var selected = new[] { defs[seed % defs.Length] }.Concat(others).ToArray();
                var match = new DaifugoMatch(rules, new System.Random(seed + 100), selected);
                for (int round = 1; round <= rules.Rounds; round++)
                {
                    int steps = 0;
                    CheckConservation(match);
                    while (match.Phase != DaifugoPhase.RoundResult)
                    {
                        Require(++steps <= 1000, "手番停止 / seed=" + seed + " / round=" + round);
                        int actor = match.Turn;
                        Require(actor >= 0 && actor < DaifugoMatch.SeatCount && match.Seats[actor].Rank == 0,
                            "手番の有効性");
                        bool accepted;
                        if (match.Phase == DaifugoPhase.Exchanging)
                            accepted = match.ExchangeCards(actor, match.ChooseExchange(actor));
                        else if (match.Phase == DaifugoPhase.Choosing)
                            accepted = match.ChooseExtra(actor, DaifugoCpu.ChooseExtra(match, actor));
                        else if (match.Phase == DaifugoPhase.Reaction)
                            accepted = match.React(actor, DaifugoCpu.ChooseReaction(match, actor));
                        else if (DaifugoCpu.TryChooseAbility(match, actor, out var ids, out var option))
                            accepted = match.TryAbility(actor, ids, option.Command, option.Target);
                        else
                        {
                            var normal = DaifugoCpu.Choose(match, actor);
                            accepted = normal.Length == 0 ? match.Pass(actor) : match.Play(actor, normal);
                        }
                        Require(accepted, "合法なCPU行動 / " + selected[actor].CharacterId + " / " + match.Phase);
                        CheckConservation(match);
                        while (match.Activations.TryTake(out AbilityActivation notice))
                        {
                            Require(notice.ActorSeat >= 0 && notice.ActorSeat < DaifugoMatch.SeatCount && notice.Round == round, "通知の席・局");
                            if (!notice.IsProgress) activated.Add(selected[notice.ActorSeat].CharacterId);
                        }
                        match.TakePrivateReport(actor);
                    }
                    Require(match.FinishOrder.Count == 5 && match.FinishOrder.Distinct().Count() == 5, "重複順位なし");
                    Require(match.Seats.Sum(s => s.RoundPoints) == 10 + match.Seats.Sum(s => s.BonusPoints), "順位点");
                    Require(match.Advance(), "次局");
                    actions += steps;
                }
                Require(match.Phase == DaifugoPhase.Finished && !match.Advance(), "終局");
                games++;
            }
            Debug.Log("Daifugo Ability Checks: PASS / " + games + " matches / " + actions +
                " actions / 発動確認キャラ " + activated.Count + "/48（ランダム試合の発動数）");
            var missing = defs.Where(d => !activated.Contains(d.CharacterId)).Select(d => d.CharacterId).ToArray();
            if (missing.Length > 0) Debug.Log("ランダム試合で未発動（条件付き・故障とは限りません）: " + string.Join(", ", missing));
        }

        private static int C(CardSuit suit, CardRank rank) => new CardData(suit, rank).Id;
        private static int H(CardRank rank) => C(CardSuit.Hearts, rank);
        private static int S(CardRank rank) => C(CardSuit.Spades, rank);
        private static int D(CardRank rank) => C(CardSuit.Diamonds, rank);
        private static int L(CardRank rank) => C(CardSuit.Clubs, rank);

        /// <summary>Editor内でのみ明示的な手札を設定。指定されなかった実カードは捨て札に置く。</summary>
        private static DaifugoMatch Fixture(string[] ids, int[][] hands, DaifugoRules rules = null)
        {
            rules = rules ?? new DaifugoRules { Abilities = true, Joker = true, EightCut = true };
            rules.Abilities = true;
            var defs = DaifugoAbilityRule.Defaults();
            var match = new DaifugoMatch(rules, new System.Random(123), ids.Select(id => Array.Find(defs, d => d.CharacterId == id)).ToArray());
            var cardsField = typeof(DaifugoSeat).GetField("Cards", BindingFlags.Instance | BindingFlags.NonPublic);
            var spentField = typeof(DaifugoMatch).GetField("spent", BindingFlags.Instance | BindingFlags.NonPublic);
            var used = new HashSet<int>();
            for (int i = 0; i < hands.Length; i++)
            {
                var cards = (List<CardData>)cardsField.GetValue(match.Seats[i]); cards.Clear();
                foreach (int id in hands[i])
                {
                    Require(used.Add(id), "fixture 重複");
                    cards.Add(CardData.FromId(id));
                }
            }
            var spent = (List<CardData>)spentField.GetValue(match);
            spent.Clear(); spent.AddRange(Enumerable.Range(0, rules.Joker ? 53 : 52).Where(id => !used.Contains(id)).Select(CardData.FromId));
            typeof(DaifugoMatch).GetProperty("Turn").GetSetMethod(true).Invoke(match, new object[] { 0 });
            CheckConservation(match); return match;
        }

        private static int[][] Hands(int[] first, int[] second) => new[] { first, second,
            new[] { L(CardRank.Three), L(CardRank.Ace) }, new[] { L(CardRank.Four), L(CardRank.Two) }, new[] { L(CardRank.Five), L(CardRank.Nine) } };

        private static string[] Ids(string first, string second = "") => new[] { first, second, "", "", "" };

        private static void CheckManualDiscard()
        {
            var match = Fixture(Ids("tianlu"), Hands(new[] { H(CardRank.King), H(CardRank.Three), H(CardRank.Five) }, new[] { S(CardRank.Two) }));
            int[] king = { H(CardRank.King) };
            Require(match.GetAbilityOptions(0, king).Any() && match.AbilityRemaining(0) == 2, "能力プレビューで未消費");
            Require(!match.TryAbility(0, new[] { H(CardRank.Three) }, DaifugoAbilityCommand.Primary), "条件外拒否");
            Require(match.TryAbility(0, king, DaifugoAbilityCommand.Primary) && match.AbilityRemaining(0) == 1 &&
                match.Phase == DaifugoPhase.Choosing && match.ExtraCount == 1, "K＋追加捨て");
            Require(match.ChooseExtra(0, new[] { H(CardRank.Three) }) && match.Seats[0].CardCount == 1, "最後の1枚保護");
            CheckConservation(match);
        }

        private static void CheckStopEight()
        {
            var match = Fixture(Ids("", "zhuangzhuang"), Hands(new[] { H(CardRank.Eight), H(CardRank.King) },
                new[] { H(CardRank.Four), S(CardRank.Four), S(CardRank.Two) }));
            Require(match.Play(0, new[] { H(CardRank.Eight) }) && match.Phase == DaifugoPhase.Reaction && match.Turn == 1, "4止め反応待ち");
            Require(!match.CanReact(1, new[] { S(CardRank.Two) }), "4以外で反応不可");
            Require(match.React(1, new[] { H(CardRank.Four), S(CardRank.Four) }) && match.Field.Count == 2 &&
                match.FieldOwner == 1 && match.AbilityActivationCount(1) == 1 && !match.LastFieldCleared, "4を新たな場札にする");
            CheckConservation(match);
            var decline = Fixture(Ids("", "zhuangzhuang"), Hands(new[] { H(CardRank.Eight), H(CardRank.King) }, new[] { H(CardRank.Four), S(CardRank.Two) }));
            Require(decline.Play(0, new[] { H(CardRank.Eight) }) && decline.React(1, Array.Empty<int>()) &&
                decline.Turn == 0 && decline.Field.Count == 0 && decline.AbilityActivationCount(1) == 0, "反応見送り");
        }

        private static void CheckSwap()
        {
            var match = Fixture(Ids("sibuxiang"), Hands(new[] { H(CardRank.Three), H(CardRank.King) }, new[] { S(CardRank.Two) }));
            Require(match.TryAbility(0, new[] { H(CardRank.Three) }, DaifugoAbilityCommand.Primary, 1), "四不像交換");
            Require(match.Seats[0].CopyHand().Any(c => c.Id == S(CardRank.Two)) && match.Seats[1].CopyHand().Single().Id == H(CardRank.Three) &&
                match.AbilityRemaining(0) == 1 && match.Turn == 0, "交換の所有権・消費");
            Require(!match.TryAbility(0, new[] { H(CardRank.King) }, DaifugoAbilityCommand.Primary, 1), "同一手番の再発動拒否");
            CheckConservation(match);
        }

        private static void CheckResource()
        {
            var match = Fixture(Ids("tubaoshu"), Hands(new[] { D(CardRank.Eight), D(CardRank.Five), H(CardRank.King), H(CardRank.Six) }, new[] { S(CardRank.Two) }));
            Require(match.Play(0, new[] { D(CardRank.Eight) }) && match.Turn == 0 && match.AbilityResource(0) == 1 &&
                match.AbilityGained(0) == 1, "宝珠獲得");
            Require(match.Activations.TryTake(out var gain) && gain.Kind == AbilityNotificationKind.ResourceGain &&
                gain.Usage.ResourceAfter == 1, "獲得カットイン通知");
            Require(match.TryAbility(0, new[] { H(CardRank.Six) }, DaifugoAbilityCommand.GemSwap) &&
                match.AbilityResource(0) == 0 && match.AbilityResourceSpent(0) == 1 && match.AbilityRemaining(0) == 1, "宝珠消費は主能力と独立");
            CheckConservation(match);
            var star = Fixture(Ids("", "liuxing"), Hands(new[] { S(CardRank.Two), H(CardRank.King) },
                new[] { H(CardRank.Three), H(CardRank.Five) }));
            Require(star.Play(0, new[] { S(CardRank.Two) }) && star.Pass(1) && star.AbilityResource(1) == 1, "パスで星獲得");
            CheckConservation(star);
        }

        private static void CheckGuard()
        {
            var match = Fixture(Ids("", "hundun"), Hands(new[] { H(CardRank.Seven), H(CardRank.Five), H(CardRank.King) },
                new[] { S(CardRank.Two), S(CardRank.Six) }), new DaifugoRules { Abilities = true, SevenGive = true });
            Require(match.Play(0, new[] { H(CardRank.Seven) }) && match.Phase == DaifugoPhase.Playing &&
                match.Seats[0].CardCount == 2 && match.Seats[1].CardCount == 2 && match.AbilityRemaining(1) == 1, "受取防御は選択前、札の移動なし");
            CheckConservation(match);
        }

        private static void CheckSkip()
        {
            var match = Fixture(Ids("erliang"), Hands(new[] { H(CardRank.Five), H(CardRank.King) },
                new[] { S(CardRank.Two), S(CardRank.Six) }));
            Require(match.TryAbility(0, new[] { H(CardRank.Five) }, DaifugoAbilityCommand.Primary) &&
                match.Turn == 2 && !match.HasPassed(1), "5スキップは場からの強制パスではない");
            CheckConservation(match);
        }

        private static void CheckPrivatePeek()
        {
            var match = Fixture(Ids("putao"), Hands(new[] { H(CardRank.Five), H(CardRank.King) }, new[] { S(CardRank.Two), S(CardRank.Six) }));
            Require(match.TryAbility(0, Array.Empty<int>(), DaifugoAbilityCommand.Primary, 1), "私的確認");
            Require(match.Activations.TryTake(out var notice) && !notice.Detail.Contains("♠"), "公開通知への非公開札混入なし");
            Require(!string.IsNullOrEmpty(match.TakePrivateReport(0)) && match.TakePrivateReport(1) == null, "確認結果は発動者のみ");
            Require(match.AbilityRemaining(0) == 2, "確認回数");
        }

        private static void CheckRuleToggle()
        {
            var match = Fixture(Ids("dafa"), Hands(new[] { H(CardRank.Eight), H(CardRank.King) }, new[] { S(CardRank.Two) }));
            Require(match.TryAbility(0, Array.Empty<int>(), DaifugoAbilityCommand.RuleToggle, 0) && !match.EightCutEnabled, "副能力のルール改定");
            Require(match.AbilityRemaining(0) == 2 && match.TryAbility(0, new[] { H(CardRank.Eight) }, DaifugoAbilityCommand.Primary) &&
                match.GlobalDemandActive && match.Field.Count == 1 && match.AbilityRemaining(0) == 1, "副能力と主能力の分離・数字指定");
            CheckConservation(match);
        }

        private static void CheckMigration()
        {
            var old = new DaifugoAbilityRule { CharacterId = "fuzai", Effect = DaifugoAbilityEffect.FinishBonus, Amount = 9 };
            var obsolete = new DaifugoAbilityRule { CharacterId = "suanni", Effect = DaifugoAbilityEffect.PassCountClear };
            var merged = DaifugoAbilityRule.MergeDefaults(new[] { old, obsolete });
            Require(merged.Length == 48 && merged.Single(d => d.CharacterId == "fuzai").Amount == 9 &&
                merged.Single(d => d.CharacterId == "suanni").Effect == DaifugoAbilityEffect.SplitAny, "Inspector既存値の移行");
        }

        private static void CheckConservation(DaifugoMatch match)
        {
            var physical = match.Seats.SelectMany(s => s.CopyHand()).Concat(match.Spent).Select(c => c.Id).ToArray();
            Require(physical.Length == (match.JokerEnabled ? 53 : 52) && physical.Distinct().Count() == physical.Length,
                "物理カード枚数・重複");
            Require(match.Field.All(c => match.Spent.Any(s => s.Id == c.Id)), "場札は公開済み札に含まれる");
            foreach (var seat in match.Seats) Require(seat.Rank >= 0 && seat.Rank <= 5, "順位範囲");
        }

        private static void Require(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("Daifugo Ability Checks: FAIL / " + label);
        }
    }
}
#endif
