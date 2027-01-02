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
        /// <summary>装備衣装を反映した外観。通常アセットは保持する。</summary>
        public CharacterAppearanceData EquippedAppearance => Framework.Customization.CustomizationAppearance.Resolve(CharacterId, Appearance);
        public PokerAbilityDefinition PokerAbility;
        [TextArea] public string Description;
        [HideInInspector] public bool InitiallyUnlocked = true; // 旧アセット互換。現在はCharacterCatalogで管理する。
        [HideInInspector] public int UnlockPrice = 300; // 旧アセット互換。現在はガチャで管理する。
    }
}
