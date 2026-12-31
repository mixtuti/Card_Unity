using UnityEngine;
using Framework.Abilities.UI;
using Game.Poker.Abilities;
namespace Game.Characters
{
    /// <summary>ゲーム共通のキャラクター情報と既存アセットへの参照。</summary>
    [CreateAssetMenu(menuName = "Card Games/Characters/Character")]
    public sealed class CharacterData : ScriptableObject
    {
        public string CharacterId;
        public string DisplayName;
        public CharacterAppearanceData Appearance;
        public PokerAbilityDefinition PokerAbility;
        [TextArea] public string Description;
        public bool InitiallyUnlocked = true;
        [Min(0)] public int UnlockPrice = 300;
    }
}
