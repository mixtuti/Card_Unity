using Framework.Abilities.UI;
using DG.Tweening;
using Game.Characters;
using Game.Cards.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Daifugo
{
    /// <summary>各席の名前・アイコン・順位・残り枚数を表示する。手札の実データは受け取らない。</summary>
    public sealed class DaifugoSeatView : MonoBehaviour
    {
        /// <summary>実プレイヤーの称号を名前欄に表示する。</summary>
        public void PresentLocalTitle(bool localPlayer) => Framework.Customization.CustomizationSeatTitle.Present(playerName,localPlayer);


        /// <summary>通信で許可された公開情報を、既存の座席レイアウトで描画する。</summary>
        internal void PresentOnline(Game.Online.OnlineTurnTable table,int actor)
        {
            table.PresentSeat(icon,playerName,status,points,turnFrame,ref portrait,actor);
            if(preview!=null) table.PresentPreview(preview,actor);
            if(detailsButton!=null)detailsButton.transform.SetAsLastSibling();
        }
        [Header("表示参照")]
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text playerName;
        [SerializeField] private TMP_Text status;
        [SerializeField] private TMP_Text points;
        [SerializeField] private Outline turnFrame;
        [SerializeField] private CardHandView preview;
        [Header("表示設定")]
        [SerializeField] private Color defaultAccent = new Color32(242, 206, 118, 255);
        [SerializeField, Min(0)] private float iconFrameWidth = 3f;
        private CircularCutinPortrait portrait;
        private CharacterAppearanceData style;
        private Button detailsButton;
        private System.Action detailsAction;
        /// <summary>順位ラベルの演出。席の再利用や破棄時に元のスケールへ戻す。</summary>
        private Tween finishPulse;
        private Vector3 finishBaseScale;

        /// <summary>上がった席の順位ラベルを短く拡大して戻す。</summary>
        public void PlayFinishPulse(float duration, float scale)
        {
            StopFinishPulse();
            if (status == null || duration <= 0f || scale <= 1f) return;
            var rect = status.rectTransform;
            finishBaseScale = rect.localScale;
            finishPulse = DOTween.Sequence().SetUpdate(true)
                .Append(rect.DOScale(finishBaseScale * scale, duration * .45f).SetEase(Ease.OutBack))
                .Append(rect.DOScale(finishBaseScale, duration * .55f).SetEase(Ease.OutCubic))
                .OnKill(() => { if (rect != null) rect.localScale = finishBaseScale; finishPulse = null; });
        }

        private void StopFinishPulse()
        {
            if (finishPulse != null) finishPulse.Kill();
        }

        private void OnDisable() => StopFinishPulse();

        /// <summary>円形マスクの元Imageが無効でも、透明な操作面から詳細を開ける。</summary>
        public void BindAbilityDetails(System.Action action)
        {
            detailsAction = action;
            if (detailsButton != null || icon == null) return;
            var hit = new GameObject("AbilityDetailsButton", typeof(RectTransform), typeof(Image), typeof(Button));
            hit.layer = icon.gameObject.layer;
            var rect = (RectTransform)hit.transform;
            rect.SetParent(icon.transform, false); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var graphic = hit.GetComponent<Image>(); graphic.color = Color.clear; graphic.raycastTarget = true;
            detailsButton = hit.GetComponent<Button>(); detailsButton.targetGraphic = graphic;
            detailsButton.transition = Selectable.Transition.None;
            Framework.Audio.UIButtonSound.Attach(detailsButton);
            detailsButton.onClick.AddListener(() => detailsAction?.Invoke());
        }
        public CardHandView Preview => preview;
        /// <summary>必須表示参照の有無。</summary>
        public bool IsConfigured => icon != null && playerName != null && status != null && points != null && turnFrame != null &&
            (preview == null || preview.IsConfigured);

        /// <summary>選択されたキャラの共通外観を席に適用する。</summary>
        public void SetIdentity(string name, CharacterData character)
        {
            StopFinishPulse();
            playerName.text = name;
            style = character != null ? character.EquippedAppearance : null;
            if (portrait == null && icon != null) portrait = CircularCutinPortrait.Create(icon);
            if (portrait != null) portrait.Apply(style != null ? style.NormalIcon : null,
                style != null ? style.PrimaryColor : defaultAccent, iconFrameWidth, style);
            if (turnFrame != null) turnFrame.effectColor = style != null ? style.AccentColor : defaultAccent;
        }

        /// <summary>公開情報を描画する。伏せ札の実カードは表示しない。</summary>
        public void Render(DaifugoSeat seat, bool active, bool passed, int? remainingUses = null, bool hasAbility = false, string abilityStatus = "", bool darkened = false)
        {
            string rank = seat.PreviousRank > 0 ? DaifugoMatch.RankName(seat.PreviousRank) + " / " : "";
            status.text = seat.Fallen ? "大貧民・都落ち" : seat.Rank > 0 ? DaifugoMatch.RankName(seat.Rank) :
                rank + (active ? "手番 / " : passed ? "パス / " : "") + "残り " + seat.CardCount + " 枚";
            if (seat.Rank == 0 && hasAbility) status.text += !string.IsNullOrEmpty(abilityStatus) ? " / " + abilityStatus : remainingUses.HasValue ? " / 能力 " + remainingUses + "回" : " / 能力 ∞";
            points.text = seat.Points + " 点";
            if (turnFrame != null) turnFrame.enabled = active || seat.Rank == 1;
            if (portrait != null && style != null)
            {
                Sprite face = darkened && style.BlackenedIcon != null ? style.BlackenedIcon : seat.Rank > 0 && seat.Rank < DaifugoMatch.SeatCount && seat.CardCount == 0 && !seat.Fallen && style.HappyIcon != null ? style.HappyIcon :
                    seat.Rank == DaifugoMatch.SeatCount && style.SadIcon != null ? style.SadIcon : style.NormalIcon;
                portrait.Apply(face, style.PrimaryColor, iconFrameWidth, style);
            }
        }
    }
}
