using UnityEngine;

namespace Game.Poker.Abilities
{
    /// <summary>キャラクターごとのポーカー能力をInspectorで編集するアセット。</summary>
    [CreateAssetMenu(menuName = "Game/Poker/Ability Definition", fileName = "PokerAbility")]
    public sealed class PokerAbilityDefinition : ScriptableObject
    {
        /// <summary>変更しないキャラクター識別子。</summary>
        [SerializeField] private string characterId;
        /// <summary>表示用の名前。</summary>
        [SerializeField] private string displayName;
        /// <summary>このキャラクターが持つ能力一覧。</summary>
        [SerializeField] private PokerAbilityRule[] rules;

        /// <summary>アセットの設定から試合データを生成する。</summary>
        /// <returns>試合用データ</returns>
        public PokerAbilitySetData CreateSnapshot() => new PokerAbilitySetData(characterId, displayName, rules);

#if UNITY_EDITOR
        /// <summary>新規プリセットに初期値を設定する。</summary>
        /// <param name="id">キャラクターID</param>
        /// <param name="label">キャラクター名</param>
        /// <param name="abilities">能力の初期設定</param>
        public void Configure(string id, string label, params PokerAbilityRule[] abilities)
        {
            characterId = id;
            displayName = label;
            rules = abilities;
        }
#endif
    }
}
