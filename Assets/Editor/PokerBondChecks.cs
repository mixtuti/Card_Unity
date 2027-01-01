using System;
using System.Collections.Generic;
using Framework.Abilities;
using Game.Poker;
using Game.Poker.Abilities;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>ポーカー連携と演出通知の一意性を、実行可能なEditorメニューで検証する。</summary>
    public static class PokerBondChecks
    {
        /// <summary>プリセット、一致ペア、初期補正、回数制限、複数同時発動、無効設定を検査する。</summary>
        [MenuItem("Tools/Poker/Run Bond Checks")]
        public static void Run()
        {
            PokerBondRule[] presets = PokerBondPresets.Create();
            var ids = new HashSet<string>();
            foreach (PokerBondRule rule in presets)
                Require(ids.Add(rule.BondId) && !string.IsNullOrEmpty(rule.FirstCharacterId) && !string.IsNullOrEmpty(rule.SecondCharacterId), "連携IDまたはキャラクターID");
            Require(presets.Length == 32, "プリセット数");
            Require(BondPairResolver.TryResolve(new[] { "mu", "fuzai", "xiangtai" }, "mu", "xiangtai", out int first, out int second)
                && first == 0 && second == 2, "IDによる席特定");
            Require(!BondPairResolver.TryResolve(new[] { "mu", "fuzai" }, "mu", "xiangtai", out _, out _), "欠けた相手の除外");

            CheckStartModifier(presets);
            CheckSettlement();
            CheckAbilityNotifications();
            CheckPresets(presets);
            Debug.Log("Poker Bond Checks: PASS (32 presets / pair / modifier / queue / usage / disabled / ability notification / preset smoke)");
        }

        /// <summary>試合開始時の補正が元アセットを変更せず、一度だけ通知されることを確認する。</summary>
        private static void CheckStartModifier(PokerBondRule[] presets)
        {
            var extra = new PokerAbilityRule { AbilityId = "extra_draw", DisplayName = "追加交換", MaxUses = 2, Action = PokerAbilityAction.ExtraDraw };
            var purify = new PokerAbilityRule { AbilityId = "purify", DisplayName = "厄払い", CooldownRounds = 2 };
            var settings = new[]
            {
                new PokerAbilitySetData("zhuangzhuang", "壮壮", new[] { extra }),
                new PokerAbilitySetData("lizhi", "荔枝", new[] { purify })
            };
            var match = new PokerMatch(100, 2, false, false, false, new System.Random(2), settings, presets);
            Require(match.Abilities.GetStatuses(0, 1, false)[0].RemainingUses == 3, "追加使用回数");
            Require(extra.MaxUses == 2 && purify.CooldownRounds == 2, "元設定を保持");
            Require(match.Bonds.GetStatuses(match.Seats, 1, false)[0].Note == "適用済み", "開始時補正の表示");
            Require(match.Activations.TryTake(out AbilityActivation activation) && activation.IsBond &&
                activation.AbilityId == "bond:knight" && activation.Detail.Contains("休止期間-1局") && activation.Usage == null, "初期補正通知");
            Require(!match.Activations.TryTake(out _), "初期補正通知の重複");
        }

        /// <summary>実試合を進めて同一席の複数連携が独立して発動することを検査する。</summary>
        private static void CheckSettlement()
        {
            var settings = new[]
            {
                new PokerAbilitySetData("mu", "牧", null),
                new PokerAbilitySetData("xiangtai", "翔太", null),
                new PokerAbilitySetData("fuzai", "福仔", null)
            };
            // テストでは偶然の役に依存しないよう実物マーク条件を0枚に設定する。
            var rules = new[]
            {
                new PokerBondRule { BondId = "first", DisplayName = "一", FirstCharacterId = "mu", SecondCharacterId = "xiangtai",
                    Condition = PokerBondCondition.BothSuit, CardMinimum = 0, Points = 2, MaxUses = 1, RequireUnfolded = false },
                new PokerBondRule { BondId = "second", DisplayName = "二", FirstCharacterId = "mu", SecondCharacterId = "fuzai",
                    Condition = PokerBondCondition.BothSuit, CardMinimum = 0, Points = 1, MaxUses = 2, RequireUnfolded = false },
                new PokerBondRule { BondId = "missing", DisplayName = "未成立", FirstCharacterId = "mu", SecondCharacterId = "none",
                    Condition = PokerBondCondition.BothSuit, CardMinimum = 0, Points = 8 }
            };
            var match = new PokerMatch(100, 3, false, false, false, new System.Random(4), settings, rules);
            var control = new PokerMatch(100, 3, false, false, false, new System.Random(4), settings, null);
            PlayRound(match);
            PlayRound(control);
            Require(match.Bonds.Records.Count == 2, "成立ペア2組");
            Require(control.Bonds.Records.Count == 0, "連携無効");
            Require(match.Seats[0].Points - control.Seats[0].Points == 3 &&
                match.Seats[1].Points - control.Seats[1].Points == 2 &&
                match.Seats[2].Points - control.Seats[2].Points == 1, "独立した加点");
            Require(match.Activations.TryTake(out AbilityActivation one) && one.AbilityId == "bond:first", "1件目の通知");
            Require(match.Activations.TryTake(out AbilityActivation two) && two.AbilityId == "bond:second" &&
                !match.Activations.TryTake(out _), "順番・通知一回");
            var status = match.Bonds.GetStatuses(match.Seats, 1, true);
            Require(status.Count == 2 && status[0].RemainingUses == 0 && status[1].RemainingUses == 1, "連携の共有残量");
            Require(one.Usage.Before == 1 && one.Usage.After == 0 && two.Usage.Before == 2 && two.Usage.After == 1, "連携の消費通知");
            int points = match.Seats[0].Points;
            match.Bonds.ApplySettlement(match.Round, match.Seats);
            Require(points == match.Seats[0].Points && !match.Activations.TryTake(out _), "再精算防止");
            Require(match.Advance(), "次局");
            PlayRound(match);
            Require(match.Bonds.Records[0].Blocked && !match.Bonds.Records[0].Activated &&
                match.Bonds.Records[1].Activated, "連携ごとの発動回数");
            Require(match.Activations.TryTake(out AbilityActivation later) && later.AbilityId == "bond:second" &&
                !match.Activations.TryTake(out _), "2局目の通知");
        }

        /// <summary>任意発動通知には先読み内容が含まれず、自動発動とは重複しないことを確認する。</summary>
        private static void CheckAbilityNotifications()
        {
            var peek = new PokerAbilityRule { AbilityId = "peek", DisplayName = "先読み", Action = PokerAbilityAction.PeekDeck, ActionAmount = 1 };
            var bonus = new PokerAbilityRule { AbilityId = "bonus", DisplayName = "加点", Condition = PokerAbilityCondition.Participation,
                Effects = new[] { new PokerAbilityEffect { Type = PokerAbilityEffectType.Points, Target = PokerAbilityTarget.Self, Points = 1 } } };
            var sets = new[] { new PokerAbilitySetData("test", "TEST", new[] { peek, bonus }) };
            var match = new PokerMatch(100, 2, false, false, false, new System.Random(12), sets);
            Require(match.Bet(1) && match.UseHumanAbility(Array.Empty<int>()), "任意能力実行");
            Require(match.Activations.TryTake(out AbilityActivation action) && action.AbilityId == "peek" &&
                !action.IsBond && action.Detail == "山札の情報を確認" && !string.IsNullOrEmpty(match.AbilityPrivateInfo) &&
                !action.Detail.Contains(match.AbilityPrivateInfo), "先読み通知と非公開情報の分離");
            Require(!match.Activations.TryTake(out _), "任意能力の重複通知なし");
            Require(!match.UseHumanAbility(Array.Empty<int>()), "同局の再使用不可");
            Require(match.Exchange(Array.Empty<int>()), "通常交換");
            if (match.Phase == PokerPhase.AfterExchange) Require(match.FinishExchange(), "交換終了");
            Require(match.Phase == PokerPhase.Result, "固有能力精算");
            Require(match.Activations.TryTake(out AbilityActivation automatic) && automatic.AbilityId == "bonus" &&
                !automatic.IsBond && !match.Activations.TryTake(out _), "自動発動を1回だけ通知");
        }

        /// <summary>全連携の条件分岐を実試合で通し、得点・通知・使用数の整合性を検査する。</summary>
        private static void CheckPresets(PokerBondRule[] presets)
        {
            foreach (PokerBondRule rule in presets)
            {
                if (rule.Condition == PokerBondCondition.StartModifier) continue;
                var sets = new[] { new PokerAbilitySetData(rule.FirstCharacterId, "A", null),
                    new PokerAbilitySetData(rule.SecondCharacterId, "B", null) };
                var match = new PokerMatch(100, 5, true, false, false, new System.Random(20), sets, new[] { rule });
                int count = 0;
                for (int round = 1; round <= 5; round++)
                {
                    PlayRound(match);
                    Require(match.Bonds.Records.Count == 1, rule.BondId + " 記録");
                    PokerBondRoundRecord record = match.Bonds.Records[0];
                    int notices = 0;
                    while (match.Activations.TryTake(out AbilityActivation activation))
                    {
                        Require(activation.IsBond && activation.AbilityId == "bond:" + rule.BondId, rule.BondId + " 通知ID");
                        notices++;
                    }
                    Require(notices == (record.Activated ? 1 : 0), rule.BondId + " 通知数");
                    if (record.Activated)
                    {
                        count++;
                        Require(record.FirstDelta == rule.Points && record.SecondDelta == rule.Points, rule.BondId + " 点数");
                    }
                    if (round < 5) Require(match.Advance(), rule.BondId + " 次局");
                }
                Require(rule.MaxUses == 0 || count <= rule.MaxUses, rule.BondId + " 最大発動回数");
            }
        }

        /// <summary>能力のないプレイヤーで1局を決着まで進める。</summary>
        private static void PlayRound(PokerMatch match)
        {
            Require(match.Bet(1), "参加料");
            Require(match.Exchange(Array.Empty<int>()), "交換");
            if (match.Phase == PokerPhase.AfterExchange) Require(match.FinishExchange(), "交換終了");
            if (match.Phase == PokerPhase.Raise) Require(match.Raise(0), "公開");
            Require(match.Phase == PokerPhase.Result, "精算");
        }

        /// <summary>検査失敗時に理由をConsoleへ出す。</summary>
        private static void Require(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("Poker Bond Checks: FAIL / " + label);
        }
    }
}
