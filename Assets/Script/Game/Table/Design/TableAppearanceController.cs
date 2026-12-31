using System.Collections.Generic;
using Game.Cards.Design;
using Game.Characters;
using Game.Progression;
using Framework.Match;
using Game.Cards.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Table.Design
{
    /// <summary>
    /// 表面・裏面・盤面のデザインを独立して切り替える。
    /// </summary>
    /// <remarks>
    /// ゲーム進行、カードの配札、得点処理とは独立して使用する。
    /// 対象のUI参照はシーンの初期化前に設定すること。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class TableAppearanceController : MonoBehaviour
    {
        /// <summary>
        /// 卓に適用するカード表面デザイン。
        /// </summary>
        [Header("使用デザイン")]
        [SerializeField]
        [Tooltip("nullの場合はCardView Prefabの元の外観")]
        private CardFaceDesign faceDesign;

        /// <summary>
        /// 卓に適用するカード裏面デザイン。
        /// </summary>
        [SerializeField]
        [Tooltip("nullの場合はCardView Prefabの元の外観")]
        private CardBackDesign backDesign;

        /// <summary>
        /// 卓に適用する盤面デザイン。
        /// </summary>
        [SerializeField]
        [Tooltip("nullの場合はシーンに設定された元の外観")]
        private BoardDesign boardDesign;

        /// <summary>共通の解放カタログ。未設定の場合は従来通りInspectorのデザインを使用する。</summary>
        [SerializeField] private CharacterCatalog progressionCatalog;

        /// <summary>
        /// デザインを適用する手札表示コンポーネント一覧。
        /// </summary>
        [Header("表示対象")]
        [SerializeField]
        private CardHandView[] hands;

        /// <summary>
        /// 卓の背景画像。
        /// </summary>
        [SerializeField]
        private Image boardBackground;

        /// <summary>
        /// プレイヤーごとのパネル画像。
        /// </summary>
        [SerializeField]
        private Image[] playerPanels;

        /// <summary>
        /// 盤面の配色に合わせるタイトル・名前等のラベル。
        /// </summary>
        [SerializeField]
        private TMP_Text[] boardLabels;

        /// <summary>
        /// 元の画像設定とラベル色を記録したか。
        /// </summary>
        private bool initialized;

        /// <summary>
        /// 元の背景画像設定。
        /// </summary>
        private ImageDefaults boardDefaults;

        /// <summary>
        /// 元のプレイヤーパネル画像設定。
        /// </summary>
        private ImageDefaults[] panelDefaults;

        /// <summary>
        /// 元のラベル色。
        /// </summary>
        private Color[] labelDefaults;

        /// <summary>
        /// 適用中の表面デザインを取得する。
        /// </summary>
        public CardFaceDesign FaceDesign => faceDesign;

        /// <summary>
        /// 適用中の裏面デザインを取得する。
        /// </summary>
        public CardBackDesign BackDesign => backDesign;

        /// <summary>
        /// 適用中の盤面デザインを取得する。
        /// </summary>
        public BoardDesign BoardDesign => boardDesign;

        /// <summary>
        /// 初期化時に元の外観を記録してデザインを適用する。
        /// </summary>
        private void Awake()
        {
            Initialize();
            ApplySavedDesigns();
            ApplyDesigns();
        }

        /// <summary>保存済みで、所有が確認できるデザインだけを反映する。</summary>
        private void ApplySavedDesigns()
        {
            if (progressionCatalog == null) return;
            try
            {
                var progress = CoinWallet.ReadProgress();
                foreach (var prize in GachaService.GetPrizes(progressionCatalog))
                {
                    if (!GachaService.IsOwned(progressionCatalog, progress, prize)) continue;
                    if (prize.Kind == PrizeKind.Face && prize.Id == progress.FaceId) faceDesign = prize.Face;
                    if (prize.Kind == PrizeKind.Back && prize.Id == progress.BackId) backDesign = prize.Back;
                    if (prize.Kind == PrizeKind.Board && prize.Id == progress.BoardId) boardDesign = prize.Board;
                }
            }
            catch (System.Exception exception) { Debug.LogWarning("保存済みデザインの読み込み失敗: " + exception.Message, this); }
        }

        /// <summary>
        /// コンポーネント追加時、既存のCardDemoCanvasから参照を補完する。
        /// </summary>
        /// <remarks>
        /// 他の構成のシーンでは不足する参照をInspectorで設定する。
        /// </remarks>
        private void Reset()
        {
            hands = GetComponentsInChildren<CardHandView>(true);

            Transform background = transform.Find("Background");
            boardBackground = background != null ? background.GetComponent<Image>() : null;

            List<Image> panels = new List<Image>();
            List<TMP_Text> labels = new List<TMP_Text>();

            AddLabel(labels, transform.Find("Title"));
            AddLabel(labels, transform.Find("Status"));

            foreach (CardHandView hand in hands)
            {
                Transform panel = hand.transform.parent;

                if (panel == null)
                {
                    continue;
                }

                Image panelImage = panel.GetComponent<Image>();

                if (panelImage != null && !panels.Contains(panelImage))
                {
                    panels.Add(panelImage);
                }

                AddLabel(labels, panel.Find("PlayerName"));
            }

            playerPanels = panels.ToArray();
            boardLabels = labels.ToArray();
        }

        /// <summary>
        /// Inspectorの設定を、現在表示しているカードと盤面へ適用する。
        /// </summary>
        [ContextMenu("デザインを反映（Play Mode）")]
        public void ApplyDesigns()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("デザインのプレビューはPlay Modeで実行してください。", this);
                return;
            }

            Initialize();
            ApplyCards();
            ApplyBoard();
        }

        /// <summary>
        /// カードの表面デザインだけを変更する。
        /// </summary>
        /// <param name="design">新しい表面デザイン。nullでPrefabの元の設定</param>
        public void SetFaceDesign(CardFaceDesign design)
        {
            faceDesign = design;

            if (Application.isPlaying)
            {
                ApplyCards();
            }
        }

        /// <summary>
        /// カードの裏面デザインだけを変更する。
        /// </summary>
        /// <param name="design">新しい裏面デザイン。nullでPrefabの元の設定</param>
        public void SetBackDesign(CardBackDesign design)
        {
            backDesign = design;

            if (Application.isPlaying)
            {
                ApplyCards();
            }
        }

        /// <summary>
        /// 盤面のデザインだけを変更する。
        /// </summary>
        /// <param name="design">新しい盤面デザイン。nullでシーンの元の設定</param>
        public void SetBoardDesign(BoardDesign design)
        {
            boardDesign = design;

            if (Application.isPlaying)
            {
                Initialize();
                ApplyBoard();
            }
        }

        /// <summary>
        /// 盤面変更前の外観を保存する。
        /// </summary>
        private void Initialize()
        {
            if (initialized)
            {
                return;
            }

            boardDefaults = new ImageDefaults(boardBackground);
            panelDefaults = new ImageDefaults[playerPanels != null ? playerPanels.Length : 0];

            for (int i = 0; i < panelDefaults.Length; i++)
            {
                panelDefaults[i] = new ImageDefaults(playerPanels[i]);
            }

            labelDefaults = new Color[boardLabels != null ? boardLabels.Length : 0];

            for (int i = 0; i < labelDefaults.Length; i++)
            {
                labelDefaults[i] = boardLabels[i] != null ? boardLabels[i].color : Color.white;
            }

            initialized = true;
        }

        /// <summary>
        /// 全員の手札に現在のカードデザインを適用する。
        /// </summary>
        private void ApplyCards()
        {
            if (hands == null)
            {
                return;
            }

            foreach (CardHandView hand in hands)
            {
                if (hand != null)
                {
                    hand.SetDesigns(faceDesign, backDesign);
                }
            }
        }

        /// <summary>
        /// 現在の盤面デザインを背景とパネルに適用する。
        /// </summary>
        private void ApplyBoard()
        {
            boardDefaults.Restore(boardBackground);

            if (boardBackground != null && boardDesign != null)
            {
                boardBackground.sprite = boardDesign.BackgroundSprite;
                boardBackground.color = boardDesign.BackgroundColor;
                boardBackground.preserveAspect = boardDesign.BackgroundPreserveAspect;
            }

            if (playerPanels != null)
            {
                for (int i = 0; i < playerPanels.Length; i++)
                {
                    Image panel = playerPanels[i];

                    if (i < panelDefaults.Length)
                    {
                        panelDefaults[i].Restore(panel);
                    }

                    if (panel != null && boardDesign != null)
                    {
                        panel.sprite = boardDesign.PanelSprite;
                        panel.color = boardDesign.PanelColor;
                    }
                }
            }

            if (boardLabels != null)
            {
                for (int i = 0; i < boardLabels.Length; i++)
                {
                    TMP_Text label = boardLabels[i];

                    if (label == null)
                    {
                        continue;
                    }

                    if (boardDesign != null)
                    {
                        label.color = boardDesign.LabelColor;
                    }
                    else if (i < labelDefaults.Length)
                    {
                        label.color = labelDefaults[i];
                    }
                }
            }
        }

        /// <summary>
        /// 自動補完するラベルを重複せず追加する。
        /// </summary>
        /// <param name="labels">追加先一覧</param>
        /// <param name="target">ラベル候補</param>
        private void AddLabel(List<TMP_Text> labels, Transform target)
        {
            TMP_Text text = target != null ? target.GetComponent<TMP_Text>() : null;

            if (text != null && !labels.Contains(text))
            {
                labels.Add(text);
            }
        }

        /// <summary>
        /// 画像の初期設定を記録し、盤面デザインの解除時に戻す。
        /// </summary>
        private readonly struct ImageDefaults
        {
            /// <summary>元の画像。</summary>
            private readonly Sprite sprite;

            /// <summary>元の色。</summary>
            private readonly Color color;

            /// <summary>元の縦横比設定。</summary>
            private readonly bool preserveAspect;

            /// <summary>
            /// 画像の初期設定を記録する。
            /// </summary>
            /// <param name="image">記録対象</param>
            public ImageDefaults(Image image)
            {
                sprite = image != null ? image.sprite : null;
                color = image != null ? image.color : Color.white;
                preserveAspect = image != null && image.preserveAspect;
            }

            /// <summary>
            /// 画像の初期設定を復元する。
            /// </summary>
            /// <param name="image">復元対象</param>
            public void Restore(Image image)
            {
                if (image != null)
                {
                    image.sprite = sprite;
                    image.color = color;
                    image.preserveAspect = preserveAspect;
                }
            }
        }
    }
}
