using System;
using System.Collections.Generic;

namespace Framework.Achievements
{
    /// <summary>全ゲーム共通の固定ID。セーブ互換のため既存値を変更しない。</summary>
    public enum AchievementGame { Any = 0, Poker = 1, Daifugo = 2, Seven = 3, Blackjack = 4, SevenBridge = 5, Snack = 6 }

    /// <summary>確定したゲームイベントの種別。CPU席の役などは送信しない。</summary>
    public enum AchievementEvent { MatchCompleted = 0, MatchWon = 1, PokerHand = 2, OpponentEliminated = 3, BlackjackNatural = 4, OpponentDropped = 5, GachaDraw = 6, Encounter = 7, CoinsEarned = 8, TicketUsed = 9, MatchStreak = 10, GachaTriple = 11, CoinsSpent = 12, RoundPlayed = 13, RoundWon = 14, RoundStreak = 15, RuleFeature = 16, AbilityUsed = 17, BondUsed = 18, ResourceGained = 19, ResourceSpent = 20, AbilityRecovered = 21, DistinctGamesPlayed = 22, DistinctGamesWon = 23, DistinctCharactersPlayed = 24, DistinctCharactersWon = 25, DistinctPokerHands = 26, DistinctBonds = 27,
        MatchFeature = 28, RoundLossStreak = 29, MatchLossStreak = 30, SpectatedMatch = 31,
        SpectatedFeature = 32, SpectatedWinner = 33, DistinctSpectatedGames = 34,
        PlayDays = 35, DailyGames = 36, CalendarFeature = 37,
        OwnedCharacters = 38, OwnedCardDesigns = 39, OwnedBoards = 40, OwnedCostumes = 41,
        UnlockedCount = 42, UnlockedRareCount = 43, UnlockedSecretCount = 44, RequiredAchievements = 45,
        CharacterGameWins = 46, CharacterGameAbilities = 47, CharacterAbilitySuccess = 48,
        OnlineMatch = 49, OnlineWin = 50, OnlineFeature = 51, OnlineStreak = 52, DistinctOnlineGames = 53,
        DistinctBondGames = 54, CharacterAbilityPoints = 55, CharacterOpponentLoss = 56,
        CharacterAbilityEffect = 57, DistinctGamesWithCharacter = 58, CharacterResourcePeak = 59, CustomizationOwned = 60, CustomizationChanged = 61, CustomizationDistinctEquipped = 62, StampUsed = 63, DistinctStampsUsed = 64, GachaCollection = 65, GachaDrawFeature = 66
    }

    /// <summary>一覧の分類。既存実績はAutoのまま分類を推定する。</summary>
    public enum AchievementCategory { Auto, Battle, Special, Ability, Bond, Character, Collection, Defeat, Spectator, Calendar, Hunter, Online }

    public enum AchievementRarity { Bronze, Silver, Gold, Platinum, Legend }

    /// <summary>コインとは別に付与できる所有権の種別。</summary>
    public enum AchievementRewardKind { None, Character, Face, Back, Board, Costume, Bgm, Title, Stamp }

    /// <summary>イベントをゲーム・キャラクター・詳細別に集計した保存用カウンター。</summary>
    [Serializable]
    public sealed class AchievementCounter
    {
        public AchievementEvent Event;
        public AchievementGame Game;
        public string CharacterId;
        public string Detail;
        public long Count;
    }

    /// <summary>ゲーム別の進行中試合と連勝状態。</summary>
    [Serializable]
    public sealed class AchievementRoundStreak
    {
        public AchievementGame Game;
        public string MatchId;
        public int LastRound;
        public int Current;
    }

    /// <summary>ローカル日付単位の対戦記録。ゲームはビットマスクで保持する。</summary>
    [Serializable]
    public sealed class AchievementPlayDay
    {
        public string Day;
        public int Games;
    }

    /// <summary>各ゲームの進行中試合だけを記録する。過去の試合結果は集計カウンターへ移す。</summary>
    [Serializable]
    public sealed class AchievementMatchTrack
    {
        public AchievementGame Game;
        public string MatchId;
        public int LastRound, Rounds, Wins, LossRun, RaisedWinRun, HighCardRun, CollisionRun;
        public int BeforeRank, BeforeScore, BeforeBest, SeatCount;
        public bool LastWon;
        public List<AchievementCounter> Features = new List<AchievementCounter>();
    }

    /// <summary>解除日時と実際に付与した報酬。後から報酬設定を変えても再配布しない。</summary>
    [Serializable]
    public sealed class AchievementUnlock
    {
        public string Id;
        public string UnlockedUtc;
        public int Coins;
        public string RewardText;
    }

    /// <summary>既存PlayerProgressの一部としてES3に一緒に保存する実績台帳。</summary>
    [Serializable]
    public sealed class AchievementLedger
    {
        public List<AchievementCounter> Counters = new List<AchievementCounter>();
        public List<AchievementUnlock> Unlocks = new List<AchievementUnlock>();
        // 試合ID・局・イベントを保持し、リザルト再表示や演出再実行による重複を防ぐ。
        public List<string> EventIds = new List<string>();
        // 衣装の装備機能は後から接続する。ここでは取得済み固定IDを保持する。
        public List<string> CostumeIds = new List<string>();
        // 同一試合内の局連勝を管理。試合を跨いで現在値を継続しない。
        public List<AchievementRoundStreak> RoundStreaks = new List<AchievementRoundStreak>();
        public List<AchievementPlayDay> PlayDays = new List<AchievementPlayDay>();
        public List<AchievementMatchTrack> MatchTracks = new List<AchievementMatchTrack>();

        /// <summary>旧セーブの未定義フィールドを補完する。</summary>
        public void Normalize()
        {
            if (Counters == null) Counters = new List<AchievementCounter>();
            if (Unlocks == null) Unlocks = new List<AchievementUnlock>();
            if (EventIds == null) EventIds = new List<string>();
            if (RoundStreaks == null) RoundStreaks = new List<AchievementRoundStreak>();
            if (PlayDays == null) PlayDays = new List<AchievementPlayDay>();
            if (MatchTracks == null) MatchTracks = new List<AchievementMatchTrack>();
            foreach (var track in MatchTracks) if(track!=null&&track.Features==null)track.Features=new List<AchievementCounter>();
            if (CostumeIds == null) CostumeIds = new List<string>();
        }
    }
}
