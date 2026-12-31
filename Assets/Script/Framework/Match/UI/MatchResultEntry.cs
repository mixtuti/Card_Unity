using Framework.Abilities.UI;
using UnityEngine;

namespace Framework.Match.UI
{
    /// <summary>ゲームに依存しないリザルトの一席分の表示情報。</summary>
    public sealed class MatchResultEntry
    {
        public int Rank { get; }
        public string Name { get; }
        public int Points { get; }
        public Sprite Icon { get; }
        public CharacterAppearanceData Appearance { get; }
        public bool IsPlayer { get; }

        /// <summary>確定済みの順位・外観を保持する。</summary>
        public MatchResultEntry(int rank, string name, int points, Sprite icon, CharacterAppearanceData appearance, bool isPlayer)
        {
            Rank = rank;
            Name = name;
            Points = points;
            Icon = icon;
            Appearance = appearance;
            IsPlayer = isPlayer;
        }
    }
}
