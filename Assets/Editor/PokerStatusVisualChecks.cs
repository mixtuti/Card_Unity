using System;
using System.Collections.Generic;
using Framework.Abilities;
using Game.Poker;
using Game.Poker.Abilities;
using Game.Table.Design;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    /// <summary>黒化と反転の試合状態・盤面色の復元を確認する。Easy Saveには触れない。</summary>
    public static class PokerStatusVisualChecks
    {
        /// <summary>実試合の黒化期間、連携短縮、反転の継続と解除を検査する。</summary>
        [MenuItem("Tools/Poker/Run Status Visual Checks")]
        public static void Run()
        {
            CheckBlackening(false, 2);
            CheckBlackening(true, 1);
            CheckVisualMode();
            CheckReversals();
            Debug.Log("Poker Status Visual Checks: PASS");
        }

        /// <summary>既存の荔枝アセットと連携短縮を用いて実際の黒化・能力再発動を確認する。</summary>
        private static void CheckBlackening(bool bond, int cooldown)
        {
            var rule = new PokerAbilityRule
            {
                AbilityId = "purify", DisplayName = "厄払い", Condition = PokerAbilityCondition.Loss,
                CooldownRounds = 2,
                Effects = new[] { new PokerAbilityEffect { Type = PokerAbilityEffectType.RefundPaid, RefundPercent = 100 } }
            };
            var extra = new PokerAbilityRule { AbilityId = "extra_draw", MaxUses = 2, Action = PokerAbilityAction.ExtraDraw };
            var sets = new[] { new PokerAbilitySetData("lizhi", "荔枝", new[] { rule }),
                new PokerAbilitySetData("zhuangzhuang", "壮壮", new[] { extra }) };
            var match = new PokerMatch(100, 6, false, false, false, new System.Random(17), sets,
                bond ? PokerBondPresets.Create() : null);
            int recovery = 1 + cooldown + 1;
            Require(match.Abilities.GetBlackenedUntilRound(0, 1) == 0, "開始時は通常");
            if (bond)
            {
                Require(match.Activations.TryTake(out AbilityActivation start) && start.AbilityId == "bond:knight", "初期連携補正");
                Require(match.Abilities.GetStatuses(1, 1, false)[0].MaxUses == 3, "再交換上限の増加");
            }
            Require(match.Bet(1) && match.Fold(), "第1局の敗北");
            Require(match.Abilities.GetBlackenedUntilRound(0, 1) == recovery, "発動直後の黒化と解除予定局");
            Require(match.Abilities.GetStatuses(0, 1, true)[0].CooldownRemaining == cooldown, "休止残量と一致");
            Require(match.Abilities.GetStatuses(0, 1, true)[0].Note.Contains("第" + recovery + "局に回復"), "状態表示");
            // CPUの任意能力通知が混ざっていても、厄払いの確定通知だけを確認する。
            bool found = false;
            while (match.Activations.TryTake(out AbilityActivation notice))
                if (notice.ActorSeat == 0 && notice.AbilityId == "purify")
                    found = notice.Detail.Contains("黒化中・第" + recovery + "局に回復");
            Require(found, "黒化を含む発動通知");
            for (int round = 2; round < recovery; round++)
            {
                Require(match.Advance() && match.Abilities.GetBlackenedUntilRound(0, round) == recovery, "黒化継続");
                Require(match.Bet(1) && match.Fold(), "休止中の局");
                foreach (var record in match.Abilities.Records)
                    if (record.SeatIndex == 0 && record.AbilityId == "purify")
                        Require(record.Blocked && !record.Activated, "黒化中は厄払い不可");
            }
            Require(match.Advance() && match.Round == recovery && match.Abilities.GetBlackenedUntilRound(0, recovery) == 0,
                "回復予定局の配札で解除");
            Require(match.Bet(1) && match.Fold(), "回復後の敗北");
            Require(match.Abilities.GetBlackenedUntilRound(0, recovery) == recovery + cooldown + 1, "回復後の再発動");
            Require(rule.CooldownRounds == 2 && rule.CooldownVisual == PokerCooldownVisual.Automatic, "元アセットを変更しない");
        }

        /// <summary>黒化表示を指定した能力、無効化した能力、0局休止の動作を確認する。</summary>
        private static void CheckVisualMode()
        {
            var rule = new PokerAbilityRule
            {
                AbilityId = "purify", Condition = PokerAbilityCondition.Loss,
                CooldownRounds = 2, CooldownVisual = PokerCooldownVisual.Normal,
                Effects = new[] { new PokerAbilityEffect { Points = 1 } }
            };
            var match = Create(rule, "lizhi");
            Require(match.Bet(1) && match.Fold(), "表示無効でも発動");
            Require(match.Abilities.GetStatuses(0, 1, true)[0].CooldownRemaining == 2 &&
                match.Abilities.GetBlackenedUntilRound(0, 1) == 0, "休止と見た目の分離");
            rule.CooldownVisual = PokerCooldownVisual.Blackened;
            match = Create(rule, "other");
            Require(match.Bet(1) && match.Fold() && match.Abilities.GetBlackenedUntilRound(0, 1) == 4, "IDに依存しない明示設定");
            rule.CooldownRounds = 0;
            match = Create(rule, "other");
            Require(match.Bet(1) && match.Fold() && match.Abilities.GetBlackenedUntilRound(0, 1) == 0, "0局休止");
            rule.CooldownRounds = 2;
            rule.Effects[0].Points = 0;
            match = Create(rule, "other");
            Require(match.Bet(1) && match.Fold() && match.Abilities.GetBlackenedUntilRound(0, 1) == 0, "実発動しない場合");
        }

        /// <summary>任意発動・CPU発動で両方の反転が共存し、精算後も次局まで続くことを確認する。</summary>
        private static void CheckReversals()
        {
            var numbers = new PokerAbilityRule { AbilityId = "reverse_numbers", Action = PokerAbilityAction.ReverseNumbers, MaxUses = 2 };
            var roles = new PokerAbilityRule { AbilityId = "reverse_roles", Action = PokerAbilityAction.ReverseRoles, MaxUses = 1 };
            var sets = new[] { new PokerAbilitySetData("bahe", "巴赫", new[] { numbers }),
                new PokerAbilitySetData("linghuzi", "令狐紫", new[] { roles }) };
            var match = new PokerMatch(100, 3, false, false, false, new System.Random(18), sets);
            Require(!match.ReverseNumbers && !match.ReverseRoles, "最初は通常");
            Require(match.Bet(1) && !match.ReverseNumbers && match.ReverseRoles, "CPUの役反転");
            Require(match.UseHumanAbility(Array.Empty<int>()) && match.ReverseNumbers && match.ReverseRoles, "両方の反転");
            Require(match.Fold() && match.ReverseNumbers && match.ReverseRoles, "精算結果まで反転が継続");
            Require(match.Advance() && !match.ReverseNumbers && !match.ReverseRoles, "次局の配札で解除");
            var solo = Create(numbers, "bahe");
            Require(solo.Bet(1) && solo.UseHumanAbility(Array.Empty<int>()) &&
                solo.ReverseNumbers && !solo.ReverseRoles, "数字だけの反転");
        }

        /// <summary>Play Modeで一時配色と通常色への復帰、デザインと画像の不変性を確認する。</summary>
        [MenuItem("Tools/Poker/Check Table Palette (Play Mode)")]
        public static void CheckTablePalette()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Play中に実行してください。"); return; }
            var table = Object.FindObjectOfType<TableAppearanceController>();
            if (table == null) { Debug.LogWarning("TableAppearanceControllerが見つかりません。"); return; }
            var savedPalette = table.TemporaryPalette;
            var board = table.BoardDesign;
            var face = table.FaceDesign;
            var back = table.BackDesign;
            try
            {
                table.SetTemporaryPalette(null);
                // 実際に登録されている背景・パネル・文字だけを検査する。
                var so = new SerializedObject(table);
                var graphicList = new List<Graphic>();
                var bg = so.FindProperty("boardBackground").objectReferenceValue as Image;
                if (bg != null) graphicList.Add(bg);
                foreach (string property in new[] { "playerPanels", "boardLabels" })
                {
                    var array = so.FindProperty(property);
                    for (int i = 0; i < array.arraySize; i++)
                    {
                        var graphic = array.GetArrayElementAtIndex(i).objectReferenceValue as Graphic;
                        if (graphic != null && !graphicList.Contains(graphic)) graphicList.Add(graphic);
                    }
                }
                Require(graphicList.Count > 0, "盤面参照");
                var colors = new Color[graphicList.Count];
                var sprites = new Sprite[graphicList.Count];
                for (int i = 0; i < graphicList.Count; i++)
                {
                    colors[i] = graphicList[i].color;
                    if (graphicList[i] is Image image) sprites[i] = image.sprite;
                }
                var palette = new TableColorPalette(Color.magenta, Color.cyan) { Strength = 1f, OverrideLabelColor = true, LabelColor = Color.yellow };
                table.SetTemporaryPalette(palette);
                bool changed = false;
                for (int i = 0; i < graphicList.Count; i++) changed |= !SameColor(graphicList[i].color, colors[i]);
                Require(changed, "一時配色が反映される");
                table.SetTemporaryPalette(null);
                for (int i = 0; i < graphicList.Count; i++)
                {
                    Require(SameColor(graphicList[i].color, colors[i]), "通常色の完全復元");
                    if (graphicList[i] is Image image) Require(image.sprite == sprites[i], "元のSprite保持");
                }
                Require(table.BoardDesign == board && table.FaceDesign == face && table.BackDesign == back, "元デザイン保持");
                Debug.Log("Table Palette Check: PASS");
            }
            finally { table.SetTemporaryPalette(savedPalette); }
        }

        /// <summary>色の誤差を許容して比較する。</summary>
        private static bool SameColor(Color a, Color b) =>
            Mathf.Abs(a.r-b.r) < .001f && Mathf.Abs(a.g-b.g) < .001f &&
            Mathf.Abs(a.b-b.b) < .001f && Mathf.Abs(a.a-b.a) < .001f;

        /// <summary>固定乱数のテスト用試合。</summary>
        private static PokerMatch Create(PokerAbilityRule rule, string id) =>
            new PokerMatch(100, 6, false, false, false, new System.Random(17),
                new[] { new PokerAbilitySetData(id, "Test", new[] { rule }) });

        /// <summary>期待値でない場合は検査を中止する。</summary>
        private static void Require(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException("Poker Status Visual Check failed: " + label);
        }
    }
}
