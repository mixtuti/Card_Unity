using System;
using System.Collections.Generic;
using Framework.Abilities.UI;
using Game.Characters;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>キャラクター外観の参照を検証し、未設定の参照のみ補完する。</summary>
    public static class CharacterAppearanceValidator
    {
        [MenuItem("Tools/Card Games/Validate Character Icons")]
        public static void Validate()
        {
            Check(false);
        }

        [MenuItem("Tools/Card Games/Repair Missing Appearance References")]
        public static void Repair()
        {
            Check(true);
        }

        /// <summary>完全一致するIDを照合し、画像未登録と参照不整合を報告する。</summary>
        /// <param name="repair">未設定の外観参照を補完するか。</param>
        private static void Check(bool repair)
        {
            var map = new Dictionary<string, List<CharacterAppearanceData>>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:CharacterAppearanceData"))
            {
                var appearance = AssetDatabase.LoadAssetAtPath<CharacterAppearanceData>(AssetDatabase.GUIDToAssetPath(guid));
                if (appearance == null || string.IsNullOrEmpty(appearance.CharacterId)) continue;
                if (!map.TryGetValue(appearance.CharacterId, out var list))
                {
                    list = new List<CharacterAppearanceData>();
                    map.Add(appearance.CharacterId, list);
                }
                list.Add(appearance);
            }
            int repaired = 0;
            int issues = 0;
            int total = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:CharacterData"))
            {
                var profile = AssetDatabase.LoadAssetAtPath<CharacterData>(AssetDatabase.GUIDToAssetPath(guid));
                if (profile == null) continue;
                total++;
                string label = profile.DisplayName + " (" + profile.CharacterId + "): ";
                if (profile.Appearance == null && repair && !string.IsNullOrEmpty(profile.CharacterId) && map.TryGetValue(profile.CharacterId, out var matches) && matches.Count == 1)
                {
                    Undo.RecordObject(profile, "Repair Character Appearance");
                    profile.Appearance = matches[0];
                    EditorUtility.SetDirty(profile);
                    repaired++;
                }
                if (profile.Appearance == null)
                {
                    Debug.LogWarning(label + "Appearance未登録。ID一致の候補がないか複数存在します。", profile);
                    issues++;
                    continue;
                }
                if (!string.Equals(profile.CharacterId, profile.Appearance.CharacterId, StringComparison.Ordinal))
                {
                    Debug.LogWarning(label + "AppearanceのID不一致: " + profile.Appearance.CharacterId, profile);
                    issues++;
                }
                if (profile.Appearance.NormalIcon == null)
                {
                    Debug.LogWarning(label + "Normal Icon未登録。Cutin Portrait登録: " + (profile.Appearance.CutinPortrait != null), profile.Appearance);
                    issues++;
                }
            }
            if (repair && repaired > 0) AssetDatabase.SaveAssets();
            Debug.Log($"[Character Icons] 検証: {total}件 / 問題: {issues}件 / 補完: {repaired}件");
        }
    }
}
