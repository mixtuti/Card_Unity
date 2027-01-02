using Framework.Audio;
using System;
using Game.Cards.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Table.UI
{
    /// <summary>
    /// 卓上の1席分の名前、アイコン、得点、手札を表示する。
    /// ポーカー固有のルールは担当しない。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerSeatView : MonoBehaviour
    {
        /// <summary>実プレイヤーの称号を名前欄に表示する。</summary>
        public void PresentLocalTitle(bool localPlayer) => Framework.Customization.CustomizationSeatTitle.Present(nameLabel,localPlayer);

        private Framework.Abilities.UI.CircularCutinPortrait onlinePortrait;
        /// <summary>オンラインで受信した外観を表示する。ソロ用の装備解決から独立。</summary>
        public void PresentOnlineAppearance(Framework.Abilities.UI.CharacterAppearanceData style, Framework.Customization.CustomizationItemData title)
        {
            if(iconImage!=null && style!=null && style.NormalIcon!=null &&
                (iconImage.transform.parent==null || iconImage.transform.parent.GetComponent<Mask>()==null))
            {
                if(onlinePortrait==null)onlinePortrait=Framework.Abilities.UI.CircularCutinPortrait.Create(iconImage);
                onlinePortrait.Apply(statusAppearanceActive&&statusIcon!=null?statusIcon:style.NormalIcon,style.AccentColor,3f,style,statusAppearanceActive?statusIconMultiplier:Color.white);
                iconImage.enabled=false;
            }
            Framework.Customization.CustomizationSeatTitle.PresentItem(nameLabel,title);
        }

        /// <summary>表示名。Inspectorで変更できる。</summary>
        [Header("プレイヤー情報")]
        [SerializeField]
        private string playerName = "Player";

        /// <summary>使用するアイコン画像（任意）。</summary>
        [SerializeField]
        private Sprite playerIcon;

        /// <summary>名前を表示するラベル。</summary>
        [Header("UI参照")]
        [SerializeField]
        private TMP_Text nameLabel;

        /// <summary>アイコン画像を表示するImage。</summary>
        [SerializeField]
        private Image iconImage;

        /// <summary>点数を表示するラベル。</summary>
        [SerializeField]
        private TMP_Text pointsLabel;

        /// <summary>役名やその局の状態を表示するラベル。</summary>
        [SerializeField]
        private TMP_Text detailLabel;

        /// <summary>能力残量の専用ラベル（任意）。未設定なら役名の下に表示する。</summary>
        [SerializeField]
        private TMP_Text abilityStatusLabel;

        /// <summary>既存役名を維持したまま残量表示を更新するための元文字列。</summary>
        private string baseDetail = "";
        /// <summary>詳細を開くための実行時ボタンとコールバック。</summary>
        private Button abilityDetailButton, abilityIconButton;
        /// <summary>席のアイコンや残量表示が押されたときに実行する処理。</summary>
        private Action abilityStatusClick;

        /// <summary>試合中だけ適用する外観と状態ラベル。元の名前・Spriteは保持する。</summary>
        private bool statusAppearanceActive;
        private string statusSuffix = "";
        private Sprite statusIcon;
        private Color statusIconMultiplier = Color.white;
        private Color normalIconColor = Color.white;

        /// <summary>この席の手札UI。</summary>
        [SerializeField]
        private CardHandView handView;

        /// <summary>席の演出コンポーネント。未設定なら実行時に生成する。</summary>
        [Header("演出（任意）")]
        [SerializeField]
        private PlayerSeatEffects effects;

        /// <summary>表示名を取得する。</summary>
        public string PlayerName => string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName;

        /// <summary>現在のプレイヤーアイコン。カットインなど別UIの表示にも使用できる。</summary>
        public Sprite PlayerIcon => playerIcon;

        /// <summary>手札UIを取得する。</summary>
        public CardHandView HandView => handView;

        /// <summary>必要な参照が揃っているかを取得する。</summary>
        public bool IsConfigured => handView != null && handView.IsConfigured &&
            nameLabel != null && iconImage != null && pointsLabel != null && detailLabel != null;

        /// <summary>外部のキャラクター選択等から名前とアイコンを変更する。</summary>
        /// <param name="displayName">プレイヤー表示名</param>
        /// <param name="icon">アイコンSprite。nullならアイコンを表示しない</param>
        public void SetIdentity(string displayName, Sprite icon)
        {
            playerName = displayName;
            playerIcon = icon;
            RefreshIdentity();
        }

        /// <summary>Inspectorの名前とアイコンを表示に反映する。</summary>
        private void Awake()
        {
            RefreshIdentity();
        }

        /// <summary>名前・アイコンを更新する。</summary>
        [ContextMenu("名前・アイコンを反映")]
        public void RefreshIdentity()
        {
            if (nameLabel != null) nameLabel.text = PlayerName + statusSuffix;
            if (iconImage != null)
            {
                Sprite sprite = statusAppearanceActive && statusIcon != null ? statusIcon : playerIcon;
                iconImage.sprite = sprite;
                iconImage.preserveAspect = true;
                iconImage.enabled = sprite != null;
                if (statusAppearanceActive) iconImage.color = normalIconColor * statusIconMultiplier;
            }
        }

        /// <summary>一時的な状態アイコン・乗算色・名前の補足を表示する。元のキャラクター設定は変更しない。</summary>
        public void SetStatusAppearance(string suffix, Sprite replacement = null, Color? multiplier = null)
        {
            bool active = !string.IsNullOrEmpty(suffix) || replacement != null || multiplier.HasValue;
            if (iconImage != null)
            {
                if (active && !statusAppearanceActive) normalIconColor = iconImage.color;
                else if (!active && statusAppearanceActive) iconImage.color = normalIconColor;
            }
            statusAppearanceActive = active;
            statusSuffix = suffix ?? "";
            statusIcon = replacement;
            statusIconMultiplier = multiplier ?? Color.white;
            RefreshIdentity();
        }

        /// <summary>通常の見た目に戻す。</summary>
        public void ClearStatusAppearance() => SetStatusAppearance("");

        /// <summary>局勝利または総合優勝の枠を反映する。</summary>
        /// <param name="won">局勝者か</param>
        /// <param name="champion">総合優勝者か</param>
        public void PresentWinner(bool won, bool champion)
        {
            if (won || champion) EnsureEffects();
            if (effects != null) effects.SetWinner(won, champion);
        }

        /// <summary>役成立演出を開始する。</summary>
        /// <param name="role">表示する役名</param>
        public void ShowStrongHand(string role)
        {
            EnsureEffects();
            effects.PlayStrongHand(role, detailLabel);
        }

        /// <summary>役名演出を解除する。</summary>
        public void HideStrongHand()
        {
            if (effects != null) effects.HideRole();
        }

        /// <summary>席の装飾をすべて解除する。</summary>
        public void ClearEffects()
        {
            if (effects != null) effects.Clear();
        }

        /// <summary>設定済みの演出コンポーネントを利用し、なければ追加する。</summary>
        private void EnsureEffects()
        {
            if (effects == null) effects = GetComponent<PlayerSeatEffects>();
            if (effects == null) effects = gameObject.AddComponent<PlayerSeatEffects>();
        }

        /// <summary>Play Mode中、点数や役を変えずに勝利と大役の演出を確認する。</summary>
        [ContextMenu("勝利・大役演出をプレビュー（Play Mode）")]
        private void PreviewEffects()
        {
            if (!Application.isPlaying) return;
            PresentWinner(true, false);
            ShowStrongHand("STRAIGHT FLUSH");
        }

        /// <summary>Play Mode中の演出プレビューを解除する。</summary>
        [ContextMenu("演出プレビューを解除（Play Mode）")]
        private void ClearPreview()
        {
            if (Application.isPlaying) ClearEffects();
        }

        /// <summary>得点と役などの状態を更新する。</summary>
        /// <param name="points">表示用の点数文字列</param>
        /// <param name="detail">役名または席の状態</param>
        public void Present(string points, string detail)
        {
            RefreshIdentity();
            if (pointsLabel != null) pointsLabel.text = points;
            baseDetail = detail ?? "";
            if (detailLabel != null) detailLabel.text = baseDetail;
        }

        /// <summary>公開能力の簡易表示を更新する。通常ルールでは空文字を渡す。</summary>
        public void PresentAbilityStatus(string status, Action openDetails = null)
        {
            status = status ?? "";
            bool show = !string.IsNullOrEmpty(status);
            abilityStatusClick = openDetails;
            if (abilityStatusLabel != null) abilityStatusLabel.text = status;
            else if (detailLabel != null)
                detailLabel.text = baseDetail + (show ? "\n" + status : "");
            if (show && openDetails != null)
            {
                if (abilityDetailButton == null && (abilityStatusLabel != null || detailLabel != null))
                    abilityDetailButton = AddAbilityButton((abilityStatusLabel != null ? abilityStatusLabel : detailLabel).rectTransform, "AbilityDetails");
                if (abilityIconButton == null && iconImage != null)
                    abilityIconButton = AddAbilityButton(iconImage.rectTransform, "AbilityIconDetails");
            }
            if (abilityDetailButton != null) abilityDetailButton.gameObject.SetActive(show && openDetails != null);
            if (abilityIconButton != null) abilityIconButton.gameObject.SetActive(show && openDetails != null && iconImage.enabled);
        }

        /// <summary>既存のアイコン・役名ラベルを改変せず、透明なクリック領域を重ねる。</summary>
        private Button AddAbilityButton(RectTransform parent, string objectName)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            Image hit = go.GetComponent<Image>();
            hit.color = new Color(1, 1, 1, .003f);
            Button button = go.GetComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            UIButtonSound.Attach(button);
            button.onClick.AddListener(() => abilityStatusClick?.Invoke());
            return button;
        }
    }
}
