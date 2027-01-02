#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Framework.Achievements;
using Framework.Customization;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>自動生成された称号用の重複実績を、元の条件・固定IDを残して統合する。</summary>
    public static class AchievementTitleMergeEditor
    {
        private const string Root = "Tools/Card Games/Achievements/";

        private sealed class Plan
        {
            public readonly Dictionary<string, string> Redirect = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly List<string> Warnings = new List<string>();
            public readonly List<string> Errors = new List<string>();
        }

        /// <summary>今後の生成で使用する。キャラ別実績の旧IDに対応する既定の元実績を検索。</summary>
        public static AchievementDefinition CharacterSource(IEnumerable<AchievementDefinition> definitions, string characterId, string key)
        {
            string id;
            switch (key)
            {
                case "first": id = "challenge.character.play." + characterId; break;
                case "play10": id = "character." + characterId + ".10"; break;
                case "win10": id = "advanced.character.win." + characterId + ".10"; break;
                case "skill50": id = "challenge.character.ability." + characterId + ".50"; break;
                case "play50": id = "character." + characterId + ".50"; break;
                case "allwins": id = "challenge.character.sixwins." + characterId; break;
                default: return null;
            }
            var matches = definitions.Where(d => d != null && d.Id == id).ToArray();
            return matches.Length == 1 ? matches[0] : null;
        }

        /// <summary>名前ではなく実際の集計条件が等しいかを確認する。</summary>
        public static bool SameCondition(AchievementDefinition a, AchievementDefinition b)
            => a != null && b != null && a.Event == b.Event && a.Game == b.Game && a.Target == b.Target &&
                (a.CharacterId ?? "") == (b.CharacterId ?? "") && (a.Detail ?? "") == (b.Detail ?? "") &&
                a.HiddenUntilUnlocked == b.HiddenUntilUnlocked &&
                new HashSet<string>(a.RequiredIds ?? Array.Empty<string>()).SetEquals(b.RequiredIds ?? Array.Empty<string>());

        /// <summary>既存報酬を上書きせず、称号を元実績に取り付け可能か確認する。</summary>
        public static bool CanAttach(AchievementDefinition d)
            => d != null && (d.RewardKind == AchievementRewardKind.None || d.RewardKind == AchievementRewardKind.Title && !string.IsNullOrWhiteSpace(d.RewardId));

        /// <summary>元実績に称号を登録する。旧IDは解除履歴の移行に使用し、新しい別実績を生成しない。</summary>
        public static void Attach(AchievementDefinition d, CustomizationItemData item, string legacyId)
        {
            if (!CanAttach(d) || item == null || item.Category != CustomizationCategory.Title || string.IsNullOrWhiteSpace(item.Id))
                throw new InvalidOperationException("称号報酬を安全に登録できません。");
            if (d.RewardKind == AchievementRewardKind.None)
            {
                d.RewardKind = AchievementRewardKind.Title;
                d.RewardId = item.Id;
                d.RewardLabel = item.DisplayName;
            }
            else if (d.RewardId != item.Id)
                d.AdditionalTitleRewardIds = (d.AdditionalTitleRewardIds ?? Array.Empty<string>()).Concat(new[] { item.Id }).Distinct().ToArray();
            d.Coins = 0;
            if (!string.IsNullOrEmpty(legacyId) && legacyId != d.Id)
                d.LegacyIds = (d.LegacyIds ?? Array.Empty<string>()).Concat(new[] { legacyId }).Distinct().ToArray();
        }

        /// <summary>旧生成処理の既知のID形式だけを判定。任意の前提実績は対象にしない。</summary>
        private static bool IsLinkedTitle(AchievementDefinition d, AchievementDefinition source)
        {
            if (d.RewardKind != AchievementRewardKind.Title || d.Event != AchievementEvent.RequiredAchievements ||
                d.Target != 1 || d.RequiredIds == null || d.RequiredIds.Length != 1 || d.Id != "reward." + d.RewardId ||
                d.Coins != 0 || d.Game != source.Game || d.HiddenUntilUnlocked != source.HiddenUntilUnlocked) return false;
            string safe = string.Concat(source.Id.Select(c => char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-' ? c : '_'));
            if (d.RewardId == "title.game." + safe || d.RewardId == "title.challenge." + source.Id)
                return true;
            const string prefix = "gacha.collection.";
            if (!source.Id.StartsWith(prefix, StringComparison.Ordinal)) return false;
            string suffix = source.Id.Substring(prefix.Length);
            var parts = suffix.Split('.');
            return parts.Length == 2 && int.TryParse(parts[0], out int season) && season >= 1 && season <= 9 &&
                (parts[1] == "half" || parts[1] == "complete") && d.RewardId == "title.collection." + suffix;
        }

        /// <summary>元実績へ到達するIDを解決する。</summary>
        private static string Resolve(Plan plan, string id)
        {
            var seen = new HashSet<string>();
            while (id != null && plan.Redirect.TryGetValue(id, out string next))
            {
                if (!seen.Add(id)) throw new InvalidOperationException("統合IDの循環: " + id);
                id = next;
            }
            return id;
        }

        private static bool HasValidTitles(AchievementDefinition d, CustomizationCatalog custom)
            => d.RewardKind == AchievementRewardKind.Title && !string.IsNullOrWhiteSpace(d.RewardId) &&
                d.TitleRewardIds().All(id => custom.Find(id)?.Category == CustomizationCategory.Title);

        /// <summary>統合前のカタログを変更せず、候補・ID・前提条件を検査する。</summary>
        private static Plan Analyze(AchievementCatalog catalog, CustomizationCatalog custom)
        {
            var plan = new Plan();
            var definitions = catalog.Definitions ?? Array.Empty<AchievementDefinition>();
            if (definitions.Any(d => d == null || string.IsNullOrWhiteSpace(d.Id) || d.Target <= 0 || d.Coins < 0))
                plan.Errors.Add("空の実績または不正なID・数値があります。");
            if (definitions.Where(d => d != null).GroupBy(d => d.Id).Any(g => g.Count() > 1))
                plan.Errors.Add("実績IDに重複があります。");
            if (plan.Errors.Count > 0) return plan;
            var byId = definitions.ToDictionary(d => d.Id, StringComparer.Ordinal);

            void Add(AchievementDefinition alias, AchievementDefinition source)
            {
                if (source == null || source.Id == alias.Id || !CanAttach(source) || !HasValidTitles(alias, custom) ||
                    source.RewardKind == AchievementRewardKind.Title && !HasValidTitles(source, custom) ||
                    !string.IsNullOrWhiteSpace(source.RewardId) && source.RewardKind == AchievementRewardKind.None)
                { plan.Warnings.Add(alias.Id + " : 元実績・報酬競合・未登録称号を確認してください。"); return; }
                plan.Redirect.Add(alias.Id, source.Id);
            }

            // キャラクター称号は明示した既定IDと条件が完全一致する場合だけ統合する。
            foreach (var d in definitions.Where(d => d.Id.StartsWith("character.title.", StringComparison.Ordinal)))
            {
                if (string.IsNullOrEmpty(d.CharacterId)) continue;
                string prefix = "character.title." + d.CharacterId + ".";
                if (!d.Id.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string key = d.Id.Substring(prefix.Length);
                var source = CharacterSource(definitions, d.CharacterId, key);
                if (d.RewardId != "title.character." + d.CharacterId + "." + key || d.Coins != 0 ||
                    !SameCondition(source, d))
                { plan.Warnings.Add(d.Id + " : 一致する既定の元実績なし／条件変更あり。維持します。"); continue; }
                Add(d, source);
            }

            // 通常・特殊・季節の既知の称号用追加実績。
            foreach (var d in definitions.Where(d => d.Id.StartsWith("reward.title.", StringComparison.Ordinal)))
            {
                if (d.RequiredIds == null || d.RequiredIds.Length != 1 || string.IsNullOrEmpty(d.RequiredIds[0]) ||
                    !byId.TryGetValue(d.RequiredIds[0], out var source) || !IsLinkedTitle(d, source))
                { plan.Warnings.Add(d.Id + " : 自動統合対象外。維持します。"); continue; }
                var canonical = byId[Resolve(plan, source.Id)];
                Add(d, canonical);
            }

            // 既存の移行IDも、今回統合するIDも、一意に元実績へ解決できること。
            var active = new HashSet<string>(definitions.Where(d => !plan.Redirect.ContainsKey(d.Id)).Select(d => d.Id));
            var legacyOwners = new Dictionary<string,string>(StringComparer.Ordinal);
            foreach (var d in definitions)
            {
                string owner = Resolve(plan,d.Id);
                var ids = (d.LegacyIds ?? Array.Empty<string>()).Concat(plan.Redirect.ContainsKey(d.Id) ? new[] { d.Id } : Array.Empty<string>());
                foreach (string id in ids)
                {
                    if (string.IsNullOrWhiteSpace(id) || active.Contains(id) ||
                        legacyOwners.TryGetValue(id,out string previous) && previous != owner)
                    { plan.Errors.Add("旧IDの競合: " + id); continue; }
                    legacyOwners[id] = owner;
                }
            }

            // 全解除型の前提実績だけ、統合後の一意な数に合わせる。それ以外の条件は変更しない。
            var graph = new Dictionary<string,string[]>();
            foreach (var d in definitions.Where(d => active.Contains(d.Id) && d.Event == AchievementEvent.RequiredAchievements))
            {
                var old = (d.RequiredIds ?? Array.Empty<string>()).Distinct().ToArray();
                var next = old.Select(id => Resolve(plan,id)).Distinct().ToArray();
                if (next.Any(id => id == d.Id || id == null || !active.Contains(id)) ||
                    next.Length != old.Length && d.Target != old.Length)
                    plan.Errors.Add("前提実績の変更が安全ではありません: " + d.Id);
                graph[d.Id] = next;
            }
            var visiting = new HashSet<string>();
            var visited = new HashSet<string>();
            bool Acyclic(string id)
            {
                if (visited.Contains(id)) return true;
                if (!visiting.Add(id)) return false;
                if (graph.TryGetValue(id, out var next))
                    foreach (string child in next)
                        if (child != null && !Acyclic(child)) return false;
                visiting.Remove(id); visited.Add(id); return true;
            }
            foreach (var id in graph.Keys)
                if (!Acyclic(id)) { plan.Errors.Add("前提実績の循環: " + id); break; }
            return plan;
        }

        private static bool Load(out AchievementCatalog catalog, out CustomizationCatalog custom)
        {
            catalog = Resources.Load<AchievementCatalog>(AchievementCatalog.ResourceName);
            custom = Resources.Load<CustomizationCatalog>(CustomizationCatalog.ResourcePath);
            if (catalog != null && custom != null) return true;
            Debug.LogError("実績・カスタマイズカタログの両方が必要です。");
            return false;
        }

        /// <summary>カタログやセーブを変更せず、対象件数と報酬変化をConsoleへ出力する。</summary>
        [MenuItem(Root + "Preview Title Achievement Merge (No Save)")]
        public static void Preview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !Load(out var catalog,out var custom)) return;
            Report(catalog, Analyze(catalog,custom));
        }

        private static void Report(AchievementCatalog catalog, Plan plan)
        {
            foreach (string s in plan.Warnings) Debug.LogWarning(s,catalog);
            foreach (string s in plan.Errors) Debug.LogError(s,catalog);
            var targets = new HashSet<string>(plan.Redirect.Values.Select(id => Resolve(plan,id)));
            long before = catalog.ValidDefinitions().Sum(d => (long)AchievementService.EffectiveCoins(catalog,d));
            long after = catalog.ValidDefinitions().Where(d => !plan.Redirect.ContainsKey(d.Id) && !targets.Contains(d.Id))
                .Sum(d => (long)AchievementService.EffectiveCoins(catalog,d));
            Debug.Log("実績統合プレビュー: " + (catalog.Definitions?.Length ?? 0) + " → " + ((catalog.Definitions?.Length ?? 0) - plan.Redirect.Count) +
                " 件（" + plan.Redirect.Count + " 件統合、元実績 " + targets.Count + " 件）\n" +
                "全定義の設定上のコイン総額: " + before + " → " + after + "（現在の所持コインとは無関係）\n" +
                "確認事項: " + plan.Warnings.Count + " / エラー: " + plan.Errors.Count + "\n" +
                string.Join("\n",plan.Redirect.Select(p => p.Key + " → " + Resolve(plan,p.Value))),catalog);
        }

        /// <summary>確認後にバックアップを作成して統合を実行。ユーザーのES3はEditorから直接変更しない。</summary>
        [MenuItem(Root + "Merge Title Achievements")]
        public static void Merge()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !Load(out var catalog,out var custom)) return;
            var plan = Analyze(catalog,custom);
            Report(catalog,plan);
            if (plan.Errors.Count > 0 || plan.Redirect.Count == 0) return;
            if (!EditorUtility.DisplayDialog("実績統合", plan.Redirect.Count + "件の称号用実績を統合します。\n元実績・称号IDは維持し、過去のコインは回収しません。\nバックアップ作成後に実行します。", "統合する", "キャンセル")) return;
            string path = AssetDatabase.GetAssetPath(catalog);
            string backup;
            try
            {
                AssetDatabase.SaveAssets();
                string root = Path.GetDirectoryName(Application.dataPath);
                backup = Path.Combine(root,"AchievementBackups",DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
                Directory.CreateDirectory(backup);
                File.Copy(Path.Combine(root,path),Path.Combine(backup,Path.GetFileName(path)));
                if (File.Exists(Path.Combine(root,path+".meta")))
                    File.Copy(Path.Combine(root,path+".meta"),Path.Combine(backup,Path.GetFileName(path)+".meta"));
            }
            catch (Exception e) { Debug.LogError("バックアップ失敗・統合中止: " + e); return; }

            Undo.RecordObject(catalog,"Merge title achievements");
            int before = catalog.Definitions.Length;
            ApplyPlan(catalog,custom,plan);
            EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets();
            Debug.Log("実績統合完了: " + before + " → " + catalog.Definitions.Length + " 件。\nバックアップ: " + backup,catalog);
            AchievementEditorTools.Validate();
        }
        /// <summary>検証済み計画だけをカタログに適用する。ファイル保存は呼び出し元が行う。</summary>
        private static void ApplyPlan(AchievementCatalog catalog, CustomizationCatalog custom, Plan plan)
        {
            var definitions = catalog.Definitions;
            var byId = definitions.ToDictionary(d => d.Id);
            foreach (var pair in plan.Redirect)
            {
                var alias = byId[pair.Key];
                var source = byId[Resolve(plan,pair.Value)];
                foreach (string titleId in alias.TitleRewardIds()) Attach(source,custom.Find(titleId),alias.Id);
                source.LegacyIds = (source.LegacyIds ?? Array.Empty<string>()).Concat(alias.LegacyIds ?? Array.Empty<string>()).Distinct().ToArray();
                if (alias.Rarity > source.Rarity) source.Rarity = alias.Rarity;
                if (source.Icon == null) source.Icon = alias.Icon;
                if (source.SoundClip == null && string.IsNullOrEmpty(source.SoundId))
                { source.SoundClip = alias.SoundClip; source.SoundId = alias.SoundId; }
            }
            catalog.Definitions = definitions.Where(d => !plan.Redirect.ContainsKey(d.Id)).ToArray();
            foreach (var d in catalog.Definitions.Where(d => d.Event == AchievementEvent.RequiredAchievements))
            {
                var old = (d.RequiredIds ?? Array.Empty<string>()).Distinct().ToArray();
                if (!old.Any(id => id != null && plan.Redirect.ContainsKey(id))) continue;
                var next = old.Select(id => Resolve(plan,id)).Distinct().ToArray();
                if (old.Length != next.Length && d.Target == old.Length) d.Target = next.Length;
                d.RequiredIds = next;
            }
        }

        /// <summary>一時アセットだけで候補判定・依存IDの変換・再実行を検証する。</summary>
        [MenuItem(Root + "Test Title Merge (No Save)")]
        public static void Test()
        {
            var catalog = ScriptableObject.CreateInstance<AchievementCatalog>();
            var custom = ScriptableObject.CreateInstance<CustomizationCatalog>();
            var items = new List<CustomizationItemData>();
            try
            {
                CustomizationItemData Item(string id)
                {
                    var item = ScriptableObject.CreateInstance<CustomizationItemData>();
                    item.Id = id; item.DisplayName = id; item.Category = CustomizationCategory.Title;
                    items.Add(item); return item;
                }
                void Require(bool value, string message)
                {
                    if (!value) throw new InvalidOperationException("Title Merge Check: FAIL / " + message);
                }
                AchievementDefinition Linked(string parent, string title, AchievementGame game = AchievementGame.Any)
                    => new AchievementDefinition{Id="reward."+title,Event=AchievementEvent.RequiredAchievements,RequiredIds=new[]{parent},
                        Target=1,Coins=0,RewardKind=AchievementRewardKind.Title,RewardId=title,Game=game};
                var a = new AchievementDefinition { Id="challenge.character.play.test", Event=AchievementEvent.MatchCompleted, CharacterId="test", Target=1, Coins=80 };
                var b = new AchievementDefinition { Id="character.title.test.first", Event=a.Event, CharacterId="test", Target=1, Coins=0,
                    RewardKind=AchievementRewardKind.Title,RewardId="title.character.test.first" };
                var c = Linked(a.Id,"title.challenge."+a.Id);
                var season = new AchievementDefinition {Id="gacha.collection.8.half",Event=AchievementEvent.GachaCollection,Detail="pool.8.percent",Target=50,Coins=150};
                var s = Linked(season.Id,"title.collection.8.half");
                var dependent = new AchievementDefinition {Id="test.master",Event=AchievementEvent.RequiredAchievements,RequiredIds=new[]{a.Id,b.Id,c.Id},Target=3};
                var distinct = new AchievementDefinition {Id="other",Event=AchievementEvent.RequiredAchievements,RequiredIds=new[]{a.Id},Target=1};
                var altered = new AchievementDefinition {Id="character.title.test.play10",Event=AchievementEvent.MatchCompleted,CharacterId="test",Target=11,Coins=0,
                    RewardKind=AchievementRewardKind.Title,RewardId="title.character.test.play10"};
                var original = new AchievementDefinition {Id="character.test.10",Event=AchievementEvent.MatchCompleted,CharacterId="test",Target=10};
                foreach (var d in new[]{b,c,s,altered}) Item(d.RewardId);
                custom.Items=items.ToArray();
                catalog.Definitions=new[]{a,b,c,season,s,dependent,distinct,altered,original};
                var plan=Analyze(catalog,custom);
                Require(plan.Errors.Count==0 && plan.Redirect.Count==3,"候補3件のみ");
                ApplyPlan(catalog,custom,plan);
                Require(catalog.Definitions.Length==6 && a.Coins==0 && a.LegacyIds.Length==2 &&
                    a.TitleRewardIds().Count()==2 && season.TitleRewardIds().Single()==s.RewardId,"統合と複数称号");
                Require(dependent.Target==1 && dependent.RequiredIds.Single()==a.Id &&
                    catalog.Definitions.Contains(distinct) && catalog.Definitions.Contains(altered),"依存関係と条件変更の維持");
                Require(Analyze(catalog,custom).Redirect.Count==0,"再実行");
                AchievementSelfTest.RunTitleMigration();
                Debug.Log("Title Merge Check: PASS (No Save)");
            }
            finally
            {
                foreach (var item in items) UnityEngine.Object.DestroyImmediate(item);
                UnityEngine.Object.DestroyImmediate(custom);
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

    }
}
#endif
