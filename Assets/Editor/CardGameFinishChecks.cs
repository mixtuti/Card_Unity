#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Framework.Match;
using Game.Cards;
using Game.Daifugo;
using Game.Poker;
using Game.Poker.Abilities;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>視点対応・長期戦補正・大富豪のルール通知と報酬を検証する。セーブデータは変更しない。</summary>
    public static class CardGameFinishChecks
    {
        [MenuItem("Tools/Card Games/Run Perspective and Reward Checks")]
        public static void Run()
        {
            CheckPerspective();
            var scaling = new MatchUseScaling();
            Require(scaling.Resolve(1, 4) == 1 && scaling.Resolve(1, 8) == 1 &&
                scaling.Resolve(1, 12) == 2 && scaling.Resolve(1, 16) == 2 && scaling.Resolve(1, 24) == 3,
                "8局基準の1回能力補正");
            Require(scaling.Resolve(2, 12) == 3 && scaling.Resolve(2, 24) == 6 &&
                scaling.Resolve(0, 24) == 0 && scaling.Resolve(1, 100) == 3, "有限回数・倍率上限");
            Require(new MatchUseScaling { Enabled = false }.Resolve(1, 24) == 1, "補正OFF");
            CheckDaifugoScaling(scaling);
            CheckPokerScaling(scaling);
            CheckRuleNotices();
            CheckRewardPolicy();
            Debug.Log("Card Game Perspective / Use Scaling / Rule Notices / Reward Checks: PASS");
        }

        private static void CheckPerspective()
        {
            foreach (int seats in new[] { 4, 5 })
            {
                var view = new SpectatorPerspective(seats);
                for (int focus = 0; focus < seats; focus++)
                {
                    Require(view.FocusSeat == focus && view.SeatAt(0) == focus &&
                        view.SlotOf(focus) == 0, "視点の表示位置");
                    for (int seat = 0; seat < seats; seat++)
                        Require(view.SeatAt(view.SlotOf(seat)) == seat && view.SlotOf(view.SeatAt(seat)) == seat, "席対応の逆変換");
                    view.Next();
                }
                Require(view.FocusSeat == 0, "視点が一周");
            }
        }

        private static DaifugoAbilityRule[] Definitions(params string[] ids)
        {
            var defs = DaifugoAbilityRule.Defaults();
            return ids.Select(id => Array.Find(defs, d => d.CharacterId == id)).ToArray();
        }

        private static void CheckDaifugoScaling(MatchUseScaling scaling)
        {
            var ids = new[] { "maomaolei", "bahe", "tianlu", "meimei", "panhu" };
            var defs = Definitions(ids);
            var match = new DaifugoMatch(new DaifugoRules { Rounds = 24, Abilities = true, Bonds = true },
                new System.Random(9), defs, characterIds: ids, useScaling: scaling);
            Require(match.AbilityRemaining(0) == 3 && match.AbilityRemaining(1) == 6, "大富豪の試合上限");
            Require(match.AbilityRemaining(2) == 2 && match.AbilityRemaining(3) == 1 &&
                match.AbilityRemaining(4) == null, "局内・回復・無制限は補正しない");
            Require(match.BondStatus(0).Single(b => b.Id == "reunion").Maximum == 3 &&
                match.BondStatus(4).Single(b => b.Id == "reunion").Remaining == 3, "大富豪の共有連携");
            Require(defs[0].MaxUses == 1 && defs[1].MaxUses == 2, "元能力定義は変更しない");
            var knightIds = new[] { "zhuangzhuang", "lizhi", "", "", "" };
            var knight = new DaifugoMatch(new DaifugoRules { Rounds = 24, Abilities = true, Bonds = true },
                new System.Random(9), Definitions(knightIds), characterIds: knightIds, useScaling: scaling);
            Require(knight.BondStatus(0).Single().Maximum == 1 && knight.BondStatus(0).Single().Remaining == 0,
                "初局連携は一度だけ");
        }

        private static void CheckPokerScaling(MatchUseScaling scaling)
        {
            var limited = new PokerAbilityRule { AbilityId = "finite", DisplayName = "試合上限", MaxUses = 1 };
            var recharge = new PokerAbilityRule { AbilityId = "recover", DisplayName = "休息回復", MaxUses = 1, RechargeRounds = 2 };
            var infinite = new PokerAbilityRule { AbilityId = "infinite", DisplayName = "無制限", MaxUses = 0 };
            var sets = new[] { new PokerAbilitySetData("a", "A", new[] { limited, recharge, infinite }),
                new PokerAbilitySetData("b", "B", null) };
            var bond = new PokerBondRule { BondId = "test", DisplayName = "テスト連携",
                FirstCharacterId = "a", SecondCharacterId = "b", Condition = PokerBondCondition.EitherWins, MaxUses = 2 };
            var match = new PokerMatch(maxRounds: 24, random: new System.Random(3),
                abilitySets: sets, bondRules: new[] { bond }, allCpu: true, useScaling: scaling);
            var status = match.Abilities.GetStatuses(0, match.Round, false, match.Seats);
            Require(status.Single(s => s.Id == "finite").MaxUses == 3 &&
                status.Single(s => s.Id == "recover").MaxUses == 1 &&
                status.Single(s => s.Id == "infinite").MaxUses == 0, "ポーカーの試合上限と例外");
            Require(match.Bonds.GetStatuses(match.Seats, match.Round, false).Single().MaxUses == 6, "ポーカー連携の上限");
            Require(limited.MaxUses == 1 && bond.MaxUses == 2, "元アセット非変更");
            Require(match.AllCpu && match.MaxRounds == 24, "観戦設定");
        }

        private static int H(CardRank rank) => new CardData(CardSuit.Hearts, rank).Id;
        private static int C(CardRank rank) => new CardData(CardSuit.Clubs, rank).Id;
        private static int S(CardRank rank) => new CardData(CardSuit.Spades, rank).Id;

        /// <summary>固定手札を用意して物理カードのID重複なしを維持する。Editor専用。</summary>
        private static DaifugoMatch Fixture(CardRank rank, bool guard = false)
        {
            var rules = new DaifugoRules { SevenGive = true, TenDiscard = true, ElevenBack = true, EightCut = true,
                Abilities = guard, Bonds = guard };
            var ids = new[] { "bajin", "erliang", "", "", "" };
            var m = new DaifugoMatch(rules, new System.Random(7), guard ? Definitions(ids) : null, characterIds: ids);
            int[][] hands = { new[] { H(rank), H(CardRank.Three), H(CardRank.Five) },
                new[] { S(CardRank.Two), S(CardRank.Six) }, new[] { C(CardRank.Three), C(CardRank.Ace) },
                new[] { C(CardRank.Four), C(CardRank.Two) }, new[] { C(CardRank.Five), C(CardRank.Nine) } };
            var cards = typeof(DaifugoSeat).GetField("Cards", BindingFlags.Instance | BindingFlags.NonPublic);
            var used = new HashSet<int>();
            for (int i = 0; i < hands.Length; i++)
            {
                var hand = (List<CardData>)cards.GetValue(m.Seats[i]);
                hand.Clear();
                foreach (int id in hands[i]) { Require(used.Add(id), "手札重複"); hand.Add(CardData.FromId(id)); }
            }
            var spent = (List<CardData>)typeof(DaifugoMatch).GetField("spent", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(m);
            spent.Clear(); spent.AddRange(Enumerable.Range(0, 53).Where(id => !used.Contains(id)).Select(CardData.FromId));
            typeof(DaifugoMatch).GetProperty("Turn").GetSetMethod(true).Invoke(m, new object[] { 0 });
            return m;
        }

        private static void CheckRuleNotices()
        {
            var m = Fixture(CardRank.Seven);
            Require(m.Play(0, new[] { H(CardRank.Seven) }) && m.ExtraAction == DaifugoExtraAction.Give && m.ExtraCount == 1,
                "7渡し選択が開始");
            Require(m.RuleActivations.TryTake(out var seven) && seven.AbilityId == "rule:seven" &&
                seven.ActorSeat == 0 && seven.Detail.Contains("1"), "7渡し発動通知");
            Require(m.ChooseExtra(0, new[] { H(CardRank.Three) }) && m.Seats[1].CopyHand().Any(c => c.Id == H(CardRank.Three)) &&
                !m.RuleActivations.TryTake(out _), "7渡し移動と二重通知防止");
            m = Fixture(CardRank.Ten);
            Require(m.Play(0, new[] { H(CardRank.Ten) }) && m.ExtraAction == DaifugoExtraAction.Discard &&
                m.RuleActivations.TryTake(out var ten) && ten.AbilityId == "rule:ten", "10捨て発動通知");
            Require(m.ChooseExtra(0, new[] { H(CardRank.Three) }) && m.Spent.Any(c => c.Id == H(CardRank.Three)) &&
                !m.RuleActivations.TryTake(out _), "10捨てと二重通知防止");
            m = Fixture(CardRank.Seven, true);
            Require(m.Play(0, new[] { H(CardRank.Seven) }) && m.Phase != DaifugoPhase.Choosing &&
                !m.RuleActivations.TryTake(out _), "防御が成功した7渡しは通知なし");
            m = Fixture(CardRank.Jack);
            Require(m.Play(0, new[] { H(CardRank.Jack) }) && m.BackActive &&
                m.RuleActivations.TryTake(out var eleven) && eleven.AbilityId == "rule:eleven", "11バック通知");
            m = Fixture(CardRank.Eight);
            Require(m.Play(0, new[] { H(CardRank.Eight) }) && m.LastFieldCleared &&
                m.RuleActivations.TryTake(out var eight) && eight.AbilityId == "rule:eight", "8切り通知");
        }

        private static void CheckRewardPolicy()
        {
            var policy = ScriptableObject.CreateInstance<MatchRewardPolicy>();
            try
            {
                Require(policy.Calculate(1, 5, 8) == 100 && policy.Calculate(2, 5, 8) == 80 &&
                    policy.Calculate(3, 5, 8) == 60 && policy.Calculate(4, 5, 8) == 40 &&
                    policy.Calculate(5, 5, 8) == 20, "大富豪の基本報酬");
                Require(policy.Calculate(1, 5, 4) == 50 && policy.Calculate(1, 5, 24) == 300 &&
                    policy.Calculate(3, 5, 16) == 120, "長さ別報酬");
            }
            finally { UnityEngine.Object.DestroyImmediate(policy); }
        }
        private static void Require(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("Card Game Finish Checks: FAIL / " + label);
        }
    }
}
#endif
