using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Match;
using Framework.Customization;
using Game.Progression;
using UnityEngine;

namespace Framework.Achievements
{
    /// <summary>実績の集計・所有権付与・通知をゲーム画面から分離する。メインスレッド専用。</summary>
    public static class AchievementService
    {
        private static AchievementCatalog catalog;
        /// <summary>保存成功後にだけ通知するイベント。</summary>
        public static event Action<AchievementDefinition, AchievementUnlock> Unlocked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { catalog = null; Unlocked = null; }

        /// <summary>設定アセットを初回のみ読み込む。未作成なら既定定義で動作する。</summary>
        public static AchievementCatalog Catalog
        {
            get
            {
                if (catalog != null) return catalog;
                catalog = Resources.Load<AchievementCatalog>(AchievementCatalog.ResourceName);
                if (catalog == null)
                {
                    catalog = ScriptableObject.CreateInstance<AchievementCatalog>();
                    catalog.Definitions = AchievementCatalog.BuildDefaults(null);
                }
                return catalog;
            }
        }

        /// <summary>初回シーン開始時に旧実績を移行する。既存の実績を再通知せず、移行がある場合のみ保存。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MigrateOnStartup()
        {
            var definitions = Catalog.ValidDefinitions().ToArray();
            if (!definitions.Any(d => (d.LegacyIds?.Length ?? 0) > 0)) return;
            try
            {
                CoinWallet.TryUpdate(state => AchievementTitleMigration.Apply(state, definitions, CustomizationService.Catalog));
            }
            catch (Exception e) { Debug.LogError("旧実績の統合保存失敗: " + e); }
        }

        /// <summary>保存済み進捗を取得する。</summary>
        public static AchievementLedger Read() => CoinWallet.ReadProgress().Achievements;

        /// <summary>衣装の所有状態。将来の衣装選択画面から呼び出す。</summary>
        public static bool IsCostumeOwned(string id) => !string.IsNullOrEmpty(id) && Read().CostumeIds.Contains(id);

