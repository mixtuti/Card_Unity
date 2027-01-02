using Framework.Achievements;
using Framework.Customization;
using System;
using System.Collections.Generic;
using Framework.Match;
using Game.Characters;
using UnityEngine;

namespace Game.Progression
{
    /// <summary>抽選・所有判定・選択権を画面から独立して管理する。</summary>
    public static class GachaService
    {
        // メインスレッドで乱数を共有し、短い間隔の連続抽選でも毎回再シードしない。
        private static readonly System.Random DrawRandom = new System.Random();
        /// <summary>従来のキャラクター・カード・卓だけを列挙する。既存盤面などの呼び出しとの互換性を維持。</summary>
        public static List<GachaPrize> GetPrizes(CharacterCatalog catalog) => GetPrizes(catalog, null);

        // テストでは実環境のResourcesを参照しないカタログを渡す。
        internal static List<GachaPrize> GetPrizes(CharacterCatalog catalog, CustomizationCatalog custom)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            var result = new List<GachaPrize>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var orderedCharacters = catalog.GetOrderedCharacters();
            var knownCharacters = new HashSet<string>(StringComparer.Ordinal);
            foreach (var character in orderedCharacters) knownCharacters.Add(character.CharacterId);
            foreach (var character in orderedCharacters)
                Add(result, keys, new GachaPrize
                {
                    Kind = PrizeKind.Character, Id = character.CharacterId, Name = character.DisplayName,
                    Preview = character.Appearance != null ? character.Appearance.NormalIcon : null,
                    Color = character.Appearance != null ? character.Appearance.PrimaryColor : Color.gray,
                    Character = character
                });
            var settings = catalog.Gacha ?? new GachaSettings();
            foreach (var face in settings.FaceRewards ?? Array.Empty<Game.Cards.Design.CardFaceDesign>())
                if (face != null) Add(result, keys, new GachaPrize { Kind = PrizeKind.Face, Id = face.DesignId,
                    Name = face.DisplayName, Preview = face.BackgroundSprite, Color = face.BackgroundColor, Face = face });
            foreach (var back in settings.BackRewards ?? Array.Empty<Game.Cards.Design.CardBackDesign>())
                if (back != null) Add(result, keys, new GachaPrize { Kind = PrizeKind.Back, Id = back.DesignId,
                    Name = back.DisplayName, Preview = back.BackSprite, Color = back.BackColor, Back = back });
            foreach (var board in settings.BoardRewards ?? Array.Empty<Game.Table.Design.BoardDesign>())
                if (board != null) Add(result, keys, new GachaPrize { Kind = PrizeKind.Board, Id = board.DesignId,
                    Name = board.DisplayName, Preview = board.BackgroundSprite, Color = board.BackgroundColor, Board = board });
            if (custom != null)
            {
                var items = custom.Items ?? Array.Empty<CustomizationItemData>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var duplicates = new HashSet<string>(StringComparer.Ordinal);
                foreach (var entry in items)
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.Id) && !seen.Add(entry.Id))
                        duplicates.Add(entry.Id);
                foreach (var item in items)
                {
                    if (item == null || string.IsNullOrWhiteSpace(item.Id) || duplicates.Contains(item.Id) ||
                        string.IsNullOrWhiteSpace(item.DisplayName) || !Enum.IsDefined(typeof(CustomizationCategory),item.Category)) continue;
                    string scope = item.Category == CustomizationCategory.Costume ? item.Appearance?.CharacterId : "";
                    if (!CustomizationService.Valid(item,item.Category,scope)) continue;
                    if (item.Category == CustomizationCategory.Costume &&
                        (item.Appearance.NormalIcon == null || !knownCharacters.Contains(scope))) continue;
                    Add(result,keys,new GachaPrize
                    {
                        Kind = KindFor(item.Category), Id = item.Id, Name = item.DisplayName, Customization = item,
                        Preview = item.Preview != null ? item.Preview : item.Appearance != null && item.Category == CustomizationCategory.Costume ? item.Appearance.NormalIcon : item.StampImage,
                        Color = item.Category == CustomizationCategory.Title ? item.TitleColor : Color.gray,
                        Weight = CustomWeight(settings,item)
                    });
                }
            }
            return result;
        }

        /// <summary>保存用の報酬種別に変換する。</summary>
        public static PrizeKind KindFor(CustomizationCategory category)
        {
            switch(category)
            {
                case CustomizationCategory.Costume: return PrizeKind.Costume;
                case CustomizationCategory.Bgm: return PrizeKind.Bgm;
                case CustomizationCategory.Title: return PrizeKind.Title;
                case CustomizationCategory.Stamp: return PrizeKind.Stamp;
                default: return PrizeKind.Empty;
            }
        }

        public static bool IsDesign(PrizeKind kind) => kind == PrizeKind.Face || kind == PrizeKind.Back || kind == PrizeKind.Board;

        private static int CustomWeight(GachaSettings settings, CustomizationItemData item)
        {
            if(item.OverrideGachaWeight) return Math.Max(0,item.GachaWeight);
            switch(item.Rarity)
            {
                case CustomizationRarity.Rare: return Math.Max(0,settings.RareWeight);
                case CustomizationRarity.Epic: return Math.Max(0,settings.EpicWeight);
                case CustomizationRarity.Legendary: return Math.Max(0,settings.LegendaryWeight);
                default: return Math.Max(0,settings.NormalWeight);
            }
        }

        private static List<GachaPrize> DrawPrizes(CharacterCatalog catalog, CustomizationCatalog custom)
        {
            int season = SeasonGacha.ActivePool;
            return GetPrizes(catalog,custom).FindAll(p => IsPoolCandidate(p, season));
        }

        private static bool IsPoolCandidate(GachaPrize p, int season) => SeasonGacha.Of(p) == season &&
            (p.Customization == null || (!SpecialTitleCodes.IsSpecial(p.Customization) && p.Customization.GachaEligible && p.Weight > 0));

        /// <summary>外観グループから重み付きで抽選する。等しい重みなら従来の均等抽選。</summary>
        private static GachaPrize PickDesign(List<GachaPrize> prizes, System.Random random)
        {
            if(prizes.TrueForAll(p => p.Weight == prizes[0].Weight)) return prizes[random.Next(prizes.Count)];
            long total = 0;
            foreach(var prize in prizes) total += prize.Weight;
            double roll = random.NextDouble() * total;
            foreach(var prize in prizes)
            {
                roll -= prize.Weight;
                if(roll < 0) return prize;
            }
            return prizes[prizes.Count-1];
        }

        private static void Add(List<GachaPrize> result, HashSet<string> keys, GachaPrize prize)
        {
            if (!string.IsNullOrWhiteSpace(prize.Id) && keys.Add(prize.Key))
                result.Add(prize);
        }

        /// <summary>本来のキャラクター所有状態。デバッグ設定は含まない。</summary>
        public static bool IsCharacterOwned(CharacterCatalog catalog, PlayerProgress progress, string id) =>
            catalog != null && (catalog.IsInitiallyUnlocked(id) || progress.CharacterIds.Contains(id));

        /// <summary>実際に使用できるか。デバッグ全解放は抽選と所有状態に影響しない。</summary>
        public static bool CanUseCharacter(CharacterCatalog catalog, PlayerProgress progress, string id, bool cpu) =>
            catalog != null && (catalog.IsDebugUnlockActive || (cpu && catalog.AllowLockedCpu) || IsCharacterOwned(catalog, progress, id));

        /// <summary>報酬の本来の所有状態。</summary>
        public static bool IsOwned(CharacterCatalog catalog, PlayerProgress progress, GachaPrize prize) =>
            prize.Kind == PrizeKind.Character ? IsCharacterOwned(catalog, progress, prize.Id) :
            prize.Customization != null ? CustomizationService.IsOwned(progress.Customization,prize.Customization) :
            progress.DesignIds.Contains(prize.Key);

        /// <summary>候補がないカテゴリの重みを実在する側へ移す。空振り率は維持する。</summary>
        public static void GetWeights(CharacterCatalog catalog, out long characters, out long designs, out long empty)
        {
            GetWeights(catalog,CustomizationService.Catalog,out characters,out designs,out empty);
        }

        internal static void GetWeights(CharacterCatalog catalog, CustomizationCatalog custom, out long characters, out long designs, out long empty)
        {
            Weights(catalog.Gacha ?? new GachaSettings(), DrawPrizes(catalog,custom), out characters, out designs, out empty);
        }

        /// <summary>抽選可能な未所有報酬が存在するか。画面と抽選で同じ条件を使用する。</summary>
        public static bool HasDrawablePrize(CharacterCatalog catalog, PlayerProgress progress)
        {
            var prizes = DrawPrizes(catalog,CustomizationService.Catalog);
            Weights(catalog.Gacha ?? new GachaSettings(),prizes,out long c,out long d,out _);
            return prizes.Exists(p => !IsOwned(catalog,progress,p) && (p.Kind == PrizeKind.Character ? c > 0 : d > 0));
        }

        /// <summary>全有効登録品。抽選対象外の景品も図鑑で確認できる。</summary>
        public static List<GachaPrize> GetRegisteredPrizes(CharacterCatalog catalog) =>
            GetPrizes(catalog, CustomizationService.Catalog);

        /// <summary>指定シーズンの実際の排出候補と1回あたりの確率。0%の候補は含めない。</summary>
        public static List<GachaPoolEntry> GetDrawPool(CharacterCatalog catalog, int season, out double emptyChance) =>
            BuildPool(catalog.Gacha ?? new GachaSettings(), GetRegisteredPrizes(catalog), season, out emptyChance);

        /// <summary>抽選と同じグループ重みと個別重みで確率を計算する。所有状態による再抽選は行わない。</summary>
        internal static List<GachaPoolEntry> BuildPool(GachaSettings settings, List<GachaPrize> registered, int season, out double emptyChance)
        {
            var prizes = registered.FindAll(p => IsPoolCandidate(p, season));
            Weights(settings, prizes, out long c, out long d, out long e);
            long total = c + d + e;
            emptyChance = total > 0 ? (double)e / total : 0;
            var pool = new List<GachaPoolEntry>();
            if (total <= 0) return pool;
            int characterCount = prizes.FindAll(p => p.Kind == PrizeKind.Character).Count;
            long designTotal = 0;
            foreach (var p in prizes) if (p.Kind != PrizeKind.Character) designTotal += p.Weight;
            foreach (var p in prizes)
            {
                double chance = p.Kind == PrizeKind.Character
                    ? (characterCount > 0 ? (double)c / total / characterCount : 0)
                    : (designTotal > 0 ? (double)d / total * p.Weight / designTotal : 0);
                if (chance > 0) pool.Add(new GachaPoolEntry(p, chance));
            }
            return pool;
        }

        /// <summary>現在のガチャでの1回あたりの確率 (0〜1)。重複候補も含む。</summary>
        public static double DrawChance(CharacterCatalog catalog, PrizeKind kind, string id)
        {
            var entries = GetDrawPool(catalog, SeasonGacha.ActivePool, out _);
            return entries.Find(p => p.Prize.Kind == kind && p.Prize.Id == id)?.Chance ?? 0;
        }

        private static void Weights(GachaSettings settings, List<GachaPrize> prizes, out long characters, out long designs, out long empty)
        {
            characters = Math.Max(0, settings.CharacterWeight);
            designs = Math.Max(0, settings.DesignWeight);
            empty = Math.Max(0, settings.EmptyWeight);
            bool hasCharacters = prizes.Exists(p => p.Kind == PrizeKind.Character);
            bool hasDesigns = prizes.Exists(p => p.Kind != PrizeKind.Character);
            if (!hasCharacters) { if (hasDesigns) designs += characters; characters = 0; }
            if (!hasDesigns) { if (hasCharacters) characters += designs; designs = 0; }
        }

        /// <summary>設定された単価で1連または10連を行い、結果と消費を一括保存する。</summary>
        public static bool TryDraw(CharacterCatalog catalog, int count, out List<GachaDrawResult> results, out string message)
        {
            var localResults = new List<GachaDrawResult>();
            string localMessage = "";
            var notices = new List<AchievementService.Notice>();
            bool success = CoinWallet.TryUpdate(state =>
            {
                if (!TryResolveDraw(catalog, state.Progress, ref state.Balance, count, DrawRandom, localResults, out localMessage)) return false;
                var ledger = state.Progress.Achievements;
                AchievementService.SetCounter(ledger, AchievementEvent.GachaDraw, AchievementGame.Any, "", state.Progress.Draws);
                AchievementService.SetCounter(ledger, AchievementEvent.CoinsSpent, AchievementGame.Any, "", state.Progress.CoinsSpent);
                int newCount = 0;
                foreach (var result in localResults)
                    if (result.IsNew && result.Prize != null && result.Prize.Kind == PrizeKind.Character)
                    {
                        newCount++;
                        AchievementService.AddEvent(ledger, "encounter:" + result.Prize.Id, AchievementGame.Any, AchievementEvent.Encounter, result.Prize.Id, "");
                    }
                if (count == 10 && newCount >= 3) AchievementService.AddEvent(ledger, "gacha.triple:" + state.Progress.Draws, AchievementGame.Any, AchievementEvent.GachaTriple, "", "");
                if (count == 10)
                {
                    if (localResults.FindAll(r => r.IsNew && r.Prize?.Customization?.Rarity == CustomizationRarity.Legendary).Count >= 2)
                        AchievementService.AddEvent(ledger, "gacha.legendary2:" + state.Progress.Draws, AchievementGame.Any, AchievementEvent.GachaDrawFeature, "", "legendary2");
                    if (localResults.Count == 10 && localResults.TrueForAll(r => r.IsNew))
                        AchievementService.AddEvent(ledger, "gacha.allnew:" + state.Progress.Draws, AchievementGame.Any, AchievementEvent.GachaDrawFeature, "", "allnew");
                }
                AchievementService.Evaluate(state, AchievementService.Catalog, notices);
                return true;
            });
            if (success) AchievementService.Publish(notices);
            results = success ? localResults : new List<GachaDrawResult>();
            message = localMessage;
            return success;
        }

        /// <summary>指定状態に抽選を適用する。保存・Unity乱数に依存しないためテストにも使える。</summary>
        /// <remarks>呼び出し側の作業用状態のみ変更する。失敗時は保存しない。</remarks>
        internal static bool TryResolveDraw(CharacterCatalog catalog, PlayerProgress progress, ref long balance, int count,
            System.Random random, List<GachaDrawResult> results, out string message) =>
            TryResolveDraw(catalog,progress,ref balance,count,random,results,out message,CustomizationService.Catalog);

        internal static bool TryResolveDraw(CharacterCatalog catalog, PlayerProgress progress, ref long balance, int count,
            System.Random random, List<GachaDrawResult> results, out string message, CustomizationCatalog custom)
        {
            message = "";
            if (catalog == null || (count != 1 && count != 10)) { message = "抽選設定が不正です。"; return false; }
            var settings = catalog.Gacha ?? new GachaSettings();
            var prizes = DrawPrizes(catalog,custom);
            var characters = prizes.FindAll(prize => prize.Kind == PrizeKind.Character);
            var designs = prizes.FindAll(prize => prize.Kind != PrizeKind.Character);
            Weights(settings, prizes, out long characterWeight, out long designWeight, out long emptyWeight);
            long total = characterWeight + designWeight + emptyWeight;
            // 解放可能な報酬がない場合は無意味なコイン消費を防止する。
            if (!prizes.Exists(p => !IsOwned(catalog, progress, p) &&
                (p.Kind == PrizeKind.Character ? characterWeight > 0 : designWeight > 0)))
            { message = "抽選で獲得できる未解放報酬がありません。"; return false; }
            if (settings.CostPerDraw <= 0 || settings.MissesPerTicket <= 0 || total <= 0)
            { message = "ガチャの設定値を確認してください。"; return false; }
            long cost = (long)settings.CostPerDraw * count;
            if (balance < cost) { message = "コインが足りません。"; return false; }
            checked
            {
                for (int i = 0; i < count; i++)
                {
                    // 200連等の追加仕様でも重みのint加算オーバーフローを起こさない。
                    double roll = random.NextDouble() * total;
                    GachaPrize prize = roll < characterWeight ? characters[random.Next(characters.Count)] :
                        roll < characterWeight + designWeight ? PickDesign(designs,random) : null;
                    var result = new GachaDrawResult { Prize = prize };
                    progress.Draws++;
                    if (prize != null && !IsOwned(catalog, progress, prize))
                    {
                        result.IsNew = true;
                        if (prize.Kind == PrizeKind.Character) { progress.CharacterIds.Add(prize.Id); progress.NewCharacters++; }
                        else if(prize.Customization != null) { progress.Customization.Owned.Add(prize.Id); progress.NewCustomizations++; }
                        else { progress.DesignIds.Add(prize.Key); progress.NewDesigns++; }
                    }
                    else
                    {
                        progress.Misses++;
                        long accumulated = (long)progress.MissProgress + 1;
                        result.TicketsGranted = accumulated / settings.MissesPerTicket;
                        progress.MissProgress = (int)(accumulated % settings.MissesPerTicket);
                        progress.SelectionTickets += result.TicketsGranted;
                        progress.TicketsEarned += result.TicketsGranted;
                    }
                    results.Add(result);
                }
                balance -= cost;
                progress.CoinsSpent += cost;
            }
            return true;
        }

        /// <summary>従来のキャラクター選択権API。</summary>
        public static bool TryRedeem(CharacterCatalog catalog, string id) => TryRedeem(catalog,PrizeKind.Character,id);

        /// <summary>選択権で許可済み報酬を入手する。所持数・IDを保存直前に再検証する。</summary>
        public static bool TryRedeem(CharacterCatalog catalog, PrizeKind kind, string id)
        {
            var notices = new List<AchievementService.Notice>();
            bool saved = CoinWallet.TryUpdate(state =>
            {
                if (!ResolveRedeem(catalog, state.Progress, kind, id, CustomizationService.Catalog)) return false;
                var ledger = state.Progress.Achievements;
                AchievementService.SetCounter(ledger, AchievementEvent.TicketUsed, AchievementGame.Any, "", state.Progress.TicketsUsed);
                if(kind == PrizeKind.Character) AchievementService.AddEvent(ledger, "encounter:" + id, AchievementGame.Any, AchievementEvent.Encounter, id, "");
                AchievementService.Evaluate(state, AchievementService.Catalog, notices);
                return true;
            });
            if (saved) AchievementService.Publish(notices);
            return saved;
        }

        /// <summary>抽選と同じ作業用データ上で選択権を処理する。</summary>
        internal static bool ResolveRedeem(CharacterCatalog catalog, PlayerProgress progress, string id) =>
            ResolveRedeem(catalog,progress,PrizeKind.Character,id,null);

        /// <summary>選択権の対象・所有状態・所持枚数を検証する。</summary>
        public static bool CanRedeem(CharacterCatalog catalog, PlayerProgress progress, PrizeKind kind, string id) =>
            CanRedeem(catalog,progress,GetPrizes(catalog,CustomizationService.Catalog).Find(p => p.Kind == kind && p.Id == id));

        private static bool CanRedeem(CharacterCatalog catalog, PlayerProgress progress, GachaPrize prize)
        {
            if(prize == null || progress.SelectionTickets <= 0 || IsOwned(catalog,progress,prize)) return false;
            if (SeasonGacha.Of(prize) != 0 && SeasonGacha.Of(prize) != SeasonGacha.Current) return false;
            return prize.Kind == PrizeKind.Character ||
                (prize.Customization != null ? !SpecialTitleCodes.IsSpecial(prize.Customization) && prize.Customization.TicketEligible :
                    IsDesign(prize.Kind) && (catalog.Gacha ?? new GachaSettings()).AllowDesignTickets);
        }

        internal static bool ResolveRedeem(CharacterCatalog catalog, PlayerProgress progress, PrizeKind kind, string id, CustomizationCatalog custom)
        {
            if(catalog == null) return false;
            var prize = GetPrizes(catalog,custom).Find(p => p.Kind == kind && p.Id == id);
            if(!CanRedeem(catalog,progress,prize)) return false;
            checked { progress.SelectionTickets--; progress.TicketsUsed++; }
            if(kind == PrizeKind.Character) progress.CharacterIds.Add(id);
            else if(prize.Customization != null) progress.Customization.Owned.Add(id);
            else progress.DesignIds.Add(prize.Key);
            return true;
        }

        /// <summary>所有済みのデザインを装備、または空IDで初期外観に戻す。</summary>
        public static bool TryEquip(CharacterCatalog catalog, PrizeKind kind, string id)
        {
            if (kind != PrizeKind.Face && kind != PrizeKind.Back && kind != PrizeKind.Board) return false;
            var prize = string.IsNullOrEmpty(id) ? null : GetPrizes(catalog).Find(p => p.Kind == kind && p.Id == id);
            if (!string.IsNullOrEmpty(id) && prize == null) return false;
            return CustomizationService.Update(state =>
            {
                if (prize != null && !IsOwned(catalog, state.Progress, prize)) return false;
                string old=kind==PrizeKind.Face?state.Progress.FaceId:kind==PrizeKind.Back?state.Progress.BackId:state.Progress.BoardId;
                if((old??"")== (id??""))return false;
                CustomizationService.RecordChange(state.Progress,kind.ToString(),new[]{id});
                if (kind == PrizeKind.Face) state.Progress.FaceId = id ?? "";
                else if (kind == PrizeKind.Back) state.Progress.BackId = id ?? "";
                else state.Progress.BoardId = id ?? "";
                return true;
            });
        }
    }
}
