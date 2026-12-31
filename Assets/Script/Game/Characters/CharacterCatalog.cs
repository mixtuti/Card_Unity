using UnityEngine;
namespace Game.Characters
{
    /// <summary>選択画面に表示するキャラクター一覧。</summary>
    [CreateAssetMenu(menuName = "Card Games/Characters/Catalog")]
    public sealed class CharacterCatalog : ScriptableObject
    {
        public CharacterData[] Characters;
    }
}
