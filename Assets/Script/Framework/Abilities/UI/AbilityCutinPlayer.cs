using Framework.Audio;
using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Framework.Abilities.UI
{
    /// <summary>固有・連携能力のカットインを順番に再生する。ゲーム固有のロジックや保存には依存しない。</summary>
    [DisallowMultipleComponent]
    public sealed class AbilityCutinPlayer : MonoBehaviour
    {
        /// <summary>操作を覆うオーバーレイ。常時有効なこのコンポーネントの子に置く。</summary>
        [Header("UI参照")]
        [SerializeField] private CanvasGroup overlay;
        /// <summary>スライドするカットイン本体。</summary>
        [SerializeField] private RectTransform banner;
        /// <summary>固有・連携で色が変わる帯。</summary>
        [SerializeField] private Image accent;
        /// <summary>能力種別・能力名・発動者名・説明のラベル。</summary>
        [SerializeField] private TMP_Text categoryText;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text actorText;
        [SerializeField] private TMP_Text detailText;
        /// <summary>発動者・連携相手の画像。任意。</summary>
        [SerializeField] private Image actorImage;
        [SerializeField] private Image partnerImage;
        /// <summary>連携相手の表示グループ。任意。</summary>
        [SerializeField] private GameObject partnerRoot;
        /// <summary>現在のカットインを飛ばすボタン。任意。</summary>
        [SerializeField] private Button skipButton;
        /// <summary>SE用AudioSource。任意。</summary>
        [SerializeField] private AudioSource audioSource;

        /// <summary>登場・静止・退場に使う秒数（TimeScale非依存）。</summary>
        [Header("演出調整")]
        [SerializeField, Min(0)] private float enterSeconds = 0.2f;
        [SerializeField, Min(0)] private float holdSeconds = 0.8f;
        [SerializeField, Min(0)] private float exitSeconds = 0.2f;
        /// <summary>残り回数と蓄積の変化も効果欄に表示する。</summary>
        [SerializeField] private bool showUsageChanges = true;
        /// <summary>画面に入る際の移動距離。</summary>
        [SerializeField] private float slideDistance = 240f;
        /// <summary>固有・連携能力のテーマ色。</summary>
        [SerializeField] private Color abilityColor = new Color(0.24f, 0.53f, 0.48f, 1);
        [SerializeField] private Color bondColor = new Color(0.78f, 0.55f, 0.24f, 1);
        /// <summary>既存のSE素材を登録できる。</summary>
        [SerializeField] private AudioClip abilitySound;
        [SerializeField] private AudioClip bondSound;

        /// <summary>キャラクターごとの専用イラスト。未登録なら通常アイコンを使う。</summary>
        [Header("カットイン専用画像（任意）")]
        [SerializeField] private AbilityCutinPortrait[] portraitOverrides = Array.Empty<AbilityCutinPortrait>();

        /// <summary>再生待ちの発動通知。</summary>
        [SerializeField] private CharacterAppearanceData[] characterAppearances = Array.Empty<CharacterAppearanceData>();
        [SerializeField] private bool circularPortraits = true;
        [SerializeField, Min(0)] private float portraitFrameWidth = 4f;
        private CircularCutinPortrait actorCircle;
        private CircularCutinPortrait partnerCircle;
        private Color defaultBackground;
        private Color defaultTitle;
        private Color defaultLine;
        /// <summary>元のカットイン画像のTint。黒化解除時にも維持する。</summary>
        private Color defaultActorTint = Color.white;
        private Color defaultPartnerTint = Color.white;
        private Image backgroundImage;
        private Image bottomLine;
        [Header("連携グラデーション")]
        [SerializeField] private bool bondGradient = true;
        [SerializeField]
        [Range(0f, 1f)] private float bondBackgroundStrength = 0.65f;
        private CutinHorizontalGradient backgroundGradient;
        private CutinHorizontalGradient accentGradient;
        /// <summary>演出を受け付けられる状態か。</summary>
        public bool CanPlay => initialized && isActiveAndEnabled;
        /// <summary>再生待ちの発動通知。</summary>
        private readonly Queue<QueuedCutin> pending = new Queue<QueuedCutin>();
        /// <summary>表示内容と先行演出を待つ時間。</summary>
        private sealed class QueuedCutin
        {
            public AbilityCutinRequest Request;
            public float Delay;
        }
        /// <summary>再生前に選択されていたUIと、その取得状態。</summary>
        private GameObject previousSelection;
        private bool capturedFocus;
        /// <summary>現在再生中のTween。</summary>
        private Sequence sequence;
        /// <summary>帯の通常位置。</summary>
        private Vector2 restPosition;
        /// <summary>表示初期化が済んでいるか。</summary>
        private bool initialized;

        /// <summary>演出または待機中の通知があるか。ゲーム側の操作抑止に使用できる。</summary>
        public bool IsPlaying => sequence != null || pending.Count > 0;
        /// <summary>再生が全て終了したときの通知。</summary>
        public event Action Finished;

        /// <summary>表示先を初期化して非表示にする。参照不足なら演出のみ無効。</summary>
        private void Awake()
        {
            initialized = overlay != null && overlay.gameObject != gameObject &&
                overlay.transform.IsChildOf(transform) && banner != null && titleText != null;
            if (!initialized)
            {
                Debug.LogWarning("AbilityCutinPlayer: Overlay（子）・Banner・Title Textを登録してください。", this);
                return;
            }
            restPosition = banner.anchoredPosition;
            backgroundImage = banner.GetComponent<Image>();
            Transform line = banner.Find("BottomLine");
            bottomLine = line != null ? line.GetComponent<Image>() : null;
            defaultBackground = backgroundImage != null ? backgroundImage.color : Color.black;
            backgroundGradient = GetGradient(backgroundImage);
            accentGradient = GetGradient(accent);
            defaultTitle = titleText.color;
            defaultLine = bottomLine != null ? bottomLine.color : Color.white;
            defaultActorTint = actorImage != null ? actorImage.color : Color.white;
            defaultPartnerTint = partnerImage != null ? partnerImage.color : Color.white;
            if (circularPortraits)
            {
                actorCircle = CircularCutinPortrait.Create(actorImage);
                partnerCircle = CircularCutinPortrait.Create(partnerImage);
            }
            Hide();
        }

        /// <summary>スキップボタンの購読。</summary>
        private void OnEnable()
        {
            if (skipButton != null) skipButton.onClick.AddListener(SkipCurrent);
        }

        /// <summary>シーン遷移等ではTweenを止め、操作ブロックを解除する。</summary>
        private void OnDisable()
        {
            if (skipButton != null) skipButton.onClick.RemoveListener(SkipCurrent);
            CancelAll();
        }

        /// <summary>通知を追加し、再生していなければ開始する。</summary>
        public void Enqueue(AbilityCutinRequest request, float delayBefore = 0f)
        {
            if (!initialized || !isActiveAndEnabled || request?.Activation == null) return;
            pending.Enqueue(new QueuedCutin { Request = request, Delay = Mathf.Max(0, delayBefore) });
            if (sequence == null)
            {
                if (!capturedFocus && EventSystem.current != null)
                {
                    previousSelection = EventSystem.current.currentSelectedGameObject;
                    capturedFocus = true;
                    EventSystem.current.SetSelectedGameObject(null);
                }
                PlayNext();
            }
        }

        /// <summary>次の通知の内容を反映してTweenを開始する。</summary>
        private void PlayNext()
        {
            if (pending.Count == 0)
            {
                Hide();
                RestoreFocus();
                Finished?.Invoke();
                return;
            }
            QueuedCutin item = pending.Dequeue();
            if (item.Delay > 0)
            {
                Hide();
                sequence = DOTween.Sequence().SetUpdate(true).AppendInterval(item.Delay)
                    .OnComplete(() => { sequence = null; StartCutin(item.Request); });
                WatchExternalKill(sequence);
                return;
            }
            StartCutin(item.Request);
        }

        /// <summary>待機後または即時に実際の帯アニメーションを開始する。</summary>
        private void StartCutin(AbilityCutinRequest request)
        {
            AbilityActivation activation = request.Activation;
            bool bond = activation.IsBond;
            if (categoryText != null) categoryText.text = request.CategoryOverride ?? (bond ? "連携能力 発動" : "固有能力 発動");
            titleText.text = string.IsNullOrEmpty(activation.DisplayName) ? activation.AbilityId : activation.DisplayName;
            if (actorText != null) actorText.text = bond ? request.ActorName + " × " + request.PartnerName : request.ActorName;
            if (detailText != null)
            {
                string detail = activation.Detail ?? "";
                string usage = showUsageChanges ? activation.Usage?.Describe() : null;
                if (!string.IsNullOrEmpty(usage))
                    detail += (string.IsNullOrEmpty(detail) ? "" : " / ") + usage;
                detailText.text = detail;
            }
            CharacterAppearanceData actorStyle = request.ActorBlackened
                ? (request.ActorAppearance ?? FindAppearance(request.ActorId))
                : (FindAppearance(request.ActorId) ?? request.ActorAppearance);
            CharacterAppearanceData partnerStyle = !bond ? null : request.PartnerBlackened
                ? (request.PartnerAppearance ?? FindAppearance(request.PartnerId))
                : (FindAppearance(request.PartnerId) ?? request.PartnerAppearance);
            Color fallbackColor = bond ? bondColor : abilityColor;
            Color left = request.ActorBlackened ? (actorStyle != null ? actorStyle.BlackenedPrimaryColor : CharacterAppearanceData.DefaultBlackenedPrimary) :
                (actorStyle != null ? actorStyle.PrimaryColor : fallbackColor);
            Color right = request.PartnerBlackened ? (partnerStyle != null ? partnerStyle.BlackenedPrimaryColor : CharacterAppearanceData.DefaultBlackenedPrimary) :
                (partnerStyle != null ? partnerStyle.PrimaryColor : fallbackColor);
            left = request.ActorColorOverride ?? left;
            right = request.PartnerColorOverride ?? right;
            Color primary = bond ? Color.Lerp(left, right, 0.5f) : left;
            Color actorFrame = request.ActorBlackened ? (actorStyle != null ? actorStyle.BlackenedAccentColor : CharacterAppearanceData.DefaultBlackenedAccent) :
                (actorStyle != null ? actorStyle.AccentColor : defaultLine);
            Color partnerFrame = request.PartnerBlackened ? (partnerStyle != null ? partnerStyle.BlackenedAccentColor : CharacterAppearanceData.DefaultBlackenedAccent) :
                (partnerStyle != null ? partnerStyle.AccentColor : defaultLine);
            actorFrame = request.ActorColorOverride ?? actorFrame;
            partnerFrame = request.PartnerColorOverride ?? partnerFrame;
            Color highlight = bond ? Color.Lerp(actorFrame, partnerFrame, 0.5f) : actorFrame;
            bool themed = actorStyle != null || partnerStyle != null || request.ActorBlackened || request.PartnerBlackened ||
                activation.AbilityId == "presentation:twinStart";
            if (accent != null) accent.color = primary;
            if (backgroundImage != null) backgroundImage.color = themed ? Color.Lerp(defaultBackground, primary, 0.28f) : defaultBackground;
            if (backgroundGradient != null) backgroundGradient.Apply(bond && bondGradient, Color.Lerp(defaultBackground, left, bondBackgroundStrength), Color.Lerp(defaultBackground, right, bondBackgroundStrength));
            if (accentGradient != null) accentGradient.Apply(bond && bondGradient, left, right);
            if (bottomLine != null) bottomLine.color = request.HighlightOverride ?? (themed ? highlight : defaultLine);
            titleText.color = request.HighlightOverride ?? (themed ? highlight : defaultTitle);
            if (partnerRoot != null) partnerRoot.SetActive(bond);
            Sprite actorSprite = ResolvePortrait(request.ActorId, actorStyle, request.ActorSprite, request.ActorBlackened, out Color actorTint);
            Color partnerTint = Color.white;
            Sprite partnerSprite = bond ? ResolvePortrait(request.PartnerId, partnerStyle, request.PartnerSprite, request.PartnerBlackened, out partnerTint) : null;
            if (actorCircle != null) actorCircle.Apply(actorSprite, actorFrame, portraitFrameWidth, actorStyle, actorTint);
            else SetPortrait(actorImage, actorSprite, defaultActorTint * actorTint);
            if (partnerCircle != null) partnerCircle.Apply(partnerSprite, partnerFrame, portraitFrameWidth, partnerStyle, partnerTint);
            else SetPortrait(partnerImage, partnerSprite, defaultPartnerTint * partnerTint);

            overlay.gameObject.SetActive(true);
            overlay.alpha = 0f;
            overlay.blocksRaycasts = true;
            overlay.interactable = true;
            if (skipButton != null && EventSystem.current != null && skipButton.gameObject.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(skipButton.gameObject);
            banner.anchoredPosition = restPosition + Vector2.left * slideDistance;
            AudioClip clip = !bond && actorStyle != null && actorStyle.CutinSound != null ? actorStyle.CutinSound : (bond ? bondSound : abilitySound);
            if (request.CategoryOverride != null && (!activation.IsProgress || request.SoundOverride != null)) clip = request.SoundOverride;
            float hold = Mathf.Max(0f, request.HoldOverride ?? holdSeconds);
            // 専用音源があれば優先し、音量は共通のSE設定で管理する。
            var audio = AudioManager.Instance;
            if (audio != null)
            {
                string id = bond ? "se.cutin.bond" : "se.cutin.ability";
                if (activation.AbilityId != null && activation.AbilityId.StartsWith("hand:", System.StringComparison.Ordinal))
                {
                    string rankId = "se.hand." + activation.AbilityId.Substring(5);
                    id = audio.HasSound(rankId) || clip != null ? rankId : "se.hand.special";
                }
                if (activation.AbilityId == "presentation:twinSwitch" || activation.AbilityId == "presentation:twinStart")
                    id = audio.HasSound("se.ability.switch") ? "se.ability.switch" : "se.cutin.ability";
                audio.PlaySe(id, clip);
            }
            else if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
            if (enterSeconds <= 0 && hold <= 0 && exitSeconds <= 0)
            {
                // ゼロ秒設定でも再帰せず、1フレーム後に完了させる。
                sequence = DOTween.Sequence().SetUpdate(true).AppendInterval(0.001f);
            }
            else
            {
                sequence = DOTween.Sequence().SetUpdate(true)
                    .Append(overlay.DOFade(1f, Mathf.Max(0, enterSeconds)))
                    .Join(banner.DOAnchorPos(restPosition, Mathf.Max(0, enterSeconds)).SetEase(Ease.OutCubic))
                    .AppendInterval(hold)
                    .Append(overlay.DOFade(0f, Mathf.Max(0, exitSeconds)))
                    .Join(banner.DOAnchorPos(restPosition + Vector2.right * slideDistance, Mathf.Max(0, exitSeconds)).SetEase(Ease.InCubic));
            }
            sequence.OnComplete(CompleteCurrent);
            WatchExternalKill(sequence);
        }

        /// <summary>キャラクターIDから共通外観を取得する。</summary>
        /// <summary>登録済みの外観設定を取得する。</summary>
        public CharacterAppearanceData GetCharacterAppearance(string id) => FindAppearance(id);

        /// <summary>既存画像にグラデーション用メッシュ効果を追加する。</summary>
        private static CutinHorizontalGradient GetGradient(Image image)
        {
            if (image == null) return null;
            var effect = image.GetComponent<CutinHorizontalGradient>();
            return effect != null ? effect : image.gameObject.AddComponent<CutinHorizontalGradient>();
        }

        private CharacterAppearanceData FindAppearance(string id)
        {
            if (string.IsNullOrEmpty(id) || characterAppearances == null) return null;
            foreach (CharacterAppearanceData item in characterAppearances)
                if (item != null && string.Equals(item.CharacterId, id, StringComparison.Ordinal)) return Framework.Customization.CustomizationAppearance.Resolve(id, item);
            return null;
        }

        /// <summary>登録済み専用画像をIDで検索し、なければ現在の席のアイコンを使う。</summary>
        private Sprite FindPortrait(string characterId, Sprite fallback)
        {
            if (!string.IsNullOrEmpty(characterId) && portraitOverrides != null)
                foreach (AbilityCutinPortrait item in portraitOverrides)
                    if (item != null && item.Sprite != null && string.Equals(item.CharacterId, characterId, StringComparison.Ordinal))
                        return item.Sprite;
            return fallback;
        }

        /// <summary>黒化専用画像を優先し、未登録なら元のカットイン画像に暗い乗算色を適用する。</summary>
        private Sprite ResolvePortrait(string id, CharacterAppearanceData style, Sprite fallback, bool blackened, out Color tint)
        {
            tint = Color.white;
            if (blackened && style != null)
            {
                if (style.BlackenedCutinPortrait != null) return style.BlackenedCutinPortrait;
                if (style.BlackenedIcon != null) return style.BlackenedIcon;
            }
            if (blackened) tint = style != null ? style.BlackenedFallbackTint : CharacterAppearanceData.DefaultBlackenedTint;
            if (style != null && style.CutinPortrait != null) return style.CutinPortrait;
            return FindPortrait(id, style != null && style.NormalIcon != null ? style.NormalIcon : fallback);
        }

        /// <summary>画像未登録時は画像だけ非表示にして、名前で表示する。</summary>
        private static void SetPortrait(Image image, Sprite sprite, Color tint)
        {
            if (image == null) return;
            image.sprite = sprite;
            image.color = tint;
            image.enabled = sprite != null;
            image.preserveAspect = true;
        }

        /// <summary>外部からTweenが停止されても入力ブロックを残さない。</summary>
        private void WatchExternalKill(Sequence watched)
        {
            watched.OnKill(() =>
            {
                if (sequence != watched) return;
                sequence = null;
                pending.Clear();
                if (initialized && overlay != null && banner != null) Hide();
                RestoreFocus();
            });
        }

        /// <summary>現在の再生を完了し、次の通知へ進む。</summary>
        private void CompleteCurrent()
        {
            sequence = null;
            PlayNext();
        }

        /// <summary>現在の演出だけ飛ばす。能力効果には影響しない。</summary>
        public void SkipCurrent()
        {
            if (sequence == null) return;
            Sequence current = sequence;
            sequence = null;
            current.Kill(false);
            PlayNext();
        }

        /// <summary>すべての演出をキャンセルして表示・入力ブロックを解除する。</summary>
        public void CancelAll()
        {
            pending.Clear();
            Sequence current = sequence;
            sequence = null;
            current?.Kill(false);
            if (initialized && overlay != null && banner != null) Hide();
            RestoreFocus();
        }

        /// <summary>キーボード・コントローラー操作の選択を再生前へ戻す。</summary>
        private void RestoreFocus()
        {
            if (!capturedFocus) return;
            if (EventSystem.current != null)
            {
                GameObject current = EventSystem.current.currentSelectedGameObject;
                if (current == null || skipButton != null && current == skipButton.gameObject)
                    EventSystem.current.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
            }
            previousSelection = null;
            capturedFocus = false;
        }

        /// <summary>通常の盤面に入力を戻す。</summary>
        private void Hide()
        {
            overlay.alpha = 0f;
            overlay.blocksRaycasts = false;
            overlay.interactable = false;
            banner.anchoredPosition = restPosition;
            overlay.gameObject.SetActive(false);
        }
    }
}
