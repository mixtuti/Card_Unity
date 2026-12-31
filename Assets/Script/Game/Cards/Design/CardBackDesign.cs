using UnityEngine;

namespace Game.Cards.Design
{
    /// <summary>
    /// カード表面とは独立した裏面デザインを定義する。
    /// </summary>
    [CreateAssetMenu(fileName = "CardBackDesign", menuName = "Card Games/Design/Card Back")]
    public sealed class CardBackDesign : ScriptableObject
    {
        /// <summary>
        /// 保存や解放状態の管理に利用する固定ID。
        /// </summary>
        [Header("識別情報")]
        [SerializeField]
        [Tooltip("同種デザイン内で一意のID。公開後は変更しない")]
        private string designId = "back_default";

        /// <summary>
        /// デザインの表示名。
        /// </summary>
        [SerializeField]
        private string displayName = "Standard";

        /// <summary>
        /// 裏面の外側の背景画像（任意）。
        /// </summary>
        [Header("カード裏面")]
        [SerializeField]
        private Sprite frameSprite;

        /// <summary>
        /// 裏面の外側の背景色。
        /// </summary>
        [SerializeField]
        private Color frameColor = new Color32(255, 249, 230, 255);

        /// <summary>
        /// 裏面に表示する画像。
        /// </summary>
        [SerializeField]
        [Tooltip("未設定のときはPrefabの既存裏面を利用する")]
        private Sprite backSprite;

        /// <summary>
        /// 画像が未指定の際の裏面色。
        /// </summary>
        [SerializeField]
        private Color backColor = new Color32(44, 83, 69, 255);

        /// <summary>
        /// 裏面画像を指定した際のTint。
        /// </summary>
        [SerializeField]
        private Color imageTint = Color.white;

        /// <summary>
        /// 裏面画像の縦横比を維持するか。
        /// </summary>
        [SerializeField]
        private bool preserveAspect = true;

        /// <summary>固定IDを取得する。</summary>
        public string DesignId => designId;

        /// <summary>表示名を取得する。</summary>
        public string DisplayName => displayName;

        /// <summary>外側の画像を取得する。</summary>
        public Sprite FrameSprite => frameSprite;

        /// <summary>外側の背景色を取得する。</summary>
        public Color FrameColor => frameColor;

        /// <summary>裏面画像を取得する。</summary>
        public Sprite BackSprite => backSprite;

        /// <summary>裏面色を取得する。</summary>
        public Color BackColor => backColor;

        /// <summary>裏面画像のTintを取得する。</summary>
        public Color ImageTint => imageTint;

        /// <summary>画像の縦横比を維持するかを取得する。</summary>
        public bool PreserveAspect => preserveAspect;
    }
}