        /// <summary>定義の条件に一致する累積回数を合計する。</summary>
        public static long Count(AchievementLedger ledger, AchievementDefinition definition)
        {
            // 収集実績は実際に記録された種類数で集計し、重複するキャラやゲームは一種類として扱う。
            var counters=ledger.Counters.Where(c=>c!=null&&c.Count>0);
            switch(definition.Event)
            {
                case AchievementEvent.DistinctGamesPlayed: return counters.Where(c=>c.Event==AchievementEvent.MatchCompleted&&c.Game!=AchievementGame.Any).Select(c=>c.Game).Distinct().Count();
                case AchievementEvent.DistinctGamesWon: return counters.Where(c=>c.Event==AchievementEvent.MatchWon&&c.Game!=AchievementGame.Any).Select(c=>c.Game).Distinct().Count();
                case AchievementEvent.DistinctCharactersPlayed: return counters.Where(c=>c.Event==AchievementEvent.MatchCompleted&&!string.IsNullOrEmpty(c.CharacterId)).Select(c=>c.CharacterId).Distinct().Count();
                case AchievementEvent.DistinctCharactersWon: return counters.Where(c=>c.Event==AchievementEvent.MatchWon&&!string.IsNullOrEmpty(c.CharacterId)).Select(c=>c.CharacterId).Distinct().Count();
                case AchievementEvent.DistinctPokerHands: return counters.Where(c=>c.Event==AchievementEvent.PokerHand&&!string.IsNullOrEmpty(c.Detail)).Select(c=>c.Detail).Distinct().Count();
                case AchievementEvent.DistinctSpectatedGames: return counters.Where(c=>c.Event==AchievementEvent.SpectatedMatch).Select(c=>c.Game).Distinct().Count();
                case AchievementEvent.DistinctOnlineGames: return counters.Where(c=>c.Event==AchievementEvent.OnlineMatch).Select(c=>c.Game).Distinct().Count();
                case AchievementEvent.DistinctGamesWithCharacter: return counters.Where(c=>c.Event==AchievementEvent.MatchCompleted&&c.CharacterId==definition.CharacterId&&c.Game!=AchievementGame.Any).Select(c=>c.Game).Distinct().Count();
                case AchievementEvent.CharacterGameWins: return counters.Where(c=>c.Event==AchievementEvent.MatchWon&&c.CharacterId==definition.CharacterId&&c.Game!=AchievementGame.Any).Select(c=>c.Game).Distinct().Count();
                case AchievementEvent.CharacterGameAbilities: return counters.Where(c=>c.Event==AchievementEvent.AbilityUsed&&c.CharacterId==definition.CharacterId&&c.Game!=AchievementGame.Any).Select(c=>c.Game).Distinct().Count();
                case AchievementEvent.DistinctBondGames: return counters.Where(c=>c.Event==AchievementEvent.BondUsed&&c.Detail==definition.Detail).Select(c=>c.Game).Distinct().Count();
                case AchievementEvent.PlayDays: return ledger.PlayDays.Count(d=>d!=null&&!string.IsNullOrEmpty(d.Day));
                case AchievementEvent.DailyGames: return ledger.PlayDays.Where(d=>d!=null).Select(d=>Enumerable.Range(0,6).Count(i=>(d.Games&(1<<i))!=0)).DefaultIfEmpty(0).Max();
                case AchievementEvent.UnlockedCount: return ledger.Unlocks.Where(u=>u!=null&&!string.IsNullOrEmpty(u.Id)).Select(u=>u.Id).Distinct().LongCount();
                case AchievementEvent.RequiredAchievements:
                    return (definition.RequiredIds??Array.Empty<string>()).Distinct().LongCount(id=>ledger.Unlocks.Exists(u=>u!=null&&u.Id==id));
                case AchievementEvent.DistinctBonds: return counters.Where(c=>c.Event==AchievementEvent.BondUsed&&!string.IsNullOrEmpty(c.Detail)).Select(c=>c.Game+":"+c.Detail).Distinct().Count();
            }
            if (definition.Event == AchievementEvent.MatchStreak || definition.Event == AchievementEvent.RoundStreak || definition.Event==AchievementEvent.MatchLossStreak || definition.Event==AchievementEvent.RoundLossStreak || definition.Event==AchievementEvent.OnlineStreak) return ReadCounter(ledger, definition.Event, definition.Game, "best");
            return ledger.Counters.Where(c => c != null && c.Event == definition.Event &&
                (definition.Game == AchievementGame.Any || c.Game == definition.Game) &&
                (string.IsNullOrEmpty(definition.CharacterId) || c.CharacterId == definition.CharacterId) &&
                (string.IsNullOrEmpty(definition.Detail) || c.Detail == definition.Detail)).Sum(c => c.Count);
        }

        /// <summary>ゲームから確定イベントを送信する。観戦除外は呼び出し側で行う。</summary>
        /// <param name="eventId">試合・局・対象ごとに一意な再送防止ID。</param>
        /// <param name="game">ゲーム種別。</param>
        /// <param name="kind">確定イベント種別。</param>
        /// <param name="character">実プレイヤーのキャラクターID。</param>
        /// <param name="detail">役名などの固定ID。</param>
        public static void Record(string eventId, AchievementGame game, AchievementEvent kind, string character, string detail = "")
        {
            var notices = new List<Notice>();
            try
            {
                if (CoinWallet.TryUpdate(state =>
                {
                    if (!AddEvent(state.Progress.Achievements, eventId, game, kind, character, detail)) return false;
                    Evaluate(state, Catalog, notices);
                    return true;
                })) Publish(notices);
            }
            catch (Exception e) { Debug.LogError("実績保存失敗: " + e); }
        }

