using System;
using Game.Cards.Design;
using UnityEngine;

namespace Game.Table.Design
{
    /// <summary>
    /// 後からデザイン選択や保存データの復元に利用するデザイン一覧。
    /// </summary>
    /// <remarks>
    /// 各カテゴリ内でDesignIdが一意であることを前提とする。
    /// 不明なIDや重複するIDは解決せずnullを返す。
    /// 実績・解放条件・購入・セーブはこのクラスで管理しない。
    /// </remarks>
    [CreateAssetMenu(fileName = "TableDesignCatalog", menuName = "Card Games/Design/Catalog")]
    public sealed class TableDesignCatalog : ScriptableObject
    {
        /// <summary>
        /// 利用できるカード表面デザインの一覧。
        /// </summary>
        [Header("デザイン一覧")]
        [SerializeField]
        private CardFaceDesign[] faceDesigns;

        /// <summary>
        /// 利用できるカード裏面デザインの一覧。
        /// </summary>
        [SerializeField]
        private CardBackDesign[] backDesigns;

        /// <summary>
        /// 利用できる盤面デザインの一覧。
        /// </summary>
        [SerializeField]
        private BoardDesign[] boardDesigns;

        /// <summary>
        /// 固定IDから表面デザインを検索する。
        /// </summary>
        /// <param name="id">表面のデザインID</param>
        /// <returns>一意に一致したデザイン。不明または重複ならnull</returns>
        public CardFaceDesign FindFace(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || faceDesigns == null)
            {
                return null;
            }

            CardFaceDesign result = null;

            foreach (CardFaceDesign design in faceDesigns)
            {
                if (design != null && string.Equals(design.DesignId, id, StringComparison.Ordinal))
                {
                    if (result != null && result != design)
                    {
                        return null;
                    }

                    result = design;
                }
            }

            return result;
        }

        /// <summary>
        /// 固定IDから裏面デザインを検索する。
        /// </summary>
        /// <param name="id">裏面のデザインID</param>
        /// <returns>一意に一致したデザイン。不明または重複ならnull</returns>
        public CardBackDesign FindBack(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || backDesigns == null)
            {
                return null;
            }

            CardBackDesign result = null;

            foreach (CardBackDesign design in backDesigns)
            {
                if (design != null && string.Equals(design.DesignId, id, StringComparison.Ordinal))
                {
                    if (result != null && result != design)
                    {
                        return null;
                    }

                    result = design;
                }
            }

            return result;
        }

        /// <summary>
        /// 固定IDから盤面デザインを検索する。
        /// </summary>
        /// <param name="id">盤面のデザインID</param>
        /// <returns>一意に一致したデザイン。不明または重複ならnull</returns>
        public BoardDesign FindBoard(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || boardDesigns == null)
            {
                return null;
            }

            BoardDesign result = null;

            foreach (BoardDesign design in boardDesigns)
            {
                if (design != null && string.Equals(design.DesignId, id, StringComparison.Ordinal))
                {
                    if (result != null && result != design)
                    {
                        return null;
                    }

                    result = design;
                }
            }

            return result;
        }
    }
}
