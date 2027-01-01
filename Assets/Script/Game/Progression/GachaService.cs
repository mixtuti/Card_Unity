using Framework.Achievements;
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
        /// <summary>カタログの表示順で、実在する抽選対象のみ列挙する。</summary>
        public static List<GachaPrize> GetPrizes(CharacterCatalog catalog)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            var result = new List<GachaPrize>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var character in catalog.GetOrderedCharacters())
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
            return result;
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
            prize.Kind == PrizeKind.Character ? IsCharacterOwned(catalog, progress, prize.Id) : progress.DesignIds.Contains(prize.Key);

        /// <summary>候補がないカテゴリの重みを実在する側へ移す。空振り率は維持する。</summary>
        public static void GetWeights(CharacterCatalog catalog, out long characters, out long designs, out long empty)
        {
            Weights(catalog.Gacha ?? new GachaSettings(), GetPrizes(catalog), out characters, out designs, out empty);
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
            System.Random random, List<GachaDrawResult> results, out string message)
        {
            message = "";
            if (catalog == null || (count != 1 && count != 10)) { message = "抽選設定が不正です。"; return false; }
            var settings = catalog.Gacha ?? new GachaSettings();
            var prizes = GetPrizes(catalog);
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
                        roll < characterWeight + designWeight ? designs[random.Next(designs.Count)] : null;
                    var result = new GachaDrawResult { Prize = prize };
                    progress.Draws++;
                    if (prize != null && !IsOwned(catalog, progress, prize))
                    {
                        result.IsNew = true;
                        if (prize.Kind == PrizeKind.Character) { progress.CharacterIds.Add(prize.Id); progress.NewCharacters++; }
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

        /// <summary>未所有キャラクターだけ選択権で入手する。所持数・IDを保存直前に再検証する。</summary>
        public static bool TryRedeem(CharacterCatalog catalog, string id)
        {
            var notices = new List<AchievementService.Notice>();
            bool saved = CoinWallet.TryUpdate(state =>
            {
                if (!ResolveRedeem(catalog, state.Progress, id)) return false;
                var ledger = state.Progress.Achievements;
                AchievementService.SetCounter(ledger, AchievementEvent.TicketUsed, AchievementGame.Any, "", state.Progress.TicketsUsed);
                AchievementService.AddEvent(ledger, "encounter:" + id, AchievementGame.Any, AchievementEvent.Encounter, id, "");
                AchievementService.Evaluate(state, AchievementService.Catalog, notices);
                return true;
            });
            if (saved) AchievementService.Publish(notices);
            return saved;
        }

        /// <summary>抽選と同じ作業用データ上で選択権を処理する。</summary>
        internal static bool ResolveRedeem(CharacterCatalog catalog, PlayerProgress progress, string id)
        {
            if (catalog == null || !catalog.GetOrderedCharacters().Exists(c => c.CharacterId == id)) return false;
            if (progress.SelectionTickets <= 0 || IsCharacterOwned(catalog, progress, id)) return false;
            checked { progress.SelectionTickets--; progress.TicketsUsed++; }
            progress.CharacterIds.Add(id);
            return true;
        }

        /// <summary>所有済みのデザインを装備、または空IDで初期外観に戻す。</summary>
        public static bool TryEquip(CharacterCatalog catalog, PrizeKind kind, string id)
        {
            if (kind != PrizeKind.Face && kind != PrizeKind.Back && kind != PrizeKind.Board) return false;
            var prize = string.IsNullOrEmpty(id) ? null : GetPrizes(catalog).Find(p => p.Kind == kind && p.Id == id);
            if (!string.IsNullOrEmpty(id) && prize == null) return false;
            return CoinWallet.TryUpdate(state =>
            {
                if (prize != null && !IsOwned(catalog, state.Progress, prize)) return false;
                if (kind == PrizeKind.Face) state.Progress.FaceId = id ?? "";
                else if (kind == PrizeKind.Back) state.Progress.BackId = id ?? "";
                else state.Progress.BoardId = id ?? "";
                return true;
            });
        }
    }
}