        /// <summary>再送されていないイベントだけを追加する。純粋ロジックとしてテスト可能。</summary>
        internal static bool AddEvent(AchievementLedger ledger, string eventId, AchievementGame game,
            AchievementEvent kind, string character, string detail, long amount = 1)
        {
            if (amount <= 0 || string.IsNullOrWhiteSpace(eventId) || ledger.EventIds.Contains(eventId)) return false;
            character = character ?? "";
            detail = detail ?? "";
            var counter = ledger.Counters.Find(c => c != null && c.Event == kind && c.Game == game &&
                c.CharacterId == character && c.Detail == detail);
            if (counter == null)
            {
                counter = new AchievementCounter { Event = kind, Game = game, CharacterId = character, Detail = detail };
                ledger.Counters.Add(counter);
            }
            checked { counter.Count += amount; }
            ledger.EventIds.Add(eventId);
            return true;
        }

        internal sealed class Notice
        {
            public AchievementDefinition Definition;
            public AchievementUnlock Unlock;
        }

        /// <summary>既存の試合報酬保存と同じトランザクションでプレイ実績を確定する。</summary>
        internal static void ApplyMatch(CoinWallet.State state, string matchId, AchievementGame game,
            string character, int rank, List<Notice> notices, AchievementMatchFacts facts = null)
        {
            if (game == AchievementGame.Any) return;
            var ledger = state.Progress.Achievements;
            if (!AddEvent(ledger, matchId + ":completed", game, AchievementEvent.MatchCompleted, character, "")) return;
            if (rank == 1) AddEvent(ledger, matchId + ":won", game, AchievementEvent.MatchWon, character, "");
            foreach (var scope in new[] { AchievementGame.Any, game })
            {
                SetCounter(ledger, AchievementEvent.MatchStreak, scope, "current", rank == 1 ? ReadCounter(ledger, AchievementEvent.MatchStreak, scope, "current") + 1 : 0);
                SetCounter(ledger, AchievementEvent.MatchStreak, scope, "best", Math.Max(ReadCounter(ledger, AchievementEvent.MatchStreak, scope, "best"), ReadCounter(ledger, AchievementEvent.MatchStreak, scope, "current")));
            }
            AchievementMatchFacts.ApplyHuman(ledger,matchId,game,character,rank,facts,Catalog,DateTime.Now);
        }

        internal static long ReadCounter(AchievementLedger ledger, AchievementEvent kind, AchievementGame game, string detail)
            => ledger.Counters.Find(c => c.Event == kind && c.Game == game && c.Detail == detail)?.Count ?? 0;

        internal static void SetCounter(AchievementLedger ledger, AchievementEvent kind, AchievementGame game, string detail, long value)
        {
            var c = ledger.Counters.Find(x => x.Event == kind && x.Game == game && x.Detail == detail);
            if (c == null) { c = new AchievementCounter { Event = kind, Game = game, Detail = detail, CharacterId = "" }; ledger.Counters.Add(c); }
            c.Count = value;
        }

