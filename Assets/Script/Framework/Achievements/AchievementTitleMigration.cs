using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Customization;
using Framework.Match;

namespace Framework.Achievements
{
    /// <summary>旧実績IDの統合と称号の所有権補完。コイン残高やイベントカウンターは変更しない。</summary>
    public static class AchievementTitleMigration
    {
        /// <summary>登録済みの称号を確認し、報酬表示用の名称を返す。</summary>
        internal static bool TryTitleText(AchievementDefinition definition, CustomizationCatalog custom, out string text)
        {
            text = "";
            if (definition.RewardKind != AchievementRewardKind.Title || string.IsNullOrWhiteSpace(definition.RewardId)) return false;
            var names = new List<string>();
            foreach (string id in definition.TitleRewardIds())
            {
                var item = custom != null ? custom.Find(id) : null;
                if (item == null || item.Category != CustomizationCategory.Title) return false;
                names.Add(string.IsNullOrWhiteSpace(item.DisplayName) ? id : item.DisplayName);
            }
            if (names.Count == 0) return false;
            text = "称号：" + string.Join(" / ", names);
            return true;
        }

        /// <summary>解除済みの元実績または旧IDを新しい元実績へ統合し、未付与称号を補完する。</summary>
        internal static bool Apply(CoinWallet.State state, AchievementDefinition[] definitions, CustomizationCatalog custom)
        {
            bool changed = false;
            var ledger = state.Progress.Achievements;
            var owned = state.Progress.Customization.Owned;
            // 不正な手動編集で複数の実績が同じ旧IDを要求している場合は処理しない。
            var active = new HashSet<string>(definitions.Select(d => d.Id), StringComparer.Ordinal);
            var unlockLookup = ledger.Unlocks.Where(u => u != null && !string.IsNullOrEmpty(u.Id)).ToLookup(u => u.Id, StringComparer.Ordinal);
            var conflicts = new HashSet<string>(definitions.SelectMany(d => d.LegacyIds ?? Array.Empty<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id)).GroupBy(id => id).Where(g => g.Count() > 1 || active.Contains(g.Key))
                .Select(g => g.Key), StringComparer.Ordinal);
            foreach (var d in definitions)
            {
                var aliases = d.LegacyIds ?? Array.Empty<string>();
                if (aliases.Length == 0 || aliases.Any(id => string.IsNullOrWhiteSpace(id) || conflicts.Contains(id))) continue;
                var history = unlockLookup[d.Id].Concat(aliases.SelectMany(id => unlockLookup[id])).ToArray();
                if (history.Length == 0 || !TryTitleText(d, custom, out string titleText)) continue;

                // すでに入手している称号・装備は削除せず、不足している所有権だけ付与。
                foreach (string titleId in d.TitleRewardIds())
                    if (!owned.Contains(titleId)) { owned.Add(titleId); changed = true; }

                // 過去の報酬額は台帳に残す。ここでは残高に一切加算しない。
                int coins = checked(history.Sum(u => u.Coins));
                string oldest = history.Select(u => u.UnlockedUtc).Where(s => !string.IsNullOrEmpty(s))
                    .OrderBy(s => s, StringComparer.Ordinal).FirstOrDefault() ?? "";
                var canonical = history.FirstOrDefault(u => u.Id == d.Id);
                if (canonical == null)
                {
                    canonical = new AchievementUnlock { Id = d.Id };
                    ledger.Unlocks.Add(canonical);
                    changed = true;
                }
                if (canonical.Coins != coins || canonical.UnlockedUtc != oldest || canonical.RewardText != titleText)
                {
                    canonical.Coins = coins;
                    canonical.UnlockedUtc = oldest;
                    canonical.RewardText = titleText;
                    changed = true;
                }
                foreach (var old in history)
                    if (!ReferenceEquals(old, canonical)) { ledger.Unlocks.Remove(old); changed = true; }
            }
            return changed;
        }
    }
}
