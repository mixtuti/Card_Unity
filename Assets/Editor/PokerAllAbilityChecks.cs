using System;
using System.Collections.Generic;
using Game.Cards;
using Game.Poker;
using Game.Poker.Abilities;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>全能力プリセットを実際の試合進行に接続して検証する。</summary>
    public static class PokerAllAbilityChecks
    {
        /// <summary>すべての能力でプレイヤー席・CPU席の進行と札の一意性を検査する。</summary>
        [MenuItem("Tools/Poker/Run All Ability Smoke Checks")]
        public static void Run()
        {
            string[] guids = AssetDatabase.FindAssets("t:PokerAbilityDefinition", new[] { "Assets/Data/Characters/Abilities/Poker" });
            var assets = new List<PokerAbilityDefinition>();
            foreach (string guid in guids)
            {
                var asset = AssetDatabase.LoadAssetAtPath<PokerAbilityDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) assets.Add(asset);
            }
            if (assets.Count < 48) throw new InvalidOperationException("能力プリセットを先に生成してください。");
            int completed = 0;
            for (int i = 0; i < assets.Count; i++)
            {
                // ジョーカー有無の両モードで、各能力を人間操作・CPU操作の両方に設定する。
                for (int mode = 0; mode < 2; mode++)
                {
                    PokerAbilitySetData[] settings = new PokerAbilitySetData[4];
                    settings[0] = assets[i].CreateSnapshot();
                    for (int seat = 1; seat < settings.Length; seat++)
                        settings[seat] = assets[(i + seat) % assets.Count].CreateSnapshot();
                    var match = new PokerMatch(50, 6, mode == 0, mode == 0, true, new System.Random(1000 + i * 2 + mode), settings);
                    RunMatch(match);
                    completed++;
                }
            }
            Debug.Log($"All Ability Smoke Checks: PASS ({completed} matches, {assets.Count} presets)");
        }

        /// <summary>1試合を進行し、無限ループ・札の重複・マイナス点を検出する。</summary>
        /// <param name="match">検査対象試合</param>
        private static void RunMatch(PokerMatch match)
        {
            int step = 0;
            while (match.Phase != PokerPhase.Finished)
            {
                if (++step > 300) throw new InvalidOperationException("試合が進行しません。");
                VerifyCards(match);
                if (match.CanUseHumanAbility)
                {
                    bool used = match.UseHumanAbility(Array.Empty<int>());
                    if (!used)
                    {
                        foreach (CardData card in match.Seats[0].CopyHand())
                            if (match.UseHumanAbility(new[] { card.Id })) { used = true; break; }
                    }
                    if (used) continue;
                }
                switch (match.Phase)
                {
                    case PokerPhase.Bet: Require(match.Bet(Math.Min(match.MaxBet, 3))); break;
                    case PokerPhase.Exchange:
                        CardData[] hand = match.Seats[0].CopyHand();
                        int n = Math.Min(match.HumanDrawLimit, 2);
                        var ids = new int[n];
                        for (int j = 0; j < n; j++) ids[j] = hand[j].Id;
                        Require(match.Exchange(ids)); break;
                    case PokerPhase.AfterExchange: Require(match.FinishExchange()); break;
                    case PokerPhase.Raise: Require(match.Raise(0)); break;
                    case PokerPhase.Result: Require(match.Advance()); break;
                    default: throw new InvalidOperationException("未知の局面");
                }
            }
            VerifyCards(match);
        }

        /// <summary>公開・非公開を問わず実札が重複せず所持点が非負であることを検査する。</summary>
        private static void VerifyCards(PokerMatch match)
        {
            var ids = new HashSet<int>();
            foreach (PokerSeat seat in match.Seats)
            {
                if (seat.Points < 0) throw new InvalidOperationException("負の所持点");
                foreach (CardData card in seat.CopyHand())
                    if (!card.IsValid || !ids.Add(card.Id)) throw new InvalidOperationException("無効札または重複札");
            }
        }

        /// <summary>期待した操作結果を検査する。</summary>
        private static void Require(bool result)
        {
            if (!result) throw new InvalidOperationException("試合操作が失敗しました。");
        }
    }
}