        /// <summary>条件を満たした未解除の報酬を同じ保存単位に加える。</summary>
        internal static bool Evaluate(CoinWallet.State state, AchievementCatalog settings, List<Notice> notices)
        {
            var ledger = state.Progress.Achievements;
            var definitions=settings.ValidDefinitions().ToArray();
            // 旧IDを統合してから解除数や前提実績を判定する。
            bool changed=AchievementTitleMigration.Apply(state,definitions,CustomizationService.Catalog);
            var unlockedIds = new HashSet<string>(ledger.Unlocks.Where(u=>u!=null).Select(u=>u.Id));
            changed|=SyncOwned(state,settings);
            bool unlocked;
            do
            {
                unlocked=false;
                changed|=SyncMeta(ledger,definitions,unlockedIds);
                foreach (var d in definitions)
            {
                if (unlockedIds.Contains(d.Id) || Count(ledger, d) < d.Target) continue;
                if (!IsAvailable(d,settings))continue;
                // 登録ミスの報酬は解除もコイン付与もせず保留。修正後に再評価する。
                if (!TryRewardText(settings, d, out string reward)) continue;
                int coins = EffectiveCoins(settings, d);
                long nextBalance = checked(state.Balance + coins);
                switch (d.RewardKind)
                {
                    case AchievementRewardKind.Character: AddUnique(state.Progress.CharacterIds, d.RewardId); break;
                    case AchievementRewardKind.Face:
                    case AchievementRewardKind.Back:
                    case AchievementRewardKind.Board: AddUnique(state.Progress.DesignIds, d.RewardKind + ":" + d.RewardId); break;
                    case AchievementRewardKind.Costume:
                        AddUnique(ledger.CostumeIds, d.RewardId);
                        if(CustomizationService.Catalog?.Find(d.RewardId)?.Category==CustomizationCategory.Costume)
                            AddUnique(state.Progress.Customization.Owned,d.RewardId);
                        break;
                    case AchievementRewardKind.Title:
                        foreach (string id in d.TitleRewardIds()) AddUnique(state.Progress.Customization.Owned,id);
                        break;
                    case AchievementRewardKind.Bgm:
                    case AchievementRewardKind.Stamp: AddUnique(state.Progress.Customization.Owned,d.RewardId); break;
                }
                state.Balance = nextBalance;
                var unlock = new AchievementUnlock { Id = d.Id, Coins = coins,
                    UnlockedUtc = DateTime.UtcNow.ToString("o"), RewardText = reward };
                ledger.Unlocks.Add(unlock);
                unlockedIds.Add(d.Id);
                notices.Add(new Notice { Definition = d, Unlock = unlock });
                unlocked=changed=true;
                }
                // 報酬で所有権が増える場合や解除数・前提実績が変わる場合も同じ保存で確定。
                changed|=SyncOwned(state,settings);
            } while(unlocked);
            return changed;
        }

        /// <summary>友人対戦で達成可能な実績だけを解放。未実装のランク戦は準備中。</summary>
        public static bool IsAvailable(AchievementDefinition definition, AchievementCatalog settings)
        {
            if(!IsOnline(definition.Event))return true;
            if(settings.EnableOnlineAchievements)return true;
            if(!settings.EnableFriendOnlineAchievements)return false;

            if(definition.Event==AchievementEvent.DistinctOnlineGames)return definition.Target<=6;
            if(definition.Event==AchievementEvent.OnlineFeature)
                return definition.Detail=="friend"||definition.Detail=="rematch"||definition.Detail=="fullHuman"||
                    definition.Detail=="comeback"||definition.Detail=="close"||definition.Detail=="rounds"||
                    definition.Detail=="roundWins"||definition.Detail=="abilities"||definition.Detail=="bonds";
            return true;
        }

        public static bool IsOnline(AchievementEvent e) => e==AchievementEvent.OnlineMatch||e==AchievementEvent.OnlineWin||
            e==AchievementEvent.OnlineStreak||e==AchievementEvent.OnlineFeature||e==AchievementEvent.DistinctOnlineGames;

