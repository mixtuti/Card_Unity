using System;
using System.Collections.Generic;

namespace Game.Statistics
{
    /// <summary>Easy Saveに保存する能力統計データ。</summary>
    [Serializable]
    public sealed class AbilityStatisticsData
    {
        /// <summary>保存形式のバージョン。</summary>
        public int SchemaVersion = 1;
        /// <summary>能力ごとの累積統計。</summary>
        public List<AbilityStatisticEntry> Entries = new List<AbilityStatisticEntry>();
    }
}
