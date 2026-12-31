using System;
using UnityEngine;

namespace Game.Cards.Design
{
    /// <summary>
    /// 特定のカードに割り当てる表面全体のイラスト。
    /// </summary>
    [Serializable]
    public sealed class CardFaceOverride
    {
        /// <summary>
        /// 対象カードのマーク。ジョーカーの場合はNone。
        /// </summary>
        [SerializeField]
        private CardSuit suit = CardSuit.Spades;

        /// <summary>
        /// 対象カードの額面。
        /// </summary>
        [SerializeField]
        private CardRank rank = CardRank.Ace;

        /// <summary>
        /// 数字やマークを含むカード表面全体の画像。
        /// </summary>
        [SerializeField]
        private Sprite sprite;

        /// <summary>
        /// 指定された画像を取得する。
        /// </summary>
        public Sprite Sprite => sprite;

        /// <summary>
        /// 対象カードと設定されたマーク・額面が一致するかを取得する。
        /// </summary>
        /// <param name="card">対象カード</param>
        /// <returns>カードが一致し、画像が指定済みの場合はtrue</returns>
        public bool Matches(CardData card)
        {
            return sprite != null && card.IsValid && card.Suit == suit && card.Rank == rank;
        }
    }
}