        /// <summary>既に所有しているアセットを数える。デバッグ全解放は含めない。</summary>
        private static bool SyncOwned(CoinWallet.State state,AchievementCatalog settings)
        {
            var p=state.Progress;var ledger=p.Achievements;
            bool changed=false;
            void Set(AchievementEvent e,long n)
            {
                if(ReadCounter(ledger,e,AchievementGame.Any,"")==n)return;
                SetCounter(ledger,e,AchievementGame.Any,"",n);changed=true;
            }
            if(settings.Characters!=null)
            {
                var expected=settings.Characters.GetOrderedCharacters();
                Set(AchievementEvent.OwnedCharacters,expected.Count(c=>p.CharacterIds.Contains(c.CharacterId)||settings.Characters.IsInitiallyUnlocked(c.CharacterId)));
            }
            Set(AchievementEvent.OwnedCardDesigns,p.DesignIds.Where(x=>x!=null&&(x.StartsWith("Face:",StringComparison.Ordinal)||x.StartsWith("Back:",StringComparison.Ordinal))).Distinct().Count());
            Set(AchievementEvent.OwnedBoards,p.DesignIds.Where(x=>x!=null&&x.StartsWith("Board:",StringComparison.Ordinal)).Distinct().Count());
            var custom=CustomizationService.Catalog;
            var items=(custom?.Items??Array.Empty<CustomizationItemData>()).Where(x=>x!=null&&custom.Find(x.Id)==x).ToArray();
            Set(AchievementEvent.StampUsed,p.Customization.StampUses);
            Set(AchievementEvent.DistinctStampsUsed,items.Where(x=>x.Category==CustomizationCategory.Stamp&&p.Customization.UsedIds.Contains(x.Id)).Select(x=>x.Id).Distinct().Count());
            Set(AchievementEvent.OwnedCostumes,ledger.CostumeIds.Concat(items.Where(x=>x.Category==CustomizationCategory.Costume&&CustomizationService.IsOwned(p.Customization,x)).Select(x=>x.Id)).Where(x=>!string.IsNullOrEmpty(x)).Distinct().Count());
            void SetDetail(AchievementEvent e,string detail,long n)
            {
                if(ReadCounter(ledger,e,AchievementGame.Any,detail)==n)return;
                SetCounter(ledger,e,AchievementGame.Any,detail,n);changed=true;
            }
            foreach(string category in new[]{"Face","Back","Board","Costume","Bgm","Title","Stamp"})
            {
                var owned=category=="Face"||category=="Back"||category=="Board"
                    ? p.DesignIds.Where(x=>x!=null&&x.StartsWith(category+":",StringComparison.Ordinal)).Select(x=>x.Substring(category.Length+1))
                    : items.Where(x=>x.Category.ToString()==category&&CustomizationService.IsOwned(p.Customization,x)).Select(x=>x.Id);
                if(category=="Costume")owned=owned.Concat(ledger.CostumeIds.Where(x=>!string.IsNullOrEmpty(x)));
                SetDetail(AchievementEvent.CustomizationOwned,category,owned.Distinct().Count());
                SetDetail(AchievementEvent.CustomizationDistinctEquipped,category,p.Customization.EquippedKeys.Where(x=>x!=null&&x.StartsWith(category+":",StringComparison.Ordinal)).Distinct().Count());
            }
            // 季節に関係なく、登録された排出候補の所有状況を同じセーブへ反映する。
            if (settings.Characters != null)
                changed |= GachaCollectionAchievements.Sync(settings.Characters, p);
            return changed;
        }

        private static bool SyncMeta(AchievementLedger ledger,AchievementDefinition[] definitions,HashSet<string> unlockedIds)
        {
            bool changed=false;
            void Set(AchievementEvent e,long n)
            {
                if(ReadCounter(ledger,e,AchievementGame.Any,"")==n)return;
                SetCounter(ledger,e,AchievementGame.Any,"",n);changed=true;
            }
            Set(AchievementEvent.UnlockedRareCount,definitions.Count(d=>d.Rarity>=AchievementRarity.Gold&&unlockedIds.Contains(d.Id)));
            Set(AchievementEvent.UnlockedSecretCount,definitions.Count(d=>d.HiddenUntilUnlocked&&unlockedIds.Contains(d.Id)));
            return changed;
        }

        private static void AddUnique(List<string> list, string id) { if (!list.Contains(id)) list.Add(id); }

        /// <summary>報酬の参照を検証する。既存デザイン一覧に登録済みの実アセットだけを使用する。</summary>
        /// <summary>称号報酬を優先する場合の実際のコイン報酬を取得する。</summary>
        public static int EffectiveCoins(AchievementCatalog settings, AchievementDefinition d)
        {
            // 統合済みの実績では設定にかかわらず称号のみを新規付与する。
            if (d.RewardKind == AchievementRewardKind.Title && (d.LegacyIds?.Length ?? 0) > 0) return 0;
            if (!settings.PreferTitleReward) return d.Coins;
            if (d.RewardKind == AchievementRewardKind.Title) return 0;
            if (d.RewardKind != AchievementRewardKind.None) return d.Coins;
            foreach (var linked in settings.ValidDefinitions())
            {
                if (linked.RewardKind != AchievementRewardKind.Title || linked.Event != AchievementEvent.RequiredAchievements ||
                    linked.RequiredIds == null || linked.RequiredIds.Length != 1 || linked.RequiredIds[0] != d.Id) continue;
                var item = CustomizationService.Catalog?.Find(linked.RewardId);
                if (item != null && item.Category == CustomizationCategory.Title) return 0;
            }
            return d.Coins;
        }

