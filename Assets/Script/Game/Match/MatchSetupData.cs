using Game.Characters;
namespace Game.Match
{
    /// <summary>対戦開始時に一度だけ消費する設定。再戦は卓側の設定を維持する。</summary>
    public sealed class MatchSetupData
    {
        public static MatchSetupData Pending;
        /// <summary>対戦準備で使用した共通カタログ。</summary>
        public CharacterCatalog ProgressionCatalog;
        public static MatchSetupData Returning;
        public static bool ReturnToCharacters;
        /// <summary>ゲーム選択から一度だけ受け取る種別と遷移先。</summary>
        public static MatchGameKind? RequestedGame;
        public static string RequestedSetupPath;
        /// <summary>既存のポーカー準備と大富豪準備を区別する。</summary>
        public MatchGameKind Game;
        // BJ固有の設定。他のゲームの初期点には影響しない。
        public int BlackjackInitialPoints = 60;
        public int BlackjackFirstDealer = 4;
        public bool BlackjackRandomDealer, BlackjackDouble = true, BlackjackSplit = true,
            BlackjackSurrender = true, BlackjackInsurance = true, BlackjackAbilities = true;
        public int SevenPassLimit = 3;
        public bool SevenTunnel;
        public bool BridgeAbilities = true, BridgeBonds = true;
        public bool SevenAbilities = true, SevenBonds = true;
        public bool DaifugoRevolution = true;
        public bool DaifugoEightCut = true;
        public bool DaifugoSpadeThree = true;
        public bool DaifugoRun = false;
        public bool DaifugoSuitLock = true;
        public bool DaifugoRankLock = false;
        public bool DaifugoElevenBack = true;
        public bool DaifugoSevenGive = true;
        public bool DaifugoTenDiscard = true;
        public bool DaifugoExchange = true;
        public bool DaifugoFall = true;
        public bool DaifugoAbilities;
        public bool DaifugoBonds = true;

        public string[] SelectedIds;
        public string SetupScenePath;
        public CharacterData[] Characters;
        public bool Spectator;
        public bool Abilities = true;
        public bool Bonds = true;
        public bool Joker = true;
        public bool Raise = true;
        public bool Multiplier = true;
        public int Rounds = 8;
        public int InitialPoints = 20;
        public string ScenePath;
    }
}
