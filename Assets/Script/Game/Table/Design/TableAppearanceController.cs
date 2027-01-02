using System.Collections.Generic;
using DG.Tweening;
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
    [DefaultExecutionOrder(-100)]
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

        /// <summary>表示中の一時配色。選択されたBoardDesignとは独立させる。</summary>
        private TableColorPalette temporaryPalette;
        /// <summary>状態色の遷移中Tween。状態変更時とシーン遷移時に停止する。</summary>
        private Tween paletteTween;

        /// <summary>配色補間中の対象と開始色・目標色。</summary>
        private readonly struct ColorTarget
        {
            /// <summary>色を変更するUI。</summary>
            public readonly Graphic Graphic;
            /// <summary>切替開始時点の色。</summary>
            public readonly Color Start;
            /// <summary>目標の色。</summary>
            public readonly Color End;
            /// <summary>現在の表示色から補間情報を生成する。</summary>
            public ColorTarget(Graphic graphic, Color end)
            {
                Graphic = graphic;
                Start = graphic.color;
                End = end;
            }
        }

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

        /// <summary>現在の一時配色。nullは通常状態。</summary>
        public TableColorPalette TemporaryPalette => temporaryPalette;

        /// <summary>場の状態色を変更する。nullで選択中の盤面デザインの通常色へ戻す。</summary>
        /// <param name="palette">状態配色。nullで解除。</param>
        /// <param name="duration">遷移時間（秒）。0なら即時反映。</param>
        public void SetTemporaryPalette(TableColorPalette palette, float duration = 0f)
        {
            if (!Application.isPlaying) return;
            Initialize();
            temporaryPalette = palette;
            ApplyTemporaryColors(duration);
        }

        /// <summary>基礎配色を元のデザインから計算し、途中の色を開始値として補間する。</summary>
        private void ApplyTemporaryColors(float duration)
        {
            paletteTween?.Kill();
            paletteTween = null;

            var targets = new List<ColorTarget>();
            var added = new HashSet<Graphic>();
            Color background = boardDesign != null ? boardDesign.BackgroundColor : boardDefaults.Color;
            Color panel = boardDesign != null ? boardDesign.PanelColor : Color.white;
            AddColorTarget(boardBackground, background, temporaryPalette?.BackgroundColor, targets, added);

            if (playerPanels != null)
                for (int i = 0; i < playerPanels.Length; i++)
                {
                    Color normal = boardDesign != null ? panel : i < panelDefaults.Length ? panelDefaults[i].Color : Color.white;
                    AddColorTarget(playerPanels[i], normal, temporaryPalette?.PanelColor, targets, added);
                }

            if (boardLabels != null)
                for (int i = 0; i < boardLabels.Length; i++)
                {
                    Color normal = boardDesign != null ? boardDesign.LabelColor : i < labelDefaults.Length ? labelDefaults[i] : Color.white;
                    Color? desired = temporaryPalette != null && temporaryPalette.OverrideLabelColor
                        ? (Color?)temporaryPalette.LabelColor : null;
                    AddColorTarget(boardLabels[i], normal, desired, targets, added, true);
                }

            if (duration <= 0f || targets.Count == 0)
            {
                WriteColors(targets, 1f);
                return;
            }
            paletteTween = DOVirtual.Float(0f, 1f, duration, progress => WriteColors(targets, progress))
                .SetEase(Ease.InOutSine).SetUpdate(true).SetTarget(this);
        }

        /// <summary>元のアルファ値を保持して、色だけを状態配色と合成する。</summary>
        private void AddColorTarget(Graphic graphic, Color normal, Color? desired,
            List<ColorTarget> targets, HashSet<Graphic> added, bool label = false)
        {
            if (graphic == null || !added.Add(graphic)) return;
            Color end = desired.HasValue
                ? Color.Lerp(normal, desired.Value, label ? 1f : Mathf.Clamp01(temporaryPalette.Strength)) : normal;
            end.a = normal.a;
            targets.Add(new ColorTarget(graphic, end));
        }

        /// <summary>生成時に確定した開始・終了色を描画する。カードや画像のSpriteは変更しない。</summary>
        private static void WriteColors(List<ColorTarget> targets, float progress)
        {
            foreach (ColorTarget target in targets)
                if (target.Graphic != null)
                    target.Graphic.color = Color.Lerp(target.Start, target.End, progress);
        }

        /// <summary>シーン無効化時に一時的な色だけを解除する。</summary>
        private void OnDisable()
        {
            paletteTween?.Kill();
            paletteTween = null;
            if (!initialized) return;
            temporaryPalette = null;
            ApplyTemporaryColors(0f);
        }

        /// <summary>
        /// 初期化時に元の外観を記録してデザインを適用する。
        /// </summary>
        private void Awake()
        {
            if (hands == null || hands.Length == 0) hands = GetComponentsInChildren<CardHandView>(true);
            Initialize();
            ApplySavedDesigns();
            ApplyDesigns();
        }

        /// <summary>保存済みで、所有が確認できるデザインだけを反映する。</summary>
        public void RestoreLocalDesigns(CharacterCatalog catalog)
        {
            if(catalog!=null)progressionCatalog=catalog;
            ApplySavedDesigns();
            ApplyDesigns();
        }

        private void ApplySavedDesigns()
        {
            // 対戦準備と同じカタログを優先する。古いシーンの参照漏れにも対応する。
            var setup = Game.Match.MatchSetupData.Pending;
            if (Game.Online.OnlineMatchFlow.Current==null || !Game.Online.OnlineMatchFlow.Current.KeepConnectionOnDestroy)
            if (setup != null && setup.ProgressionCatalog != null)
                progressionCatalog = setup.ProgressionCatalog;
            if (progressionCatalog == null)
            {
                Debug.LogWarning("デザイン復元: CharacterCatalog が未設定です。", this);
                return;
            }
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
            // デザインを変更しても状態色は保持し、解除時は新しい通常色へ戻す。
            ApplyTemporaryColors(0f);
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
            /// <summary>状態色解除時に使用する通常色。</summary>
            public Color Color => color;

            /// <summary>元の縦横比設定。</summary>
            private readonly bool preserveAspect;

            /// <summary>
            /// 画像の初期設定を記録する。
            /// </summary>
            /// <param name="image">記録対象</param>
            public ImageDefaults(Image image)
            {
                sprite = image != null ? image.sprite : null;
                color = image != null ? image.color : UnityEngine.Color.white;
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