        public static bool TryRewardText(AchievementCatalog settings, AchievementDefinition d, out string text)
        {
            int coins = EffectiveCoins(settings, d);
            text = coins > 0 ? "+" + coins + " コイン" : "";
            if (d.RewardKind == AchievementRewardKind.None)
            {
                if (string.IsNullOrEmpty(text)) text = "";
                return true;
            }
            if (string.IsNullOrWhiteSpace(d.RewardId)) return false;
            string label;
            if (d.RewardKind == AchievementRewardKind.Costume)
                label = "衣装：" + (string.IsNullOrEmpty(d.RewardLabel) ? d.RewardId : d.RewardLabel);
            else if (d.RewardKind == AchievementRewardKind.Title)
            {
                if (!AchievementTitleMigration.TryTitleText(d, CustomizationService.Catalog, out label)) return false;
            }
            else if(d.RewardKind==AchievementRewardKind.Bgm||d.RewardKind==AchievementRewardKind.Stamp)
            {
                var item=CustomizationService.Catalog?.Find(d.RewardId);
                if(item==null||item.Category.ToString()!=d.RewardKind.ToString())return false;
                label=CustomizationService.CategoryName(item.Category)+"："+item.DisplayName;
            }
            else
            {
                if (settings.Characters == null) return false;
                var prize = GachaService.GetPrizes(settings.Characters).Find(p =>
                    p.Kind.ToString() == d.RewardKind.ToString() && p.Id == d.RewardId);
                if (prize == null) return false;
                label = (d.RewardKind == AchievementRewardKind.Character ? "キャラ：" : "デザイン：") + prize.Name;
            }
            text += (text.Length == 0 ? "" : " / ") + label;
            return true;
        }

        /// <summary>条件変更・報酬登録の修正後に未解除分を再評価する。</summary>
        public static void Reconcile()
        {
            var notices = new List<Notice>();
            try
            {
                if (CoinWallet.TryUpdate(state =>
                {
                    var ledger = state.Progress.Achievements;
                    // 旧セーブに既に保存されているガチャ回数・消費総額は再利用する。
                    long draws = Math.Max(state.Progress.Draws, ReadCounter(ledger, AchievementEvent.GachaDraw, AchievementGame.Any, ""));
                    long spent = Math.Max(state.Progress.CoinsSpent, ReadCounter(ledger, AchievementEvent.CoinsSpent, AchievementGame.Any, ""));
                    bool changed = draws != ReadCounter(ledger, AchievementEvent.GachaDraw, AchievementGame.Any, "") ||
                        spent != ReadCounter(ledger, AchievementEvent.CoinsSpent, AchievementGame.Any, "");
                    if (changed)
                    {
                        SetCounter(ledger, AchievementEvent.GachaDraw, AchievementGame.Any, "", draws);
                        SetCounter(ledger, AchievementEvent.CoinsSpent, AchievementGame.Any, "", spent);
                    }
                    changed |= Evaluate(state, Catalog, notices);
                    return changed || notices.Count > 0;
                }))
                    Publish(notices);
            }
            catch (Exception e) { Debug.LogError("実績再評価失敗: " + e); }
        }

        /// <summary>保存成功後にだけ通知を配信する。UI失敗で確定済みの保存を失敗扱いしない。</summary>
        internal static void Publish(List<Notice> notices)
        {
            foreach (var n in notices)
            {
                try { Unlocked?.Invoke(n.Definition, n.Unlock); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }
    }
}
