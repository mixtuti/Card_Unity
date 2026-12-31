using UnityEngine;

namespace Game.Table.Design
{
    /// <summary>
    /// 対戦卓の背景・プレイヤーパネル・ラベルの外観を定義する。
    /// </summary>
    [CreateAssetMenu(fileName = "BoardDesign", menuName = "Card Games/Design/Board")]
    public sealed class BoardDesign : ScriptableObject
    {
        /// <summary>
        /// 保存や解放状態の管理に利用する固定ID。
        /// </summary>
        [Header("識別情報")]
        [SerializeField]
        [Tooltip("同種デザイン内で一意のID。公開後は変更しない")]
        private string designId = "board_default";

        /// <summary>
        /// デザインの表示名。
        /// </summary>
        [SerializeField]
        private string displayName = "Green Table";

        /// <summary>
        /// 盤面全体の背景画像（任意）。
        /// </summary>
        [Header("盤面")]
        [SerializeField]
        private Sprite backgroundSprite;

        /// <summary>
        /// 背景色または画像のTint。
        /// </summary>
        [SerializeField]
        private Color backgroundColor = new Color32(34, 63, 52, 255);

        /// <summary>
        /// 背景画像の縦横比を維持するか。
        /// </summary>
        [SerializeField]
        private bool backgroundPreserveAspect;

        /// <summary>
        /// プレイヤーパネルの背景画像（任意）。
        /// </summary>
        [SerializeField]
        private Sprite panelSprite;

        /// <summary>
        /// プレイヤーパネルの色または画像のTint。
        /// </summary>
        [SerializeField]
        private Color panelColor = new Color32(47, 86, 70, 255);

        /// <summary>
        /// 対戦卓上のラベルの文字色。
        /// </summary>
        [SerializeField]
        private Color labelColor = new Color32(248, 236, 203, 255);

        /// <summary>固定IDを取得する。</summary>
        public string DesignId => designId;

        /// <summary>表示名を取得する。</summary>
        public string DisplayName => displayName;

        /// <summary>盤面の背景画像を取得する。</summary>
        public Sprite BackgroundSprite => backgroundSprite;

        /// <summary>盤面の背景色を取得する。</summary>
        public Color BackgroundColor => backgroundColor;

        /// <summary>背景画像の縦横比を維持するかを取得する。</summary>
        public bool BackgroundPreserveAspect => backgroundPreserveAspect;

        /// <summary>パネル画像を取得する。</summary>
        public Sprite PanelSprite => panelSprite;

        /// <summary>パネル色を取得する。</summary>
        public Color PanelColor => panelColor;

        /// <summary>ラベル色を取得する。</summary>
        public Color LabelColor => labelColor;
    }
}
