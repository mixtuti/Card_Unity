using System;
using Game.Poker;
using Game.Poker.Abilities;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>実際の試合ロジックで能力精算を検証する。統計ファイルは変更しない。</summary>
    public static class PokerAbilityChecks
    {
        /// <summary>発動条件・回数制限・休止・0点復活・再描画による重複防止を検査する。</summary>
        [MenuItem("Tools/Poker/Run Ability Checks")]
        public static void Run()
        {
            var rule = new PokerAbilityRule
            {
                AbilityId = "refund", DisplayName = "Test", Condition = PokerAbilityCondition.Loss,
                MaxUses = 2, CooldownRounds = 1,
                Effects = new[] { new PokerAbilityEffect { Type = PokerAbilityEffectType.RefundPaid, RefundPercent = 100 } }
            };
            var sets = new[] { new PokerAbilitySetData("test", "Test", new[] { rule }) };
            var match = new PokerMatch(30, 6, false, false, false, new System.Random(17), sets);
            var baseline = new PokerMatch(30, 6, false, false, false, new System.Random(17));
            int expectedDelta = 0;
            for (int round = 1; round <= 6; round++)
            {
                Require(match.Bet(1) && baseline.Bet(1), "参加料");
                Require(match.Fold() && baseline.Fold(), "フォールド");
                PokerAbilityRoundRecord result = match.Abilities.Records[0];
                bool expected = round == 1 || round == 3;
                Require(result.Eligible && result.Activated == expected && result.Blocked == !expected, "条件・回数・休止：局" + round);
                if (expected) expectedDelta++;
                Require(match.Seats[0].Points == baseline.Seats[0].Points + expectedDelta, "点数差");
                int before = match.Seats[0].Points;
                match.Abilities.ApplySettlement(round, match.Seats);
                Require(match.Seats[0].Points == before, "同一局の重複発動防止");
                Require(match.Advance() && baseline.Advance(), "次局");
            }

            // 参加料で0点になった人も、能力によって脱落前に復帰できる。
            rule = new PokerAbilityRule
            {
                AbilityId = "revive", Condition = PokerAbilityCondition.PointsAtMost, ConditionValue = 0, MaxUses = 1,
                Effects = new[] { new PokerAbilityEffect { Points = 8 } }
            };
            sets = new[] { new PokerAbilitySetData("test", "Test", new[] { rule }) };
            match = new PokerMatch(1, 2, false, false, false, new System.Random(17), sets);
            Require(match.Bet(1) && match.Fold(), "復活準備");
            Require(match.Seats[0].Points == 8 && match.Abilities.Records[0].Activated, "0点復帰");
            Require(match.Advance() && match.Phase == PokerPhase.Bet, "脱落回避");

            rule = new PokerAbilityRule
            {
                AbilityId = "loss", Condition = PokerAbilityCondition.Participation,
                Effects = new[] { new PokerAbilityEffect { Points = -100 } }
            };
            sets = new[] { new PokerAbilitySetData("test", "Test", new[] { rule }) };
            match = new PokerMatch(2, 2, false, false, false, new System.Random(17), sets);
            Require(match.Bet(1) && match.Fold(), "減点準備");
            Require(match.Seats[0].Points == 0 && match.Abilities.Records[0].SelfDelta == -1, "0点下限・実際の減少量");
            rule = new PokerAbilityRule
            {
                AbilityId = "recharge", Condition = PokerAbilityCondition.Loss, MaxUses = 1, RechargeRounds = 1,
                Effects = new[] { new PokerAbilityEffect { Points = 1 } }
            };
            sets = new[] { new PokerAbilitySetData("test", "Test", new[] { rule }) };
            match = new PokerMatch(30, 4, true, false, false, new System.Random(17), sets);
            for (int round = 1; round <= 4; round++)
            {
                Require(match.Bet(1) && match.Fold(), "回復テスト準備");
                Require(match.Abilities.Records[0].Activated == (round % 2 == 1), "1局休止後の1回復");
                Require(match.Advance(), "回復テスト次局");
            }
            rule = new PokerAbilityRule
            {
                AbilityId = "draw_limit", Condition = PokerAbilityCondition.Win,
                LimitNormalDraw = true, NormalDrawLimit = 1
            };
            sets = new[] { new PokerAbilitySetData("test", "Test", new[] { rule }) };
            match = new PokerMatch(30, 2, true, false, false, new System.Random(17), sets);
            Require(match.Bet(1), "交換制限準備");
            var hand = match.Seats[0].CopyHand();
            Require(!match.Exchange(new[] { hand[0].Id, hand[1].Id }), "交換制限超過拒否");
            Require(match.Exchange(new[] { hand[0].Id }), "1枚交換");
            Debug.Log("Poker Ability Checks: PASS");
        }

        /// <summary>条件が成立しない場合は検査を中止する。</summary>
        /// <param name="condition">検査条件</param>
        /// <param name="label">検査内容</param>
        private static void Require(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException("Poker Ability Check failed: " + label);
        }
    }
}
