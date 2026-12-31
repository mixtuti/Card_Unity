using System;
using System.Globalization;
using System.IO;
using System.Text;
using Game.Statistics;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>保存済みの能力統計を確認するための開発ツール。</summary>
    public static class AbilityStatisticsTools
    {
        /// <summary>既定のEasy Save統計をCSVに出力する。</summary>
        [MenuItem("Tools/Poker/Export Ability Statistics CSV")]
        public static void ExportCsv()
        {
            var store = new AbilityStatisticsStore();
            if (!store.IsWritable) return;
            string path = EditorUtility.SaveFilePanel("能力統計をCSVに出力", "", "ability-statistics", "csv");
            if (string.IsNullOrEmpty(path)) return;
            var csv = new StringBuilder();
            csv.AppendLine("GameId,BalanceVersion,CharacterId,AbilityId,Operator,Rounds,Wins,Eligible,Blocked,Activated,ActivatedWins,SelfDelta,OtherDelta,ResourceGained,ResourceSpent,Recovered,ActivationRate,EligibleActivationRate");
            foreach (AbilityStatisticEntry entry in store.Data.Entries)
            {
                if (entry == null) continue;
                csv.AppendLine(string.Join(",", new[]
                {
                    Escape(entry.GameId), Escape(entry.BalanceVersion), Escape(entry.CharacterId), Escape(entry.AbilityId), entry.IsHuman ? "Human" : "CPU",
                    Number(entry.ParticipatingRounds), Number(entry.RoundWins), Number(entry.EligibleCount),
                    Number(entry.BlockedCount), Number(entry.ActivatedCount), Number(entry.ActivatedWinCount),
                    Number(entry.SelfPointsDelta), Number(entry.OtherPointsDelta),
                    Number(entry.ResourceGained), Number(entry.ResourceSpent), Number(entry.Recovered),
                    Rate(entry.ActivatedCount, entry.ParticipatingRounds), Rate(entry.ActivatedCount, entry.EligibleCount)
                }));
            }
            try
            {
                File.WriteAllText(path, csv.ToString(), new UTF8Encoding(true));
                Debug.Log("能力統計をCSVに出力しました。");
            }
            catch (Exception exception) { Debug.LogException(exception); }
        }

        /// <summary>一時ファイルでEasy Saveの保存と復元を検証し、既存の統計を変更しない。</summary>
        [MenuItem("Tools/Poker/Run Ability Save Check")]
        public static void RunSaveCheck()
        {
            string path = "ability-test-" + Guid.NewGuid().ToString("N") + ".es3";
            try
            {
                var store = new AbilityStatisticsStore(path);
                store.Record("poker", "test", "test", true, false, true, false, true, 3, -2, "v1", 2, 1, 1);
                store.Record("poker", "test", "test", true, true, true, true, false, 0, 0);
                if (!store.Save()) throw new InvalidOperationException("能力統計の保存に失敗");
                var reloaded = new AbilityStatisticsStore(path);
                if (!reloaded.IsWritable || reloaded.Data.Entries.Count != 1)
                    throw new InvalidOperationException("能力統計の読み込みに失敗");
                AbilityStatisticEntry entry = reloaded.Data.Entries[0];
                if (entry.ParticipatingRounds != 2 || entry.RoundWins != 1 || entry.EligibleCount != 2 ||
                    entry.BlockedCount != 1 || entry.ActivatedCount != 1 || entry.ActivatedWinCount != 0 ||
                    entry.SelfPointsDelta != 3 || entry.OtherPointsDelta != -2 || entry.ResourceGained != 2 || entry.ResourceSpent != 1 || entry.Recovered != 1 || !reloaded.HasSavedData)
                    throw new InvalidOperationException("復元した値が一致しません");
                Debug.Log("Ability Save Check: PASS");
            }
            finally
            {
                // テスト専用のランダム名のファイルだけを削除する。
                if (ES3.FileExists(path)) ES3.DeleteFile(path);
            }
        }

        /// <summary>CSVの文字列を引用符で囲む。</summary>
        /// <param name="value">対象文字列</param>
        /// <returns>エスケープ済みの列</returns>
        private static string Escape(string value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";

        /// <summary>整数をロケールに依存せず文字列化する。</summary>
        /// <param name="value">整数値</param>
        /// <returns>数値文字列</returns>
        private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

        /// <summary>発動率を0〜1の小数で表す。分母0なら空欄。</summary>
        /// <param name="numerator">発動数</param>
        /// <param name="denominator">比較対象数</param>
        /// <returns>発動率文字列</returns>
        private static string Rate(long numerator, long denominator) => denominator == 0 ? "" :
            ((double)numerator / denominator).ToString("0.000000", CultureInfo.InvariantCulture);
    }
}
