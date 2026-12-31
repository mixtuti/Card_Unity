using Game.Characters;
namespace Game.Match
{
    /// <summary>対戦開始時に一度だけ消費する設定。再戦は卓側の設定を維持する。</summary>
    public sealed class MatchSetupData
    {
        public static MatchSetupData Pending;
        public static MatchSetupData Returning;
        public static bool ReturnToCharacters;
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
