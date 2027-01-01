using System;
using UnityEngine;

namespace Game.Statistics
{
    /// <summary>能力統計の集計とEasy Save 3による永続化。ゲーム固有の型に依存しない。</summary>
    public sealed class AbilityStatisticsStore
    {
        /// <summary>統計専用の保存ファイル名。</summary>
        public const string DefaultFilePath = "ability-statistics.es3";
        /// <summary>Easy Saveの統計キー。</summary>
        public const string SaveKey = "ability-statistics-v1";
        /// <summary>保存先。</summary>
        private readonly string filePath;
        /// <summary>未保存の変更があるか。</summary>
        private bool dirty;
        /// <summary>既存データの読み込みエラー時は上書きを防ぐ。</summary>
        private bool writable = true;
        /// <summary>既存ファイルの読み込みが正常で保存可能か。</summary>
        public bool IsWritable => writable;
        /// <summary>既存の保存キーを正常に読み込んだか。</summary>
        public bool HasSavedData { get; private set; }
        /// <summary>現在の累積値。</summary>
        public AbilityStatisticsData Data { get; private set; } = new AbilityStatisticsData();

        /// <summary>既存の統計を読み込む。なければ空のデータから始める。</summary>
        /// <param name="path">Easy Saveのファイルパス</param>
        public AbilityStatisticsStore(string path = DefaultFilePath)
        {
            filePath = string.IsNullOrWhiteSpace(path) ? DefaultFilePath : path;
            try
            {
                if (ES3.KeyExists(SaveKey, filePath))
                {
                    AbilityStatisticsData loaded = ES3.Load<AbilityStatisticsData>(SaveKey, filePath);
                    if (loaded == null || loaded.SchemaVersion != 1 || loaded.Entries == null)
                        throw new InvalidOperationException("未対応または不正な能力統計データです。");
                    Data = loaded;
                    HasSavedData = true;
                }
            }
            catch (Exception exception)
            {
                writable = false;
                Debug.LogError("能力統計の読み込みに失敗しました。既存ファイルは上書きしません。\n" + exception);
            }
        }

        /// <summary>1能力の1局分の記録を累積する。呼び出し側で局の重複を防ぐ。</summary>
        /// <param name="gameId">ゲームID</param>
        /// <param name="characterId">キャラクターID</param>
        /// <param name="abilityId">能力ID</param>
        /// <param name="isHuman">人間の操作か</param>
        /// <param name="won">局勝利したか</param>
        /// <param name="eligible">発動条件を満たしたか</param>
        /// <param name="blocked">使用制限で発動できなかったか</param>
        /// <param name="activated">実際に発動したか</param>
        /// <param name="selfDelta">自身の点数増減</param>
        /// <param name="otherDelta">他者の点数増減</param>
        /// <param name="balanceVersion">バランス調整のバージョン</param>
        /// <param name="resourceGained">獲得リソース数</param>
        /// <param name="resourceSpent">消費リソース数</param>
        /// <param name="recovered">回復した能力回数</param>
        /// <param name="activationCount">1局内の実発動回数。-1は従来通りboolで集計。</param>
        /// <param name="eligibleCount">1局内の条件成立数。-1は従来方式。</param>
        /// <param name="blockedCount">1局内の制限回数。-1は従来方式。</param>
        public void Record(string gameId, string characterId, string abilityId, bool isHuman,
            bool won, bool eligible, bool blocked, bool activated, int selfDelta, int otherDelta, string balanceVersion = "v1", int resourceGained = 0, int resourceSpent = 0, int recovered = 0,
            int activationCount = -1, int eligibleCount = -1, int blockedCount = -1)
        {
            if (string.IsNullOrWhiteSpace(balanceVersion)) balanceVersion = "v1";
            AbilityStatisticEntry entry = Data.Entries.Find(e => e != null && e.GameId == gameId &&
                e.CharacterId == characterId && e.AbilityId == abilityId && e.IsHuman == isHuman &&
                e.BalanceVersion == balanceVersion);
            if (entry == null)
            {
                entry = new AbilityStatisticEntry
                {
                    GameId = gameId, CharacterId = characterId, AbilityId = abilityId, IsHuman = isHuman, BalanceVersion = balanceVersion
                };
                Data.Entries.Add(entry);
            }
            entry.ParticipatingRounds++;
            if (won) entry.RoundWins++;
            entry.EligibleCount += eligibleCount >= 0 ? eligibleCount : (eligible ? 1 : 0);
            entry.BlockedCount += blockedCount >= 0 ? blockedCount : (blocked ? 1 : 0);
            if (activated)
            {
                entry.ActivatedCount += activationCount >= 0 ? activationCount : 1;
                if (won) entry.ActivatedWinCount++;
                entry.SelfPointsDelta += selfDelta;
                entry.OtherPointsDelta += otherDelta;
            }
            entry.ResourceGained += resourceGained;
            entry.ResourceSpent += resourceSpent;
            entry.Recovered += recovered;
            dirty = true;
        }

        /// <summary>変更があるときだけ統計を保存する。失敗時は次回に再試行する。</summary>
        /// <returns>保存済み、または変更がない場合true</returns>
        public bool Save()
        {
            if (!dirty) return true;
            if (!writable) return false;
            try
            {
                ES3.Save(SaveKey, Data, filePath);
                dirty = false;
                HasSavedData = true;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError("能力統計を保存できませんでした。\n" + exception);
                return false;
            }
        }
    }
}
