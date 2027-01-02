#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Achievements;
using Framework.Customization;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>既存の計測済み実績から称号を生成し、装飾の初期値を補完する。</summary>
    public static class SpecialAchievementTitleEditor
    {
        [MenuItem("Tools/Card Games/Customization Setup/12. Generate Special Achievement Titles")]
        public static void Generate()
        {
            var catalog = CustomizationService.Catalog;
            var achievements = Resources.Load<AchievementCatalog>(AchievementCatalog.ResourceName);
            if (catalog == null || achievements == null) { Debug.LogError("カタログが未登録です。"); return; }
            var items = new List<CustomizationItemData>(catalog.Items ?? Array.Empty<CustomizationItemData>());
            var definitions = new List<AchievementDefinition>(achievements.Definitions ?? Array.Empty<AchievementDefinition>());
            const string folder = "Assets/Data/Customization/SpecialAchievementTitles";
            Ensure(folder);
            Undo.RecordObject(catalog, "Special achievement titles");
            Undo.RecordObject(achievements, "Special achievement titles");
            int added = 0;
            foreach (var d in definitions.ToArray())
            {
                if (d == null || string.IsNullOrEmpty(d.Id) || d.Id.StartsWith("reward.", StringComparison.Ordinal) || d.Category == AchievementCategory.Online || (int)d.Event >= 49 && (int)d.Event <= 53) continue;
                if (!d.HiddenUntilUnlocked && d.Category != AchievementCategory.Defeat && d.Category != AchievementCategory.Special && d.Category != AchievementCategory.Hunter && d.Category != AchievementCategory.Calendar && d.Category != AchievementCategory.Spectator && d.Rarity < AchievementRarity.Platinum) continue;
                if (d.RewardKind != AchievementRewardKind.None || definitions.Any(x => x != null && x.RewardKind == AchievementRewardKind.Title && x.Event == AchievementEvent.RequiredAchievements && x.RequiredIds != null && x.RequiredIds.Length == 1 && x.RequiredIds[0] == d.Id)) continue;
                string id = "title.challenge." + d.Id;
                string rewardId = "reward." + id;
                if (definitions.Any(x => x != null && x.Id == rewardId)) continue;
                var item = items.Find(x => x != null && x.Id == id);
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<CustomizationItemData>();
                    item.Id = id; item.DisplayName = d.Title; item.Category = CustomizationCategory.Title;
                    item.Theme = d.HiddenUntilUnlocked ? "隠し実績" : AchievementCatalog.GameName(d.Game);
                    item.Description = d.Description; item.AcquisitionHint = "実績報酬";
                    item.RelatedCharacterId = d.CharacterId; item.HideTitleUntilOwned = d.HiddenUntilUnlocked;
                    item.Rarity = d.Rarity >= AchievementRarity.Platinum ? CustomizationRarity.Legendary : CustomizationRarity.Epic;
                    item.TitleColor = d.HiddenUntilUnlocked ? new Color32(204,175,240,255) : new Color32(244,215,150,255);
                    item.TitleSymbol = d.Category == AchievementCategory.Defeat ? "†" : d.HiddenUntilUnlocked ? "☾" : "✦";
                    AssetDatabase.CreateAsset(item, AssetDatabase.GenerateUniqueAssetPath(folder + "/Title.asset"));
                    items.Add(item);
                }
                if (item.Category != CustomizationCategory.Title) continue;
                AchievementTitleMergeEditor.Attach(d,item,rewardId);
                added++;
            }
            foreach (var item in items)
            {
                if (item == null || item.Category != CustomizationCategory.Title || !string.IsNullOrEmpty(item.TitleSymbol) || item.TitleSymbolAtlas != null) continue;
                string symbol = SpecialTitleCodes.IsSpecial(item) ? "♛" : item.Theme == "クリスマス" ? "❄" : !string.IsNullOrEmpty(item.RelatedCharacterId) ? "♥" : item.Rarity == CustomizationRarity.Legendary ? "✦" : "";
                if (symbol.Length == 0) continue;
                Undo.RecordObject(item, "Title symbol"); item.TitleSymbol = symbol; EditorUtility.SetDirty(item);
            }
            catalog.Items = items.ToArray(); achievements.Definitions = definitions.ToArray();
            EditorUtility.SetDirty(catalog); EditorUtility.SetDirty(achievements); AssetDatabase.SaveAssets();
            Debug.Log("特殊実績称号追加: " + added + " 件（既存称号・報酬は維持）");
        }
        private static void Ensure(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/'); Ensure(path.Substring(0, slash)); AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
    }
}
#endif
