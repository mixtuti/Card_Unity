#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Game.Poker;
using Game.Poker.Abilities;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>CPU観戦の進行とカード重複を確認する。</summary>
    public static class PokerSpectatorChecks
    {
        /// <summary>通常ルールと登録済み能力で自動対戦を検証する。</summary>
        [MenuItem("Tools/Poker/Run Spectator Checks")]
        public static void Run()
        {
            var definitions = new List<PokerAbilityDefinition>();
            foreach (string guid in AssetDatabase.FindAssets("t:PokerAbilityDefinition"))
            {
                var asset = AssetDatabase.LoadAssetAtPath<PokerAbilityDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) definitions.Add(asset);
            }
            int count = Math.Max(100, definitions.Count * 4);
            for (int seed = 0; seed < count; seed++)
            {
                PokerAbilitySetData[] sets = null;
                if (seed % 2 != 0 && definitions.Count > 0)
                {
                    sets = new PokerAbilitySetData[PokerMatch.SeatCount];
                    for (int i = 0; i < sets.Length; i++)
                        sets[i] = definitions[(seed / 2 + i) % definitions.Count].CreateSnapshot();
                }
                var match = new PokerMatch(random: new System.Random(seed),
                    includeJoker: seed % 4 < 2, abilitySets: sets,
                    bondRules: sets == null ? null : PokerBondPresets.Create(), allCpu: true);
                for (int step = 0; step < 100 && match.Phase != PokerPhase.Finished; step++)
                {
                    if (!match.StepCpu()) throw new InvalidOperationException("進行失敗: seed=" + seed);
                    var ids = new HashSet<int>();
                    foreach (PokerSeat seat in match.Seats)
                    {
                        if (seat.Points < 0) throw new InvalidOperationException("負の点数: seed=" + seed);
                        foreach (var card in seat.CopyHand())
                            if (!ids.Add(card.Id)) throw new InvalidOperationException("手札重複: seed=" + seed);
                    }
                }
                if (match.Phase != PokerPhase.Finished)
                    throw new InvalidOperationException("試合未終了: seed=" + seed);
            }
            Debug.Log($"[Poker Spectator] PASS: {count} matches / {definitions.Count} ability assets");
        }
    }
}
#endif
