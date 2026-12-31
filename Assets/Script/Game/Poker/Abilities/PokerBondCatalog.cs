using UnityEngine;

namespace Game.Poker.Abilities
{
    /// <summary>ポーカーの連携能力一覧。Inspectorでルールを差し替えるためのアセット。</summary>
    [CreateAssetMenu(menuName = "Game/Poker/Bond Catalog", fileName = "PokerBondCatalog")]
    public sealed class PokerBondCatalog : ScriptableObject
    {
        /// <summary>登録する連携一覧。同じIDは最初の設定を優先。</summary>
        [SerializeField] private PokerBondRule[] rules = System.Array.Empty<PokerBondRule>();

#if UNITY_EDITOR
        /// <summary>新規カタログに既定値を設定する。既存アセットを上書きしない。</summary>
        public void Configure(PokerBondRule[] values) => rules = values;
#endif

        /// <summary>試合で使うルールのコピーを取得する。</summary>
        public PokerBondRule[] CreateSnapshot()
        {
            var result = System.Array.FindAll(rules ?? System.Array.Empty<PokerBondRule>(), x => x != null);
            for (int i = 0; i < result.Length; i++) result[i] = result[i].Copy();
            return result;
        }
    }
}
