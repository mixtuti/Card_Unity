using System;
using Framework.Abilities;
using Game.Poker;
using Game.Poker.Abilities;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>残量の表示が実試合の状態と一致することを確認する。保存ファイルには触れない。</summary>
    public static class PokerAbilityStatusChecks
    {
        /// <summary>有限使用回数、休止・回復、表示専用参照、蓄積の消費をまとめて確認する。</summary>
        [MenuItem("Tools/Poker/Run Ability Status Checks")]
        public static void Run()
        {
            CheckRecharge();
            CheckPreviewAndResource();
            CheckAutomaticResource();
            Debug.Log("Poker Ability Status Checks: PASS");
        }

        /// <summary>自動発動の残量、休止、回復のタイミングと通知のスナップショットを検証する。</summary>
        private static void CheckRecharge()
        {
            var rule = new PokerAbilityRule
            {
                AbilityId = "test", DisplayName = "Test", Condition = PokerAbilityCondition.Loss,
                MaxUses = 2, CooldownRounds = 1, RechargeRounds = 1,
                Effects = new[] { new PokerAbilityEffect { Points = 1 } }
            };
            var match = Create(rule);
            var initial = match.Abilities.GetStatuses(0, 1, false)[0];
            Require(initial.RemainingUses == 2 && initial.CooldownRemaining == 0, "初期残量");
            Require(match.Bet(1) && match.Fold(), "第1局");
            var result = match.Abilities.GetStatuses(0, 1, true)[0];
            Require(result.RemainingUses == 1 && result.CooldownRemaining == 1 && result.Note == "今局使用済み", "消費・休止");
            Require(match.Activations.TryTake(out var first) && first.Usage.Before == 2 && first.Usage.After == 1, "消費通知");
            Require(initial.RemainingUses == 2, "過去のスナップショット不変");
            Require(match.Advance(), "第2局開始");
            Require(match.Abilities.GetStatuses(0, 2, false)[0].CooldownRemaining == 1, "休止中");
            Require(match.Bet(1) && match.Fold() && !match.Activations.TryTake(out _), "休止中の発動なし");
            Require(match.Advance() && match.Abilities.GetStatuses(0, 3, false)[0].CooldownRemaining == 0, "休止解除");
            Require(match.Bet(1) && match.Fold(), "第3局");
            result = match.Abilities.GetStatuses(0, 3, true)[0];
            Require(result.RemainingUses == 0 && result.RecoveryRound == 5, "回数切れと回復予約");
            Require(match.Activations.TryTake(out var exhausted) && exhausted.Kind == AbilityNotificationKind.Activation, "最後の消費通知");
            Require(match.Advance() && match.Abilities.GetStatuses(0, 4, false)[0].RemainingUses == 0, "回復前");
            Require(match.Bet(1) && match.Fold() && match.Advance(), "第5局開始");
            result = match.Abilities.GetStatuses(0, 5, false)[0];
            Require(result.RemainingUses == 1 && result.RecoveryRound == 0 && result.Note == "今局回復", "回復済み");
            Require(match.Activations.TryTake(out var recovery) && recovery.Kind == AbilityNotificationKind.Recovery &&
                recovery.Usage.Before == 0 && recovery.Usage.After == 1 && !match.Activations.TryTake(out _), "回復通知一回");
            Require(rule.MaxUses == 2 && rule.CooldownRounds == 1, "元設定不変");
        }

        /// <summary>表示専用の可否判定が統計を変えず、任意能力の蓄積消費が通知と一致することを検証する。</summary>
        private static void CheckPreviewAndResource()
        {
            var rule = new PokerAbilityRule
            {
                AbilityId = "gems", Action = PokerAbilityAction.PeekDeck, ActionAmount = 1,
                CounterLimit = 2, ActionCounterCost = 2, MaxUses = 1
            };
            var match = Create(rule);
            for (int i = 1; i <= 2; i++)
            {
                Require(match.Bet(1) && !match.CanPreviewHumanAbility && match.Fold(), "蓄積の準備");
                Require(match.Abilities.GetStatuses(0, i, true)[0].Progress.Contains("宝珠 " + i + "/2"), "蓄積の表示");
                Require(match.Activations.TryTake(out var gain) && gain.Kind == AbilityNotificationKind.ResourceGain &&
                    gain.Usage.ResourceBefore == i - 1 && gain.Usage.ResourceAfter == i && !match.Activations.TryTake(out _),
                    "蓄積通知一回");
                Require(!match.Abilities.Records[0].Activated && match.Abilities.Records[0].ResourceGained == 1, "発動と蓄積統計の分離");
                Require(match.Advance(), "次局");
            }
            Require(match.Bet(1) && match.CanPreviewHumanAbility, "蓄積後の任意発動可否");
            Require(match.UseHumanAbility(Array.Empty<int>()), "任意発動");
            Require(match.Activations.TryTake(out var action) && action.Usage.Before == 1 && action.Usage.After == 0 &&
                action.Usage.ResourceBefore == 2 && action.Usage.ResourceAfter == 0 && action.Detail == "山札の情報を確認" && !string.IsNullOrEmpty(match.AbilityPrivateInfo) &&
                !action.Detail.Contains(match.AbilityPrivateInfo), "任意発動の消費通知");
            Require(match.Abilities.GetStatuses(0, 3, false)[0].Progress.Contains("宝珠 0/2"), "発動直後の蓄積");
            Require(match.Fold() && match.Abilities.Records[0].ResourceSpent == 2, "消費統計");
            // 発動可能な局面で、表示専用の参照を繰り返しても機会を記録しない。
            rule.ActionCounterCost = 0;
            match = Create(rule);
            Require(match.Bet(1), "表示専用参照の準備");
            for (int i = 0; i < 10; i++)
                Require(match.CanPreviewHumanAbility && match.Abilities.GetStatuses(0, 1, false)[0].RemainingUses == 1, "表示専用の参照");
            Require(match.Fold() && !match.Abilities.Records[0].Eligible && !match.Abilities.Records[0].Activated, "参照による統計変更なし");
        }

        /// <summary>自動能力の蓄積消費と、その局の新規蓄積を混同しないことを検証する。</summary>
        private static void CheckAutomaticResource()
        {
            var rule = new PokerAbilityRule
            {
                AbilityId = "gems", Condition = PokerAbilityCondition.Metric, Metric = PokerAbilityMetric.Counters,
                Minimum = 2, CounterLimit = 2, SpendCounterOnSettlement = true,
                Effects = new[] { new PokerAbilityEffect { Points = 1 } }
            };
            var match = Create(rule);
            for (int i = 1; i <= 2; i++)
            {
                Require(match.Bet(1) && match.Fold(), "自動能力の蓄積");
                Require(match.Activations.TryTake(out var gain) && gain.Kind == AbilityNotificationKind.ResourceGain &&
                    gain.Usage.ResourceBefore == i - 1 && gain.Usage.ResourceAfter == i && !match.Activations.TryTake(out _),
                    "自動能力の蓄積通知");
                Require(match.Advance(), "次局");
            }
            Require(match.Bet(1) && match.Fold(), "自動発動");
            Require(match.Activations.TryTake(out var action) && action.Usage.Before == null && action.Usage.ResourceBefore == 2 &&
                action.Usage.ResourceAfter == 0, "自動消費通知");
            Require(match.Activations.TryTake(out var refill) && refill.Kind == AbilityNotificationKind.ResourceGain &&
                refill.Usage.ResourceBefore == 0 && refill.Usage.ResourceAfter == 1 && !match.Activations.TryTake(out _),
                "消費と再蓄積の通知順");
            var snapshot = match.Abilities.GetStatuses(0, 3, true)[0];
            Require(snapshot.MaxUses == 0 && snapshot.RemainingUses == null && snapshot.Progress.Contains("宝珠 1/2"), "無制限・精算後の再蓄積");
        }

        /// <summary>テスト専用の固定乱数で、外部アセット不要の試合を開始する。</summary>
        private static PokerMatch Create(PokerAbilityRule rule) =>
            new PokerMatch(100, 6, false, false, false, new System.Random(17),
                new[] { new PokerAbilitySetData("tubaoshu", "Test", new[] { rule }) });

        /// <summary>失敗したチェックをConsoleの例外で知らせる。</summary>
        private static void Require(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException("Poker Ability Status Check failed: " + label);
        }
    }
}
