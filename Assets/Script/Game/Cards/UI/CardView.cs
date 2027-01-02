using Framework.Audio;
using System;
using DG.Tweening;
using Game.Cards.Design;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Game.Cards.UI
{
    /// <summary>
    /// トランプ1枚の表裏、マーク、数字、選択状態をUIへ反映する。
    /// </summary>
    /// <remarks>
    /// 選択の可否や交換する枚数はゲーム進行側が決定する。
    /// LayoutGroupで制御されるルートではなく子のVisualRootを移動する。
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class CardView : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
    {
        /// <summary>
        /// 選択操作を受け付けるボタン。
        /// </summary>
        [Header("UI参照")]
        [SerializeField]
        [Tooltip("カードの選択を受け付けるButton")]
        private Button cardButton;

        /// <summary>
        /// 選択演出で動かすカード表示のルート。
        /// </summary>
        [SerializeField]
        [Tooltip("ルートの子にあるカード全体のRectTransform")]
        private RectTransform visualRoot;

        /// <summary>
        /// 表面の表示ルート。
        /// </summary>
        [SerializeField]
        private GameObject frontRoot;

        /// <summary>
        /// 裏面の表示ルート。
        /// </summary>
        [SerializeField]
        private GameObject backRoot;

        /// <summary>
        /// 選択時に表示する枠（任意）。
        /// </summary>
        [SerializeField]
        private GameObject selectionFrame;

        /// <summary>
        /// カード全体のベース画像。未設定ならVisualRoot内のBaseを使用する。
        /// </summary>
        [Header("デザイン追加参照（任意）")]
        [SerializeField]
        [Tooltip("未設定なら既存のVisualRoot/Baseから取得")]
        private Image baseImage;

        /// <summary>
        /// 裏面画像。未設定ならBackRootのImageを使用する。
        /// </summary>
        [SerializeField]
        private Image backImage;

        /// <summary>
        /// 裏面の既存装飾。裏面Sprite指定中のみ非表示にする。
        /// </summary>
        [SerializeField]
        [Tooltip("未設定ならBack内のBorderを使用する")]
        private GameObject defaultBackDecoration;

        /// <summary>
        /// カード全体のイラスト表示先（必要時に自動生成可能）。
        /// </summary>
        [SerializeField]
        private Image fullFaceImage;

        /// <summary>
        /// フォーカス枠。未指定なら既存Prefabの構造から自動生成する。
        /// </summary>
        [SerializeField]
        private Image focusFrame;

        /// <summary>
        /// 左上の数字表示。
        /// </summary>
        [Header("表面")]
        [SerializeField]
        private TMP_Text cornerRank;

        /// <summary>
        /// 左上のマーク表示。
        /// </summary>
        [SerializeField]
        private TMP_Text cornerSuit;

        /// <summary>
        /// 中央の数字表示。
        /// </summary>
        [SerializeField]
        private TMP_Text centerRank;

        /// <summary>
        /// 中央のマーク表示。
        /// </summary>
        [SerializeField]
        private TMP_Text centerSuit;

        /// <summary>
        /// 絵札イラストの表示先（任意）。
        /// </summary>
        [Header("絵札イラスト（任意）")]
        [SerializeField]
        private Image faceArt;

        /// <summary>
        /// Jのイラスト。
        /// </summary>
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
        /// スペード・クラブの文字色。
        /// </summary>
        [Header("配色")]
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
        /// 選択時にカードを上げる距離。
        /// </summary>
        [Header("選択演出")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("上方向の移動量（Canvasのローカル座標）")]
        private float selectionOffset = 18f;

        /// <summary>
        /// 選択移動の再生時間（秒）。
        /// </summary>
        [SerializeField]
        [Min(0f)]
        [Tooltip("0の場合は即座に移動")]
        private float selectionDuration = 0.18f;

        /// <summary>
        /// 現在適用している表面デザイン。
        /// </summary>
        private CardFaceDesign faceDesign;

        /// <summary>
        /// 現在適用している裏面デザイン。
        /// </summary>
        private CardBackDesign backDesign;

        /// <summary>
        /// Prefabの元のベース画像設定。
        /// </summary>
        private ImageDefaults baseDefaults;

        /// <summary>
        /// Prefabの元の裏面画像設定。
        /// </summary>
        private ImageDefaults backDefaults;

        /// <summary>
        /// Prefabの裏面装飾の元の表示状態。
        /// </summary>
        private bool backDecorationWasActive;

        /// <summary>
        /// Prefabの元の選択枠色。
        /// </summary>
        private Color originalSelectionColor;

        /// <summary>
        /// Prefabの元のフォーカス枠色。
        /// </summary>
        private Color originalFocusColor;

        /// <summary>
        /// ポインターがカードに重なっているか。
        /// </summary>
        private bool pointerOver;

        /// <summary>
        /// EventSystemのフォーカスがカードにあるか。
        /// </summary>
        private bool focused;

        /// <summary>
        /// 表示ルートの初期座標。
        /// </summary>
        private Vector2 defaultPosition;

        /// <summary>
        /// 初期座標を保持したか。
        /// </summary>
        private bool initialized;

        /// <summary>
        /// 再生中の選択Tween。
        /// </summary>
        private Tween selectionTween;
        private Tween dealTween;

        /// <summary>
        /// このUIに割り当てられたカード。正体不明の伏せ札では無効値。
        /// </summary>
        public CardData Card { get; private set; }

        /// <summary>
        /// カードの表面を表示しているかを取得する。
        /// </summary>
        public bool IsFaceUp { get; private set; }

        /// <summary>
        /// カードがゲーム内で選択されているかを取得する。
        /// </summary>
        public bool IsSelected { get; private set; }

        /// <summary>
        /// ユーザーがカードを押した際に通知する。
        /// </summary>
        public event Action<CardView> Clicked;

        /// <summary>
        /// 表面・裏面のデザインを変更する。
        /// </summary>
        /// <param name="face">表面デザイン。nullの場合はPrefabの元の設定</param>
        /// <param name="back">裏面デザイン。nullの場合はPrefabの元の設定</param>
        /// <remarks>
        /// カードデータ、選択状態、手札の順序を変更しない。
        /// </remarks>
        public void ApplyDesigns(CardFaceDesign face, CardBackDesign back)
        {
            Initialize();
            faceDesign = face;
            backDesign = back;
            RefreshFace();
            RefreshFocus();
        }

        /// <summary>
        /// 初期参照と表示位置を取得する。
        /// </summary>
        private void Awake()
        {
            Initialize();
            // カードの操作音はゲーム側が成立した操作に対して発音する。
            UIButtonSound.Attach(cardButton, silent: true);
            BindHidden();
        }

        /// <summary>
        /// uGUIのクリックを購読する。
        /// </summary>
        private void OnEnable()
        {
            Initialize();

            if (cardButton != null)
            {
                cardButton.onClick.AddListener(HandleClick);
            }
        }

        /// <summary>
        /// 操作の購読を解除し、選択演出を停止する。
        /// </summary>
        private void OnDisable()
        {
            dealTween?.Kill();
            dealTween = null;
            if (cardButton != null)
            {
                cardButton.onClick.RemoveListener(HandleClick);
            }

            SetSelected(false, false);
            pointerOver = false;
            focused = false;
            RefreshFocus();
        }

        /// <summary>
        /// カード情報と表裏、操作の可否を設定する。
        /// </summary>
        /// <param name="card">有効なカードデータ</param>
        /// <param name="faceUp">表を表示するか</param>
        /// <param name="interactable">ユーザーから選択可能にするか</param>
        /// <exception cref="ArgumentException">無効なカードを渡した場合</exception>
        public void Bind(CardData card, bool faceUp = true, bool interactable = true)
        {
            if (!card.IsValid)
            {
                throw new ArgumentException("無効なカードを表示することはできません。", nameof(card));
            }

            Initialize();
            Card = card;
            IsFaceUp = faceUp;
            SetSelected(false, false);
            RefreshFace();

            if (cardButton != null)
            {
                cardButton.interactable = faceUp && interactable;
            }

            RefreshFocus();
        }

        /// <summary>
        /// カード情報を持たない伏せ札として表示する。
        /// </summary>
        /// <remarks>
        /// 通信対戦で相手の未公開手札を表示する場合にも使用できる。
        /// </remarks>
        public void BindHidden()
        {
            Initialize();
            Card = default(CardData);
            IsFaceUp = false;
            SetSelected(false, false);
            RefreshFace();

            if (cardButton != null)
            {
                cardButton.interactable = false;
            }

            RefreshFocus();
        }

        /// <summary>
        /// ゲーム進行側からカードの選択状態を更新する。
        /// </summary>
        /// <param name="selected">選択するか</param>
        /// <param name="animate">移動をアニメーションするか</param>
        public void SetSelected(bool selected, bool animate = true)
        {
            Initialize();

            IsSelected = selected && Card.IsValid && IsFaceUp;

            if (selectionFrame != null)
            {
                selectionFrame.SetActive(IsSelected);
            }

            if (selectionTween != null)
            {
                selectionTween.Kill();
                selectionTween = null;
            }

            if (visualRoot == null)
            {
                return;
            }

            Vector2 targetPosition = defaultPosition + Vector2.up * (IsSelected ? selectionOffset : 0f);

            if (!animate || selectionDuration <= 0f || !isActiveAndEnabled)
            {
                visualRoot.anchoredPosition = targetPosition;
                return;
            }

            selectionTween = visualRoot.DOAnchorPos(targetPosition, selectionDuration)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetRecyclable(false);
        }

        /// <summary>カード表示の現在のワールド位置。並び替え時の連続した移動に使用する。</summary>
        public Vector3 VisualWorldPosition => visualRoot != null ? visualRoot.position : transform.position;

        /// <summary>
        /// 指定されたワールド位置へカード表示を退場させる。
        /// 選択移動を止め、現在の見た目の位置から滑らかに移動する。
        /// </summary>
        /// <param name="worldDestination">捨て札等の移動先。</param>
        /// <param name="seconds">移動時間（秒）。</param>
        /// <param name="ease">移動のイージング。</param>
        public void SlideOutOfHand(Vector3 worldDestination, float seconds, Ease ease)
        {
            Initialize();
            if (visualRoot == null) return;
            selectionTween?.Kill();
            selectionTween = null;
            dealTween?.Kill();
            dealTween = null;
            Vector3 delta = visualRoot.parent.InverseTransformVector(worldDestination - visualRoot.position);
            Vector2 target = visualRoot.anchoredPosition + new Vector2(delta.x, delta.y);
            if (seconds <= 0f)
            {
                visualRoot.anchoredPosition = target;
                return;
            }
            dealTween = visualRoot.DOAnchorPos(target, seconds).SetEase(ease).SetUpdate(true);
        }

        /// <summary>
        /// 山札位置からカード表示を滑らかに移動する。
        /// </summary>
        public void SlideIntoHand(Vector3 worldOrigin, float seconds, Ease ease)
        {
            Initialize();
            if (visualRoot == null) return;
            selectionTween?.Kill();
            selectionTween = null;
            dealTween?.Kill();
            dealTween = null;
            Vector2 target = defaultPosition + Vector2.up * (IsSelected ? selectionOffset : 0f);
            visualRoot.anchoredPosition = target;
            if (seconds <= 0f) return;
            // LayoutGroupの管理対象を動かさず、子の表示だけを移動する。
            Vector3 delta = visualRoot.parent.InverseTransformVector(worldOrigin - visualRoot.position);
            visualRoot.anchoredPosition = target + new Vector2(delta.x, delta.y);
            dealTween = visualRoot.DOAnchorPos(target, seconds).SetEase(ease).SetUpdate(true);
        }

        /// <summary>表示参照を初期化する。</summary>
        private void Initialize()
        {
            if (initialized)
            {
                return;
            }

            if (cardButton == null)
            {
                cardButton = GetComponent<Button>();
            }

            if (visualRoot != null)
            {
                defaultPosition = visualRoot.anchoredPosition;

                if (baseImage == null)
                {
                    Transform baseTransform = visualRoot.Find("Base");
                    baseImage = baseTransform != null ? baseTransform.GetComponent<Image>() : null;
                }

                if (focusFrame == null)
                {
                    Transform existingFrame = visualRoot.Find("FocusFrame");
                    focusFrame = existingFrame != null ? existingFrame.GetComponent<Image>() : null;
                }

                // v0.1.0のPrefabでも独立したフォーカス枠を利用できるようにする。
                // 既存のBaseや絵札画像は変更せず、実行時だけ枠を作る。
                if (focusFrame == null && baseImage != null && baseImage.transform.parent == visualRoot)
                {
                    focusFrame = CreateOverlayImage("FocusFrame", visualRoot, 5f, true);
                    focusFrame.color = new Color32(111, 202, 185, 255);
                }
            }

            if (backRoot != null)
            {
                if (backImage == null)
                {
                    backImage = backRoot.GetComponent<Image>();
                }

                if (defaultBackDecoration == null)
                {
                    Transform border = backRoot.transform.Find("Border");
                    defaultBackDecoration = border != null ? border.gameObject : null;
                }
            }

            baseDefaults = new ImageDefaults(baseImage);
            backDefaults = new ImageDefaults(backImage);
            backDecorationWasActive = defaultBackDecoration != null && defaultBackDecoration.activeSelf;

            Image selectionImage = selectionFrame != null ? selectionFrame.GetComponent<Image>() : null;
            originalSelectionColor = selectionImage != null ? selectionImage.color : Color.white;
            originalFocusColor = focusFrame != null ? focusFrame.color : Color.white;

            if (focusFrame != null)
            {
                focusFrame.raycastTarget = false;
                focusFrame.gameObject.SetActive(false);

                if (cardButton != null)
                {
                    // フォーカスでカード本体の色が変わり、絵札だけ浮く現象を防ぐ。
                    cardButton.transition = Selectable.Transition.None;
                }
            }

            initialized = true;
        }

        /// <summary>
        /// 表裏と文字・イラストを更新する。
        /// </summary>
        private void RefreshFace()
        {
            bool showFront = IsFaceUp && Card.IsValid;
            RefreshDesign(showFront);

            if (frontRoot != null)
            {
                frontRoot.SetActive(showFront);
            }

            if (backRoot != null)
            {
                backRoot.SetActive(!showFront);
            }

            // 全面画像を指定した場合は数字・マーク・絵札を置き換える。
            Sprite fullFace = showFront && faceDesign != null ? faceDesign.GetFullFace(Card) : null;

            if (fullFace != null && fullFaceImage == null && frontRoot != null
                && frontRoot.transform is RectTransform faceRect)
            {
                fullFaceImage = CreateOverlayImage("FullFaceImage", faceRect, 0f, false);
                fullFaceImage.preserveAspect = true;
            }

            bool showFullFace = fullFace != null && fullFaceImage != null;

            if (fullFaceImage != null)
            {
                fullFaceImage.sprite = fullFace;
                fullFaceImage.color = Color.white;
                fullFaceImage.gameObject.SetActive(showFullFace);
            }

            Color selectedBlack = faceDesign != null ? faceDesign.BlackSuitColor : blackSuitColor;
            Color selectedRed = faceDesign != null ? faceDesign.RedSuitColor : redSuitColor;
            Color selectedJoker = faceDesign != null ? faceDesign.JokerColor : jokerColor;
            Color color = Card.IsJoker ? selectedJoker : (Card.IsRed ? selectedRed : selectedBlack);

            bool showLabels = showFront && !showFullFace;

            // 伏せ札に変更した場合、以前表示していた内容も消去する。
            string suitFallback = Card.Suit == CardSuit.None ? string.Empty : Card.Suit.ToString().Substring(0, 1);
            string rankText = Card.IsJoker ? ResolveSymbol(cornerRank, "★", "JK") : Card.RankLabel;

            if(cornerRank!=null)cornerRank.enableWordWrapping=false;
            SetLabel(cornerRank, showLabels ? rankText : string.Empty, color);
            SetLabel(cornerSuit, showLabels ? ResolveSymbol(cornerSuit, Card.SuitSymbol, suitFallback) : string.Empty, color);
            SetLabel(centerRank, showLabels ? Card.RankLabel : string.Empty, color);
            SetLabel(centerSuit, showLabels ? ResolveSymbol(centerSuit, Card.SuitSymbol, suitFallback) : string.Empty, color);

            Sprite art = showLabels ? FindFaceArt(Card.Rank) : null;
            bool showArt = faceArt != null && art != null;

            if (faceArt != null)
            {
                faceArt.sprite = art;
                faceArt.gameObject.SetActive(showArt);
            }

            if (cornerRank != null)
            {
                cornerRank.gameObject.SetActive(showLabels);
            }

            if (cornerSuit != null)
            {
                cornerSuit.gameObject.SetActive(showLabels && !Card.IsJoker);
            }

            if (centerRank != null)
            {
                centerRank.gameObject.SetActive(showLabels && !showArt);
            }

            if (centerSuit != null)
            {
                centerSuit.gameObject.SetActive(showLabels && !showArt && !Card.IsJoker);
            }
        }

        /// <summary>
        /// 現在の表裏に合わせて背景画像、配色、装飾、操作枠を反映する。
        /// </summary>
        /// <param name="showFront">表面を表示しているか</param>
        private void RefreshDesign(bool showFront)
        {
            baseDefaults.Restore(baseImage);
            backDefaults.Restore(backImage);

            if (baseImage != null)
            {
                if (showFront && faceDesign != null)
                {
                    baseImage.sprite = faceDesign.BackgroundSprite;
                    baseImage.color = faceDesign.BackgroundColor;
                }
                else if (!showFront && backDesign != null)
                {
                    baseImage.sprite = backDesign.FrameSprite;
                    baseImage.color = backDesign.FrameColor;
                }
            }

            bool customBack = backDesign != null && backDesign.BackSprite != null && backImage != null;

            if (backImage != null && backDesign != null)
            {
                if (customBack)
                {
                    backImage.sprite = backDesign.BackSprite;
                    backImage.color = backDesign.ImageTint;
                    backImage.preserveAspect = backDesign.PreserveAspect;
                }
                else
                {
                    backImage.color = backDesign.BackColor;
                }
            }

            if (defaultBackDecoration != null)
            {
                defaultBackDecoration.SetActive(!customBack && backDecorationWasActive);
            }

            Image selectionImage = selectionFrame != null ? selectionFrame.GetComponent<Image>() : null;

            if (selectionImage != null)
            {
                selectionImage.color = faceDesign != null ? faceDesign.SelectionFrameColor : originalSelectionColor;
            }

            if (focusFrame != null)
            {
                focusFrame.color = faceDesign != null ? faceDesign.FocusFrameColor : originalFocusColor;
            }
        }

        /// <summary>
        /// カード上の装飾用Imageを生成する。
        /// </summary>
        /// <param name="objectName">生成するオブジェクト名</param>
        /// <param name="parent">親RectTransform</param>
        /// <param name="padding">親の外側への余白</param>
        /// <param name="behind">他の画像より背面に置くか</param>
        /// <returns>生成したImage</returns>
        private Image CreateOverlayImage(string objectName, RectTransform parent, float padding, bool behind)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-padding, -padding);
            rect.offsetMax = new Vector2(padding, padding);

            if (behind)
            {
                rect.SetAsFirstSibling();
            }

            Image image = go.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// EventSystemからのフォーカス取得を受け取る。
        /// </summary>
        /// <param name="eventData">入力イベント</param>
        public void OnSelect(BaseEventData eventData)
        {
            focused = true;
            RefreshFocus();
        }

        /// <summary>
        /// EventSystemからのフォーカス解除を受け取る。
        /// </summary>
        /// <param name="eventData">入力イベント</param>
        public void OnDeselect(BaseEventData eventData)
        {
            focused = false;
            RefreshFocus();
        }

        /// <summary>
        /// ポインターがカードへ重なったことを受け取る。
        /// </summary>
        /// <param name="eventData">入力イベント</param>
        public void OnPointerEnter(PointerEventData eventData)
        {
            pointerOver = true;
            RefreshFocus();
        }

        /// <summary>
        /// ポインターがカードから離れたことを受け取る。
        /// </summary>
        /// <param name="eventData">入力イベント</param>
        public void OnPointerExit(PointerEventData eventData)
        {
            pointerOver = false;
            RefreshFocus();
        }

        /// <summary>
        /// 選択枠とは独立したフォーカス枠を更新する。
        /// </summary>
        private void RefreshFocus()
        {
            if (focusFrame != null)
            {
                bool show = IsFaceUp && Card.IsValid && cardButton != null && cardButton.IsInteractable()
                    && isActiveAndEnabled && (focused || pointerOver);
                focusFrame.gameObject.SetActive(show);
            }
        }

        /// <summary>
        /// 額面に対応するイラストを取得する。
        /// </summary>
        /// <param name="rank">カードの額面</param>
        /// <returns>割り当て済みのイラスト。未設定ならnull</returns>
        private Sprite FindFaceArt(CardRank rank)
        {
            if (faceDesign != null)
            {
                Sprite designArt = faceDesign.GetFaceArt(rank);

                if (designArt != null || !faceDesign.UsePrefabArtWhenMissing)
                {
                    return designArt;
                }
            }

            switch (rank)
            {
                case CardRank.Jack:
                    return jackArt;
                case CardRank.Queen:
                    return queenArt;
                case CardRank.King:
                    return kingArt;
                case CardRank.Joker:
                    return jokerArt;
                default:
                    return null;
            }
        }

        /// <summary>
        /// フォントが記号に対応している場合は記号を、対応していない場合は代替文字を取得する。
        /// </summary>
        /// <param name="label">対象テキスト</param>
        /// <param name="symbol">表示する記号</param>
        /// <param name="fallback">記号を表示できない場合の代替文字</param>
        /// <returns>表示可能な記号または代替文字</returns>
        private string ResolveSymbol(TMP_Text label, string symbol, string fallback)
        {
            if (string.IsNullOrEmpty(symbol))
            {
                return string.Empty;
            }

            return label != null && label.font != null && label.font.HasCharacter(symbol[0], true, true)
                ? symbol : fallback;
        }

        /// <summary>
        /// テキストの表示内容と文字色を更新する。
        /// </summary>
        /// <param name="label">対象テキスト</param>
        /// <param name="value">表示文字列</param>
        /// <param name="color">文字色</param>
        private void SetLabel(TMP_Text label, string value, Color color)
        {
            if (label != null)
            {
                label.text = value;
                label.color = color;
            }
        }

        /// <summary>
        /// ボタンからのクリックや決定操作をゲーム進行側へ通知する。
        /// </summary>
        private void HandleClick()
        {
            if (Card.IsValid && IsFaceUp && cardButton != null && cardButton.IsInteractable())
            {
                Clicked?.Invoke(this);
            }
        }
        /// <summary>
        /// Prefabの画像設定を保持し、テーマを解除した際に復元する。
        /// </summary>
        private readonly struct ImageDefaults
        {
            /// <summary>元の画像。</summary>
            private readonly Sprite sprite;

            /// <summary>元の色。</summary>
            private readonly Color color;

            /// <summary>元のアスペクト比維持設定。</summary>
            private readonly bool preserveAspect;

            /// <summary>
            /// 元の画像設定を記録する。
            /// </summary>
            /// <param name="image">取得元Image</param>
            public ImageDefaults(Image image)
            {
                sprite = image != null ? image.sprite : null;
                color = image != null ? image.color : Color.white;
                preserveAspect = image != null && image.preserveAspect;
            }

            /// <summary>
            /// 記録した画像設定を復元する。
            /// </summary>
            /// <param name="image">復元先Image</param>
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
