using System;
using UnityEngine;

namespace Game.Progression
{
    /// <summary>端末日時と季節ガチャの選択状態を管理する。デバッグ固定は保存しない。</summary>
    public static class SeasonGacha
    {
        public static readonly string[] Names = { "通常", "お正月", "バレンタイン", "春・お花見", "七夕", "夏祭り", "お月見", "ハロウィン", "クリスマス", "年末" };
        private static int fixedSeason = -1;
        public static bool Seasonal { get; set; }
        public static int Current => fixedSeason >= 0 && (Application.isEditor || Debug.isDebugBuild) ? fixedSeason : Resolve(DateTime.Now);
        /// <summary>通常=0、開催中の限定=1〜9、開催外の限定=-1。</summary>
        public static int ActivePool { get { int season = Current; return Seasonal ? (season == 0 ? -1 : season) : 0; } }
        public static string DebugLabel => fixedSeason < 0 ? "自動" : Names[fixedSeason];
        /// <summary>開催期間を判定する。期間外は0。</summary>
        public static int Resolve(DateTime date)
        {
            int d = date.Month * 100 + date.Day;
            if(d >= 101 && d <= 115) return 1;
            if(d >= 201 && d <= 214) return 2;
            if(d >= 320 && d <= 415) return 3;
            if(d >= 701 && d <= 707) return 4;
            if(d >= 801 && d <= 831) return 5;
            if(d >= 901 && d <= 930) return 6;
            if(d >= 1001 && d <= 1031) return 7;
            if(d >= 1201 && d <= 1225) return 8;
            if(d >= 1226 && d <= 1231) return 9;
            return 0;
        }
        /// <summary>Editor・開発ビルドだけで開催イベントを順送り固定する。</summary>
        public static void CycleDebug()
        {
            if(Application.isEditor || Debug.isDebugBuild) fixedSeason = fixedSeason >= 9 ? -1 : fixedSeason + 1;
        }
        /// <summary>既存テーマ名とデザインIDから季節を判定する。</summary>
        public static int Of(GachaPrize prize)
        {
            string theme = prize.Customization != null ? prize.Customization.Theme : "";
            string id = (prize.Id ?? "").ToLowerInvariant();
            for(int i=1;i<Names.Length;i++) if(theme == Names[i] || id.Contains("season."+i+".")) return i;
            if(theme == "正月" || id.Contains("newyear")) return 1;
            if(theme == "春" || theme == "お花見") return 3;
            if(id.Contains("christmas") || theme == "クリスマス衣装") return 8;
            return 0;
        }
        public static bool Includes(GachaPrize prize) => Of(prize) == ActivePool;
    }
}
