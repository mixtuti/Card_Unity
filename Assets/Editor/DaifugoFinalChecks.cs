#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Framework.Abilities;
using Framework.Match;
using Game.Cards;
using Game.Daifugo;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>全連携の定義・代表的な効果・CPU進行をセーブ変更なしで検査。</summary>
    public static class DaifugoFinalChecks
    {
        [MenuItem("Tools/Card Games/Daifugo/Run Final Checks")]
        public static void Run()
        {
            var rules = DaifugoBondRule.Defaults();
            var definitions = DaifugoAbilityRule.Defaults();
            var ids = new HashSet<string>(definitions.Select(d => d.CharacterId));
            Require(rules.Length == 32 && rules.Select(b => b.Id).Distinct().Count() == rules.Length &&
                rules.All(b => ids.Contains(b.FirstCharacterId) && ids.Contains(b.SecondCharacterId) &&
                    b.FirstCharacterId != b.SecondCharacterId), "連携32組のキャラID");
            var playback = new MatchPlaybackController { Paused = true, Speed = 2 };
            playback.Delay(0, 2);
            Require(!playback.Ready(10), "観戦停止");
            playback.Paused = false;
            Require(!playback.Ready(.5f) && playback.Ready(1f), "観戦速度");

            // 貔貅の絆：強い実物単体に続く追加捨て、共有ではなく各1回。
            var match = Fixture("tianlu", "bixie", new[] { H(CardRank.Jack), H(CardRank.Three), H(CardRank.Five) },
                new[] { S(CardRank.Two), S(CardRank.Six) });
            Require(match.BondStatus(0).Single().Remaining == 1 && match.CanPlay(0, new[] { H(CardRank.Jack) }), "連携プレビュー");
            Require(match.Play(0, new[] { H(CardRank.Jack) }) && match.Seats[0].CardCount == 1 &&
                match.BondStatus(0).Single().Remaining == 0 && match.BondStatus(1).Single().Remaining == 1,
                "個別連携消費・追加捨て");
            Require(match.Activations.TryTake(out var notice) && notice.IsBond && notice.PartnerSeat == 1 &&
                notice.AbilityId == "bond:brothers" && notice.Usage.After == 0, "二人カットイン通知");
            Conservation(match, 53);

            // 龍猫兄弟：7渡しを防ぐ。送り主の手札はそのまま。
            match = Fixture("bajin", "erliang", new[] { H(CardRank.Seven), H(CardRank.King), H(CardRank.Five) },
                new[] { S(CardRank.Two), S(CardRank.Six) }, true);
            Require(match.Play(0, new[] { H(CardRank.Seven) }) && match.Phase != DaifugoPhase.Choosing &&
                match.Seats[0].CardCount == 2 && match.Seats[1].CardCount == 2 &&
                match.BondStatus(1).Single().Remaining == 0 && match.BondStatus(0).Single().Remaining == 1, "渡し札防御");
            Conservation(match, 53);

            // 双尾と幻狐：第1局だけの追加回数。残量の別管理。
            match = Fixture("hetao", "meimei", new[] { H(CardRank.Jack), H(CardRank.Three) },
                new[] { S(CardRank.Two), S(CardRank.Six) });
            Require(match.AbilityRemaining(0) == 3 && match.AbilityRemaining(1) == 2 &&
                match.BondStatus(0).Single().Remaining == 0 && match.BondStatus(1).Single().Remaining == 0, "第1局の追加回数");

            // 山神の見守り：発動通知に相手の札を載せず、本人だけの報告に載せる。
            match = Fixture("dafa", "xiaoshanque", new[] { H(CardRank.Eight), H(CardRank.Nine), H(CardRank.Three) },
                new[] { S(CardRank.Two), S(CardRank.Six) });
            Require(match.Play(0, new[] { H(CardRank.Eight) }) && match.Turn == 0 &&
                match.Play(0, new[] { H(CardRank.Nine) }), "見守り2回出札");
            Require(match.Activations.TryTake(out var watch) && watch.AbilityId == "bond:watchBird" &&
                !watch.Detail.Contains("♠") && match.TakePrivateReport(1) == null &&
                match.TakePrivateReport(0).Contains(DaifugoMatch.CardLabel(CardData.FromId(S(CardRank.Two)))), "見守り非公開");
            Conservation(match, 53);

            // 共有型：決着時に双方へ加点し、次局でも残量は復元されない。
            match = Fixture("fuzai", "hetao", new[] { H(CardRank.Three) }, new[] { S(CardRank.Six) });
            Require(match.Play(0, new[] { H(CardRank.Three) }) && match.Seats[0].Rank == 1, "共有条件の1位");
            for (int step = 0; match.Phase != DaifugoPhase.RoundResult && step < 200; step++)
            {
                int seat = match.Turn;
                var cards = DaifugoCpu.Choose(match, seat);
                Require(cards.Length > 0 ? match.Play(seat, cards) : match.Pass(seat), "共有条件のCPU決着");
            }
            Require(match.Phase == DaifugoPhase.RoundResult && match.BondPoints(0) == 1 && match.BondPoints(1) == 1 &&
                match.BondStatus(0).Single().Remaining == 0 && match.BondStatus(1).Single().Remaining == 0,
                "共有連携の双方加点・残量");
            Require(match.Advance() && match.BondStatus(0).Single().Remaining == 0, "連携は局をまたいで消費維持");

            // 固有能力OFFなら連携も成立しない。固有能力だけONでも連携OFFを尊重。
            match = new DaifugoMatch(new DaifugoRules { Abilities = false, Bonds = true }, new System.Random(1),
                characterIds: new[] { "tianlu", "bixie" });
            Require(match.BondStatus(0).Count == 0, "固有能力OFF時");
            match = new DaifugoMatch(new DaifugoRules { Abilities = true, Bonds = false }, new System.Random(1),
                characterIds: new[] { "tianlu", "bixie" });
            Require(match.BondStatus(0).Count == 0, "連携OFF時");

            int actions = 0;
            var seen = new HashSet<string>();
            // 各ペアを必ず参加させ、席0もCPUとして最後まで進行させる。
            for (int seed = 0; seed < rules.Length * 2; seed++)
            {
                var pair = rules[seed % rules.Length];
                var random = new System.Random(4000 + seed);
                var selection = new[] { pair.FirstCharacterId, pair.SecondCharacterId }.Concat(
                    definitions.Where(d => d.CharacterId != pair.FirstCharacterId && d.CharacterId != pair.SecondCharacterId)
                        .OrderBy(_ => random.Next()).Take(3).Select(d => d.CharacterId)).ToArray();
                if (seed >= rules.Length) Array.Reverse(selection);
                var selected = selection.Select(id => Array.Find(definitions, d => d.CharacterId == id)).ToArray();
                var settings = new DaifugoRules { Abilities = true, Bonds = true, Rounds = 3, Joker = (seed & 1) == 0,
                    Run = (seed & 2) == 0, SuitLock = (seed & 4) == 0, RankLock = (seed & 8) == 0,
                    Exchange = true, Fall = true, ElevenBack = true, SevenGive = true, TenDiscard = true,
                    EightCut = (seed & 16) == 0 };
                match = new DaifugoMatch(settings, random, selected, rules, selection);
                for (int round = 1; round <= settings.Rounds; round++)
                {
                    int steps = 0;
                    Conservation(match, settings.Joker ? 53 : 52);
                    while (match.Phase != DaifugoPhase.RoundResult)
                    {
                        Require(++steps < 1000 && match.Phase != DaifugoPhase.Finished, "CPU進行停止 seed=" + seed + " round=" + round);
                        int actor = match.Turn;
                        Require(actor >= 0 && actor < 5 && match.Seats[actor].Rank == 0, "CPU席");
                        bool ok;
                        if (match.Phase == DaifugoPhase.Exchanging) ok = match.ExchangeCards(actor, match.ChooseExchange(actor));
                        else if (match.Phase == DaifugoPhase.Choosing) ok = match.ChooseExtra(actor, DaifugoCpu.ChooseExtra(match, actor));
                        else if (match.Phase == DaifugoPhase.Reaction) ok = match.React(actor, DaifugoCpu.ChooseReaction(match, actor));
                        else if (DaifugoCpu.TryChooseAbility(match, actor, out var chosen, out var option))
                            ok = match.TryAbility(actor, chosen, option.Command, option.Target);
                        else
                        {
                            var normal = DaifugoCpu.Choose(match, actor);
                            ok = normal.Length == 0 ? match.Pass(actor) : match.Play(actor, normal);
                        }
                        Require(ok, "CPU合法手 seed=" + seed + " / " + selection[actor] + " / " + match.Phase);
                        Conservation(match, settings.Joker ? 53 : 52);
                        Drain(match, seen);
                        for (int i = 0; i < 5; i++) match.TakePrivateReport(i);
                    }
                    Drain(match, seen);
                    Require(match.FinishOrder.Count == 5 && match.FinishOrder.Distinct().Count() == 5, "重複順位");
                    Require(match.Seats.Sum(s => s.RoundPoints) == 10 + match.Seats.Sum(s => s.BonusPoints), "連携加点");
                    for (int i = 0; i < 5; i++)
                        foreach (var bond in match.BondStatus(i))
                        {
                            var mate = match.BondStatus(bond.PartnerSeat).Single(b => b.Id == bond.Id);
                            Require(bond.Remaining >= 0 && bond.Remaining <= bond.Maximum &&
                                (!bond.Shared || bond.Remaining == mate.Remaining), "連携残量");
                            Require(bond.Eligible == bond.Activations + bond.Blocked, "連携統計");
                        }
                    actions += steps;
                    Require(match.Advance(), "局進行");
                }
                Require(match.Phase == DaifugoPhase.Finished, "最終結果");
            }
            Debug.Log("Daifugo Final Checks: PASS / 64 CPU matches / " + actions + " actions / 自然発動連携 " + seen.Count + "/32");
            Debug.Log("自然発動未確認（条件未成立の場合あり）: " + string.Join(", ", rules.Where(b => !seen.Contains("bond:" + b.Id)).Select(b => b.DisplayName)));
        }

        private static void Drain(DaifugoMatch match, HashSet<string> seen)
        {
            while (match.Activations.TryTake(out var n))
                if (n.IsBond)
                {
                    Require(n.PartnerSeat != n.ActorSeat && n.PartnerSeat >= 0 && n.PartnerSeat < 5 &&
                        n.Usage != null && n.Usage.After >= 0, "連携通知");
                    if (n.AbilityId == "bond:watchBird") Require(!n.Detail.Contains("♠") && !n.Detail.Contains("♥") &&
                        !n.Detail.Contains("♦") && !n.Detail.Contains("♣"), "先読み非公開");
                    seen.Add(n.AbilityId);
                }
        }

        private static int H(CardRank rank) => new CardData(CardSuit.Hearts, rank).Id;
        private static int S(CardRank rank) => new CardData(CardSuit.Spades, rank).Id;
        private static int C(CardRank rank) => new CardData(CardSuit.Clubs, rank).Id;
        private static DaifugoMatch Fixture(string a, string b, int[] first, int[] second, bool give = false)
        {
            var defs = DaifugoAbilityRule.Defaults();
            var ids = new[] { a, b, "", "", "" };
            var m = new DaifugoMatch(new DaifugoRules { Abilities = true, Bonds = true, SevenGive = give },
                new System.Random(1), ids.Select(id => Array.Find(defs, d => d.CharacterId == id)).ToArray(), characterIds: ids);
            int[][] hands = { first, second, new[] { C(CardRank.Three), C(CardRank.Ace) },
                new[] { C(CardRank.Four), C(CardRank.Two) }, new[] { C(CardRank.Five), C(CardRank.Nine) } };
            var set = new HashSet<int>();
            var cards = typeof(DaifugoSeat).GetField("Cards", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i < 5; i++)
            {
                var hand = (List<CardData>)cards.GetValue(m.Seats[i]); hand.Clear();
                foreach (int id in hands[i]) { Require(set.Add(id), "fixture重複"); hand.Add(CardData.FromId(id)); }
            }
            var spent = (List<CardData>)typeof(DaifugoMatch).GetField("spent", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(m);
            spent.Clear(); spent.AddRange(Enumerable.Range(0, 53).Where(id => !set.Contains(id)).Select(CardData.FromId));
            typeof(DaifugoMatch).GetProperty("Turn").GetSetMethod(true).Invoke(m, new object[] { 0 });
            Conservation(m, 53);
            return m;
        }
        private static void Conservation(DaifugoMatch match, int total)
        {
            var cards = match.Seats.SelectMany(s => s.CopyHand()).Concat(match.Spent).Select(c => c.Id).ToArray();
            Require(cards.Length == total && cards.Distinct().Count() == total, "実カード保存則");
        }
        private static void Require(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("Daifugo Final Checks: FAIL / " + label);
        }
    }
}
#endif
