using Framework.Achievements;
using Framework.Customization;
using System;
using System.Collections.Generic;

namespace Framework.Match
{
    /// <summary>コインと同じ保存単位で扱う解放・抽選・プレイ統計。</summary>
    [Serializable]
    public sealed class PlayerProgress
    {
        /// <summary>抽選または選択権で獲得済みの固定ID。</summary>
        public List<string> CharacterIds = new List<string>();
        public List<string> DesignIds = new List<string>();
        /// <summary>選択権までに積み立てられた外れ回数と未使用の選択権。</summary>
        public int MissProgress;
        public long SelectionTickets;
        /// <summary>ガチャ累積統計。</summary>
        public long Draws;
        public long Misses;
        public long NewCharacters;
        public long NewDesigns;
        /// <summary>ガチャで新規獲得した衣装・BGM・称号・スタンプの累計。選択権は含まない。</summary>
        public long NewCustomizations;
        public long TicketsEarned;
        public long TicketsUsed;
        public long CoinsSpent;
        /// <summary>装備中デザイン。空文字列でゲーム既定。</summary>
        public string FaceId = "";
        public string BackId = "";
        public string BoardId = "";
        /// <summary>プレイヤーが完了した試合の累積統計。</summary>
        public List<CharacterPlayStatistics> CharacterStats = new List<CharacterPlayStatistics>();
        /// <summary>実績の進捗・解除済み報酬。旧セーブは空の台帳から開始。</summary>
        public AchievementLedger Achievements = new AchievementLedger();
        /// <summary>追加カスタマイズの保存情報。</summary>
        public CustomizationState Customization = new CustomizationState();
        /// <summary>ローカルの表示名とお気に入り。対戦統計や装備とは独立して保存する。</summary>
        public PlayerProfileData Profile = new PlayerProfileData();

        /// <summary>古いJSONの未定義フィールドを補完する。</summary>
        internal void Normalize()
        {
            if (CharacterIds == null) CharacterIds = new List<string>();
            if (DesignIds == null) DesignIds = new List<string>();
            if (CharacterStats == null) CharacterStats = new List<CharacterPlayStatistics>();
            if (Achievements == null) Achievements = new AchievementLedger();
            Achievements.Normalize();
            if (Customization == null) Customization = new CustomizationState();
            Customization.Normalize();
            if (Profile == null) Profile = new PlayerProfileData();
            Profile.Normalize();
            if (MissProgress < 0 || SelectionTickets < 0 || Draws < 0 || Misses < 0 ||
                NewCharacters < 0 || NewDesigns < 0 || NewCustomizations < 0 || TicketsEarned < 0 || TicketsUsed < 0 || CoinsSpent < 0)
                throw new InvalidOperationException("進行データが不正です。");
        }
    }

    /// <summary>キャラクターごとの実プレイヤーの試合統計。</summary>
    [Serializable]
    public sealed class CharacterPlayStatistics
    {
        public string CharacterId;
        public long Matches;
        public long Wins;
        public long Rounds;
        public long Points;
    }
}
