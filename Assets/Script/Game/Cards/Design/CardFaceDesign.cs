using UnityEngine;

namespace Game.Cards.Design
{
    /// <summary>
    /// トランプの表面の配色、画像、選択枠を定義する。
    /// </summary>
    [CreateAssetMenu(fileName = "CardFaceDesign", menuName = "Card Games/Design/Card Face")]
    public sealed class CardFaceDesign : ScriptableObject
    {
        /// <summary>
        /// 保存や解放状態の管理に利用する固定ID。
        /// </summary>
        [Header("識別情報")]
        [SerializeField]
        [Tooltip("同種デザイン内で一意のID。公開後は変更しない")]
        private string designId = "face_default";

        /// <summary>
        /// デザインの表示名。
        /// </summary>
        [SerializeField]
        private string displayName = "Standard";

        /// <summary>
        /// 表面の背景画像（任意）。
        /// </summary>
        [Header("カード表面")]
        [SerializeField]
        private Sprite backgroundSprite;

        /// <summary>
        /// 表面の背景色または画像のTint。
        /// </summary>
        [SerializeField]
        private Color backgroundColor = new Color32(255, 249, 230, 255);

        /// <summary>
        /// スペード・クラブの文字色。
        /// </summary>
        [SerializeField]
        private Color blackSuitColor = new Color32(38, 48, 39, 255);

        /// <summary>
        /// ハート・ダイヤの文字色。
        /// </summary>
        [SerializeField]
        private Color redSuitColor = new Color32(166, 62, 57, 255);

        /// <summary>
        /// ジョーカーの文字色。
        /// </summary>
        [SerializeField]
        private Color jokerColor = new Color32(151, 111, 49, 255);

        /// <summary>
        /// 選択されたカードの枠の色。
        /// </summary>
        [Header("操作表示")]
        [SerializeField]
        private Color selectionFrameColor = new Color32(231, 183, 81, 255);

        /// <summary>
        /// カーソルまたはキーボード・コントローラーのフォーカス枠の色。
        /// </summary>
        [SerializeField]
        private Color focusFrameColor = new Color32(111, 202, 185, 255);

        /// <summary>
        /// Jのイラスト。
        /// </summary>
        [Header("絵札（任意）")]
        [SerializeField]
        private Sprite jackArt;

        /// <summary>
        /// Qのイラスト。
        /// </summary>
        [SerializeField]
        private Sprite queenArt;

        /// <summary>
        /// Kのイラスト。
        /// </summary>
        [SerializeField]
        private Sprite kingArt;

        /// <summary>
        /// ジョーカーのイラスト。
        /// </summary>
        [SerializeField]
        private Sprite jokerArt;

        /// <summary>
        /// 画像が未指定の場合に既存Prefabの画像を使用するか。
        /// </summary>
        [SerializeField]
        [Tooltip("ONなら、未設定の絵札はPrefabの既存画像を使用する")]
        private bool usePrefabArtWhenMissing = true;

        /// <summary>
        /// カード表面全体を画像で置き換える設定。
        /// </summary>
        [Header("カード別の全面画像（任意）")]
        [SerializeField]
        [Tooltip("指定したカードだけ、数字・マークを含む画像で表面全体を置き換える")]
        private CardFaceOverride[] fullFaceOverrides = new CardFaceOverride[0];

        /// <summary>固定IDを取得する。</summary>
        public string DesignId => designId;

        /// <summary>表示名を取得する。</summary>
        public string DisplayName => displayName;

        /// <summary>背景画像を取得する。</summary>
        public Sprite BackgroundSprite => backgroundSprite;

        /// <summary>背景色を取得する。</summary>
        public Color BackgroundColor => backgroundColor;

        /// <summary>黒札の文字色を取得する。</summary>
        public Color BlackSuitColor => blackSuitColor;

        /// <summary>赤札の文字色を取得する。</summary>
        public Color RedSuitColor => redSuitColor;

        /// <summary>ジョーカーの文字色を取得する。</summary>
        public Color JokerColor => jokerColor;

        /// <summary>選択枠の色を取得する。</summary>
        public Color SelectionFrameColor => selectionFrameColor;

        /// <summary>フォーカス枠の色を取得する。</summary>
        public Color FocusFrameColor => focusFrameColor;

        /// <summary>既存Prefabの絵札を使用できるかを取得する。</summary>
        public bool UsePrefabArtWhenMissing => usePrefabArtWhenMissing;

        /// <summary>
        /// 額面に対応する絵札イラストを取得する。
        /// </summary>
        /// <param name="rank">カードの額面</param>
        /// <returns>設定済みの画像。なければnull</returns>
        public Sprite GetFaceArt(CardRank rank)
        {
            switch (rank)
            {
                case CardRank.Jack: return jackArt;
                case CardRank.Queen: return queenArt;
                case CardRank.King: return kingArt;
                case CardRank.Joker: return jokerArt;
                default: return null;
            }
        }

        /// <summary>
        /// カード専用の全面画像を取得する。
        /// </summary>
        /// <param name="card">対象カード</param>
        /// <returns>設定済みの全面画像。存在しなければnull</returns>
        public Sprite GetFullFace(CardData card)
        {
            if (fullFaceOverrides == null)
            {
                return null;
            }

            foreach (CardFaceOverride entry in fullFaceOverrides)
            {
                if (entry != null && entry.Matches(card))
                {
                    return entry.Sprite;
                }
            }

            return null;
        }
    }
}
